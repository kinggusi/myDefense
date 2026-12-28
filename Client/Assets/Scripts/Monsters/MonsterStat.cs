using UnityEngine;
using MyDefense.Battle;
using MyDefense.Battle.Presentation;
using MyDefense.Shared.Contracts;
using System.Collections;
using System.Collections.Generic;

public class MonsterStat : MonoBehaviour, IDamageable
{
    public float CurrentHp => hp;
    public float MaxHp => maxHp;
    public bool IsDead => isDead;
    public long LastDamageAttackerId { get; private set; }
    private readonly HashSet<long> damageAttackerIds = new();
    public IReadOnlyCollection<long> DamageAttackerIds => damageAttackerIds;

    public float hp = 30f;
    public float maxHp = 30f;

    public event System.Action<float, float> OnHpChanged;
    public event System.Action<float, float> OnHpInitialized;
    public event System.Action OnDied;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public event System.Action<AppliedDamageObservation> DevelopmentDamageApplied;
#endif

    public long monsterSpecId = 1;

    private bool isDead = false;
    private LaneType battleLane;
    private bool countsTowardLaneLimit;
    private bool battleContextInitialized;

    private void Awake()
    {
        maxHp = hp;
    }

    public void InitializeHp(float newMaxHp)
    {
        if (newMaxHp < 1f) newMaxHp = 1f;
        maxHp = newMaxHp;
        hp = newMaxHp;
        LastDamageAttackerId = 0;
        damageAttackerIds.Clear();
        OnHpInitialized?.Invoke(hp, maxHp);
    }

    public void InitializeBattleContext(LaneType lane, bool shouldCountTowardLaneLimit)
    {
        battleLane = lane;
        countsTowardLaneLimit = shouldCountTowardLaneLimit;
        battleContextInitialized = true;
    }

    public void ApplyDamage(DamagePayload payload)
    {
        if (isDead || !payload.IsFinitePositive()) return;
        if (payload.AttackerId > 0)
        {
            LastDamageAttackerId = payload.AttackerId;
            damageAttackerIds.Add(payload.AttackerId);
        }
        float before = hp;
        TakeDamage(payload.Amount);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float accepted = before - hp;
        if (accepted > 0f && DevelopmentDamageApplied != null)
        {
            var observation = new AppliedDamageObservation(payload, accepted, isDead);
            // A diagnostic subscriber must never interrupt combat or another observer.
            foreach (System.Action<AppliedDamageObservation> observer in DevelopmentDamageApplied.GetInvocationList())
                try { observer(observation); }
                catch (System.Exception exception) { Debug.LogException(exception); }
        }
#endif
    }

    public void TakeDamage(float amount)
    {
        BattleMonsterNetworkState networkState = GetComponent<BattleMonsterNetworkState>();
        if (networkState != null
            && networkState.Object != null
            && networkState.Object.IsValid
            && !networkState.HasStateAuthority)
        {
            return;
        }

        if (isDead) return;
        hp -= amount;
        if (hp < 0f) hp = 0f;

        OnHpChanged?.Invoke(hp, maxHp);

        if (hp <= 0) Die();
    }

    public void ApplyNetworkState(float currentHp, float networkMaxHp, bool dead)
    {
        maxHp = Mathf.Max(1f, networkMaxHp);
        hp = Mathf.Clamp(currentHp, 0f, maxHp);
        isDead = dead;
        OnHpChanged?.Invoke(hp, maxHp);
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;
        OnDied?.Invoke();

        if (battleContextInitialized
            && countsTowardLaneLimit
            && BattleWaveExecutor.Instance != null)
        {
            BattleWaveExecutor.Instance.RegisterMonsterKilled(battleLane);
        }

        GameManager gm = UnityEngine.Object.FindFirstObjectByType<GameManager>();
        if (gm != null)
        {
            gm.OnKillMonster(monsterSpecId);
        }

        StartCoroutine(FadeOutAndDestroy());
    }

    IEnumerator FadeOutAndDestroy()
    {
        Renderer rend = GetComponent<Renderer>();
        if (rend != null)
        {
            var tint = new BattleRendererTint(rend);
            Color color = tint.Original;
            float alpha = 1.0f;
            while (alpha > 0)
            {
                alpha = Mathf.Max(0f, alpha - Time.deltaTime);
                color.a = tint.Original.a * alpha;
                tint.Apply(color);
                yield return null;
            }
        }
        Destroy(gameObject);
    }
}

namespace MyDefense.Battle.Presentation
{
    // Keep the prefab's shared material. Renderer.material would clone it on every spawn/death.
    internal readonly struct BattleRendererTint
    {
        private readonly Renderer _renderer;
        private readonly MaterialPropertyBlock _block;
        private readonly int _property;
        private readonly bool _indexed;
        public readonly Color Original;

        public BattleRendererTint(Renderer renderer)
        {
            this = default;
            var material = renderer != null ? renderer.sharedMaterial : null;
            if (material == null || material.shader == null) return;
            _property = MainColorProperty(material);
            if (_property == -1) return;

            _renderer = renderer;
            _block = new MaterialPropertyBlock();
            // Only an existing per-material block takes priority over the renderer-wide block.
            if (renderer.HasPropertyBlock()) renderer.GetPropertyBlock(_block, 0);
            _indexed = !_block.isEmpty;
            if (!_indexed) renderer.GetPropertyBlock(_block);
            Original = _block.HasColor(_property) ? _block.GetColor(_property) : material.GetColor(_property);
        }

        private static int MainColorProperty(Material material)
        {
            var shader = material.shader;
            int count = shader.GetPropertyCount();
            for (int i = 0; i < count; i++)
                if ((shader.GetPropertyFlags(i) & UnityEngine.Rendering.ShaderPropertyFlags.MainColor) != 0)
                    return shader.GetPropertyNameId(i);
            if (material.HasColor("_Color")) return Shader.PropertyToID("_Color");
            if (material.HasColor("_BaseColor")) return Shader.PropertyToID("_BaseColor");
            return -1;
        }

        public void Apply(Color color)
        {
            if (_renderer == null) return;
            // Other effects can update the block between fade frames.
            if (_indexed) _renderer.GetPropertyBlock(_block, 0);
            else _renderer.GetPropertyBlock(_block);
            _block.SetColor(_property, color);
            if (_indexed) _renderer.SetPropertyBlock(_block, 0);
            else _renderer.SetPropertyBlock(_block);
        }
    }
}
