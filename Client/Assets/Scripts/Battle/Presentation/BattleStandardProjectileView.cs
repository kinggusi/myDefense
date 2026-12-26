using MyDefense.Battle.Combat;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Draws the shared basic shot at the locally presented network position.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(900)]
    public sealed class BattleStandardProjectileView : MonoBehaviour
    {
        private const float WorldWidth = .34f;
        private SpriteRenderer _dart;
        private BattleProjectileNetworkState _state;
        private ulong _flight;
        private float _startDistance;

        private void OnEnable()
        {
            _dart = GetComponent<SpriteRenderer>();
            _state = GetComponentInParent<BattleProjectileNetworkState>();
            _flight = 0;
            _dart.forceRenderingOff = true;
        }

        private void OnDisable()
        {
            if (_dart != null) _dart.forceRenderingOff = true;
        }

        private void LateUpdate()
        {
            if (!_dart.enabled || _state == null || _state.Object == null || !_state.Object.IsValid ||
                _state.RuntimeProjectileId == 0 || _state.IsConsumed ||
                !_state.TryGetLocalPresentationPosition(out Vector3 position))
            {
                _dart.forceRenderingOff = true;
                return;
            }

            Camera camera = Camera.main;
            if (camera == null || _dart.sprite == null)
            {
                _dart.forceRenderingOff = true;
                return;
            }

            Vector3 heading = _state.Direction;
            if (_state.TryResolvePresentationTarget(out Vector3 target, out Transform victim))
            {
                Vector3 contact = BattleMonsterArtView.ResolveHitPoint(victim, target);
                position = ProjectDart(_state.RuntimeProjectileId, position, target, contact);
                heading = contact - position;
            }
            Draw(camera, position, heading);
        }

        // Match the painted projectile's terminal socket without moving its networked parent.
        private Vector3 ProjectDart(ulong flight, Vector3 position, Vector3 target, Vector3 contact)
        {
            float distance = Vector3.Distance(position, target);
            if (flight != _flight)
            {
                _flight = flight;
                _startDistance = Mathf.Max(.001f, distance);
            }
            return position + (contact - target) * (1f - Mathf.Clamp01(distance / _startDistance));
        }

        private void Draw(Camera camera, Vector3 position, Vector3 heading)
        {
            if (_dart == null) _dart = GetComponent<SpriteRenderer>();
            Vector2 screenHeading = camera.WorldToScreenPoint(position + heading) - camera.WorldToScreenPoint(position);
            float angle = Mathf.Atan2(screenHeading.y, screenHeading.x) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(position,
                Quaternion.AngleAxis(angle, camera.transform.forward) * camera.transform.rotation);
            transform.localScale = Vector3.one * (WorldWidth / _dart.sprite.bounds.size.x);
            // The painted shot owns Renderer.enabled while its dedicated artwork is valid.
            _dart.forceRenderingOff = false;
        }
    }
}
