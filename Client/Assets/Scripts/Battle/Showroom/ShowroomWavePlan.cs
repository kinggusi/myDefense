#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Linq;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Balance.Canonical;

namespace MyDefense.Battle.Showroom
{
    public struct ShowroomWavePreview
    {
        public int Count;
        public float TeamHp, SpawnSeconds, BossSeconds, MinimumSeconds;
    }

    // SHORT_V1 is a local experiment. Never mutate the catalog, including on repeated runs.
    public static class ShowroomWavePlan
    {
        public const int LastWave = 80;
        public static bool CanStart(bool free, int firstWave, bool compact) =>
            firstWave >= 1 && firstWave <= LastWave && (free || (firstWave == 1 && !compact));

        // The executor finishes one row before starting the next. Each lane pair spawns together.
        static float Span(WaveSpawnSpecData row) =>
            row.SpawnDelaySeconds + (row.SpawnCount - 1) * row.SpawnIntervalSeconds;

        public static void ApplyShort(string mapId, ref WaveSpecData spec, ref IReadOnlyList<WaveSpawnSpecData> rows)
        {
            int wave = spec.RoundNumber;
            bool boss = spec.WaveType == WaveType.BOSS;
            float span = 0;
            foreach (var row in rows) span += Span(row);
            // 7s at W1 -> 14s at W79. Keep the existing relative elite entry timing.
            float pace = boss || span <= 0 ? 1f : (7f + (wave - 1) * (7f / 78)) / span;
            // Smooth Mercury -> Sun to ~35%, like the preceding steps. The actual planet
            // multiplier is still applied once, by BattleWaveExecutor, when spawning.
            float planetAdjustment = mapId == "SUN" ? 10.5f / 11f : 1f;
            // SHORT_V1 is a fixed benchmark: retain its original boss budget even
            // though the canonical Sun now uses 2.7 rather than 3.0.
            if (boss && mapId == "SUN") planetAdjustment *= 3f / 2.7f;
            var result = new WaveSpawnSpecData[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                // Offset denser packs without lowering kill counts. Boss budget is calibrated
                // to ~23-24s at the preceding wave's two-lane HP / (spawn span + 4s).
                float hp = boss ? row.HpMultiplier * (1f + .015f * (wave - 10))
                                : .72f + .024f * (wave - 1);
                result[i] = new WaveSpawnSpecData(row.WaveId, row.SpawnOrder, row.LanePolicy,
                    row.MonsterId, row.SpawnCount, row.SpawnDelaySeconds * pace,
                    row.SpawnIntervalSeconds * pace, hp * planetAdjustment, row.MoveSpeedMultiplier, row.SpawnGroupId);
            }
            spec = new WaveSpecData(spec.WaveId, wave, spec.WaveType, 1.5f, spec.BossTimeLimitSeconds, spec.Enabled);
            rows = result;
        }

        public static bool TryPreview(CanonicalBalanceBundle bundle, string mapId, int wave, bool compact,
            out ShowroomWavePreview preview)
        {
            preview = default;
            if (!CanStart(true, wave, compact) || bundle == null || !bundle.PlanetBattles.TryGet(mapId, out var planet))
                return false;

            var groups = new Dictionary<string,List<WaveSpawnSpecData>>();
            foreach (var row in bundle.RuntimeSpawns.Items)
            {
                if (!groups.TryGetValue(row.WaveId, out var list))
                    groups.Add(row.WaveId, list = new List<WaveSpawnSpecData>());
                list.Add(row);
            }
            int expected = 1;
            foreach (var original in bundle.RuntimeWaves.Items.OrderBy(w => w.RoundNumber))
            {
                if (!original.Enabled) continue;
                if (original.RoundNumber != expected++ || !groups.TryGetValue(original.WaveId, out var group)) return false;
                var spec = original;
                IReadOnlyList<WaveSpawnSpecData> rows = group;
                if (compact) ApplyShort(mapId, ref spec, ref rows);
                if (spec.RoundNumber < LastWave) preview.MinimumSeconds += spec.NextWaveDelaySeconds;
                foreach (var row in rows)
                {
                    preview.MinimumSeconds += Span(row);
                    if (spec.RoundNumber != wave) continue;
                    if (!bundle.Monsters.TryGet(row.MonsterId, out var monster) || !monster.Enabled) return false;
                    bool shared = row.LanePolicy == BattleLanePolicy.BOSS_SHARED;
                    int count = row.SpawnCount * (shared ? 1 : 2);
                    preview.Count += count;
                    preview.TeamHp += monster.BaseHp * row.HpMultiplier * planet.HpMultiplier
                        * (shared ? planet.BossHpMultiplier : 1f) * count;
                    preview.SpawnSeconds += Span(row);
                    preview.BossSeconds = spec.BossTimeLimitSeconds;
                }
            }
            return expected == LastWave + 1 && preview.Count > 0;
        }
    }
}
#endif
