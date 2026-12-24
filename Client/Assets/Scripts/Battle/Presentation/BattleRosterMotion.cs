using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Local animation cues only. A confirmed launch starts the clip, never a second shot.</summary>
    internal readonly struct BattleRosterMotion
    {
        private enum Gesture
        {
            Cut, Cannon, Tendril, Flap, Cast, Crystal, Flame, Orbit, Spark, Bounce,
            Horn, TwinBlades, Slabs, Artillery, Lash, Crescent, Shield,
            Fins, Dagger, Sprout, Shell, Punch, Feelers, Saber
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
        internal static BattleRosterMotion For(long species) => species switch
        {
            1 => new(Gesture.Horn, .40f, 1.1f),
            2 => new(Gesture.TwinBlades, .29f, 1f),
            3 => new(Gesture.Slabs, .43f, .90f),
            4 => new(Gesture.Artillery, .38f, 1.15f),
            5 => new(Gesture.Lash, .36f, .92f),
            6 => new(Gesture.Crescent, .41f, .87f),
            7 => new(Gesture.Shield, .38f, 1.1f),
            8 => new(Gesture.Cast, .37f, .87f),
            9 => new(Gesture.Crystal, .32f, 1f),
            10 => new(Gesture.Flame, .39f, .95f),
            11 => new(Gesture.Flap, .35f, 1f),
            12 => new(Gesture.Cast, .39f, 1.1f),
            13 => new(Gesture.Cut, .34f, .9f),
            14 => new(Gesture.Crystal, .38f, .93f),
            15 => new(Gesture.Flame, .35f, .84f),
            16 => new(Gesture.Spark, .30f, .82f),
            17 => new(Gesture.Orbit, .41f, .90f),
            18 => new(Gesture.Cannon, .31f, .72f),
            19 => new(Gesture.Orbit, .37f, .95f),
            20 => new(Gesture.Tendril, .43f, 1f),
            21 => new(Gesture.Flap, .28f, .75f),
            22 => new(Gesture.Fins, .35f, 1f),
            23 => new(Gesture.Dagger, .28f, 1f),
            24 => new(Gesture.Sprout, .41f, .96f),
            25 => new(Gesture.Shell, .36f, .72f),
            26 => new(Gesture.Punch, .31f, 1.1f),
            27 => new(Gesture.Feelers, .40f, .74f),
            28 => new(Gesture.Saber, .30f, .93f),
            33 => new(Gesture.Cast, .34f, .98f),
            34 => new(Gesture.Spark, .26f, 1.1f),
            35 => new(Gesture.Cast, .42f, 1.03f),
            36 => new(Gesture.Orbit, .32f, 1.1f),
            37 => new(Gesture.Cannon, .45f, 1.03f),
            38 => new(Gesture.Bounce, .32f, .82f),
            39 => new(Gesture.Crystal, .40f, 1.06f),
            40 => new(Gesture.Flap, .46f, 1.05f),
            _ => throw new System.ArgumentOutOfRangeException(nameof(species))
        };

        internal void Sample(float age, float phase, BattleArtFacing facing, out Vector4 body, out Vector4 parts,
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
            float stroke = (fire - ready * .55f - settle * .16f) * _amplitude;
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
                case Gesture.Horn:
                    lean = .108f; lift = -.035f; pitch = -.082f;
                    crown = .004f * phase + .042f * follow;
                    spread = .024f * ready;
                    break;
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
                    // The barrel kicks back before the crab braces on its claws.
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
                case Gesture.Shield:
                    lean = .059f; lift = -.037f; pitch = -.022f;
                    spread = .049f * stroke;
                    crown = .005f * phase - .027f * follow;
                    break;
                case Gesture.Fins:
                    lean = .058f; lift = .046f; pitch = .042f;
                    sweep = .011f * phase - .071f * follow;
                    spread = .052f * stroke;
                    break;
                case Gesture.Dagger:
                    lean = .104f; lift = -.013f; pitch = -.046f;
                    spread = .060f * stroke;
                    crown = .007f * phase - .034f * follow;
                    roll = -.098f * stroke;
                    break;
                case Gesture.Sprout:
                    // The seed pops up inside the shell, the leaves flick on the return.
                    lean = .032f; lift = .062f;
                    crown = .013f * phase - .064f * stroke + .052f * follow;
                    spread = -.035f * stroke;
                    break;
                case Gesture.Shell:
                    lean = .087f; lift = -.059f; pitch = -.056f;
                    spread = .045f * follow;
                    crown = .003f * phase + .038f * follow;
                    break;
                case Gesture.Punch:
                    lean = .094f; lift = .012f; pitch = -.032f;
                    spread = .048f * stroke; roll = -.072f * stroke;
                    crown = .012f * phase + .042f * follow;
                    break;
                case Gesture.Feelers:
                    lean = .060f; lift = .023f; pitch = .036f;
                    crown = .009f * phase + .069f * stroke - .052f * follow;
                    sweep = .045f * follow;
                    break;
                case Gesture.Saber:
                    lean = .076f; lift = .047f; pitch = -.090f;
                    spread = .049f * stroke - .022f * follow;
                    sweep = .012f * phase - .073f * stroke + .042f * follow;
                    roll = .113f * stroke - .063f * follow;
                    break;
                case Gesture.Cut: lean = .083f; sweep = -.098f * stroke; spread = -.052f * stroke; break;
                case Gesture.Cannon: lean = -.091f; lift = -.024f; pitch = .064f; crown = -.026f * stroke; break;
                case Gesture.Tendril: lift = .049f; spread = .038f * stroke; sweep = -.056f * stroke; break;
                case Gesture.Flap: sweep = -.084f * stroke + phase * .012f; spread = .033f * stroke; break;
                case Gesture.Cast: sweep = .068f * stroke; pitch = .04f; crown = .031f * stroke; break;
                case Gesture.Crystal: lean = .028f; spread = .044f * stroke; crown = .034f * stroke; break;
                case Gesture.Flame: lift = .040f; crown = .052f * stroke + phase * .009f; break;
                case Gesture.Orbit: pitch = -.074f; crown = .048f * stroke; sweep = .032f * stroke; break;
                case Gesture.Spark: crown = .076f * stroke; spread = -.029f * stroke; break;
                case Gesture.Bounce: lift = .073f; spread = -.047f * stroke; break;
            }
            body = new Vector4(side ? lean * stroke : 0f,
                phase * .006f + lift * stroke + (side ? 0f : .030f * direction * stroke),
                side ? pitch * stroke : direction * roll, fire * .16f);
            parts = new Vector4(spread, sweep, crown, side ? 0f : direction * lean * stroke);
        }

        private static float Pulse(float time, float start, float peak, float end)
            => time < peak ? Mathf.SmoothStep(0f, 1f, (time - start) / (peak - start))
                           : Mathf.SmoothStep(1f, 0f, (time - peak) / (end - peak));
    }
}
