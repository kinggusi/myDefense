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
        bool resultPanel;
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
            panel.sizeDelta = new Vector2(Mathf.Min(960, size.x * .91f),
                resultPanel ? Mathf.Min(1010, size.y * .86f) : Mathf.Min(750, size.y * .82f));
        }

        Text Open(string title, string message, bool accepted = false)
        {
            Close();
            resultPanel = accepted;
            overlay = ShopCatalogView.Rect(accepted ? "AlphaBattleResultAccepted" : "AlphaBattleModal", canvas.transform);
            ShopCatalogView.Stretch(overlay, 0, 0, 1, 1);
            overlay.gameObject.AddComponent<Image>().color = new Color(.01f, .025f, .065f, .84f);
            safe = ShopCatalogView.Rect("SafeArea", overlay);
            ShopCatalogView.Stretch(safe, 0, 0, 1, 1);
            panel = ShopCatalogView.Rect("Panel", safe);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            ShopCatalogView.Frame(panel, LobbyNeonGraphic.FrameStyle.Panel);
            Fit();
            if (accepted)
            {
                var sky = MidnightLobbyTheme.Art(panel, "Observatory", MidnightLobbyTheme.BackgroundResource,
                    .015f, .718f, .985f, .984f);
                sky.color = new Color(.76f, .86f, 1f, .70f);
            }
            int size = accepted ? 78 : 58;
            var heading = ShopCatalogView.Label(panel, "Title", title, size, .05f, accepted ? .82f : .74f, .95f, accepted ? .95f : .93f);
            MidnightLobbyTheme.DisplayTypography(heading, size);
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

        public void Result(Receipt receipt, bool updated, string unlockedMapId = null, Action showUnlocked = null)
        {
            string title = receipt.result == "VICTORY" ? "행성 방어 성공"
                : receipt.result == "DEFEAT" ? "방어 실패" : "전투 종료";
            var rewards = receipt.rewards.Where(r => r.gold > 0 || r.universalPiece > 0 || r.diamond > 0).ToArray();
            var record = Open(title, $"{Name(receipt.mapId)}   ·   {receipt.finalWave} 웨이브", true);
            record.color = MidnightLobbyTheme.Accent;
            ShopCatalogView.Stretch(record.rectTransform, .055f, .736f, .945f, .812f);
            bool first = rewards.Any(r => r.rewardType == "MAP_FIRST_CLEAR");
            int checkpoints = rewards.Count(r => r.rewardType == "CHECKPOINT");
            string sources = string.Join("    ·    ", new[] {
                rewards.Any(r => r.rewardType == "SETTLEMENT") ? "전투 보상" : null,
                checkpoints > 0 ? $"구간 돌파 {checkpoints}회" : null,
                first ? "최초 클리어" : null
            }.Where(s => s != null));
            if (rewards.Length > 0)
            {
                var summary = ShopCatalogView.Label(panel, "RewardSources", sources.Length > 0 ? sources : "획득 보상",
                    31, .04f, .639f, .96f, .71f);
                summary.color = first ? new Color(1f, .84f, .49f) : MidnightLobbyTheme.Ink;
                summary.fontStyle = FontStyle.Bold;
            }
            var totals = new[] { rewards.Sum(r => (long)r.gold), rewards.Sum(r => (long)r.universalPiece),
                rewards.Sum(r => (long)r.diamond) };
            int count = totals.Count(n => n > 0);
            if (count == 0)
                ShopCatalogView.Label(panel, "NoRewards", "이번 전투에서 획득한 보상이 없습니다.", 34,
                    .05f, .38f, .95f, .63f).color = MidnightLobbyTheme.Muted;
            float x = .5f - count * .15f;
            for (int i = 0; i < totals.Length; i++)
            {
                if (totals[i] == 0) continue;
                RewardCard(i, totals[i], x);
                x += .3f;
            }
            bool reveal = showUnlocked != null && unlockedMapId != null && receipt.unlockedMapId == unlockedMapId
                && receipt.status == "ACCEPTED" && receipt.result == "VICTORY";
            if (reveal)
            {
                var banner = ShopCatalogView.Rect("UnlockBanner", panel);
                ShopCatalogView.Stretch(banner, .06f, .243f, .94f, .331f);
                ShopCatalogView.Frame(banner, LobbyNeonGraphic.FrameStyle.Panel);
                banner.GetComponent<LobbyNeonGraphic>().UseMidnightAccent(new Color(.07f, .22f, .29f));
                var text = ShopCatalogView.Label(banner, "UnlockName", $"새 행성 개방   ·   {Name(unlockedMapId)}",
                    38, .03f, .02f, .97f, .98f);
                text.color = MidnightLobbyTheme.Accent;
                text.fontStyle = FontStyle.Bold;
            }
            if (!updated)
                ShopCatalogView.Label(panel, "RefreshWarning", "보유 재화를 새로고침하지 못했습니다.", 25,
                    .04f, .177f, .96f, .24f).color = new Color(1f,.8f,.46f);
            ResultButton("AlphaResultClose", "확인", reveal ? .06f : .2f, reveal ? .39f : .8f, Close, !reveal);
            if (reveal)
                ResultButton("AlphaShowUnlocked", Name(unlockedMapId) + " 보기", .41f, .94f,
                    () => { Close(); showUnlocked(); }, true);
        }

        void RewardCard(int i, long total, float x)
        {
            var card = ShopCatalogView.Rect("RewardCard" + i, panel);
            ShopCatalogView.Stretch(card, x + .01f, .355f, x + .29f, .635f);
            ShopCatalogView.Frame(card, LobbyNeonGraphic.FrameStyle.Panel);
            var accent = i == 0 ? new Color(1f,.84f,.47f) : i == 1 ? new Color(.84f,.69f,1f) : MidnightLobbyTheme.Accent;
            card.GetComponent<LobbyNeonGraphic>().UseMidnightAccent(Color.Lerp(MidnightLobbyTheme.Surface, accent, .09f));
            var icon = ShopCatalogView.Rect("Icon", card);
            ShopCatalogView.Stretch(icon, .10f, .44f, .90f, .96f);
            if (i == 2) MidnightIconAtlas.Place(icon, MidnightIconAtlas.Icon.Diamond);
            else MidnightShopIconAtlas.Place(icon, i == 0 ? MidnightShopIconAtlas.Icon.Coin : MidnightShopIconAtlas.Icon.Dna);
            string currency = i == 0 ? "골드" : i == 1 ? "왹져DNA" : "다이아";
            ShopCatalogView.Label(panel, "Currency" + i, currency, 29, x + .02f, .430f, x + .28f, .478f).color = accent;
            var amount = ShopCatalogView.Label(panel, "Amount" + i, $"+{total:N0}", 44, x + .02f, .362f, x + .28f, .430f);
            amount.resizeTextMinSize = 18;
            amount.fontStyle = FontStyle.Bold;
        }

        void ResultButton(string id, string text, float left, float right, Action action, bool primary)
        {
            var button = ActionButton(id, text, left, right, action, primary);
            ShopCatalogView.Stretch((RectTransform)button.transform, left, .052f, right, .173f);
            if (primary) button.GetComponent<LobbyNeonGraphic>().UseMidnightMainCta();
            MidnightLobbyTheme.DisplayTypography(button.GetComponentInChildren<Text>(true), 42);
        }
    }
}
