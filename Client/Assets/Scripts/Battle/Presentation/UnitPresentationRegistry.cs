using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    public sealed class UnitPresentationRegistry
    {
        private readonly Dictionary<long, UnitPresentationProfile> _profiles = new();
        public IReadOnlyCollection<UnitPresentationProfile> Profiles => _profiles.Values;
        public UnitPresentationRegistry(IEnumerable<UnitPresentationProfile> profiles)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (UnitPresentationProfile profile in profiles)
            {
                if (profile == null || !profile.IsValid(false, out string _))
                    throw new ArgumentException("Invalid unit presentation profile.");
                if (_profiles.ContainsKey(profile.alienSpecId) || !keys.Add(profile.presentationKey))
                    throw new ArgumentException("Duplicate unit ID or presentation key: " + profile.name);
                _profiles.Add(profile.alienSpecId, profile);
            }
        }
        public bool TryGet(long id, out UnitPresentationProfile profile) => _profiles.TryGetValue(id, out profile);
        public bool TryGet(long id, string grade, out UnitPresentationProfile profile)
        {
            if (TryGet(id, out profile) && !string.IsNullOrWhiteSpace(grade)
                && string.Equals(grade, profile.registeredGrade, StringComparison.Ordinal)) return true;
            profile = null;
            return false;
        }

        // Called on board changes, not every frame. A Merge can reuse the target object.
        public BattleUnitArtView BindBattle(GameObject unit)
        {
            if (unit == null || !unit.TryGetComponent<UnitData>(out var data)) return null;
            var art = unit.GetComponent<BattleUnitArtView>();
            if (!TryGet(data.specId, data.grade, out var profile) || !profile.useInBattle)
            {
                ReleaseBattle(unit);
                return null;
            }
            if (art != null && art.enabled && art.IsArtworkActive && art.Profile == null && art.BoundSpecId == data.specId)
                return null; // A live, explicit development override owns this view.
            if (art == null) art = unit.AddComponent<BattleUnitArtView>();
            art.enabled = true;
            if (!art.IsArtworkActive || art.Profile != profile || art.BoundSpecId != data.specId)
            {
                if (!art.Configure(profile, false))
                {
                    art.ReleaseArtwork();
                    art.enabled = false;
                    SetGradeLabel(unit, true);
                    return null;
                }
            }
            SetGradeLabel(unit, false);
            return art;
        }

        internal static void ReleaseBattle(GameObject unit)
        {
            if (unit == null || !unit.TryGetComponent<BattleUnitArtView>(out var art) || art.Profile == null) return;
            art.ReleaseArtwork();
            art.enabled = false;
            SetGradeLabel(unit, true);
        }

        private static void SetGradeLabel(GameObject unit, bool visible)
        {
            var label = unit.transform.Find("GradeLabel");
            if (label != null) label.gameObject.SetActive(visible);
        }

        public static UnitPresentationRegistry Load() =>
            LoadAvailable(Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder),
                message => Debug.LogWarning(message));

        // Keep strict constructor checks for authoring. At runtime quarantine all ambiguous
        // identities (not just the last one returned by Resources) without blocking other units.
        public static UnitPresentationRegistry LoadAvailable(UnitPresentationProfile[] profiles, Action<string> warn)
        {
            var ids = new HashSet<long>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var duplicateIds = new HashSet<long>();
            var duplicateKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in profiles)
            {
                if (p == null) continue;
                if (!ids.Add(p.alienSpecId)) duplicateIds.Add(p.alienSpecId);
                if (!keys.Add(p.presentationKey)) duplicateKeys.Add(p.presentationKey);
            }
            var accepted = new List<UnitPresentationProfile>();
            foreach (var p in profiles)
            {
                if (p == null) { warn?.Invoke("[UnitArt] 누락된 외형 프로필"); continue; }
                if (duplicateIds.Contains(p.alienSpecId) || duplicateKeys.Contains(p.presentationKey))
                    warn?.Invoke($"[UnitArt] 중복된 ID 또는 외형 키: {p.alienSpecId} / {p.presentationKey}");
                else if (!p.IsValid(false, out string reason))
                    warn?.Invoke($"[UnitArt] {p.name}: {reason}");
                else accepted.Add(p);
            }
            return new UnitPresentationRegistry(accepted);
        }
    }
}
