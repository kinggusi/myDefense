using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    public readonly struct BattleAttackCue
    {
        public enum Timbre
        {
            Bubble, Spark, Leaf, Stone,
            Diad, DiadReverse, DiadSever,
            Mecharon, MecharonSalvo,
            PuppeteerTrio, PuppeteerBurst,
            PuppeteerArc, PuppeteerDetonate,
            TwinCut, Void, Fuse, Ice, Gust, Orbit, Core, Tremor, Flare, Rail
        }
        public readonly Timbre Voice;
        public readonly float Pitch;
        public readonly float Volume;

        private BattleAttackCue(Timbre voice, float semitones, bool special)
        {
            Voice = voice;
            Pitch = Mathf.Pow(2f, semitones / 12f);
            Volume = special ? .23f : .16f;
        }

        public static bool TryResolve(long species, bool special, byte pattern, out BattleAttackCue cue)
        {
            cue = default;
            if (species <= 0) return false;
            if (!BattleUnitArtCatalog.TryGetCanonicalVisual(species, out var visual))
            {
                // Keep the same material from Normal through Legendary. Larger forms sound heavier.
                (Timbre voice, float register) = species switch
                {
                    <= 28 => (FamilyVoice((species - 1) % 7), (species - 1) / 7 * 2f - 3f),
                    33 => (Timbre.Core, 4f),
                    34 => (Timbre.Orbit, 2f),
                    35 => (Timbre.Bubble, -5f),
                    36 => (Timbre.Core, -2f),
                    37 => (Timbre.Tremor, 0f),
                    38 => (Timbre.Tremor, 4f),
                    39 => (Timbre.Leaf, 1f),
                    40 => (Timbre.Void, -6f),
                    41 => (Timbre.Flare, 3f),
                    42 => (Timbre.Flare, -2f),
                    43 => (Timbre.Orbit, -4f),
                    44 => (Timbre.Rail, -2f),
                    _ => ((Timbre)((species - 1) % 4), 6f)
                };
                cue = new BattleAttackCue(voice, register + (special ? 3 : 0), special);
                return true;
            }
            switch (visual)
            {
                case BattleUnitVisual.Diad:
                    var slash = pattern % 2 == 0 ? Timbre.Diad : Timbre.DiadReverse;
                    cue = new BattleAttackCue(special ? Timbre.DiadSever : slash, 0, special);
                    break;
                case BattleUnitVisual.Mecharon:
                    cue = new BattleAttackCue(special ? Timbre.MecharonSalvo : Timbre.Mecharon, 0, special);
                    break;
                case BattleUnitVisual.Puppeteer1: // Each of the three dolls has its own short percussion register.
                    cue = new BattleAttackCue(special ? Timbre.PuppeteerBurst : Timbre.PuppeteerTrio,
                        special ? 0 : (pattern % 3) - 1, special);
                    break;
                case BattleUnitVisual.Puppeteer2:
                    cue = new BattleAttackCue(special ? Timbre.PuppeteerDetonate : Timbre.PuppeteerArc, 0, special);
                    break;
                default:
                    return false;
            }
            return true;
        }

        private static Timbre FamilyVoice(long column) => column switch
        {
            0 => Timbre.Bubble, 1 => Timbre.TwinCut, 2 => Timbre.Void, 3 => Timbre.Spark,
            4 => Timbre.Fuse, 5 => Timbre.Ice, _ => Timbre.Gust
        };

        public static string ResourceName(Timbre voice) => "Shot" + voice;
    }

    public readonly struct BattleShotSound
    {
        public readonly ulong Projectile;
        public readonly long Attacker, Species;
        public readonly bool Special;
        public readonly byte Pattern;
        public readonly int Tick;
        public readonly BattleAttackCue Cue;

        public BattleShotSound(ulong projectile, long attacker, long species, bool special,
            byte pattern, int tick, BattleAttackCue cue)
        {
            Projectile = projectile;
            Attacker = attacker;
            Species = species;
            Special = special;
            Pattern = pattern;
            Tick = tick;
            Cue = cue;
        }
    }

    /// <summary>Pick from this render frame's casts in order of least recently heard species.</summary>
    public sealed class BattleAttackVoiceMix
    {
        private sealed class Turn
        {
            public long LastPlay;
            public float MissedUntil;
        }

        private readonly Dictionary<(long, bool), Turn> _turns = new();
        private readonly HashSet<(long, BattleAttackCue.Timbre)> _heardClips = new();
        private readonly List<BattleShotSound> _pending = new(48);
        private long _sequence = 1;

        public void Reset()
        {
            _turns.Clear();
            _heardClips.Clear();
            _pending.Clear();
            _sequence = 1;
        }

        public void Offer(BattleShotSound shot)
        {
            var key = (shot.Species, shot.Special);
            if (!_turns.ContainsKey(key)) _turns.Add(key, new Turn());
            _pending.Add(shot);
        }

        public bool TryTake(bool special, bool lastBasicVoice, float now, out BattleShotSound next)
        {
            next = default;
            int best = -1;
            long priority = long.MaxValue;
            for (int i = 0; i < _pending.Count; i++)
            {
                var shot = _pending[i];
                if (shot.Special != special) continue;
                long order = _turns[(shot.Species, special)].LastPlay;
                // Introduce an unheard alternate swipe just after species that have never played.
                if (order > 0 && !_heardClips.Contains((shot.Species, shot.Cue.Voice))) order = 1;
                if (order >= priority) continue;
                best = i;
                priority = order;
            }
            if (best < 0) return false;
            if (lastBasicVoice && !special && priority > 0)
            {
                // Peers' simultaneous casts can straddle render frames. Leave the last basic slot
                // for a recently crowded-out species. An idle pair always admits the first shot.
                foreach (var pair in _turns)
                    if (!pair.Key.Item2 && pair.Value.MissedUntil > now && pair.Value.LastPlay < priority)
                        return false;
            }
            next = _pending[best];
            _pending.RemoveAt(best);
            return true;
        }

        public void Played(BattleShotSound shot)
        {
            var turn = _turns[(shot.Species, shot.Special)];
            turn.LastPlay = ++_sequence;
            turn.MissedUntil = 0;
            _heardClips.Add((shot.Species, shot.Cue.Voice));
        }

        public void EndFrame(float now)
        {
            // Remember competition for the next volley; never carry an old attack into another frame.
            foreach (var shot in _pending)
                _turns[(shot.Species, shot.Special)].MissedUntil = now + 2f;
            _pending.Clear();
        }
    }

    /// <summary>Suppress historical spawns and collapse several projectiles from one cast to one sound.</summary>
    public sealed class BattleAttackSoundGate
    {
        private struct Heard
        {
            public ulong Projectile;
            public long Attacker;
            public int Tick;
            public bool Special;
        }

        // Only actually audible shots need remembering. Three voices cannot finish this many clips
        // within the freshness window even when the board is full.
        private readonly Heard[] _heard = new Heard[32];
        private int _next;
        private int _firstLiveTick;

        public void Begin(int tick)
        {
            _firstLiveTick = tick;
            _next = 0;
            Array.Clear(_heard, 0, _heard.Length);
        }

        public bool Accept(ulong projectile, long attacker, bool special, int launchTick, int nowTick, float tickDuration)
        {
            if (projectile == 0 || attacker <= 0 || tickDuration <= 0f || unchecked(launchTick - _firstLiveTick) < 0)
                return false;
            int age = unchecked(nowTick - launchTick);
            if (Mathf.Abs(age * tickDuration) > .35f) return false;
            foreach (var earlier in _heard)
            {
                if (earlier.Projectile == projectile || (earlier.Attacker == attacker
                        && earlier.Tick == launchTick && earlier.Special == special)) return false;
            }
            _heard[_next] = new Heard { Projectile = projectile, Attacker = attacker, Tick = launchTick, Special = special };
            _next = (_next + 1) % _heard.Length;
            return true;
        }
    }
}
