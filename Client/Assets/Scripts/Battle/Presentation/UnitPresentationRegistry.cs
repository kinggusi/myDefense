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
            var keys = new HashSet<string>(StringComparer.Ordinal);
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
        public static UnitPresentationRegistry Load() => new(Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder));
    }
}
