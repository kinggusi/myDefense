using System;
using MyDefense.Battle.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MyDefense.Battle.Runtime
{
    // Runtime-only modal: never modify the Battle scene, showroom, or the shared HUD prefab.
    internal sealed class AlphaBattleOverlay
    {
        private readonly RectTransform _root, _panel;
        private readonly Font _font;
        private readonly Text _title, _detail;
        private readonly Text _warning;
        private readonly Image _accent;
        private int _seconds;
        private readonly Button _primary, _secondary;

        internal AlphaBattleOverlay(Transform parent)
        {
            _root = Rect(parent, "AlphaBattleCanvas", 0, 0, 1, 1);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = _root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _root.gameObject.AddComponent<GraphicRaycaster>();
            var style = Resources.Load<BattleHudStyleCatalog>(BattleHudStyleCatalog.ResourcePath);
            _font = style != null && style.Korean != null ? style.Korean : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var shade = Rect(_root, "Backdrop", 0, 0, 1, 1);
            shade.gameObject.AddComponent<Image>().color = new Color(.016f, .031f, .08f, .78f);
            _panel = Rect(shade, "Panel", .5f, .5f, .5f, .5f);
            _panel.sizeDelta = new Vector2(618f, 378f);
            _panel.gameObject.AddComponent<Image>().color = new Color(.06f, .097f, .165f, .99f);
            _accent = Rect(_panel, "Accent", .18f, .982f, .82f, .994f).gameObject.AddComponent<Image>();
            _accent.raycastTarget = false;
            _accent.color = BattleHudGraphic.Cyan;
            _title = Label(_panel, "Title", 44, .64f, .93f);
            _detail = Label(_panel, "Detail", 26, .35f, .66f);
            _detail.color = new Color(.78f, .87f, .99f);
            _primary = MakeButton("Primary", true);
            _secondary = MakeButton("Secondary", false);
            var banner = Rect(_root, "EmptyBoardWarning", .06f, .71f, .94f, .77f);
            var background = banner.gameObject.AddComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color(.14f, .04f, .015f, .90f);
            _warning = Label(banner, "Countdown", 26, 0f, 1f);
            _warning.color = new Color(1f, .85f, .55f);
            banner.gameObject.SetActive(false);
        }

        private static RectTransform Rect(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Text Label(Transform parent, string name, int size, float bottom, float top)
        {
            var label = Rect(parent, name, .06f, bottom, .94f, top).gameObject.AddComponent<Text>();
            label.font = _font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.supportRichText = false;
            return label;
        }

        private Button MakeButton(string name, bool primary)
        {
            var rect = Rect(_panel, name, .52f, .09f, .93f, .29f);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = primary ? BattleHudGraphic.Cyan : new Color(.17f, .23f, .32f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Label(rect, "Text", 28, 0f, 1f).color = primary ? new Color(.02f, .09f, .16f) : Color.white;
            return button;
        }

        internal void Hide()
        {
            _panel.parent.gameObject.SetActive(false);
            WarnNoUnits(0);
        }

        internal void WarnNoUnits(int seconds)
        {
            if (_seconds == seconds) return;
            _seconds = seconds;
            _warning.transform.parent.gameObject.SetActive(seconds > 0);
            if (seconds > 0) _warning.text = $"유닛을 납치하세요!  {seconds}초 후 패배";
        }

        internal void Show(string title, string detail, string action = null, Action click = null,
            string otherAction = null, Action otherClick = null)
        {
            if (EventSystem.current == null)
            {
                var events = new GameObject("AlphaEvents", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(_root.parent, false);
            }
            _root.gameObject.SetActive(true);
            WarnNoUnits(0);
            _panel.parent.gameObject.SetActive(true);
            // This overlay sits above BattleHudCanvas while the match result is being persisted.
            bool won = title == "전투 클리어", lost = title == "전투 종료";
            _accent.color = lost ? new Color32(255,157,116,255) : BattleHudGraphic.Cyan;
            _title.color = won || lost ? _accent.color : Color.white;
            _title.text = lost ? "전투 실패" : title;
            _detail.text = detail;
            var primary = (RectTransform)_primary.transform;
            primary.anchorMin = new Vector2(otherClick == null ? .22f : .07f, .09f);
            primary.anchorMax = new Vector2(otherClick == null ? .78f : .48f, .29f);
            SetButton(_primary, action, click);
            SetButton(_secondary, otherAction, otherClick);
        }

        private static void SetButton(Button button, string action, Action click)
        {
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(click != null);
            if (click == null) return;
            button.GetComponentInChildren<Text>().text = action;
            button.onClick.AddListener(() => click());
        }
    }
}
