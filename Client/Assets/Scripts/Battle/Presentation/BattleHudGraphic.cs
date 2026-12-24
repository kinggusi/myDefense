using UnityEngine;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Battle HUD frames and command-bridge panels.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleHudGraphic : MaskableGraphic
    {
        public bool Accent;
        public bool OutlineOnly;
        public bool UseDirectOutlineColor;
        public bool Flat;
        internal bool PortraitWell;
        internal enum AugmentSurface { None, Window, Bay }
        internal AugmentSurface Augment;
        public float OutlineWidth=1.2f;
        public static readonly Color Ink = new(.018f, .044f, .073f, .98f);
        public static readonly Color Cyan = new(.30f, .82f, .86f, 1f);

        private Texture2D _panel;
        public override Texture mainTexture => _panel != null ? _panel : base.mainTexture;

        internal void SetPanel(string resource)
        {
            _panel = Resources.Load<Texture2D>("Battle/Presentation/Orbit/" + resource);
            if (_panel == null) Debug.LogWarning("[BattleHud] Missing orbital panel " + resource, this);
            SetAllDirty();
        }

        private bool _gradeAura;
        private string _mutation;

        internal void SetGradeAura(Color32 tint)
        {
            _gradeAura = true;
            color = tint;
            raycastTarget = false;
        }

        internal bool SetMutationIcon(string type)
        {
            if (type is not ("GIANT" or "BERSERK" or "SWIFT" or "TOXIC" or "GREEDY" or "OBESE" or "FROZEN" or "BLANK"))
                return false;
            if (_mutation != type)
            {
                _mutation = type;
                raycastTarget = false;
                SetVerticesDirty();
            }
            return true;
        }

        private bool _tileFocus, _partner;
        private int _focusFrame;
        private const float FocusFps = 24f;

        internal void SetTileFocus(bool partner, float time)
        {
            // Only the selected unit moves. Identical partner markers stay batched.
            int frame = partner ? 0 : Mathf.FloorToInt(time * FocusFps);
            if (_tileFocus && _partner == partner && _focusFrame == frame) return;
            _tileFocus = true;
            _partner = partner;
            _focusFrame = frame;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0) return;
            if (PortraitWell)
            {
                // The selection frame contains a painted DNA glyph. Cover its centre, keeping the outer dial.
                const int segments = 40;
                vh.AddVert(r.center, new Color32(40, 76, 114, 255), Vector2.zero);
                for (int i = 0; i < segments; ++i)
                {
                    float a = Mathf.PI * 2f * i / segments;
                    var p = r.center + new Vector2(r.width * Mathf.Cos(a), r.height * Mathf.Sin(a)) * .5f;
                    vh.AddVert(p, new Color32(8, 17, 40, 255), Vector2.zero);
                }
                for (int i = 0; i < segments; ++i) vh.AddTriangle(0, 1 + (i + 1) % segments, 1 + i);
                return;
            }
            if (_panel != null)
            {
                vh.AddVert(new Vector2(r.xMin,r.yMin), color, Vector2.zero);
                vh.AddVert(new Vector2(r.xMin,r.yMax), color, Vector2.up);
                vh.AddVert(new Vector2(r.xMax,r.yMax), color, Vector2.one);
                vh.AddVert(new Vector2(r.xMax,r.yMin), color, Vector2.right);
                vh.AddTriangle(0,1,2);
                vh.AddTriangle(0,2,3);
                return;
            }
            if (_gradeAura)
            {
                GradeAura(vh, r, color);
                return;
            }
            if (_mutation != null)
            {
                MutationIcon(vh, r, _mutation);
                return;
            }
            if (_tileFocus)
            {
                var focus = new TileFocusMesh(vh, r);
                if (_partner) focus.Partner();
                else focus.Selected(_focusFrame / FocusFps);
                return;
            }
            if (Augment != AugmentSurface.None)
            {
                if (Augment == AugmentSurface.Window)
                    new AugmentFrameMesh(vh, r, Mathf.Min(r.height/475f,r.width/366f)).Window();
                else
                    new AugmentFrameMesh(vh, r, Mathf.Min(r.height/285f,r.width/104f)).Bay();
                return;
            }
            if(Flat&&!OutlineOnly)
            {
                Quad(vh,r,new Color(.018f,.044f,.073f,.92f)*color);
                Quad(vh,new Rect(r.xMin,r.yMin,r.width,1),new Color(.22f,.56f,.62f,.35f)*color);return;
            }
            float cut = Mathf.Min(12f, Mathf.Min(r.width, r.height) * .14f);
            float stroke = Mathf.Max(OutlineWidth, OutlineWidth / Mathf.Max(.01f, canvas == null ? 1 : canvas.scaleFactor));
            Vector2[] outer = Points(r, cut);
            Rect innerRect = Rect.MinMaxRect(r.xMin + stroke, r.yMin + stroke, r.xMax - stroke, r.yMax - stroke);
            Vector2[] inner = Points(innerRect, Mathf.Max(0, cut - stroke));
            Color rim = OutlineOnly&&UseDirectOutlineColor?Color.white:Accent ? Cyan : new Color(.22f, .40f, .47f, .95f);
            if (!OutlineOnly)
            {
                Color fill = Accent ? new Color(.23f, .78f, .89f, 1f) : Ink;
                vh.AddVert(r.center, fill * color, Vector2.zero);
                for (int i = 0; i < inner.Length; i++)
                {
                    Color tint = Accent ? Color.Lerp(new Color(.15f, .72f, .87f), new Color(.40f, .93f, .96f), Mathf.InverseLerp(r.yMin, r.yMax, inner[i].y)) : fill;
                    vh.AddVert(inner[i], tint * color, Vector2.zero);
                }
                for (int i = 0; i < 8; i++) vh.AddTriangle(0, i + 1, (i + 1) % 8 + 1);
            }
            int offset = vh.currentVertCount;
            for (int i = 0; i < 8; i++) { vh.AddVert(outer[i], rim * color, Vector2.zero); vh.AddVert(inner[i], rim * color, Vector2.zero); }
            for (int i = 0; i < 8; i++)
            {
                int a = offset + i * 2, b = offset + (i + 1) % 8 * 2;
                vh.AddTriangle(a, b, a + 1); vh.AddTriangle(b, b + 1, a + 1);
            }
        }
        private static void Quad(VertexHelper vh,Rect r,Color tint)
        {
            int offset=vh.currentVertCount;vh.AddVert(new Vector2(r.xMin,r.yMin),tint,Vector2.zero);vh.AddVert(new Vector2(r.xMax,r.yMin),tint,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax,r.yMax),tint,Vector2.zero);vh.AddVert(new Vector2(r.xMin,r.yMax),tint,Vector2.zero);
            vh.AddTriangle(offset,offset+1,offset+2);vh.AddTriangle(offset,offset+2,offset+3);
        }

        private static Vector2[] Points(Rect r, float cut) => new[]
        {
            new Vector2(r.xMin + cut,r.yMin), new Vector2(r.xMax - cut,r.yMin),
            new Vector2(r.xMax,r.yMin + cut), new Vector2(r.xMax,r.yMax - cut),
            new Vector2(r.xMax - cut,r.yMax), new Vector2(r.xMin + cut,r.yMax),
            new Vector2(r.xMin,r.yMax - cut), new Vector2(r.xMin,r.yMin + cut)
        };

        // A feathered pool of light follows the tile's near edge. It never obscures the unit's face.
        private static void GradeAura(VertexHelper mesh, Rect rect, Color32 tint)
        {
            const int segments = 20;
            for (int i = 0; i <= segments; i++)
            {
                float u = i * 2f / segments - 1f;
                float falloff = 1f - u * u;
                float x = rect.center.x + u * .38f * rect.width;
                float y = rect.yMin + (.11f + .062f * u * u) * rect.height;
                int start = mesh.currentVertCount;
                Point(-.081f, 0);
                Point(-.032f, 44);
                Point(0, 173);
                Point(.035f, 54);
                Point(.09f, 0);
                if (i == 0) continue;
                for (int v = start; v < start + 4; v++)
                {
                    mesh.AddTriangle(v - 5, v - 4, v);
                    mesh.AddTriangle(v, v - 4, v + 1);
                }

                void Point(float dy, byte opacity)
                {
                    var ink = tint;
                    ink.a = (byte)(opacity * falloff * falloff);
                    mesh.AddVert(new Vector2(x, y + dy * rect.height), ink, Vector2.zero);
                }
            }
        }

        // A dark lens and one high-contrast silhouette per DNA. Drawn in a 24-unit square
        // so the marker remains readable without a font, a texture or a raycast target.
        private static void MutationIcon(VertexHelper mesh, Rect rect, string type)
        {
            float scale = rect.width / 24f;
            Vector2 At(float x, float y) => new(rect.xMin + x * scale, rect.yMax - y * scale);
            void Disc(float x, float y, float radius, Color32 ink)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(At(x,y), ink, Vector2.zero);
                for (int i = 0; i <= 20; i++)
                {
                    float a = i * Mathf.PI * .1f;
                    mesh.AddVert(At(x + radius * Mathf.Cos(a), y + radius * Mathf.Sin(a)), ink, Vector2.zero);
                    if (i > 0) mesh.AddTriangle(first, first+i, first+i+1);
                }
            }
            var dark = new Color32(6, 15, 30, 247);
            Disc(12, 12, 12, new Color32(187, 214, 236, 235));
            Disc(12, 12, 10.5f, dark);
            Color32 glyph = type switch
            {
                "BERSERK" => new Color32(255, 99, 81, 255),
                "SWIFT" => new Color32(255, 224, 79, 255),
                "TOXIC" => new Color32(145, 248, 79, 255),
                "GREEDY" => new Color32(255, 179, 52, 255),
                "OBESE" => new Color32(241, 155, 255, 255),
                "FROZEN" => new Color32(133, 228, 255, 255),
                _ => new Color32(241, 250, 255, 255)
            };
            void Triangle(float x, float y, float u, float v, float a, float b)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(At(x,y), glyph, Vector2.zero);
                mesh.AddVert(At(u,v), glyph, Vector2.zero);
                mesh.AddVert(At(a,b), glyph, Vector2.zero);
                mesh.AddTriangle(start, start+1, start+2);
            }
            void Stroke(float x, float y, float u, float v, float width)
            {
                Vector2 n = new Vector2(v-y, x-u).normalized * (.5f * width);
                Triangle(x-n.x,y-n.y, x+n.x,y+n.y, u+n.x,v+n.y);
                Triangle(u+n.x,v+n.y, u-n.x,v-n.y, x-n.x,y-n.y);
            }
            switch (type)
            {
                case "GIANT":
                    Stroke(7,17,17,7,2.7f);
                    Triangle(5,19,5,12,12,19);
                    Triangle(19,5,19,12,12,5);
                    break;
                case "BERSERK":
                    for (int i = -1; i <= 1; i++)
                        Triangle(5+i*3,19+i*3, 12+i*3,8+i*3, 19+i*3,5+i*3);
                    break;
                case "SWIFT":
                    Triangle(11,4,17,4,6,13);
                    Triangle(11,4,6,13,14,13);
                    Triangle(12,10,19,10,9,21);
                    break;
                case "TOXIC":
                    Triangle(12,3,7,12,17,12);
                    Disc(12,14,5.5f,glyph);
                    Disc(10,13,1.35f,new Color32(248,255,242,255));
                    break;
                case "GREEDY":
                    Disc(12,12,7.3f,glyph);
                    glyph = dark;
                    Triangle(12,7,9,12,15,12);
                    Triangle(12,17,9,12,15,12);
                    break;
                case "OBESE":
                    Disc(12,12,4,glyph);
                    Triangle(2,12,7,7,7,17);
                    Triangle(22,12,17,7,17,17);
                    break;
                case "FROZEN":
                    Stroke(12,4,12,20,2.6f);
                    Stroke(5,8,19,16,2.6f);
                    Stroke(5,16,19,8,2.6f);
                    break;
                case "BLANK":
                    Disc(12,12,7.2f,glyph);
                    Disc(12,12,4.6f,dark);
                    Stroke(7,17,17,7,2.5f);
                    break;
            }
        }

        // The tile artwork uses a 100 x 100 grid measured from the top left.
        // All strokes are filled strips, so small tiles don't need extra UI objects or textures.
        private readonly struct TileFocusMesh
        {
            private static readonly Color32 Aqua = new(80, 244, 255, 255);
            private static readonly Color32 Ice = new(229, 255, 255, 255);
            private static readonly Color32 Navy = new(4, 32, 52, 255);
            private static readonly Color32 Green = new(128, 255, 156, 255);
            private readonly VertexHelper _mesh;
            private readonly Rect _rect;

            public TileFocusMesh(VertexHelper mesh, Rect rect)
            {
                _mesh = mesh;
                _rect = rect;
            }

            public void Selected(float time)
            {
                // Leave the top left free for the DNA icon.
                float inset = 1f + .8f * Mathf.Cos(time * 2.2f);
                SelectedCorner(true, false, inset);
                SelectedCorner(true, true, inset);
                SelectedCorner(false, true, inset);

                float top = 1.7f + 1.1f * Mathf.Sin(time * 2.2f);
                // The DNA icon uses at most 36% of the tile width.
                float half = Mathf.Clamp(50f - 1300f / _rect.width, 10f, 15f);
                Pointer(Navy, top, half, 14f);
                Pointer(Aqua, top + 1.5f, half * .85f, 10.5f);
                Pointer(Ice, top + 2.4f, half * .55f, 3.5f);
                Strip(Aqua, 35, 65, 95.2f, 35, 65, 96.8f);
            }

            private void SelectedCorner(bool right, bool bottom, float d)
            {
                Corner(right, bottom, Navy, d + .7f, d + 12.5f, d + 34, d + 8.3f, d + 15.6f, d + 26);
                Corner(right, bottom, Aqua, d + 2, d + 13, d + 31, d + 7, d + 15, d + 26);
                Corner(right, bottom, Ice, d + 3, d + 13.4f, d + 25, d + 5, d + 14.2f, d + 23);
            }

            public void Partner()
            {
                for (int side = 0; side < 2; side++)
                {
                    Corner(side == 1, true, new Color32(6, 35, 32, 255), 1, 14, 31, 7, 17, 31);
                    Corner(side == 1, true, Green, 2.4f, 14.5f, 31, 5.6f, 16, 31);
                }

                float radius = Mathf.Clamp(540f / Mathf.Min(_rect.width, _rect.height), 13.5f, 17f);
                float x = 96 - radius, y = 3 + radius;
                Octagon(new Color32(112, 255, 154, 255), x, y, radius);
                Octagon(new Color32(7, 43, 39, 255), x, y, radius * .89f);
                Chevron(x, y - .42f * radius, radius);
                Chevron(x, y + .1f * radius, radius);
            }

            private void Corner(bool right, bool bottom, Color32 color, float edge, float bend, float tip,
                float inner, float innerBend, float innerTip)
            {
                int start = _mesh.currentVertCount;
                float x = right ? 100 : 0, y = bottom ? 100 : 0;
                float sx = right ? -1 : 1, sy = bottom ? -1 : 1;
                Vertex(x + sx * edge, y + sy * tip, color);
                Vertex(x + sx * inner, y + sy * innerTip, color);
                Vertex(x + sx * edge, y + sy * bend, color);
                Vertex(x + sx * inner, y + sy * innerBend, color);
                Vertex(x + sx * bend, y + sy * edge, color);
                Vertex(x + sx * innerBend, y + sy * inner, color);
                Vertex(x + sx * tip, y + sy * edge, color);
                Vertex(x + sx * innerTip, y + sy * inner, color);
                for (int i = start; i < start + 6; i += 2) Join(i);
            }

            private void Pointer(Color32 color, float top, float half, float height)
            {
                int i = _mesh.currentVertCount;
                Vertex(50 - half, top, color);
                Vertex(50 + half, top, color);
                Vertex(50, top + height, color);
                _mesh.AddTriangle(i, i + 1, i + 2);
            }

            private void Octagon(Color32 color, float x, float y, float r)
            {
                float a = r * .66f;
                Strip(color, x - a, x + a, y - r, x - r, x + r, y - a);
                Strip(color, x - r, x + r, y - a, x - r, x + r, y + a);
                Strip(color, x - r, x + r, y + a, x - a, x + a, y + r);
            }

            private void Chevron(float x, float y, float r)
            {
                int i = _mesh.currentVertCount;
                float tip = y + .32f * r, width = .56f * r, thickness = .27f * r;
                Vertex(x - width, tip, Green);
                Vertex(x - width, tip + thickness, Green);
                Vertex(x, y, Green);
                Vertex(x, y + thickness, Green);
                Vertex(x + width, tip, Green);
                Vertex(x + width, tip + thickness, Green);
                Join(i);
                Join(i + 2);
            }

            private void Strip(Color32 color, float left, float right, float top, float lowerLeft, float lowerRight, float bottom)
            {
                int i = _mesh.currentVertCount;
                Vertex(left, top, color);
                Vertex(right, top, color);
                Vertex(lowerLeft, bottom, color);
                Vertex(lowerRight, bottom, color);
                Join(i);
            }

            private void Join(int i)
            {
                _mesh.AddTriangle(i, i + 1, i + 2);
                _mesh.AddTriangle(i + 2, i + 1, i + 3);
            }

            private void Vertex(float x, float y, Color32 color)
            {
                _mesh.AddVert(new Vector3(_rect.xMin + _rect.width * (x * .01f),
                    _rect.yMax - _rect.height * (y * .01f)), color, Vector2.zero);
            }
        }
    }
}
