using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static MyDefense.Lobby.AlphaLobbyContract;

namespace MyDefense.Lobby
{
    public sealed class LobbyBattleView
    {
        readonly Canvas canvas;
        RectTransform overlay, safe, panel;
        public LobbyBattleView(Canvas canvas) { this.canvas = canvas; }

        public void Close()
        {
            if (overlay == null) return;
            overlay.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(overlay.gameObject);
            else UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            overlay = safe = panel = null;
        }

        public void Fit()
        {
            if (safe == null) return;
            MidnightSafeInsets.Read(canvas).Fit(safe, Vector2.zero, Vector2.zero);
            var size = safe.rect.size;
            panel.sizeDelta = new Vector2(Mathf.Min(960, size.x * .91f), Mathf.Min(750, size.y * .82f));
        }

        Text Open(string title, string message, bool accepted = false)
        {
            Close();
            overlay = ShopCatalogView.Rect(accepted ? "AlphaBattleResultAccepted" : "AlphaBattleModal", canvas.transform);
            ShopCatalogView.Stretch(overlay, 0, 0, 1, 1);
            overlay.gameObject.AddComponent<Image>().color = new Color(.01f, .025f, .065f, .84f);
            safe = ShopCatalogView.Rect("SafeArea", overlay);
            ShopCatalogView.Stretch(safe, 0, 0, 1, 1);
            panel = ShopCatalogView.Rect("Panel", safe);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            ShopCatalogView.Frame(panel, LobbyNeonGraphic.FrameStyle.Panel);
            Fit();
            var heading = ShopCatalogView.Label(panel, "Title", title, 58, .05f, .74f, .95f, .93f);
            MidnightLobbyTheme.DisplayTypography(heading, 58);
            var line = ShopCatalogView.Rect("Divider", panel);
            ShopCatalogView.Stretch(line, .08f, .715f, .92f, .718f);
            line.gameObject.AddComponent<Image>().color = new Color(.39f, .73f, .9f, .5f);
            var info = ShopCatalogView.Label(panel, "Detail", message, 36, .06f, .30f, .94f, .69f);
            info.color = MidnightLobbyTheme.Ink;
            info.lineSpacing = 1.18f;
            return info;
        }

        Button ActionButton(string name, string title, float left, float right, Action action, bool primary = false)
        {
            var button = ShopCatalogView.Button(panel, name, title, left, .075f, right, .235f);
            if (primary)
            {
                button.GetComponent<LobbyNeonGraphic>().UseMidnightPrimary();
                button.GetComponentInChildren<Text>().color = new Color(.025f,.065f,.10f);
            }
            button.onClick.AddListener(() => { if (button != null && button.gameObject.activeInHierarchy && button.interactable) action(); });
            return button;
        }

        public void Loading(string title, string message) => Open(title, message);
        public void Message(string title, string message)
        {
            Open(title, message);
            ActionButton("AlphaMessageClose", "확인", .20f, .80f, Close, true);
        }
        public void Retry(string title, string message, Action retry, Action close)
        {
            Open(title, message);
            ActionButton("AlphaDismiss", "닫기", .07f, .48f, close);
            ActionButton("AlphaRetry", "다시 확인", .52f, .93f, retry, true);
        }

        public void Unregistered(string planet, Action retry, Action cancel)
        {
            Open(planet + "  ·  매칭 대기", "이전 매칭이 아직 남아 있습니다.\n전투가 시작되기 전에 취소할 수 있습니다.");
            ActionButton("AlphaMatchCancel", "매칭 취소", .07f, .48f, cancel);
            ActionButton("AlphaRetry", "다시 확인", .52f, .93f, retry, true);
        }

        public void Resume(string planet, Action resume, Action abandon)
        {
            Open(planet + "  ·  전투 진행 중", "연결이 끊어진 전투가 있습니다.\n하트 추가 사용 없이 이어서 플레이하세요.");
            ActionButton("AlphaAbandon", "전투 포기", .07f, .48f, () =>
            {
                Open("전투를 포기할까요?", "다시 입장할 수 없으며\n이 전투의 보상을 받을 수 없습니다.");
                ActionButton("AlphaConfirmAbandon", "포기 확정", .07f, .48f, abandon);
                ActionButton("AlphaAbandonBack", "돌아가기", .52f, .93f, () => Resume(planet, resume, abandon), true);
            });
            ActionButton("AlphaResume", "재접속", .52f, .93f, resume, true);
        }

