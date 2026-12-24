using UnityEngine;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Split the single painted console at its sloped seams without reading the textures on the CPU.</summary>
    public sealed class BattleConsoleHitArea : Image
    {
        public enum Region { Mutation, Kidnap, Upgrade }

        private RectTransform _console;
        private Region _region;

        public void Bind(RectTransform console, Region region)
        {
            _console = console;
            _region = region;
            color = Color.clear;
            raycastTarget = true;
        }

        public void Fit(float consoleWidth)
        {
            // Widen uGUI's rectangular first pass to include the tips of each trapezoid.
            float extra = -.05f * consoleWidth;
            raycastPadding = new Vector4(_region == Region.Mutation ? 0 : extra, 0,
                _region == Region.Upgrade ? 0 : extra, 0);
        }

        public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (_console == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _console, screenPoint, eventCamera, out Vector2 point)) return false;
            Rect bounds = _console.rect;
            if (!bounds.Contains(point)) return false;
            Vector2 uv = Rect.PointToNormalized(bounds, point);
            float seam = Mathf.Lerp(.23f, .307f, uv.y);
            Region hit = uv.x < seam ? Region.Mutation : uv.x > 1 - seam ? Region.Upgrade : Region.Kidnap;
            return _region == hit;
        }
    }
}
