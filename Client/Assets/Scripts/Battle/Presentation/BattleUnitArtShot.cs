using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Immutable local cosmetics captured when a real projectile is observed.</summary>
    public readonly struct BattleUnitArtShot
    {
        public BattleUnitArtCatalog Catalog { get; }
        public BattleUnitVisual Visual { get; }
        public bool DarkBold { get; }
        public long AlienSpecId { get; }
        public Vector3 LaunchFoot { get; }
        public Vector3 SimulationOrigin { get; }
        public int Ordinal { get; }
        public uint Generation { get; }
        public UnitPresentationProfile Profile { get; }
        public BattleEffectArt Effects => Profile != null ? Profile.Effects : Catalog?.Effects(Visual);
        public bool IsSpecial { get; }
        public int Pattern { get; }
        private readonly ulong _projectileId;
        private readonly bool _tightFormation;
        private readonly float _capturedAt;
        private readonly Playback _playback;

        internal bool HasExpired(float now) => now - _capturedAt > 12f;

        // All copies of a single launch share its render/impact ordering. The state is released
        // with the last projectile or pending impact; the unit never retains a lifetime shot log.
        private sealed class Playback
        {
            public bool Animated;
            public bool FlightEnded;
        }

        public BattleUnitArtShot(BattleUnitArtCatalog catalog, BattleUnitVisual visual, bool darkBold,
            long alienSpecId, Vector3 launchFoot, Vector3 simulationOrigin, int ordinal, uint generation,
            UnitPresentationProfile profile = null, bool isSpecial = false, ulong projectileId = 0, int pattern = -1,
            bool tightFormation = false)
        {
            Catalog = catalog; Visual = visual; DarkBold = darkBold;
            AlienSpecId = alienSpecId; LaunchFoot = launchFoot; SimulationOrigin = simulationOrigin; Ordinal = ordinal;
            Generation = generation;
            Profile = profile;
            IsSpecial = isSpecial;
            Pattern = pattern >= 0 ? pattern : Mathf.Max(0, ordinal - 1);
            _projectileId = projectileId;
            _tightFormation = tightFormation;
            _capturedAt = Time.unscaledTime;
            _playback = new Playback();
        }

        public bool Matches(BattleUnitArtView source) => source != null && source.enabled && source.IsArtworkActive
            && source.Catalog == Catalog && source.Visual == Visual && source.DarkBold == DarkBold
            && source.BoundSpecId == AlienSpecId && source.GetComponent<UnitData>()?.specId == AlienSpecId
            && source.ShotGeneration == Generation && source.Profile == Profile;

        public void Observe(BattleUnitArtView source, Vector3 target)
        {
            if (_playback == null || _playback.Animated || !Matches(source)) return;
            _playback.Animated = true;
            source.AnimateShot(_projectileId, target, !_playback.FlightEnded, Pattern, IsSpecial);
        }

        public void EndFlight(BattleUnitArtView source)
        {
            if (_playback == null || _playback.FlightEnded) return;
            _playback.FlightEnded = true;
            if (Matches(source)) source.EndFlight(_projectileId);
        }

        public Sprite CreateProjectileSprite()
        {
            if (Visual < BattleUnitVisual.Puppeteer1)
                return Effects?.Create(Visual == BattleUnitVisual.Mecharon
                    ? (IsSpecial ? 2 : 1) : (IsSpecial ? 3 : (Pattern & 1) == 0 ? 1 : 2));
            if (Catalog == null) return null;
            var doll = Profile == null ? BattleRosterArt.FeaturedDoll : null;
            return (doll ?? Catalog.Doll).Pose(BattleArtPose.Attack)?.Create(
                BattleArtFacing.Side, doll != null ? BattleUnitArtView.BoardDollHeight : .455f, doll == null && DarkBold);
        }

        public Vector3 ResolveEmissionPoint(Vector3 localTarget)
            => Visual == BattleUnitVisual.Puppeteer1
                ? LaunchFoot + BattleUnitArtView.DollRestOffset(Visual, Pattern % 3,
                    Profile == null && BattleRosterArt.FeaturedDoll != null, _tightFormation) + Vector3.up * .165f
                : Profile != null ? Profile.Muzzle(LaunchFoot, localTarget)
                : BattleUnitArtView.ResolveEmissionPoint(Visual, LaunchFoot, localTarget);

        public void PlayImpact(Vector3 position, BattleUnitArtView source, bool removed = false)
        {
            bool airburst = IsSpecial && Visual == BattleUnitVisual.Puppeteer2;
            int frame = Visual >= BattleUnitVisual.Puppeteer1 && !IsSpecial ? 2 : 4;
            if (airburst) BattleArtImpact.Play(Effects, 0, position, 1.05f, .25f);
            var motion = !IsSpecial || Profile != null ? BattleArtImpact.Motion.Pulse : Visual switch
            {
                BattleUnitVisual.Diad => BattleArtImpact.Motion.Cleave,
                BattleUnitVisual.Mecharon => BattleArtImpact.Motion.Shock,
                BattleUnitVisual.Puppeteer1 => BattleArtImpact.Motion.Collapse,
                _ => BattleArtImpact.Motion.Airburst
            };
            var heading = motion == BattleArtImpact.Motion.Cleave && Ordinal > 0 ? position - LaunchFoot : Vector3.zero;
            BattleArtImpact.PlayTinted(Effects, frame, position + (airburst ? Vector3.up * .6f : Vector3.zero),
                IsSpecial ? 1.3f : .72f, IsSpecial ? .40f : .30f, heading, Color.white, false, motion);
            if (removed)
            {
                EndFlight(source);
                return;
            }
            if (!Matches(source)) return;
            Observe(source, position);
            EndFlight(source);
            if (Visual == BattleUnitVisual.Puppeteer2 && !IsSpecial) source.ReturnDollFrom(position);
        }
    }
}
