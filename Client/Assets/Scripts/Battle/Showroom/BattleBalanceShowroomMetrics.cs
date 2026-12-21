#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MyDefense.Shared.Contracts;

namespace MyDefense.Battle.Showroom
{
    [Serializable] public sealed class ShowroomDamageRow
    {
        public string label, statsSource;
        public long generation, alienId;
        public int player, level;
        public float baseDamage, baseAttackRate, baseRange;
        public float damage, overkill, dotDamage;
        public float activeSeconds, activeDps, intervalDps, sharePercent;
        public int hits, kills, shots;
        [NonSerialized] internal float joined = -1, left = -1;
        public float ActiveSeconds(float seconds) => joined < 0 ? 0 : Math.Max(0, (left < 0 ? seconds : left) - joined);
        public float ActiveDps(float seconds) => ActiveSeconds(seconds) > 0 ? damage / ActiveSeconds(seconds) : 0;
        public float IntervalDps(float seconds) => seconds > 0 ? damage / seconds : 0;
        public float SharePercent(float total) => total > 0 ? damage / total * 100 : 0;
        public ShowroomDamageRow Snapshot(float seconds, float total)
        {
            var copy = (ShowroomDamageRow)MemberwiseClone();
            copy.activeSeconds = ActiveSeconds(seconds); copy.activeDps = ActiveDps(seconds);
            copy.intervalDps = IntervalDps(seconds); copy.sharePercent = SharePercent(total);
            return copy;
        }
    }
    [Serializable] public sealed class ShowroomMetricsExport
    {
        public string schema = "battle-balance-showroom-v2";
#if UNITY_EDITOR
        public Combat.ShowroomSkillRecipe customSkill;
#endif
        public string mode, session, mapId, balanceVersion, contentHash, settingsJson, limitations;
        public float seconds, damage, overkill, meanTtk, dotDamage;
        public int kills, wave, alive, spentGold;
        public int startingWave;
        public string wavePlanVersion = "NONE";
        public ShowroomDamageRow[] units;
        public string currentControlsJson;
        public ShowroomBoardExport[] board;
        public ShowroomEnemyExport[] enemies;
        public int player1Gold, player2Gold, player1NormalResonance, player1MythicResonance, player2NormalResonance, player2MythicResonance;
    }
    [Serializable] public sealed class ShowroomBoardExport
    {
        public int player, slot, grade, level, mutationState;
        public long alienId, generation;
        public string dna, statsSource;
        public bool injector, manual;
        public float baseDamage, baseAttackRate, baseRange;
    }
    [Serializable] public sealed class ShowroomEnemyExport
    {
        public ulong runtimeId;
        public string monsterId;
        public float currentHp, x, y, z;
    }
    public sealed class BattleBalanceShowroomMetrics
    {
        private readonly Dictionary<long, ShowroomDamageRow> _rows = new();
        private readonly Dictionary<ulong, long> _shots = new();
        private readonly Dictionary<ulong, float> _birth = new();
        private readonly HashSet<ulong> _dead = new();
        public IReadOnlyCollection<ShowroomDamageRow> Rows => _rows.Values;
        public float Damage { get; private set; }
        public float DotDamage { get; private set; }
        public float Overkill { get; private set; }
        public int Kills { get; private set; }
        public float TtkSum { get; private set; }
        public string Session { get; private set; }
        private readonly ulong _previousShot;
        private ulong _lastShot;
        public BattleBalanceShowroomMetrics(string session, BattleBalanceShowroomMetrics previous = null)
        {
            Session = session;
            // The Single runner issues monotonically increasing IDs, including while paused.
            if (previous != null && previous.Session == session) _previousShot = _lastShot = previous._lastShot;
        }
        public void RegisterTarget(ulong id, float time) { if (id > 0 && !_birth.ContainsKey(id)) _birth[id] = time; }
        // The caller supplies the measurement clock, which freezes during pauses. Time on
        // the board includes idle time; a move or swap does not change the generation.
        public void Deploy(int player, ShowroomUnitTuning tune, string label, float elapsed)
        {
            if (tune == null || tune.generation <= 0 || !BalanceLabSettings.Bound(elapsed, 0, float.MaxValue)) return;
            var row = Row(tune.generation, label);
            if (row.joined >= 0) return;
            row.joined = elapsed; row.player = player; row.alienId = tune.alienId;
            row.level = tune.level; row.statsSource = tune.statsSource;
            row.baseDamage = tune.damage; row.baseAttackRate = tune.rate; row.baseRange = tune.range;
        }
        public void Retire(long generation, float elapsed)
        {
            if (_rows.TryGetValue(generation, out var row) && row.joined >= 0 && row.left < 0
                && BalanceLabSettings.Bound(elapsed, row.joined, float.MaxValue)) row.left = elapsed;
        }
        public void RegisterShot(ulong id, long generation, string label, bool count = true)
        {
            if (id <= _previousShot) return;
            _lastShot = Math.Max(_lastShot, id);
            _shots[id] = generation;
            if (count) Row(generation, label).shots++;
        }
        private ShowroomDamageRow Row(long id, string label)
        {
            if (!_rows.TryGetValue(id, out var row)) _rows[id] = row = new ShowroomDamageRow { generation = id, label = label };
            return row;
        }
        public bool Record(AppliedDamageObservation observation, float elapsed)
        {
            var p = observation.Payload;
            if (p.RuntimeProjectileId != 0 && p.RuntimeProjectileId <= _previousShot) return false;
            if (!BalanceLabSettings.Bound(elapsed, 0, float.MaxValue) || p.BattleSessionId != Session || !p.IsFinitePositive() || !BalanceLabSettings.Bound(observation.EffectiveDamage, .000001f, float.MaxValue)
                || !_birth.ContainsKey(p.TargetRuntimeId) || _dead.Contains(p.TargetRuntimeId)) return false;
            long id = p.RuntimeProjectileId != 0 && _shots.TryGetValue(p.RuntimeProjectileId, out long found) ? found : 0;
            var row = Row(id, "귀속 미확정");
            row.damage += observation.EffectiveDamage; row.overkill += observation.Overkill; row.hits++;
            if (p.ObservationKind == DamageObservationKind.DamageOverTime)
            { row.dotDamage += observation.EffectiveDamage; DotDamage += observation.EffectiveDamage; }
            Damage += observation.EffectiveDamage; Overkill += observation.Overkill;
            if (observation.Killed && _dead.Add(p.TargetRuntimeId))
            { row.kills++; Kills++; TtkSum += Math.Max(0, elapsed - _birth[p.TargetRuntimeId]); }
            return true;
        }
        public static string Csv(ShowroomMetricsExport export)
        {
            string Q(string text) => "\"" + (text ?? "").Replace("\"", "\"\"") + "\"";
            string N(float number) => number.ToString("R", CultureInfo.InvariantCulture);
            var b = new StringBuilder("session,mode,map,seconds,generation,label,damage,dps,overkill,hits,kills,shots,activeSeconds,activeDps,intervalDps,sharePercent,dotDamage,player,alienId,level,statsSource,baseDamage,baseAttackRate,baseRange,startingWave,wavePlanVersion\n");
            // Session-only record: leave all unit columns empty, including IDs and DPS.
            if (export.units == null || export.units.Length == 0)
                return b.Append(Q(export.session)).Append(',').Append(Q(export.mode)).Append(',').Append(Q(export.mapId))
                    .Append(',').Append(N(export.seconds)).Append(',', 21).Append(export.startingWave)
                    .Append(',').Append(Q(export.wavePlanVersion ?? "NONE")).Append('\n').ToString();
            foreach (var row in export.units)
                b.Append(Q(export.session)).Append(',').Append(Q(export.mode)).Append(',').Append(Q(export.mapId)).Append(',')
                    .Append(N(export.seconds)).Append(',').Append(row.generation).Append(',').Append(Q(row.label)).Append(',')
                    .Append(N(row.damage)).Append(',').Append(N(row.IntervalDps(export.seconds))).Append(',')
                    .Append(N(row.overkill)).Append(',').Append(row.hits).Append(',').Append(row.kills).Append(',').Append(row.shots).Append(',')
                    .Append(N(row.activeSeconds)).Append(',').Append(N(row.activeDps)).Append(',').Append(N(row.IntervalDps(export.seconds))).Append(',')
                    .Append(N(row.SharePercent(export.damage))).Append(',').Append(N(row.dotDamage)).Append(',').Append(row.player).Append(',')
                    .Append(row.alienId).Append(',').Append(row.level).Append(',').Append(Q(row.statsSource)).Append(',')
                    .Append(N(row.baseDamage)).Append(',').Append(N(row.baseAttackRate)).Append(',').Append(N(row.baseRange)).Append(',')
                    .Append(export.startingWave).Append(',').Append(Q(export.wavePlanVersion ?? "NONE")).Append('\n');
            return b.ToString();
        }
    }
}
#endif
