using UnityEngine;
using MyDefense.Shared.Contracts;
using MyDefense.Battle;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Combat;
using Fusion;
using System.Collections.Generic;

public class UnitAttack : MonoBehaviour, IAlienAttackSnapshotConsumer
{
    [Header("Battle Settings")]
    public float range = 100f;      // Legacy fallback until a calculated snapshot is supplied.
    public float fireRate = 1f;    
    public GameObject bulletPrefab;

    [SerializeField] private float targetSearchInterval = 0.2f;
    private float nextTargetSearchTime;

    private const int MaxShotsPerUpdate = 4;
    private double fireCountdown;
    private Transform target;
    private UnitData cachedUnitData;

    private AlienAttackSnapshot attackSnapshot;
    private bool hasAttackSnapshot;
    private BattleWaveStateAuthority battleAuthority;
    private bool boardBound;
    // Unity treats a destroyed authority as null. Retain that binding so a network unit
    // cannot switch to local projectile simulation while its runner is shutting down.
    private bool HasFusionBinding => !ReferenceEquals(battleAuthority, null);
    private bool HasLiveBattleAuthority => battleAuthority != null && battleAuthority.IsSpawnedForAccess
        && battleAuthority.Object != null && battleAuthority.Object.IsValid
        && battleAuthority.Runner != null && battleAuthority.Runner.IsRunning;
    private BattleProjectileSpawner projectileSpawner;
    private bool missingProjectilePipelineLogged;
    private BattleUnitSkillCast basicSkill;
    private BattleUnitSkillCast activeSkill;
    private long casterSpecies;
    private string casterSession;
    private TickTimer specialCooldown;
    private byte nextBasicPattern;
    private float nextSpecialSearch;
    private readonly List<BattleMonsterNetworkState> castTargets = new();

    private void Awake()
    {
        cachedUnitData = GetComponent<UnitData>();
        battleAuthority = FindFirstObjectByType<BattleWaveStateAuthority>();
    }

    // The owning board calls this when it creates or reconciles an occupied slot.
    internal bool BindBoardAuthority(BattleWaveStateAuthority authority)
    {
        if (authority == null) return false;
        // Free-standing lab attackers have no slot. The live board binds even
        // if Awake already found this authority.
        boardBound = true;
        if (ReferenceEquals(battleAuthority, authority)) return false;
        battleAuthority = authority;
        projectileSpawner = null;
        hasAttackSnapshot = false;
        target = null;
        casterSession = null;
        basicSkill = null;
        activeSkill = null;
        fireCountdown = 0f;
        nextTargetSearchTime = 0f;
        return true;
    }

    private void OnDisable()
    {
        target = null;
        nextTargetSearchTime = 0f;
    }

    public void ApplyAttackSnapshot(AlienAttackSnapshot snapshot)
    {
        if (cachedUnitData == null)
        {
            Debug.LogError("[UnitAttack] ApplyAttackSnapshot rejected: cachedUnitData is null.");
            return;
        }

        if (snapshot.AttackerServerId != cachedUnitData.serverId)
        {
            Debug.LogError($"[UnitAttack] ApplyAttackSnapshot rejected: AttackerServerId ({snapshot.AttackerServerId}) does not match serverId ({cachedUnitData.serverId}).");
            return;
        }

        if (snapshot.Damage <= 0f || snapshot.AttackRate <= 0f || snapshot.Range <= 0f)
        {
            Debug.LogError($"[UnitAttack] ApplyAttackSnapshot rejected: invalid stats (Damage:{snapshot.Damage}, AttackRate:{snapshot.AttackRate}, Range:{snapshot.Range}).");
            return;
        }

        attackSnapshot = snapshot;
        hasAttackSnapshot = true;
        Debug.Log($"[UnitAttack] Attack snapshot applied. Damage:{snapshot.Damage}, AttackRate:{snapshot.AttackRate}, Range:{snapshot.Range}, Mutation:{snapshot.ActiveMutationType}");
    }

