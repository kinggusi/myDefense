#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using MyDefense.Shared.Contracts;

namespace MyDefense.Battle.Showroom
{
    [Serializable]
    public sealed class BalanceLabResult
    {
        public int run;
        public string sessionId;
        public string balanceVersion;
        public string contentHash;
        public string settingsJson;
        public string statsSource;
        public string experimentId;
        public string battleVersion;
        public string battleContentHash;
        public long alienId;
        public int level;
        public string grade;
        public float baseDamage, baseAttackRate, baseRange;
        public AlienAttackSnapshot appliedSnapshot;
        public float plannedSeconds;
        public float elapsedSeconds;
        public float effectiveDamage;
        public float overkill;
        public float directDamage;
        public float splashDamage;
        public float dotDamage;
        public float firstKillSeconds = -1f;
        public float meanTargetTtkSeconds = -1f;
        public int kills;
        public int shots;
        public int damageEvents;
        public int spawnedTargets;
        public bool completed;
        public string stopReason;
        public float Dps => elapsedSeconds > 0f ? effectiveDamage / elapsedSeconds : 0f;
        public float actualDps;
    }

    /// <summary>Caller supplies simulation elapsed time; idle time remains in the denominator.</summary>
    public sealed class BalanceLabMeasurement
    {
        private readonly HashSet<long> _attackers = new();
        private readonly Dictionary<ulong, float> _targets = new();
        private readonly HashSet<ulong> _killed = new();
        private float _ttkTotal;
        private bool _finished;
        public BalanceLabResult Result { get; }
        public BalanceLabMeasurement(string session, float seconds, IEnumerable<long> attackers)
        {
            if (string.IsNullOrWhiteSpace(session) || !Finite(seconds) || seconds <= 0f)
                throw new ArgumentException("A session and positive duration are required.");
            Result = new BalanceLabResult { sessionId = session, plannedSeconds = seconds };
            foreach (long id in attackers) if (id > 0) _attackers.Add(id);
        }
        public bool RegisterTarget(ulong id, float spawnElapsed)
        {
            if (_finished || id == 0 || !Finite(spawnElapsed) || spawnElapsed < 0f || spawnElapsed > Result.plannedSeconds || _targets.ContainsKey(id)) return false;
            _targets.Add(id, spawnElapsed);
            Result.spawnedTargets++;
            return true;
        }
        public void Shot(string session, long attacker)
        {
            if (!_finished && session == Result.sessionId && _attackers.Contains(attacker)) Result.shots++;
        }
        public bool Record(AppliedDamageObservation hit, float elapsed)
        {
            DamagePayload p = hit.Payload;
            if (_finished || p.BattleSessionId != Result.sessionId || !_attackers.Contains(p.AttackerId)
                || !_targets.TryGetValue(p.TargetRuntimeId, out float born) || _killed.Contains(p.TargetRuntimeId)
                || !p.IsFinitePositive() || !Finite(hit.EffectiveDamage) || hit.EffectiveDamage <= 0f
                || !Finite(elapsed) || elapsed < born || elapsed > Result.plannedSeconds)
                return false;
            Result.effectiveDamage += hit.EffectiveDamage;
            Result.overkill += hit.Overkill;
            Result.damageEvents++;
            switch (p.ObservationKind)
            {
                case DamageObservationKind.Splash: Result.splashDamage += hit.EffectiveDamage; break;
                case DamageObservationKind.DamageOverTime: Result.dotDamage += hit.EffectiveDamage; break;
                default: Result.directDamage += hit.EffectiveDamage; break;
            }
            if (hit.Killed && _killed.Add(p.TargetRuntimeId))
            {
                Result.kills++;
                _ttkTotal += elapsed - born;
                Result.meanTargetTtkSeconds = _ttkTotal / Result.kills;
                if (Result.firstKillSeconds < 0f) Result.firstKillSeconds = elapsed;
            }
            Advance(elapsed);
            return true;
        }
        public void Advance(float elapsed)
        {
            if (!_finished && Finite(elapsed))
                Result.elapsedSeconds = Math.Max(Result.elapsedSeconds, Math.Min(Result.plannedSeconds, Math.Max(0f, elapsed)));
        }
        public void Finish(float elapsed, bool completed, string reason)
        {
            if (_finished) return;
            Advance(elapsed);
            _finished = true;
            Result.stopReason = reason;
            Result.actualDps = Result.Dps;
            // A cancellation is explicitly distinguished from a full-window measurement.
            Result.completed = completed && Result.elapsedSeconds >= Result.plannedSeconds;
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
#endif
