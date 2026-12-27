using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Balance.Canonical;

namespace MyDefense.Battle
{
    public static class BattleKidnapPoolResolver
    {
        public const int TotalKidnapWeight = 10000;
        public const int MutationInjectorWeight = 50;

        // Resolve grades once per immutable pool, including after a balance reload.
        private static readonly ConditionalWeakTable<CanonicalSummonPool, CanonicalBattleAlienIdProvider> Grades = new();

        public readonly struct KidnapResult
        {
            public readonly long AlienId;
            public readonly byte GradeCode;
            public readonly string MutationType;
            public bool IsInjector => !string.IsNullOrWhiteSpace(MutationType);
            public bool IsValidKidnap => IsInjector
                ? AlienId == 0 && GradeCode == byte.MaxValue && MutationType != "BLANK"
                : AlienId > 0 && GradeCode == 0;

            public KidnapResult(long alienId, byte gradeCode, string mutationType)
            {
                AlienId = alienId; GradeCode = gradeCode; MutationType = mutationType;
            }
        }

        public static bool TrySelect(
            IReadOnlyDictionary<string, CanonicalSummonPool> pools,
            string alienPoolId,
            IReadOnlyList<CanonicalInjectorPoolEntry> injectorPool,
            ulong seed,
            out KidnapResult result)
        {
            result = default;
            uint roll = Mix(seed) % TotalKidnapWeight;
            if (roll < MutationInjectorWeight)
            {
                if (TrySelectInjector(injectorPool, seed ^ 0xA24BAED4963EE407UL, out string mutationType))
                {
                    result = new KidnapResult(0, byte.MaxValue, mutationType);
                    return true;
                }
                return false;
            }
            if (!TrySelect(pools, alienPoolId, seed ^ 0x9E3779B97F4A7C15UL, out long alienId, out byte gradeCode)) return false;
            result = new KidnapResult(alienId, gradeCode, null);
            return true;
        }

        private static bool TrySelectInjector(IReadOnlyList<CanonicalInjectorPoolEntry> entries, ulong seed, out string mutationType)
        {
            mutationType = null;
            if (entries == null || entries.Count == 0) return false;
            int total = 0;
            foreach (CanonicalInjectorPoolEntry entry in entries)
                if (entry != null && entry.Active && entry.Weight > 0) total = checked(total + entry.Weight);
            if (total <= 0) return false;
            int pick = (int)(Mix(seed) % (uint)total);
            foreach (CanonicalInjectorPoolEntry entry in entries)
            {
                if (entry == null || !entry.Active || entry.Weight <= 0) continue;
                if (pick < entry.Weight) { mutationType = entry.MutationType; return true; }
                pick -= entry.Weight;
            }
            return false;
        }

        public static bool TrySelectForcedInjector(
            IReadOnlyList<CanonicalInjectorPoolEntry> entries,
            ulong seed,
            out KidnapResult result)
        {
            result = default;
            if (!TrySelectInjector(entries, seed, out string mutationType)) return false;
            result = new KidnapResult(0, byte.MaxValue, mutationType);
            return true;
        }

        public static bool TrySelect(IReadOnlyDictionary<string, CanonicalSummonPool> pools, string poolId, ulong seed, out long alienId, out byte gradeCode)
        {
            alienId = 0;
            gradeCode = 0;
            if (pools == null || string.IsNullOrWhiteSpace(poolId) || !pools.TryGetValue(poolId, out CanonicalSummonPool pool) || pool == null || !pool.Active)
                return false;
            if (!Grades.TryGetValue(pool, out var catalog))
            {
                if (!CanonicalBattleAlienIdProvider.TryCreate(out catalog, out _)) return false;
                Grades.Add(pool, catalog);
            }
            int totalWeight = 0;
            foreach (CanonicalSummonPoolEntry entry in pool.Entries)
            {
                if (!IsNormalEntry(entry)) continue;
                // Never turn a higher-grade Alien into a Normal by relabeling its pool entry.
                foreach (long id in entry.AlienIds)
                    if (!catalog.TryGetGrade(id, out string grade) || grade != "NORMAL") return false;
                if (entry.Weight > int.MaxValue - totalWeight) return false;
                totalWeight += entry.Weight;
            }
            if (totalWeight <= 0) return false;
            int weightPick = (int)(Mix(seed) % (uint)totalWeight);
            foreach (CanonicalSummonPoolEntry entry in pool.Entries)
            {
                if (!IsNormalEntry(entry)) continue;
                if (weightPick < entry.Weight)
                {
                    int index = (int)(Mix(seed ^ 0x9E3779B97F4A7C15UL) % (uint)entry.AlienIds.Count);
                    alienId = entry.AlienIds[index];
                    return true;
                }
                weightPick -= entry.Weight;
            }
            return false;
        }

        private static bool IsNormalEntry(CanonicalSummonPoolEntry entry) =>
            entry != null && entry.Grade == "NORMAL" && entry.Weight > 0 && entry.AlienIds.Count > 0;

        private static uint Mix(ulong value)
        {
            value ^= value >> 30;
            value *= 0xBF58476D1CE4E5B9UL;
            value ^= value >> 27;
            value *= 0x94D049BB133111EBUL;
            value ^= value >> 31;
            return (uint)value;
        }
    }
}