    private bool IsSnapshotValid()
    {
        if (!hasAttackSnapshot) return false;
        if (cachedUnitData == null) return false;
        if (attackSnapshot.AttackerServerId != cachedUnitData.serverId) return false;

        string currentMutation = string.IsNullOrEmpty(cachedUnitData.activeMutationType) ? "NONE" : cachedUnitData.activeMutationType;
        string snapshotMutation = string.IsNullOrEmpty(attackSnapshot.ActiveMutationType) ? "NONE" : attackSnapshot.ActiveMutationType;

        return currentMutation.Equals(snapshotMutation, System.StringComparison.OrdinalIgnoreCase);
    }

    void Update()
    {
        // In a Fusion battle only State Authority searches targets and fires.
        // The resulting NetworkObject projectile is replicated for peers to render.

        // Only Alien objects with UnitData may attack.
        if (cachedUnitData == null || !gameObject.activeInHierarchy || !enabled)
        {
            target = null;
            return;
        }

        if (!HasFusionBinding)
            battleAuthority = FindFirstObjectByType<BattleWaveStateAuthority>();
        if (HasFusionBinding)
        {
            if (!HasLiveBattleAuthority || !battleAuthority.IsAuthoritative ||
                battleAuthority.MatchState != MatchState.RUNNING || !IsSnapshotValid() ||
                (boardBound && !OccupiesCurrentSlot()) || IsAttackSuppressedByMythicChoice())
            {
                target = null;
                return;
            }
            PrepareCanonicalSkills();
            if (activeSkill != null && specialCooldown.Expired(battleAuthority.Runner)
                && Time.time >= nextSpecialSearch)
            {
                if (FireSkill(activeSkill, null))
                    specialCooldown = TickTimer.CreateFromSeconds(battleAuthority.Runner, activeSkill.Skill.CooldownSeconds);
                nextSpecialSearch = Time.time + Mathf.Max(.05f, targetSearchInterval);
            }
        }

        // Drop inactive, dead, destroyed, or out-of-range targets. A dead
        // Monster remains active while its fade presentation finishes.
        float currentRange = Mathf.Max(0f, IsSnapshotValid() ? attackSnapshot.Range : range);
        if (target != null)
        {
            if (!IsTargetAlive(target) || Vector3.Distance(transform.position, AimPoint(target)) > currentRange)
            {
                target = null;
            }
        }

        bool keptTarget = target != null;
        // Throttle target searches while no valid target exists.
        if (target == null)
        {
            if (Time.time >= nextTargetSearchTime)
            {
                UpdateTarget(currentRange);
                // Clamp the interval to prevent a search every frame.
                float interval = Mathf.Max(0.05f, targetSearchInterval);
                nextTargetSearchTime = Time.time + interval;
            }
        }

        float currentFireRate = IsSnapshotValid() ? attackSnapshot.AttackRate : fireRate;
        int shots = AdvanceFireCountdown(ref fireCountdown, Time.deltaTime, currentFireRate, target != null, keptTarget);
        for (int i = 0; i < shots && target != null; i++)
            Shoot();
    }

    private static int AdvanceFireCountdown(ref double remaining, float elapsed, float rate, bool hasTarget, bool keptTarget)
    {
        remaining -= elapsed;
        // Idle time cools down the last shot, but never banks shots for a new target.
        if (!hasTarget || !keptTarget) remaining = System.Math.Max(0d, remaining);
        if (!hasTarget || remaining > 0d) return 0;

        double interval = 1d / Mathf.Max(0.01f, rate);
        int shots = 0;
        while (remaining <= 0d && shots < MaxShotsPerUpdate)
        {
            remaining += interval;
            shots++;
        }
        // Drop a long hitch's excess backlog rather than bursting for several frames.
        if (remaining <= 0d) remaining = interval;
        return shots;
    }

    // A sold unit's GameObject may survive until the end of this frame.
    internal bool OccupiesCurrentSlot()
    {
        if (!HasLiveBattleAuthority || cachedUnitData == null) return false;
        int player = (int)(cachedUnitData.serverId >> 32);
        int slot = (int)((cachedUnitData.serverId & uint.MaxValue) - 1L);
        return player is 1 or 2 && slot is >= 0 and < 24 && battleAuthority.IsBoardOccupied(player, slot)
            && !battleAuthority.IsBoardInjector(player, slot)
            && battleAuthority.GetBoardAlienId(player, slot) == cachedUnitData.specId;
    }

