using Fusion;
using System.Collections.Generic;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using UnityEngine;

namespace MyDefense.Battle.Combat
{
    // Captured before ApplyDamage can release the victim. The camera socket is
    // reconstructed on the receiving peer, including its near/far lane mapping.
    public struct BattleImpactStamp : INetworkStruct
    {
        public Vector3 CanonicalRoot;
        public float BodyHeight;
        public int LaneCode; // zero means no verified authority sample

        internal static BattleImpactStamp Capture(BattleMonsterNetworkState monster)
        {
            if (!monster.TryGetComponent(out BattleMonsterMovement movement)) return default;
            var lane = monster.LanePolicy == BattleMonsterLanePolicy.BOSS_SHARED
                ? LaneType.BossSharedLane : movement.Lane;
            return new BattleImpactStamp {
                CanonicalRoot = monster.transform.position, LaneCode = (int)lane + 1,
                BodyHeight = BattleMonsterArtView.BodyHeight(monster.MonsterId.ToString(),
                    BattleMonsterNetworkState.ResolvePresentationScale(monster.PresentationScale))
            };
        }

        public bool TryProject(int localSlot, IReadOnlyList<Transform> source, IReadOnlyList<Transform> opposite,
            Quaternion cameraRotation, out Vector3 socket, PlanetBattlefieldView field = null)
        {
            socket = default;
            if ((localSlot != 1 && localSlot != 2) || LaneCode < 1 || LaneCode > 3 ||
                !float.IsFinite(BodyHeight) || BodyHeight <= 0 || !float.IsFinite(CanonicalRoot.sqrMagnitude)) return false;
            Vector3 root = CanonicalRoot;
            if (localSlot == 2 && LaneCode != (int)LaneType.BossSharedLane + 1)
            {
                if (source == null || opposite == null || source.Count < 2 || opposite.Count < 2) return false;
                float progress = BattleMonsterNetworkState.ProjectProgress(root, source, true);
                root = BattleMonsterNetworkState.EvaluateProgress(opposite, progress, true);
            }
            socket = BattleMonsterArtView.ResolveSocket(root, BodyHeight, cameraRotation, field);
            return true;
        }
    }

