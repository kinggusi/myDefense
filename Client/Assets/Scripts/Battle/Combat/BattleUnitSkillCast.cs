using MyDefense.Battle.Balance;
using MyDefense.Shared.Contracts;

namespace MyDefense.Battle.Combat
{
#if UNITY_EDITOR
    // An authoring model only, never serialized into combat balance or a network packet.
    [System.Serializable]
    public sealed class ShowroomSkillRecipe
    {
        public float damageMultiplier = 1.5f, cooldown = 4, range = 4;
        public int targets = 1;
        public bool bossFirst, splash, poison, freeze, chain;
        public float splashRadius = 2, splashMultiplier = .5f;
        public float poisonMultiplier = .2f, poisonInterval = 1;
        public int poisonTicks = 3;
        public float freezeSeconds = 2, slowPercent = 50;
        public int chainJumps = 2;
        public float chainRadius = 3, chainMultiplier = .7f;

        public bool Validate(out string error)
        {
            static bool Within(float value, float min, float max) => value >= min && value <= max;
            if (!Within(damageMultiplier, .01f, 10) || !Within(cooldown, .2f, 120)
                || !Within(range, .1f, 100) || targets < 1 || targets > 5)
                error = "직격 0.01~10배 · 쿨타임 0.2~120초 · 사거리 0.1~100 · 대상 1~5";
            else if (splash && (!Within(splashRadius, .1f, 20) || !Within(splashMultiplier, .01f, 3)))
                error = "광역 반경 0.1~20 · 피해 0.01~3배";
            else if (poison && (!Within(poisonMultiplier, .01f, 3) || !Within(poisonInterval, .1f, 10)
                || poisonTicks < 1 || poisonTicks > 20))
                error = "중독 0.01~3배 · 간격 0.1~10초 · 횟수 1~20";
            else if (freeze && (!Within(freezeSeconds, .1f, 15) || !Within(slowPercent, 1, 99)))
                error = "빙결 감속 1~99% · 지속 0.1~15초";
            else if (chain && (!Within(chainRadius, .1f, 20) || !Within(chainMultiplier, .01f, 1)
                || chainJumps < 1 || chainJumps > 5))
                error = "연쇄 반경 0.1~20 · 단계별 피해 0.01~1배 · 추가 대상 1~5";
            else error = null;
            return error == null;
        }

        internal ShowroomSkillRecipe Copy() => (ShowroomSkillRecipe)MemberwiseClone();
        internal float NextChainDamage(float previous) => previous * chainMultiplier;

        internal AlienAttackSnapshot BuildShot(AlienAttackSnapshot stats)
        {
            var shot = AlienAttackSnapshot.FromCalculatedStats(stats.AttackerServerId,
                stats.Damage * damageMultiplier, stats.AttackRate, stats.Range, "NONE");
            if (splash)
            {
                shot.SplashRadius = splashRadius;
                shot.SplashDamageMultiplier = splashMultiplier;
            }
            if (poison)
            {
                shot.DotDamagePerTick = shot.Damage * poisonMultiplier;
                shot.DotTickCount = poisonTicks;
                shot.DotTickIntervalSeconds = poisonInterval;
            }
            if (freeze)
            {
                shot.SlowMultiplier = 1 - slowPercent / 100f;
                shot.SlowDurationSeconds = freezeSeconds;
            }
            return shot;
        }
    }
#endif

    /// <summary>Verified canonical projectile and effects for one board-unit skill slot.</summary>
    public sealed class BattleUnitSkillCast
    {
        public SkillSpecData Skill { get; }
        public ProjectileSpecData Projectile { get; }
        private readonly SkillEffectSpecData _direct;
        private readonly SkillEffectSpecData _splash;

#if UNITY_EDITOR
        internal ShowroomSkillRecipe Recipe { get; private set; }

        internal static BattleUnitSkillCast CreateShowroomSpecial(ProjectileSpecData projectile, ShowroomSkillRecipe recipe)
        {
            var skill = new SkillSpecData("SHOWROOM_CUSTOM", "", "", BattleSkillType.ACTIVE,
                BattleSkillTriggerType.AUTO_COOLDOWN, recipe.cooldown, 0, recipe.range,
                recipe.bossFirst ? BattleTargetPolicy.BOSS_FIRST : BattleTargetPolicy.DEFAULT_PROGRESS,
                recipe.targets, projectile.ProjectileId, "", "", "", true);
            return new BattleUnitSkillCast(skill, projectile, null, null) { Recipe = recipe.Copy() };
        }
#endif

