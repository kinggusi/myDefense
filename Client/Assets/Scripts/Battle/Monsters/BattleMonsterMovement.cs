using UnityEngine;
using System.Collections.Generic;
using Fusion;

namespace MyDefense.Battle
{
    public class BattleMonsterMovement : NetworkBehaviour
    {
        [Header("이동 설정")]
        [SerializeField] private LaneType _laneType = LaneType.Player1Lane;
        [SerializeField] private float _speed = 5f;

        private List<Transform> _waypoints;
        private int _targetIndex = 0;
        // BOSS_SHARED remains the single reward and health identity. Its world
        // transform follows P1's loop. P2's body uses the same lap on the other loop.
        internal static LaneType RouteFor(LaneType lane) =>
            lane == LaneType.BossSharedLane ? LaneType.Player1Lane : lane;
        private bool _isInitialized = false;
        private bool _isPathCompleted = false;
        private bool _pathInitializationAttempted = false;
        private bool _invalidPathReported = false;

        private bool HasMovementAuthority()
        {
            NetworkObject networkObject = GetComponent<NetworkObject>();
            return networkObject == null
                || networkObject.Runner == null
                || networkObject.HasStateAuthority;
        }

        public float Speed
        {
            get => _speed;
            set => _speed = value;
        }

        public LaneType Lane
        {
            get => _laneType;
            set
            {
                _laneType = value;
                _isInitialized = false; // 새로운 레인으로 지정 시 재초기화 유도
                _isPathCompleted = false;
                _pathInitializationAttempted = false;
                _invalidPathReported = false;
                _targetIndex = 0;
                _waypoints = null;
            }
        }

        private void Start()
        {
            if (!HasMovementAuthority() || _isInitialized || _pathInitializationAttempted) return;
            InitializePath();
        }

        public override void Spawned()
        {
            if (!HasMovementAuthority()) return;
            InitializePath();
        }

        private void Update()
        {
            NetworkObject networkObject = GetComponent<NetworkObject>();
            if (networkObject != null && networkObject.Runner != null)
                return;

            TickMovement(Time.deltaTime);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasMovementAuthority()) return;

            TickMovement(Runner != null ? Runner.DeltaTime : Time.fixedDeltaTime);
        }

        private void TickMovement(float deltaTime)
        {
            if (!HasMovementAuthority()) return;

            if (!_isInitialized)
            {
                if (!_pathInitializationAttempted)
                {
                    InitializePath();
                }
                if (!_isInitialized) return; // 경로 획득 실패 시 보류
            }

            if (_isPathCompleted) return; // 경로가 완료되어 대기 중이면 이동 연산 생략

            Move(deltaTime);
        }

        private void InitializePath()
        {
            if (!HasMovementAuthority()) return;
            if (PathManager.Instance == null) return;

            _pathInitializationAttempted = true;
            TryInitializePath(PathManager.Instance.GetPath(RouteFor(_laneType)));
        }

        private bool TryInitializePath(List<Transform> waypoints)
        {
            _waypoints = waypoints;
            if (_waypoints == null || _waypoints.Count < 2)
            {
                ReportInvalidPathOnce(_waypoints?.Count ?? 0, "at least two waypoints are required");
                _isPathCompleted = true;
                return false;
            }

            for (int i = 0; i < _waypoints.Count; i++)
            {
                if (_waypoints[i] != null) continue;

                ReportInvalidPathOnce(_waypoints.Count, $"waypoint at index {i} is null");
                _isPathCompleted = true;
                return false;
            }

            transform.position = _waypoints[0].position;
            _targetIndex = 1;
            _isInitialized = true;
            _isPathCompleted = false;
            _invalidPathReported = false;
            return true;
        }

        private void ReportInvalidPathOnce(int waypointCount, string reason)
        {
            if (_invalidPathReported) return;

            _invalidPathReported = true;
            Debug.LogError($"[BattleMonsterMovement] Cannot move on {_laneType}: invalid path ({waypointCount} waypoints; {reason}). Movement stopped.");
        }

        private void Move(float deltaTime)
        {
            if (_waypoints == null || _waypoints.Count == 0) return;

            AdvanceLoop(Mathf.Max(0f, _speed) * ResolveMutationSpeedMultiplier() * Mathf.Max(0f, deltaTime), deltaTime);
        }

        // Spend the whole step on the perimeter. Switching direction early would
        // cut a corner, where the proxy's nearest-segment projection can snap.
        private void AdvanceLoop(float remaining, float deltaTime)
        {
            Vector3 position = transform.position;
            Vector3 direction = Vector3.zero;
            for (int i = 0; remaining > 0f && i <= _waypoints.Count; ++i)
            {
                Vector3 target = _waypoints[_targetIndex].position;
                Vector3 delta = target - position;
                float distance = delta.magnitude;
                if (distance > .00001f) direction = delta;
                if (remaining < distance)
                {
                    position += delta * (remaining / distance);
                    break;
                }
                position = target;
                remaining -= distance;
                GetNextWaypoint();
            }
            transform.position = position;
            if (direction != Vector3.zero)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 10f * deltaTime);
        }

        private float ResolveMutationSpeedMultiplier()
        {
            BattleMonsterNetworkState state = GetComponent<BattleMonsterNetworkState>();
            return state == null ? 1f : Mathf.Max(0f, state.CurrentMoveSpeedMultiplier);
        }

        private void GetNextWaypoint()
        {
            if (_waypoints != null && _waypoints.Count >= 2)
                _targetIndex = (_targetIndex + 1) % _waypoints.Count;
        }
    }
}
