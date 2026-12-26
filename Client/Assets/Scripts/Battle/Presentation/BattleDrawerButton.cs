using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Ignore a held touch if the drawer replaces its offer before release.</summary>
    public sealed class BattleDrawerButton : Button
    {
        private int? _held, _released;

        internal void CancelPress() => _held = _released = null;

        public override void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            CancelPress();
            if (IsActive() && IsInteractable()) _held = data.pointerId;
            base.OnPointerDown(data);
        }

        public override void OnPointerUp(PointerEventData data)
        {
            base.OnPointerUp(data);
            if (data.button != PointerEventData.InputButton.Left || data.pointerId != _held) return;
            _released = _held;
            _held = null;
        }

        public override void OnPointerClick(PointerEventData data)
        {
            if (_released != data.pointerId) return;
            _released = null;
            base.OnPointerClick(data);
        }

        protected override void OnDisable()
        {
            CancelPress();
            base.OnDisable();
        }
    }
}
