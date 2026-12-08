using UnityEngine;
using MyDefense.Shared.Contracts;
using MyDefense.Battle.Runtime;

namespace MyDefense.Battle.Presentation
{
    /// <summary>
    /// Switches the local camera to the surviving player's field after local
    /// elimination. The state authority remains the source of truth; this
    /// component only changes presentation and never mutates battle state.
    /// </summary>
    public sealed class BattleSpectatorCameraController : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private BattleWaveStateAuthority _stateAuthority;
        [SerializeField] private BattleRunnerLifecycle _runnerLifecycle;
        [SerializeField] private Transform _player1Field;
        [SerializeField] private Transform _player2Field;
        [SerializeField] private Vector3 _spectatorOffset = new Vector3(0f, 12f, -10f);
        [SerializeField] private float _transitionSeconds = 0.35f;

        private Vector3 _normalPosition;
        private Quaternion _normalRotation;
        private float _normalSize;
        private Vector3 _restorePosition;
        private float _restoreSize;
        private float _transitionElapsed;
        private Bounds _fieldBounds;
        private BattleHudPresentation _hud;
        private bool _isSpectating;
        private Transform _spectatorTarget;

        public bool IsSpectating => _isSpectating;
        public int SpectatorTargetSlot { get; private set; }

        private void OnEnable() => ResolveReferences();
        private void Start() => ResolveReferences();

        private void OnDisable()
        {
            RestoreNormalCamera();
        }

        private void LateUpdate()
        {
            if (_camera == null || _stateAuthority == null || !_stateAuthority.IsSpawnedForAccess ||
                _runnerLifecycle?.Runner == null || !_runnerLifecycle.Runner.IsRunning ||
                _stateAuthority.Runner != _runnerLifecycle.Runner)
            {
                RestoreNormalCamera();
                return;
            }

            int localSlot = _stateAuthority.GetNetworkedPlayerSlot(_runnerLifecycle.Runner.LocalPlayer);
            if (localSlot != 1 && localSlot != 2)
            {
                RestoreNormalCamera();
                return;
            }

            PlayerBattleState state = localSlot == 1
                ? _stateAuthority.Player1BattleState
                : _stateAuthority.Player2BattleState;
            PlayerBattleState partner = localSlot == 1 ? _stateAuthority.Player2BattleState : _stateAuthority.Player1BattleState;
            bool partnerRegistered = localSlot == 1 ? _stateAuthority.Player2UserId.Length > 0 : _stateAuthority.Player1UserId.Length > 0;
            Transform target = localSlot == 1 ? _player2Field : _player1Field;

            if (target != null && target.gameObject.activeInHierarchy && CanWatchPartner(_stateAuthority.MatchState,
                state, partner, partnerRegistered, _stateAuthority.Executor != null && _stateAuthority.Executor.IsDailyBattle))
            {
                if (!_isSpectating || _spectatorTarget != target)
                    EnterSpectatorMode(target, localSlot == 1 ? 2 : 1);
                if (_isSpectating)
                {
                    Rect world = _hud != null && _hud.IsVisible ? _hud.Layout.World : _camera.pixelRect;
                    FrameSpectator(Time.unscaledDeltaTime, world, Screen.width, Screen.height);
                }
                return;
            }
            RestoreNormalCamera();
        }

        public static bool CanWatchPartner(MatchState match, PlayerBattleState local, PlayerBattleState partner,
            bool partnerRegistered, bool isDaily)
            => match == MatchState.RUNNING && !isDaily && partnerRegistered && partner == PlayerBattleState.ACTIVE &&
                (local == PlayerBattleState.ELIMINATED || local == PlayerBattleState.SPECTATING);

