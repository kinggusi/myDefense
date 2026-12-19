using MyDefense.Battle.Balance;
using MyDefense.Shared.Contracts;

namespace MyDefense.Battle.Combat
{
    /// <summary>Verified canonical projectile and effects for one board-unit skill slot.</summary>
    public sealed class BattleUnitSkillCast
    {
        public SkillSpecData Skill { get; }
        public ProjectileSpecData Projectile { get; }
        private readonly SkillEffectSpecData _direct;
        private readonly SkillEffectSpecData _splash;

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
