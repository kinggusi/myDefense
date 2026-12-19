using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Safe HUD and board-input regions, in bottom-left screen pixels. The map renders edge to edge.</summary>
    public readonly struct BattleHudLayout
    {
        public readonly Rect Safe, Header, Footer, World, Drawer, Modal;
        public readonly bool Landscape;
        public readonly float Scale;

        private BattleHudLayout(Rect safe, Rect header, Rect footer, Rect world, Rect drawer, Rect modal, bool landscape, float scale)
        { Safe = safe; Header = header; Footer = footer; World = world; Drawer = drawer; Modal = modal; Landscape = landscape; Scale = scale; }

        public static BattleHudLayout Calculate(int width, int height, Rect safeArea)
        {
            width = Mathf.Max(1, width); height = Mathf.Max(1, height);
            float left = Mathf.Clamp(safeArea.xMin, 0, width), bottom = Mathf.Clamp(safeArea.yMin, 0, height);
            float right = Mathf.Clamp(safeArea.xMax, left + 1, width), top = Mathf.Clamp(safeArea.yMax, bottom + 1, height);
            Rect safe = Rect.MinMaxRect(left, bottom, right, top);
            bool landscape = safe.width > safe.height * 1.2f;
            float scale = Mathf.Clamp(Mathf.Min(safe.width / (landscape ? 800f : 390f),
                safe.height / (landscape ? 480f : 700f)), .72f, 4f);
            float gap = 6 * scale;
            float headerHeight = (landscape ? 62 : 70) * scale;
            float footerHeight = Mathf.Max(44f, 64 * scale) + 29 * scale;
            Rect header = new(safe.x + gap, safe.yMax - gap - headerHeight, safe.width - gap * 2, headerHeight);
            Rect footer = new(safe.x + gap, safe.y + gap, safe.width - gap * 2, footerHeight);
            Rect world = Rect.MinMaxRect(safe.x, footer.yMax + gap, safe.xMax, header.yMin - gap);
            float drawerWidth = Mathf.Min(430 * scale, safe.width - gap * 2);
            Rect drawer = new(safe.xMax - drawerWidth - gap, footer.yMax + gap, drawerWidth,
                Mathf.Min(268 * scale, world.height - gap));
            Rect modal = new(safe.center.x - Mathf.Min(760 * scale, safe.width - 24 * scale) / 2,
                safe.center.y - Mathf.Min(475 * scale, safe.height - 24 * scale) / 2,
                Mathf.Min(760 * scale, safe.width - 24 * scale), Mathf.Min(475 * scale, safe.height - 24 * scale));
            return new(safe, header, footer, world, drawer, modal, landscape, scale);
        }

        public bool BlocksWorld(Vector2 point, bool drawerOpen, bool modalOpen)
            => modalOpen || !World.Contains(point) || (drawerOpen && Drawer.Contains(point));

    }
}