    private Vector3 AimPoint(Transform candidate)
        => HasLiveBattleAuthority && candidate.TryGetComponent(out BattleMonsterNetworkState monster)
            ? monster.AttackRoot(cachedUnitData.serverId) : candidate.position;

    internal bool IsAttackSuppressedByMythicChoice()
    {
        if (cachedUnitData == null || !HasLiveBattleAuthority)
            return false;

        int playerSlot = (int)(cachedUnitData.serverId >> 32);
        int boardSlot = (int)((cachedUnitData.serverId & uint.MaxValue) - 1L);
        return battleAuthority.IsBoardSlotLockedForMythicChoice(playerSlot, boardSlot);
    }

    void UpdateTarget(float currentRange)
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Monster");
        
        if (enemies.Length == 0) {
            return;
        }

        float shortestDistance = Mathf.Infinity;
        GameObject nearestEnemy = null;

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null || !IsTargetAlive(enemy.transform)) continue;
            if (battleAuthority != null && battleAuthority.IsSpawnedForAccess)
            {
                var monster = enemy.GetComponentInParent<BattleMonsterNetworkState>();
                if (monster == null || monster.Object == null || !monster.Object.IsValid
                    || monster.Runner != battleAuthority.Runner || !monster.IsInitialized
                    || monster.BattleSessionId.ToString() != casterSession) continue;
            }

            float distanceToEnemy = Vector3.Distance(transform.position, AimPoint(enemy.transform));
            if (distanceToEnemy < shortestDistance)
            {
                shortestDistance = distanceToEnemy;
                nearestEnemy = enemy;
            }
        }

        if (nearestEnemy != null && shortestDistance <= currentRange)
        {
            target = nearestEnemy.transform;
        }
    }

    void Shoot()
    {
        if (cachedUnitData == null || !IsTargetAlive(target)) {
            target = null;
            return;
        }

        Vector3 spawnPos = transform.position + Vector3.up * 1.0f;
        if (HasFusionBinding)
        {
            ShootAuthoritativeProjectile();
            return;
        }
        // Non-Fusion/offline fixtures retain the legacy local projectile path.
        if (bulletPrefab == null)
            return;
        GameObject bulletGO = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
        Bullet bullet = bulletGO.GetComponent<Bullet>();
        if (bullet != null)
        {
            float finalDamage = IsSnapshotValid() ? attackSnapshot.Damage : bullet.damage;

            DamagePayload payload = new DamagePayload
            {
                AttackerId = cachedUnitData.serverId,
                Amount = finalDamage,
                IsCritical = false
            };
            bullet.SetDamagePayload(payload);
            bullet.Seek(target);
        }
    }

    private void ShootAuthoritativeProjectile()
    {
        if (!HasLiveBattleAuthority || !battleAuthority.IsAuthoritative || !IsSnapshotValid())
            return;

        if (basicSkill == null || projectileSpawner == null)
        {
            if (!missingProjectilePipelineLogged)
            {
                missingProjectilePipelineLogged = true;
                Debug.LogError("[UnitAttack] Canonical Fusion projectile pipeline is unavailable.");
            }
            return;
        }

        if (FireSkill(basicSkill, target))
            missingProjectilePipelineLogged = false;
    }

    private void PrepareCanonicalSkills()
    {
        BattleWaveExecutor executor = battleAuthority.Executor;
        string session = executor?.RuntimeSession?.BattleSessionId;
        if (string.IsNullOrEmpty(session)) return;
        projectileSpawner ??= battleAuthority.GetComponent<BattleProjectileSpawner>();
        if (cachedUnitData.specId == casterSpecies && session == casterSession && basicSkill != null) return;
        casterSpecies = cachedUnitData.specId;
        casterSession = session;
        nextBasicPattern = 0;
#if UNITY_EDITOR
        var draft = battleAuthority.CombatDraft;
        if (draft != null && draft.Id == casterSpecies && battleAuthority.IsBalanceShowroomFreeSession)
        {
            basicSkill = draft.Basic;
            activeSkill = draft.Active;
        }
        else
#endif
        {
            executor.TryGetCanonicalUnitSkill(casterSpecies, 0, out basicSkill);
            executor.TryGetCanonicalUnitSkill(casterSpecies, 1, out activeSkill);
        }
        specialCooldown = activeSkill == null ? default
            : TickTimer.CreateFromSeconds(battleAuthority.Runner, activeSkill.Skill.CooldownSeconds);
        nextSpecialSearch = 0;
    }

    private bool FireSkill(BattleUnitSkillCast cast, Transform lockedPrimary)
    {
        if (projectileSpawner == null || !IsSnapshotValid()) return false;
        bool special = cast.Skill.SkillType == BattleSkillType.ACTIVE;
        float radius = cast.TargetRange(attackSnapshot);
        var shot = cast.ForProjectile(attackSnapshot);
        Vector3 origin = transform.position + Vector3.up;
        int fired = 0;
        if (lockedPrimary != null && cast.Skill.MaxTargetCount == 1
            && cast.Skill.TargetPolicy != BattleTargetPolicy.BOSS_FIRST)
            return SpawnAt(lockedPrimary.GetComponentInParent<BattleMonsterNetworkState>());

        castTargets.Clear();
        foreach (GameObject enemy in GameObject.FindGameObjectsWithTag("Monster"))
        {
            var monster = enemy.GetComponentInParent<BattleMonsterNetworkState>();
            if (IsCandidate(monster) && !castTargets.Contains(monster))
                castTargets.Add(monster);
        }
        castTargets.Sort((left, right) =>
        {
            if (cast.Skill.TargetPolicy == BattleTargetPolicy.BOSS_FIRST && (bool)left.IsBoss != (bool)right.IsBoss)
                return left.IsBoss ? -1 : 1;
            if (lockedPrimary != null)
            {
                if (left.transform == lockedPrimary && right.transform != lockedPrimary) return -1;
                if (right.transform == lockedPrimary && left.transform != lockedPrimary) return 1;
            }
            int distance = (left.AttackRoot(cachedUnitData.serverId) - transform.position).sqrMagnitude.CompareTo(
                (right.AttackRoot(cachedUnitData.serverId) - transform.position).sqrMagnitude);
            return distance != 0 ? distance : left.RuntimeMonsterId.CompareTo(right.RuntimeMonsterId);
        });
        foreach (BattleMonsterNetworkState monster in castTargets)
        {
            if (fired >= cast.Skill.MaxTargetCount) break;
            if (SpawnAt(monster)) fired++;
        }
        return fired > 0;

        bool IsCandidate(BattleMonsterNetworkState monster)
            => monster != null && monster.Object != null && monster.Object.IsValid && monster.Runner == battleAuthority.Runner
                && monster.IsInitialized && monster.BattleSessionId.ToString() == casterSession
                && !monster.IsDead && IsTargetAlive(monster.transform)
                && (monster.AttackRoot(cachedUnitData.serverId) - transform.position).sqrMagnitude <= radius * radius;

        bool SpawnAt(BattleMonsterNetworkState monster)
        {
            // Six phases cover both alternating Diad and the three dolls. Only an accepted basic
            // shot advances its caster's sequence; a special, another unit, or a late join cannot shift it.
            byte pattern = special ? (byte)(fired % 3) : nextBasicPattern;
            if (!IsCandidate(monster) || !projectileSpawner.TrySpawnFromAttackSnapshot(
                    cast.Projectile, shot, casterSession, origin, (monster.AttackRoot(cachedUnitData.serverId) - origin).normalized,
                    monster.Object.Id, out _, casterSpecies, special, pattern)) return false;
            if (!special) nextBasicPattern = (byte)((nextBasicPattern + 1) % 6);
            return true;
        }
    }

    private static bool IsTargetAlive(Transform candidate)
    {
        if (candidate == null || !candidate.gameObject.activeInHierarchy)
            return false;

        IDamageable damageable = ResolveDamageable(candidate);
        if (damageable == null || damageable.IsDead)
            return false;

        BattleMonsterNetworkState networkState = candidate.GetComponentInParent<BattleMonsterNetworkState>()
            ?? candidate.GetComponentInChildren<BattleMonsterNetworkState>();
        bool hasNetworkState = networkState != null
            && networkState.Object != null
            && networkState.Object.IsValid;
        return !hasNetworkState || !networkState.IsDead;
    }

    private static IDamageable ResolveDamageable(Transform candidate)
        => candidate == null
            ? null
            : candidate.GetComponentInParent<IDamageable>()
                ?? candidate.GetComponentInChildren<IDamageable>();

}