        private void ResolveReferences()
        {
            _camera ??= GetComponent<Camera>();
            _camera ??= Camera.main;
            _stateAuthority ??= FindFirstObjectByType<BattleWaveStateAuthority>();
            _runnerLifecycle ??= FindFirstObjectByType<BattleRunnerLifecycle>();
            if (_player1Field == null || _player2Field == null)
            {
                GridManager[] grids = FindObjectsByType<GridManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int index = 0; index < grids.Length; index++)
                {
                    if (_player1Field == null && grids[index].name == "GridManager")
                        _player1Field = grids[index].transform;
                    else if (_player2Field == null && grids[index].name == "EnemyGridParent")
                        _player2Field = grids[index].transform;
                }
            }
        }

        private void EnterSpectatorMode(Transform target, int targetSlot)
        {
            if (target == null || _camera == null) return;
            if (_camera.orthographic && !TryGetFieldBounds(target, out _fieldBounds)) return;
            RestoreNormalCamera();
            _normalPosition = _camera.transform.position;
            _normalRotation = _camera.transform.rotation;
            _normalSize = _camera.orthographicSize;
            _restorePosition = _normalPosition;
            _restoreSize = _normalSize;
            _transitionElapsed = 0f;
            if (_hud == null) _hud = FindFirstObjectByType<BattleHudPresentation>();
            _isSpectating = true;
            _spectatorTarget = target;
            SpectatorTargetSlot = targetSlot;
            Debug.LogFormat(
                "[BattleSpectator] Local player eliminated; spectating player {0} field.",
                targetSlot);
        }

        private static bool TryGetFieldBounds(Transform field, out Bounds bounds)
        {
            bounds = new Bounds();
            Transform first = field.Find("Tile_0_0");
            Transform last = field.Find("Tile_5_3");
            if (first == null || last == null) return false;
            Vector3 center = (first.position + last.position) * .5f;
            bounds = new Bounds(center, Vector3.zero);
            foreach (Transform tile in field)
                if (tile.name.StartsWith("Tile_", System.StringComparison.Ordinal)) bounds.Encapsulate(tile.position);
            // Both peers present the surviving remote board in the upper physical lane.
            // Include the visible patrol and shared boss lane while keeping the board centered.
            var paths = PathManager.Instance;
            if (paths != null && paths.gameObject.scene == field.gameObject.scene)
            {
                foreach (LaneType lane in new[] { LaneType.Player2Lane, LaneType.BossSharedLane })
                {
                    var points = paths.GetPath(lane);
                    if (points != null) foreach (Transform point in points) if (point != null) bounds.Encapsulate(point.position);
                }
            }
            Vector3 extent = Vector3.Max(bounds.max - center, center - bounds.min);
            bounds = new Bounds(center + Vector3.up * .85f, new Vector3(2f * extent.x + 1.4f, 1.7f, 2f * extent.z + 1.4f));
            return true;
        }

        private void FrameSpectator(float deltaTime, Rect world, int width, int height)
        {
            _transitionElapsed = Mathf.Min(_transitionElapsed + Mathf.Max(0f, deltaTime), _transitionSeconds);
            float blend = _transitionSeconds <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, _transitionElapsed / _transitionSeconds);
            Vector3 destination;
            if (_camera.orthographic)
            {
                if (!BattleFieldFraming.TryGetFit(_camera, _fieldBounds, world, width, height, out destination, out float size)) return;
                _camera.orthographicSize = Mathf.Lerp(_normalSize, size, blend);
            }
            else
            {
                destination = _spectatorTarget.position + _spectatorOffset;
                if (_spectatorOffset.sqrMagnitude > .0001f)
                    _camera.transform.rotation = Quaternion.Slerp(_normalRotation, Quaternion.LookRotation(-_spectatorOffset), blend);
            }
            _camera.transform.position = Vector3.Lerp(_normalPosition, destination, blend);
        }

        private void RestoreNormalCamera()
        {
            if (!_isSpectating) return;
            if (_camera != null)
            {
                _camera.transform.SetPositionAndRotation(_restorePosition, _normalRotation);
                if (_camera.orthographic) _camera.orthographicSize = _restoreSize;
            }

            _isSpectating = false;
            _spectatorTarget = null;
            SpectatorTargetSlot = 0;
        }

        // When the HUD releases its own gameplay framing during spectating, restore
        // the camera that preceded both owners without interrupting the current shot.
        internal bool DeferGameplayRestore(Camera camera, Vector3 position, float size)
        {
            if (!_isSpectating || _camera != camera) return false;
            _restorePosition = position;
            _restoreSize = size;
            return true;
        }

        private void OnGUI()
        {
            if (BattleHudPresentation.HasActiveHud) return;
            if (!_isSpectating)
                return;

            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = Mathf.Max(16, Screen.height / 45);
            GUI.Box(
                new Rect(20f, 20f, 300f, 48f),
                SpectatorTargetSlot == 1 ? "SPECTATING · P1" : "SPECTATING · P2",
                style);
        }
    }
}