        private BattleUnitSkillCast(SkillSpecData skill, ProjectileSpecData projectile,
            SkillEffectSpecData direct, SkillEffectSpecData splash)
        {
            Skill = skill;
            Projectile = projectile;
            _direct = direct;
            _splash = splash;
        }

        public static bool TryLoad(BattleBalanceCatalog catalog, long species, int slot, out BattleUnitSkillCast cast)
        {
            cast = null;
            if (catalog == null || !catalog.AlienSkills.TryGet(species, slot, out AlienSkillLinkData link) || !link.Enabled
                || !catalog.Skills.TryGet(link.SkillId, out SkillSpecData skill) || !skill.Enabled
                || !catalog.TryGetProjectileForSkill(skill.SkillId, out ProjectileSpecData projectile) || !projectile.Enabled
                || skill.MaxTargetCount <= 0 || skill.CastRange <= 0 || skill.MpCost != 0
                || (skill.TargetPolicy != BattleTargetPolicy.DEFAULT_PROGRESS && skill.TargetPolicy != BattleTargetPolicy.BOSS_FIRST))
                return false;
            bool basic = slot == 0 && skill.SkillType == BattleSkillType.BASIC_ATTACK
                && skill.TriggerType == BattleSkillTriggerType.BASIC_ATTACK;
            bool active = slot == 1 && skill.SkillType == BattleSkillType.ACTIVE
                && skill.TriggerType == BattleSkillTriggerType.AUTO_COOLDOWN && skill.CooldownSeconds > 0;
            if (!basic && !active)
                return false;

            SkillEffectSpecData direct = null;
            SkillEffectSpecData splash = null;
            foreach (SkillEffectSpecData effect in catalog.SkillEffects.GetBySkill(skill.SkillId))
            {
                if (effect.TriggerPhase != SkillEffectTriggerPhase.ON_HIT || effect.Chance != 1f
                    || effect.MagnitudeSource != SkillMagnitudeSource.ATTACK_SNAPSHOT_DAMAGE
                    || effect.BaseMagnitude != 0f || effect.Coefficient <= 0f || effect.BossMultiplier < 1f)
                    return false;
                if (effect.EffectType == BattleSkillEffectType.DAMAGE && direct == null)
                    direct = effect;
                else if (active && effect.EffectType == BattleSkillEffectType.SPLASH_DAMAGE && splash == null
                    && effect.Radius > 0f && effect.BossMultiplier == 1f)
                    splash = effect;
                else return false;
            }
            if (direct == null) return false;
            cast = new BattleUnitSkillCast(skill, projectile, direct, splash);
            return true;
        }

        public float TargetRange(AlienAttackSnapshot calculated)
            => Skill.SkillType == BattleSkillType.BASIC_ATTACK ? calculated.Range : Skill.CastRange;

        public AlienAttackSnapshot ForProjectile(AlienAttackSnapshot calculated)
        {
#if UNITY_EDITOR
            if (Recipe != null) return Recipe.BuildShot(calculated);
#endif
            bool basic = Skill.SkillType == BattleSkillType.BASIC_ATTACK;
            var shot = basic ? calculated : AlienAttackSnapshot.FromCalculatedStats(
                calculated.AttackerServerId, calculated.Damage, calculated.AttackRate, calculated.Range, "NONE");
            shot.Damage = calculated.Damage * _direct.Coefficient;
            shot.BossDamageMultiplier = System.Math.Max(1f, shot.BossDamageMultiplier) * _direct.BossMultiplier;
            if (_splash != null)
            {
                shot.SplashRadius = _splash.Radius;
                // The projectile computes splash relative to its direct damage; both canonical coefficients
                // are expressed relative to the original, already calculated attack snapshot instead.
                shot.SplashDamageMultiplier = _splash.Coefficient / _direct.Coefficient;
            }
            return shot;
        }
    }
}
