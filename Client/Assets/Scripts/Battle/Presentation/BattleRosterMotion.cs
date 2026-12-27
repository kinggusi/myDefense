using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Local animation cues only. A confirmed launch starts the clip, never a second shot.</summary>
    internal readonly struct BattleRosterMotion
    {
        private enum Gesture
        {
            Tendril, Flap, Cast, Crystal, Orbit, Spark, Bounce, TwinBlades, Slabs,
            Artillery, Lash, Crescent, Fins, Punch, Saber, Spore, Spindle, Sunrise, Dive
        }
        private readonly Gesture _gesture;
        private readonly float _duration;
        private readonly float _amplitude;

        private BattleRosterMotion(Gesture gesture, float duration, float amplitude)
        {
            _gesture = gesture;
            _duration = duration;
            _amplitude = amplitude;
        }

        // Match the painted anatomy, independently of the balance or skill definitions.
        internal static BattleRosterMotion For(long species)
        {
            if (species is >= 1 and <= 28)
            {
                float reach = 1.10f - (int)((species - 1) / 7) * .07f;
                return ((species - 1) % 7) switch
                {
                    0 => new(Gesture.Fins, .35f, reach),
                    1 => new(Gesture.TwinBlades, .29f, reach),
                    2 => new(Gesture.Lash, .39f, reach),
                    3 => new(Gesture.Spark, .28f, reach),
                    4 => new(Gesture.Bounce, .34f, reach),
                    5 => new(Gesture.Crystal, .40f, reach),
                    _ => new(Gesture.Saber, .32f, reach)
                };
            }
            return species switch
            {
                33 => new(Gesture.Cast, .34f, .98f),
                34 => new(Gesture.Orbit, .37f, .95f),
                35 => new(Gesture.Spore, .42f, 1.03f),
                36 => new(Gesture.Spindle, .32f, 1.1f),
                37 => new(Gesture.Punch, .45f, 1.03f),
                38 => new(Gesture.Slabs, .35f, .95f),
                39 => new(Gesture.Tendril, .42f, .97f),
                40 => new(Gesture.Flap, .46f, 1.05f),
                41 => new(Gesture.Dive, .35f, 1.1f),
                42 => new(Gesture.Sunrise, .38f, .93f),
                43 => new(Gesture.Crescent, .36f, .92f),
                44 => new(Gesture.Artillery, .38f, 1.15f),
                _ => throw new System.ArgumentOutOfRangeException(nameof(species))
            };
        }

        internal void Sample(float age, float phase, float lag, BattleArtFacing facing, bool special,
            out Vector4 body, out Vector4 parts,
            out float strike)
        {
            // The pose is evaluated from absolute time so skipped frames never extend the recoil.
            float t = age >= 0f ? age / _duration : 1f;
            float ready = 0f, fire = 0f, settle = 0f;
            if (t < 1f)
            {
                ready = Pulse(t, 0f, .16f, .35f);
                fire = Pulse(t, .16f, .35f, .82f);
                settle = Pulse(t, .55f, .75f, 1f);
            }
            // A short transition and a held contact pose keep the weapon readable at phone scale.
            strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.24f, .67f, fire));
            float stroke = (fire - ready * .55f - settle * .16f) * _amplitude * (special ? 1.12f : 1f);
            // The tips of the limbs trail the main impulse, then settle before the next idle.
            float follow = t < 1f ? Pulse(t, .27f, .53f, .96f) * _amplitude : 0f;
            bool side = facing == BattleArtFacing.Side;
            float direction = facing == BattleArtFacing.Front ? -1f : 1f;
            // Body shear, lift, pitch and a brief rim light. Part channels articulate
            // the two flanks, crest and depth separately. No horizontal idle movement.
            float lean = .055f, lift = .029f, pitch = 0f;
            float spread = 0f, sweep = 0f, crown = 0f, roll = 0f;
            switch (_gesture)
            {
                case Gesture.TwinBlades:
                    // Close both arms, with one blade leading the other through the cut.
                    lean = .078f; lift = .014f; pitch = -.075f;
                    spread = -.090f * stroke + .024f * follow;
                    sweep = -.072f * follow + .007f * phase;
                    roll = .10f * (stroke - follow);
                    break;
                case Gesture.Slabs:
                    lean = .031f; lift = -.070f;
                    crown = .012f * phase + .054f * follow;
                    spread = .055f * stroke; sweep = -.045f * follow;
                    break;
                case Gesture.Artillery:
                    // The barrel recoils before the hull settles.
                    lean = -.102f; lift = -.018f; pitch = .086f;
                    crown = .004f * phase + .032f * stroke - .048f * follow;
                    spread = .028f * follow;
                    break;
                case Gesture.Lash:
                    lean = .067f; lift = .059f; pitch = .024f;
                    spread = .066f * stroke - .040f * follow;
                    sweep = .012f * phase - .081f * follow;
                    break;
                case Gesture.Crescent:
                    lean = .083f; lift = .043f; pitch = .086f;
                    sweep = .016f * phase - .091f * follow;
                    spread = .036f * stroke; roll = .118f * stroke;
                    break;
                case Gesture.Spore: // Venok compresses the hood before the delayed release.
                    lean = .032f; lift = -.036f;
                    crown = -.057f * stroke + .052f * follow + .014f * lag;
                    spread = .065f * follow; sweep = -.043f * stroke;
                    break;
                case Gesture.Spindle: // Blade ring sweeps past the core and recoils.
                    lean = .046f; pitch = -.086f;
                    roll = .129f * stroke - .062f * follow;
                    sweep = -.082f * stroke + .023f * phase; spread = .054f * follow;
                    break;
                case Gesture.Dive:
                    lean = .089f; lift = -.052f; pitch = -.091f;
                    spread = .041f * phase - .069f * stroke + .062f * follow;
                    sweep = .093f * stroke - .071f * follow;
                    break;
                case Gesture.Sunrise:
                    lean = .029f; lift = .058f; pitch = .037f;
                    crown = .064f * stroke + .019f * lag;
                    spread = .082f * follow; roll = -.079f * stroke;
                    break;
                case Gesture.Fins:
                    lean = .058f; lift = .046f; pitch = .042f;
                    sweep = .011f * phase - .071f * follow;
                    spread = .052f * stroke;
                    break;
                case Gesture.Punch:
                    lean = .094f; lift = .012f; pitch = -.032f;
                    spread = .048f * stroke; roll = -.072f * stroke;
                    crown = .012f * phase + .042f * follow;
                    break;
                case Gesture.Saber:
                    lean = .076f; lift = .047f; pitch = -.090f;
                    spread = .049f * stroke - .022f * follow;
                    sweep = .012f * phase - .073f * stroke + .042f * follow;
                    roll = .113f * stroke - .063f * follow;
                    break;
                case Gesture.Tendril: lift = .049f; spread = .038f * stroke - .054f * follow; sweep = -.056f * stroke; break;
                case Gesture.Flap: sweep = -.084f * stroke + phase * .012f; spread = .033f * stroke + .041f * follow; break;
                case Gesture.Cast: sweep = .068f * stroke; pitch = .04f; crown = .031f * stroke; break;
                case Gesture.Crystal: lean = .028f; spread = .044f * stroke; crown = .034f * stroke; break;
                case Gesture.Orbit: pitch = -.074f; crown = .048f * stroke; sweep = .032f * stroke; roll = .08f * follow; break;
                case Gesture.Spark: crown = .076f * stroke; spread = -.029f * stroke + .053f * follow; pitch = -.061f; break;
                case Gesture.Bounce: lift = .073f; spread = -.047f * stroke; sweep = .048f * follow; pitch = .055f; break;
            }
            // The outer fins and crests unfold against the breathing torso, without lateral drift.
            float idle = phase * Mathf.Clamp01(1f - Mathf.Abs(stroke) - follow);
            if (_gesture is Gesture.Flap or Gesture.Fins or Gesture.Tendril)
                sweep += idle * .029f;
            else if (_gesture is Gesture.Spark or Gesture.Crystal or Gesture.Lash)
                crown += idle * .019f;
            else
                spread += idle * .016f;
            // Different resonant parts settle after the torso. The foot and the aiming socket stay fixed.
            float secondary = lag * Mathf.Clamp01(1f - fire - ready);
            switch (_gesture)
            {
                case Gesture.Fins: spread += .034f * secondary; crown -= .019f * secondary; break;
                case Gesture.TwinBlades: sweep -= .032f * secondary; spread += .018f * idle; break;
                case Gesture.Lash: spread += .032f * secondary; sweep -= .021f * idle; break;
                case Gesture.Spark: spread += .029f * secondary * secondary; crown += .015f * idle; break;
                case Gesture.Bounce: crown -= .032f * secondary; spread -= .019f * idle; break;
                case Gesture.Crystal: spread += .018f * secondary; sweep -= .020f * idle; break;
                case Gesture.Saber: sweep -= .028f * secondary; crown += .026f * idle; break;
                case Gesture.Flap: spread += .030f * secondary; break;
                case Gesture.Orbit:
                case Gesture.Crescent: crown -= .020f * secondary; sweep += .025f * idle; break;
                case Gesture.Cast:
                case Gesture.Tendril: sweep -= .025f * secondary; crown += .017f * idle; break;
            }
            // Distinguish a reach towards the camera from a rear cast, even with no strike atlas.
            if (!side)
            {
                spread -= direction * .038f * stroke;
                sweep += direction * .033f * follow;
            }
            else crown -= pitch * .42f * follow;
            // Recover in two beats. Heavy frames compress as the gun resets,
            // blades reopen after crossing, floating fins trail behind the torso.
            float reset = t < 1f ? Pulse(t, .66f, .84f, 1f) * _amplitude : 0f;
            bool heavy = _gesture is Gesture.Artillery or Gesture.Punch or Gesture.Slabs;
            if (heavy)
            {
                crown += .031f * reset;
                sweep -= .022f * settle;
            }
            else if (_gesture == Gesture.TwinBlades)
            {
                spread += .041f * reset;
                roll -= .034f * reset;
            }
            else
            {
                sweep += .035f * reset;
                crown -= .022f * settle;
            }
            body = new Vector4(side ? lean * stroke : 0f,
                idle * (heavy ? .019f : .031f) + lift * stroke + (side ? 0f : .030f * direction * stroke)
                    + (heavy ? -.022f : .013f) * reset,
                side ? pitch * stroke : direction * roll, fire * .16f);
            parts = new Vector4(spread, sweep, crown, side ? 0f : direction * lean * stroke);
        }

        private static float Pulse(float time, float start, float peak, float end)
            => time < peak ? Mathf.SmoothStep(0f, 1f, (time - start) / (peak - start))
                           : Mathf.SmoothStep(1f, 0f, (time - peak) / (end - peak));
    }
}
