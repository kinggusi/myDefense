using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    // Applied to the artwork only, leaving collision, targeting and the board root untouched.
    internal readonly struct BattleMutationAppearance
    {
        private static readonly int Form = Shader.PropertyToID("_DnaForm");
        private static readonly int Belly = Shader.PropertyToID("_DnaBelly");
        private static readonly int Left = Shader.PropertyToID("_GraftLeft");
        private static readonly int Right = Shader.PropertyToID("_GraftRight");
        private static readonly int Atlas = Shader.PropertyToID("_GraftTex");
        private static Texture2D _parts;
        private readonly Vector4 _form;
        private readonly float _belly;
        private readonly Vector4 _left, _right;

        // Whole-body scale, edge pigment and wing layering are independent of lower-body volume.
        private BattleMutationAppearance(float width, float height, float pigment = 0f,
            Vector4 left = default, Vector4 right = default, bool behind = false, float belly = 0f)
        {
            _form = new Vector4(width, height, pigment, behind ? 1f : 0f);
            _belly = belly;
            _left = left;
            _right = right;
        }

        // One-based cell number in the 3x3 sheet. A negative sign mirrors the part.
        private static Vector4 Part(float x, float y, float extent, int cell) => new(x, y, extent, cell);

        internal static BattleMutationAppearance Resolve(string type, bool sculpted, bool side)
        {
            if (sculpted)
                return type == "GIANT" ? new BattleMutationAppearance(.07f, .13f) : default;
            return type switch
            {
                "GIANT" => new(.26f, .21f),
                "BERSERK" => new(.04f, .02f, 1,
                    Part(.26f, .78f, .40f, -4), Part(.74f, .78f, .40f, 4)),
                // Keep the near wing outside the shell in profile. From the front both wings
                // emerge behind the shoulders and leave the face unobstructed.
                "SWIFT" when side => new(-.05f, .03f, 2, Part(.25f, .64f, .46f, -3)),
                "SWIFT" => new(-.05f, .03f, 2,
                    Part(.25f, .68f, .50f, -3), Part(.75f, .68f, .50f, 3), true),
                "TOXIC" => new(.03f, 0, 3,
                    Part(.24f, .36f, .32f, 1), Part(.77f, .27f, .24f, -1)),
                "GREEDY" => new(0, 0, 4,
                    Part(.23f, .40f, .41f, 5), Part(.73f, .76f, .28f, 8)),
                "OBESE" => new(0f, 0f, belly: .39f),
                "FROZEN" => new(0, .015f, 5,
                    Part(.25f, .38f, .48f, -2), Part(.76f, .39f, .46f, 2)),
                "BLANK" => new(.04f, -.06f, 0, Part(.76f, .78f, .38f, 7)),
                _ => default
            };
        }

        internal void Bind(MaterialPropertyBlock properties)
        {
            properties.SetVector(Form, _form);
            properties.SetFloat(Belly, _belly);
            if (_left.w != 0 && _parts == null)
            {
                _parts = Resources.Load<Texture2D>("Battle/Roster/Grafts");
                if (_parts == null) Debug.LogWarning("Missing Battle/Roster/Grafts");
            }
            if (_parts != null && _left.w != 0) properties.SetTexture(Atlas, _parts);
            properties.SetVector(Left, _parts != null ? _left : default);
            properties.SetVector(Right, _parts != null ? _right : default);
        }
    }
}
