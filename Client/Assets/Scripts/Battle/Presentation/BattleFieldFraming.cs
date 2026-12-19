using MyDefense.Battle.Runtime;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Keep the playable footprint between the overlaid HUD controls on any display.</summary>
    [DefaultExecutionOrder(1150)]
    public sealed class BattleFieldFraming : MonoBehaviour
    {
        private BattleHudPresentation _hud;
        private BattleSceneSessionAdapter _session;
        private BattleSpectatorCameraController _spectator;
        private Camera _camera;
        private Vector3 _originalPosition;
        private float _originalSize;
        private bool _framed;
        private float _nextLookup;
        private GameObject _soloEnvironment;
        private Bounds _soloBounds;

        public void Initialize(BattleHudPresentation hud)
        {
            _hud = hud;
        }

        private void LateUpdate()
        {
            if (_hud == null || !_hud.IsVisible)
            {
                Restore();
                return;
            }
            if (_session == null || _camera == null)
            {
                if (Time.unscaledTime < _nextLookup) return;
                _nextLookup = Time.unscaledTime + .5f;
                _session = FindFirstObjectByType<BattleSceneSessionAdapter>();
                _camera = Camera.main;
                _spectator = FindFirstObjectByType<BattleSpectatorCameraController>();
            }
            if (_camera == null || !_camera.orthographic || _camera.gameObject.scene != gameObject.scene
                || _session == null || _session.gameObject.scene != gameObject.scene) return;
            if (_spectator != null && _spectator.IsSpectating) return;
            var content = _session.PlanetContentApplicator;
            Bounds bounds;
            if (content != null && content.ActiveBattlefield != null)
                bounds = content.ActiveBattlefield.FocusBounds;
            else if (!TryGetSoloBounds(content, out bounds))
            {
                Restore();
                return;
            }
            if (!_framed)
            {
                _originalPosition = _camera.transform.position;
                _originalSize = _camera.orthographicSize;
                _framed = true;
            }
            Fit(_camera, bounds, _hud.Layout.World, Screen.width, Screen.height);
        }

        private bool TryGetSoloBounds(PlanetContentApplicator content, out Bounds bounds)
        {
            bounds = default;
            if (content == null || content.ActiveEnvironment == null
                || (content.ActiveMapId != "DAILY_CULTIVATION_ZONE" && content.ActiveMapId != "DAILY_MUTATION_LAB"))
                return false;
            if (_soloEnvironment != content.ActiveEnvironment)
            {
                // Daily Bosses use the active Player 1 lane as well. Player 2 is disabled.
                Transform board = null;
                WaypointGroup lane = null;
                foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                {
                    if (root.name == "GridManager") board = root.transform;
                    foreach (var group in root.GetComponentsInChildren<WaypointGroup>(false))
                        if (group.Lane == LaneType.Player1Lane) lane = group;
                }
                if (board == null || lane == null) return false;
                Transform first = board.Find("Tile_0_0");
                if (first == null) return false;
                _soloBounds = new Bounds(first.position, Vector3.zero);
                foreach (Transform tile in board)
                    if (tile.name.StartsWith("Tile_", System.StringComparison.Ordinal)) _soloBounds.Encapsulate(tile.position);
                foreach (Transform point in lane.Waypoints) _soloBounds.Encapsulate(point.position);
                _soloBounds.Expand(new Vector3(1.7f, 1.7f, 1.7f));
                _soloBounds.center += Vector3.up * .85f;
                _soloEnvironment = content.ActiveEnvironment;
            }
            bounds = _soloBounds;
            return true;
        }

        public static void Fit(Camera camera, Bounds bounds, Rect available, int width, int height)
        {
            if (!TryGetFit(camera, bounds, available, width, height, out Vector3 position, out float size)) return;
            if (!Mathf.Approximately(camera.orthographicSize, size)) camera.orthographicSize = size;
            if ((position - camera.transform.position).sqrMagnitude > .0000001f) camera.transform.position = position;
        }

        internal static bool TryGetFit(Camera camera, Bounds bounds, Rect available, int width, int height,
            out Vector3 position, out float size)
        {
            Transform view = camera.transform;
            position = view.position;
            size = camera.orthographicSize;
            if (available.width < 1 || available.height < 1 || width < 1 || height < 1) return false;
            float halfWidth = ProjectedExtent(view.right, bounds.extents);
            float halfHeight = ProjectedExtent(view.up, bounds.extents);
            size = Mathf.Max(halfWidth * height / available.width, halfHeight * height / available.height);
            if (size <= 0) return false;
            float distance = Vector3.Dot(bounds.center - view.position, view.forward);
            Vector2 offset = (available.center - new Vector2(width, height) * .5f) * (2f * size / height);
            position = bounds.center - view.forward * distance - view.right * offset.x - view.up * offset.y;
            return true;
        }

        private static float ProjectedExtent(Vector3 axis, Vector3 extents)
            => Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (!_framed) return;
            if (_camera != null && (_spectator == null || !_spectator.DeferGameplayRestore(_camera, _originalPosition, _originalSize)))
            {
                _camera.transform.position = _originalPosition;
                _camera.orthographicSize = _originalSize;
            }
            _framed = false;
        }
    }
}