        public Text Waiting(string planet, Action cancel)
        {
            var description = Open(planet + "  ·  매칭 중", "매칭을 요청하고 있습니다.");
            var button = ActionButton("AlphaMatchCancel", "매칭 취소", .20f, .80f, cancel);
            button.onClick.AddListener(() => { button.interactable = false; description.text = "취소 중입니다."; });
            return description;
        }

        public void Invite(string planet, Action<string, string> queue)
        {
            var info = Open(planet + "  ·  친구와 플레이", "친구와 같은 행성을 선택해 주세요.");
            ShopCatalogView.Stretch(info.rectTransform, .055f, .545f, .945f, .695f);
            var field = ShopCatalogView.Rect("AlphaInviteCode", panel);
            ShopCatalogView.Stretch(field, .07f, .30f, .51f, .51f);
            var background = field.gameObject.AddComponent<Image>();
            background.color = new Color(.025f,.04f,.075f);
            var label = ShopCatalogView.Label(field, "Digits", "", 46, .03f, .06f, .97f, .94f);
            label.supportRichText = false;
            var placeholder = ShopCatalogView.Label(field, "Prompt", "초대 코드 6자리", 32, .02f, .05f, .98f, .95f);
            placeholder.color = MidnightLobbyTheme.Muted;
            var input = field.gameObject.AddComponent<InputField>();
            input.targetGraphic = background;
            input.textComponent = label; input.placeholder = placeholder;
            input.characterLimit = 6;
            input.lineType = InputField.LineType.SingleLine;
            input.keyboardType = TouchScreenKeyboardType.NumberPad;
            input.onValidateInput = (_, _, c) => c >= '0' && c <= '9' ? c : '\0';
            var join = ActionButton("AlphaJoin", "참가하기", .54f, .93f, () => queue("JOIN", input.text));
            ShopCatalogView.Stretch((RectTransform)join.transform, .54f, .30f, .93f, .51f);
            join.interactable = false;
            input.onValueChanged.AddListener(value => join.interactable = ValidCode(value));
            ActionButton("AlphaInviteClose", "닫기", .07f, .45f, Close);
            ActionButton("AlphaCreate", "초대 코드 만들기", .48f, .93f, () => queue("CREATE", ""), true);
        }

        public void Result(Receipt receipt, bool updated)
        {
            string title = receipt.result == "VICTORY" ? "행성 방어 성공"
                : receipt.result == "DEFEAT" ? "방어 실패" : "전투 종료";
            var rewards = receipt.rewards;
            var record = Open(title, $"{Name(receipt.mapId)}   ·   {receipt.finalWave} 웨이브", true);
            record.color = MidnightLobbyTheme.Accent;
            ShopCatalogView.Stretch(record.rectTransform, .055f, .55f, .945f, .69f);
            var totals = new[] { rewards.Sum(r => (long)r.gold), rewards.Sum(r => (long)r.universalPiece),
                rewards.Sum(r => (long)r.diamond) };
            string[] names = { "골드", "왹져 DNA", "다이아" };
            for (int i = 0; i < 3; i++)
            {
                float x = .055f + i * .3f;
                ShopCatalogView.Label(panel, "Currency" + i, names[i], 30, x, .45f, x + .29f, .54f).color = MidnightLobbyTheme.Muted;
                var amount = ShopCatalogView.Label(panel, "Amount" + i, $"+{totals[i]:N0}", 40, x, .33f, x + .29f, .45f);
                amount.fontStyle = FontStyle.Bold;
            }
            if (!updated)
                ShopCatalogView.Label(panel, "RefreshWarning", "지급 완료 · 보유 재화 새로고침 실패", 25, .04f, .24f, .96f, .32f);
            ActionButton("AlphaResultClose", "확인", .2f, .8f, Close, true);
        }
    }
}