    /// <summary>
    /// Small authority boundary for runtime projectile creation. The caller must
    /// provide a canonical ProjectileSpec; clients cannot directly spawn damage.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(950)]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BattleProjectileSpawner : NetworkBehaviour
    {
        [SerializeField] private GameObject _projectilePrefab;
        private readonly System.Collections.Generic.HashSet<ulong> _spawnedProjectileIds = new();
        private ulong _nextRuntimeProjectileId = 1;

        public GameObject ProjectilePrefab => _projectilePrefab;
        public static event System.Action<BattleProjectileSpawner, ulong, long, Vector3> PresentationPrimaryHit;
        internal static event System.Action<BattleProjectileSpawner, ulong, long, long, bool, Vector3, bool> PresentationPrimaryArtHit;
        public static event System.Action<BattleProjectileSpawner> PresentationSessionReset;
        public static event System.Action<BattleProjectileSpawner, string, ulong, long, long, bool, byte, int> PresentationCastAccepted;
        private readonly System.Collections.Generic.HashSet<(long attacker, bool special)> _castsThisTick = new();
        private int _castTick;
        private struct PresentationHit
        {
            public ulong Projectile, Runtime;
            public long Attacker, Species;
            public NetworkId Target;
            public string Session;
            public bool Special;
            public BattleImpactStamp Stamp;
            public int Tick;
        }
        private readonly Queue<PresentationHit> _presentationHits = new();
        private readonly System.Collections.Generic.HashSet<(string session, ulong projectile, NetworkId target, ulong runtime)> _presentedHits = new();
        // Only removals observed after this scene spawner's Spawned belong to this generation.
        private readonly Dictionary<(string session, NetworkId network, ulong runtime), double> _recentRemovals = new();
        private readonly Queue<((string session, NetworkId network, ulong runtime) key, double time)> _removalOrder = new();
        private readonly List<BattleWaveStateAuthority> _authorities = new();
        private BattleWaveStateAuthority _presentationAuthority;
        private int _generationTick;
        private bool _hasGenerationTick;
        private const double RemovalGrace = .40;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public event System.Action<BattleProjectileNetworkState> DevelopmentProjectileSpawned;
        public bool SetDevelopmentSequenceSeed(int seed)
        {
            if (!HasStateAuthority || Runner == null || !Runner.IsRunning || Runner.GameMode != GameMode.Single
                || _spawnedProjectileIds.Count != 0 || seed < 0 || seed > 999999) return false;
            _nextRuntimeProjectileId = 1UL + (ulong)seed * 1000000UL;
            return true;
        }
#endif

        internal void PublishAcceptedPrimaryHit(ulong projectileId, long attackerId, NetworkId targetId,
            string session, ulong targetRuntimeId, long attackerAlienSpecId, bool isUnitSpecial, BattleImpactStamp stamp)
        {
            if (HasStateAuthority && Runner != null && Runner.IsRunning)
                RPC_PresentationPrimaryHit(projectileId, attackerId, targetId, session, targetRuntimeId,
                    attackerAlienSpecId, isUnitSpecial, stamp);
        }

        private void PublishAcceptedCast(BattleProjectileSpawnData shot)
        {
            if (shot.AttackerAlienSpecId <= 0) return;
            int tick = Runner.Tick.Raw;
            if (tick != _castTick)
            {
                _castTick = tick;
                _castsThisTick.Clear();
            }
            if (!_castsThisTick.Add((shot.AttackerServerId, shot.IsUnitSpecial))) return;
            // Point-blank shots can hit and despawn between two proxy snapshots.
            // Deliver the accepted cast from the persistent scene spawner on both peers.
            try
            {
                RPC_PresentationCast(shot.BattleSessionId, shot.RuntimeProjectileId, shot.AttackerServerId,
                    shot.AttackerAlienSpecId, shot.IsUnitSpecial, shot.UnitShotPattern, tick);
            }
            catch (System.Exception error) { Debug.LogException(error); }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Reliable)]
        private void RPC_PresentationCast(string session, ulong projectile, long attacker, long species, bool special, byte pattern, int tick)
        {
            try { PresentationCastAccepted?.Invoke(this, session, projectile, attacker, species, special, pattern, tick); }
            catch (System.Exception error) { Debug.LogException(error); }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Reliable)]
        private void RPC_PresentationPrimaryHit(ulong projectileId, long attackerId, NetworkId targetId,
            string session, ulong targetRuntimeId, long attackerAlienSpecId, bool isUnitSpecial, BattleImpactStamp stamp, RpcInfo info = default)
            => QueuePrimaryHit(projectileId, attackerId, targetId, session, targetRuntimeId, attackerAlienSpecId, isUnitSpecial, stamp, info.Tick.Raw);

        private void QueuePrimaryHit(ulong projectileId, long attackerId, NetworkId targetId,
            string session, ulong targetRuntimeId, long attackerAlienSpecId, bool isUnitSpecial, BattleImpactStamp stamp, int tick)
        {
            if (projectileId != 0 && attackerId > 0 && targetId.IsValid && targetRuntimeId != 0
                && !string.IsNullOrWhiteSpace(session))
                _presentationHits.Enqueue(new PresentationHit {
                    Projectile = projectileId, Attacker = attackerId, Target = targetId, Session = session,
                    Runtime = targetRuntimeId, Species = attackerAlienSpecId, Special = isUnitSpecial, Stamp = stamp, Tick = tick
                });
        }

        private bool TryTakeCurrentHit(string session, out PresentationHit hit)
        {
            while (_presentationHits.Count > 0)
            {
                hit = _presentationHits.Dequeue();
                if (session == hit.Session && unchecked(hit.Tick - _generationTick) >= 0 &&
                    _presentedHits.Add((hit.Session, hit.Projectile, hit.Target, hit.Runtime))) return true;
            }
            hit = default;
            return false;
        }

        private void LateUpdate()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            PruneRemovals(now);
            if (!_hasGenerationTick && Object != null && Object.IsValid && Runner != null && Runner.IsRunning)
                EstablishGenerationTick();
            if (_presentationHits.Count == 0 || !_hasGenerationTick || Runner == null || !Runner.IsRunning) return;
            string currentSession = ResolveCurrentSession();
            if (string.IsNullOrEmpty(currentSession)) return;
            while (TryTakeCurrentHit(currentSession, out var hit))
            {
                if (Runner.TryFindObject(hit.Target, out NetworkObject target) && target != null && target.IsValid)
                {
                    // A reused NetworkId must never qualify as a removed target.
                    if (!target.TryGetComponent(out BattleMonsterNetworkState monster) || !monster.IsInitialized ||
                        !MatchesPresentationHitIdentity(hit.Session, hit.Runtime, monster.BattleSessionId.ToString(), monster.RuntimeMonsterId)) continue;
                    Vector3 local = monster.TryGetPresentationPosition(out Vector3 position) ? position : target.transform.position;
                    DispatchImpact(hit.Projectile, hit.Attacker, hit.Species, hit.Special, BattleMonsterArtView.ResolveHitPoint(target.transform, local), false);
                    continue;
                }
                if (!_recentRemovals.TryGetValue((hit.Session, hit.Target, hit.Runtime), out double removedAt) ||
                    !IsRecentRemovedHit(_generationTick, hit.Tick, ConfirmedTick(), Runner.DeltaTime, now - removedAt)) continue;
                if (TryProjectRemovedImpact(hit.Stamp, out Vector3 socket))
                    DispatchImpact(hit.Projectile, hit.Attacker, hit.Species, hit.Special, socket, true);
            }
        }

        private void DispatchImpact(ulong projectile, long attacker, long species, bool special, Vector3 socket, bool removed)
        {
            try { PresentationPrimaryArtHit?.Invoke(this, projectile, attacker, species, special, socket, removed); }
            catch (System.Exception exception) { Debug.LogException(exception); }
            if (removed) return;
            try { PresentationPrimaryHit?.Invoke(this, projectile, attacker, socket); }
            catch (System.Exception exception) { Debug.LogException(exception); }
        }

        private int ConfirmedTick() => HasStateAuthority ? Runner.Tick.Raw : Runner.LatestServerTick.Raw;

        private void EstablishGenerationTick()
        {
            _generationTick = ConfirmedTick();
            _hasGenerationTick = HasStateAuthority || _generationTick != 0;
        }

        // Age of the authority event and age of the observed removal are independent.
        // Local simulation ticks on a predicting client are ahead of the server clock.
        public static bool IsRecentRemovedHit(int generationTick, int eventTick, int serverTick, float tickSeconds, double removalAge)
            => tickSeconds > 0 && tickSeconds < 1 && removalAge >= 0 && removalAge <= RemovalGrace &&
               unchecked(eventTick - generationTick) >= 0 && unchecked(serverTick - eventTick) >= 0 &&
               unchecked(serverTick - eventTick) * (double)tickSeconds <= 2.0;

        private string ResolveCurrentSession()
        {
            if (_presentationAuthority == null || !_presentationAuthority.IsSpawnedForAccess || _presentationAuthority.Runner != Runner)
            {
                _authorities.Clear();
                Runner.GetAllBehaviours(_authorities);
                _presentationAuthority = _authorities.Count == 1 ? _authorities[0] : null;
            }
            string currentSession = _presentationAuthority?.Executor?.PresentationSessionId;
            if (string.IsNullOrEmpty(currentSession) && Runner.SessionInfo.IsValid) currentSession = Runner.SessionInfo.Name;
            return currentSession;
        }

        private bool TryProjectRemovedImpact(BattleImpactStamp stamp, out Vector3 socket)
        {
            socket = default;
            if (_presentationAuthority == null || !_presentationAuthority.IsSpawnedForAccess || _presentationAuthority.Runner != Runner) return false;
            int slot = _presentationAuthority.GetNetworkedPlayerSlot(Runner.LocalPlayer);
            if (HasStateAuthority && slot == 2) slot = 1; // The authority always renders canonical movement.
            var field = PlanetBattlefieldView.ForSession(this);
            if (slot != 2 || stamp.LaneCode == (int)LaneType.BossSharedLane + 1)
                return stamp.TryProject(slot, null, null, BattleSpriteGeometry.ViewRotation, out socket, field);
            if (stamp.LaneCode != (int)LaneType.Player1Lane + 1 && stamp.LaneCode != (int)LaneType.Player2Lane + 1) return false;
            var paths = PathManager.Instance;
            if (paths == null || paths.gameObject.scene != gameObject.scene) return false;
            var lane = (LaneType)(stamp.LaneCode - 1);
            var opposite = lane == LaneType.Player1Lane ? LaneType.Player2Lane : LaneType.Player1Lane;
            return stamp.TryProject(slot, paths.GetPath(lane), paths.GetPath(opposite), BattleSpriteGeometry.ViewRotation, out socket, field);
        }

        private void RememberRemoval(NetworkRunner runner, string session, NetworkId network, ulong runtime)
        {
            if (runner == null || runner != Runner || !network.IsValid || runtime == 0 || string.IsNullOrEmpty(session)) return;
            RecordRemoval(session, network, runtime, Time.realtimeSinceStartupAsDouble);
        }

        private void RecordRemoval(string session, NetworkId network, ulong runtime, double now)
        {
            var key = (session, network, runtime);
            _recentRemovals[key] = now;
            _removalOrder.Enqueue((key, now));
            PruneRemovals(now);
        }

        private void PruneRemovals(double now)
        {
            while (_removalOrder.Count > 0 && (_removalOrder.Count > 512 || now - _removalOrder.Peek().time > RemovalGrace))
            {
                var expired = _removalOrder.Dequeue();
                if (_recentRemovals.TryGetValue(expired.key, out double recorded) && recorded == expired.time)
                    _recentRemovals.Remove(expired.key);
            }
        }

        public static bool MatchesPresentationHitIdentity(string expectedSession,ulong expectedRuntime,string actualSession,ulong actualRuntime)
            =>!string.IsNullOrWhiteSpace(expectedSession)&&expectedRuntime!=0&&expectedSession==actualSession&&expectedRuntime==actualRuntime;

        public override void Spawned()
        {
            ResetPresentationSession();
            EstablishGenerationTick();
            BattleMonsterNetworkState.PresentationLifetimeEnded -= RememberRemoval;
            BattleMonsterNetworkState.PresentationLifetimeEnded += RememberRemoval;
            if (HasStateAuthority)
            {
                _spawnedProjectileIds.Clear();
                _nextRuntimeProjectileId = 1;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            BattleMonsterNetworkState.PresentationLifetimeEnded -= RememberRemoval;
            _spawnedProjectileIds.Clear();
            ResetPresentationSession();
        }

        private void ResetPresentationSession()
        {
            _recentRemovals.Clear();
            _removalOrder.Clear();
            _authorities.Clear();
            _presentationAuthority = null;
            _hasGenerationTick = false;
            _castsThisTick.Clear();
            _presentationHits.Clear(); _presentedHits.Clear();
            try { PresentationSessionReset?.Invoke(this); }
            catch (System.Exception exception) { Debug.LogException(exception); }
        }

        public bool TrySpawn(
            ProjectileSpecData spec,
            BattleProjectileSpawnData spawnData,
            out BattleProjectileNetworkState projectile)
        {
            projectile = null;
            if (!HasStateAuthority || Runner == null || !Runner.IsRunning)
                return false;
            if (spawnData.RuntimeProjectileId == 0)
                spawnData.RuntimeProjectileId = _nextRuntimeProjectileId++;
            if (!_spawnedProjectileIds.Add(spawnData.RuntimeProjectileId))
                return false;
            if (!BattleProjectileSpawnValidator.TryValidate(spec, spawnData, out _))
            {
                _spawnedProjectileIds.Remove(spawnData.RuntimeProjectileId);
                return false;
            }
            if (_projectilePrefab == null)
            {
                _spawnedProjectileIds.Remove(spawnData.RuntimeProjectileId);
                return false;
            }

            if (!_projectilePrefab.TryGetComponent(out NetworkObject prefabObject))
            {
                _spawnedProjectileIds.Remove(spawnData.RuntimeProjectileId);
                return false;
            }

            Quaternion rotation = spawnData.Direction.sqrMagnitude > 0.000001f
                ? Quaternion.LookRotation(spawnData.Direction.normalized)
                : Quaternion.identity;
            NetworkObject spawnedObject = Runner.Spawn(prefabObject, spawnData.Origin, rotation);
            if (spawnedObject == null)
            {
                _spawnedProjectileIds.Remove(spawnData.RuntimeProjectileId);
                return false;
            }

            if (spawnedObject.TryGetComponent(out projectile))
                projectile.BindPresentationSpawner(this);
            if (projectile == null || !projectile.InitializeFromAuthority(spawnData, spec, Runner))
            {
                if (spawnedObject.IsValid)
                    Runner.Despawn(spawnedObject);
                _spawnedProjectileIds.Remove(spawnData.RuntimeProjectileId);
                projectile = null;
                return false;
            }

            PublishAcceptedCast(spawnData);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevelopmentProjectileSpawned?.Invoke(projectile);
#endif
            return true;
        }

        public bool TrySpawnFromAttackSnapshot(
            ProjectileSpecData spec,
            AlienAttackSnapshot attackSnapshot,
            string battleSessionId,
            Vector3 origin,
            Vector3 direction,
            NetworkId targetNetworkId,
            out BattleProjectileNetworkState projectile,
            long attackerAlienSpecId = 0,
            bool isUnitSpecial = false,
            byte unitShotPattern = 0)
        {
            BattleProjectileSpawnData spawnData = new BattleProjectileSpawnData
            {
                ProjectileId = spec == null ? null : spec.ProjectileId,
                BattleSessionId = battleSessionId,
                AttackerServerId = attackSnapshot.AttackerServerId,
                AttackerAlienSpecId = attackerAlienSpecId,
                IsUnitSpecial = isUnitSpecial,
                UnitShotPattern = unitShotPattern,
                Damage = attackSnapshot.Damage,
                ActiveMutationType = attackSnapshot.ActiveMutationType,
                SplashRadius = attackSnapshot.SplashRadius,
                SplashDamageMultiplier = attackSnapshot.SplashDamageMultiplier,
                BossDamageMultiplier = attackSnapshot.BossDamageMultiplier,
                DotDamagePerTick = attackSnapshot.DotDamagePerTick,
                DotTickCount = attackSnapshot.DotTickCount,
                DotTickIntervalSeconds = attackSnapshot.DotTickIntervalSeconds,
                SlowMultiplier = attackSnapshot.SlowMultiplier,
                SlowDurationSeconds = attackSnapshot.SlowDurationSeconds,
                GoldPerHit = attackSnapshot.GoldPerHit,
                GambleSuccessChance = attackSnapshot.GambleSuccessChance,
                GambleSuccessMultiplier = attackSnapshot.GambleSuccessMultiplier,
                GambleFailureMultiplier = attackSnapshot.GambleFailureMultiplier,
                Origin = origin,
                Direction = direction,
                TargetNetworkId = targetNetworkId
            };
            return TrySpawn(spec, spawnData, out projectile);
        }

        public void SetProjectilePrefabForTests(GameObject prefab)
        {
            _projectilePrefab = prefab;
        }
    }
}
