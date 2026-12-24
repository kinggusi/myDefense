using UnityEngine;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    // Twenty slanted notches align with the empty tracks in HudCommandBridge.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleHudMeter : MaskableGraphic
    {
        public float Fraction { get; private set; }
        internal bool FitInside { get; set; }

        public void SetCount(int count, int limit, Color tint)
        {
            color = tint;
            float value = limit > 0 ? Mathf.Clamp01((float)count / limit) : 0;
            if (Fraction == value) return;
            Fraction = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            const int ticks = 20;
            var box = rectTransform.rect;
            // The command bridge has painted gutters. Standalone tracks must leave
            // room for the first slant within the rect, even on a wide dialog.
            float tilt = box.width * (2.226f / 98f);
            if (FitInside) tilt = Mathf.Min(tilt, box.height);
            float inset = FitInside ? tilt : 0f;
            float dx = (box.width - inset) / ticks;
            // The modal has no painted track. Leave unfilled notches behind its countdown.
            void Notch(float x, float width, Color tint)
            {
                int start = vh.currentVertCount;
                vh.AddVert(new Vector2(x, box.yMax), tint, Vector2.zero);
                vh.AddVert(new Vector2(x + width, box.yMax), tint, Vector2.zero);
                vh.AddVert(new Vector2(x + width - tilt, box.yMin), tint, Vector2.zero);
                vh.AddVert(new Vector2(x - tilt, box.yMin), tint, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
            for (int i = 0; i < ticks; i++)
            {
                float x = box.xMin + inset + i * dx;
                float width = dx * (3.6f / 4.9f);
                float fill = Mathf.Clamp01(Fraction * ticks - i);
                if (FitInside && fill < 1) Notch(x, width, new Color32(34,73,101,255));
                if (fill > 0) Notch(x, width * fill, color);
            }
        }
    }
}
