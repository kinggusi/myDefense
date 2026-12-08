using UnityEngine;
using UnityEngine.Rendering;

namespace MyDefense.Battle.Presentation
{
    /// <summary>One strand pair travels from the consumed slot and folds into the recipient.</summary>
    public sealed class BattleDnaTransfer : MonoBehaviour
    {
        private const int Samples = 19;
        private const float Duration = .72f;
        private readonly LineRenderer[] _strands = new LineRenderer[2];
        private readonly LineRenderer[] _rungs = new LineRenderer[4];
        private Transform _recipient;
        private Vector3 _start, _end;
        private Color _first, _second;
        private float _elapsed;

        public static BattleDnaTransfer Play(Transform owner, Transform sourceTile, Transform targetTile,
            Transform recipient, string mutationType)
        {
            if (owner == null || targetTile == null) return null;
            var transfer = new GameObject("DNA transfer").AddComponent<BattleDnaTransfer>();
            transfer.transform.SetParent(owner, false);
            transfer._recipient = recipient;
            transfer._end = recipient != null ? recipient.position : targetTile.position + Vector3.up * .8f;
            // A paid mutation has no source item and condenses directly above the recipient.
            transfer._start = sourceTile != null
                ? sourceTile.position + Vector3.up * .8f
                : transfer._end + Vector3.up * .9f + Vector3.left * .45f;
            Color accent = MutationAuraView.ResolveColor(mutationType);
            transfer._first = Color.Lerp(new Color(.43f, .97f, 1f), Color.white, .3f);
            transfer._second = Color.Lerp(accent.a > 0 ? accent : new Color(.68f, .42f, 1f), Color.white, .23f);
            // Reuse the included sprite shader. The carrier has no sprite and draws nothing.
            var carrier = transfer.gameObject.AddComponent<SpriteRenderer>();
            for (int i = 0; i < transfer._strands.Length; i++)
                transfer._strands[i] = MakeLine(transfer.transform, "Strand", Samples, .036f, carrier.sharedMaterial);
            for (int i = 0; i < transfer._rungs.Length; i++)
                transfer._rungs[i] = MakeLine(transfer.transform, "Base pair", 2, .020f, carrier.sharedMaterial);
            transfer.Draw(0f);
            return transfer;
        }

        private static LineRenderer MakeLine(Transform parent, string name, int points, float width, Material ink)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.useWorldSpace = true;
            line.sharedMaterial = ink;
            line.positionCount = points;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.sortingOrder = 12;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void LateUpdate()
        {
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= Duration)
            {
                BattleSpriteGeometry.Release(gameObject);
                return;
            }
            if (_recipient != null) _end = _recipient.position;
            Draw(_elapsed / Duration);
        }

        private void Draw(float time)
        {
            float head = Mathf.SmoothStep(0f, 1.45f, time);
            float tail = Mathf.Clamp01(head - .45f);
            head = Mathf.Clamp01(head);
            float alpha = Mathf.Clamp01(time * 12f) * Mathf.Clamp01((1f - time) * 7f);
            Color front = _first;
            Color back = _second;
            front.a = alpha;
            back.a = alpha;
            _strands[0].startColor = _strands[0].endColor = front;
            _strands[1].startColor = _strands[1].endColor = back;
            Camera camera = Camera.main;
            Vector3 view = camera != null ? camera.transform.forward : Vector3.down;
            Vector3 along = (_end - _start).normalized;
            Vector3 side = Vector3.Cross(view, along);
            side = side.sqrMagnitude > .001f ? side.normalized : Vector3.right;
            Vector3 normal = Vector3.Cross(along, side).normalized;
            for (int i = 0; i < Samples; i++)
            {
                float u = i / (Samples - 1f);
                float t = Mathf.Lerp(tail, head, u);
                float arch = Mathf.Sin(t * Mathf.PI);
                Vector3 center = Vector3.Lerp(_start, _end, t) + Vector3.up * (.55f * arch);
                float angle = (u * 1.55f + time * .7f) * (2f * Mathf.PI);
                float radius = (.10f + .035f * arch) * Mathf.Sin(Mathf.PI * u) * Mathf.Min(1f, (1f - t) * 9f);
                Vector3 offset = radius * (side * Mathf.Cos(angle) + normal * Mathf.Sin(angle));
                _strands[0].SetPosition(i, center + offset);
                _strands[1].SetPosition(i, center - offset);
                if (i > 0 && i % 4 == 0)
                {
                    LineRenderer rung = _rungs[i / 4 - 1];
                    rung.startColor = front;
                    rung.endColor = back;
                    rung.SetPosition(0, center + offset);
                    rung.SetPosition(1, center - offset);
                }
            }
        }
    }
}
