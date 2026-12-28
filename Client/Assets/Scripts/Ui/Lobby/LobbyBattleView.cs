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
        bool resultPanel, illustrated;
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
            if (illustrated)
            {
                panel.sizeDelta = new Vector2(Mathf.Min(960, size.x * .875f),
                    Mathf.Min(resultPanel ? 1440 : 1344, size.y * (resultPanel ? .67f : .625f)));
                panel.anchoredPosition = new Vector2(0, size.y * (resultPanel ? .015f : .022f));
                return;
            }
            panel.sizeDelta = new Vector2(Mathf.Min(960, size.x * .91f),
                resultPanel ? Mathf.Min(1010, size.y * .86f) : Mathf.Min(750, size.y * .82f));
        }

        Text Open(string title, string message, bool accepted = false, bool illustrate = false)
        {
            Close();
            resultPanel = accepted;
            illustrated = MidnightLobbyTheme.Enabled && (accepted || illustrate);
            overlay = ShopCatalogView.Rect(accepted ? "AlphaBattleResultAccepted" : "AlphaBattleModal", canvas.transform);
            ShopCatalogView.Stretch(overlay, 0, 0, 1, 1);
            overlay.gameObject.AddComponent<Image>().color = new Color(.01f, .025f, .065f, illustrated ? .61f : .84f);
            safe = ShopCatalogView.Rect("SafeArea", overlay);
            ShopCatalogView.Stretch(safe, 0, 0, 1, 1);
            panel = ShopCatalogView.Rect("Panel", safe);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            ShopCatalogView.Frame(panel, LobbyNeonGraphic.FrameStyle.Panel);
            Fit();
            if (illustrated)
                panel.GetComponent<LobbyNeonGraphic>().UseMidnightAccent(new Color(.028f,.06f,.125f));
            else if (accepted)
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
            line.gameObject.AddComponent<Image>().color = new Color(.39f, .73f, .9f, illustrated ? 0 : .5f);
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
            var info = Open(planet + "  ·  전투 진행 중", "연결이 끊어진 전투가 있습니다.\n하트 추가 사용 없이 이어서 플레이하세요.", illustrate:true);
            var leave = ActionButton("AlphaAbandon", "전투 포기", .07f, .48f, () =>
            {
                Open("전투를 포기할까요?", "다시 입장할 수 없으며\n이 전투의 보상을 받을 수 없습니다.");
                ActionButton("AlphaConfirmAbandon", "포기 확정", .07f, .48f, abandon);
                ActionButton("AlphaAbandonBack", "돌아가기", .52f, .93f, () => Resume(planet, resume, abandon), true);
            });
            var reconnect = ActionButton("AlphaResume", "재접속", .52f, .93f, resume, true);
            if(!illustrated)return;
            CoopBanner(planet,info,true);
            StyleAction(reconnect,.08f,.215f,.92f,.315f,74,true);
            StyleAction(leave,.28f,.065f,.72f,.18f,45,false);
            var leaveColors=leave.colors;
            leaveColors.normalColor=leaveColors.highlightedColor=Color.clear;
            leave.colors=leaveColors;
            var leaveText=leave.GetComponentInChildren<Text>();
            MidnightLobbyTheme.Typography(leaveText,48);leaveText.color=MidnightLobbyTheme.Muted;
            var underline=ShopCatalogView.Rect("Underline",leave.transform);
            ShopCatalogView.Stretch(underline,.24f,.232f,.76f,.248f);
            var rule=underline.gameObject.AddComponent<Image>();rule.color=MidnightLobbyTheme.Muted;rule.raycastTarget=false;
        }

        void CoopBanner(string planet,Text info,bool recovery)
        {
            var heading=panel.Find("Title").GetComponent<Text>();
            heading.text=recovery?"전투 진행 중":"친구와 플레이";
            MidnightLobbyTheme.DisplayTypography(heading,102);
            heading.alignment=TextAnchor.MiddleLeft;
            ShopCatalogView.Stretch(heading.rectTransform,.1f,.87f,.84f,.982f);
            var art=planet==Name("NEPTUNE")
                ? MidnightPanelArt.Place(panel,"CoopArt","coop",recovery?1:0,
                    recovery?new Rect(40,244,440,233):new Rect(40,245,440,194),
                    .01f,recovery?.52f:.58f,.99f,.88f)
                : MidnightLobbyTheme.Art(panel,"Observatory",MidnightLobbyTheme.BackgroundResource,
                    .01f,recovery?.52f:.58f,.99f,.88f);
            art.transform.SetAsFirstSibling();
            var world=ShopCatalogView.Label(panel,"Planet",planet,72,.18f,recovery?.44f:.50f,.82f,recovery?.525f:.59f);
            MidnightLobbyTheme.DisplayTypography(world,72);
            foreach(bool right in new[]{false,true})
                MidnightPanelArt.Place(panel,right?"RightLeaf":"LeftLeaf","coop",0,
                    new Rect(right?311:172,443,37,37),right?.625f:.3f,recovery?.452f:.514f,right?.707f:.382f,recovery?.51f:.572f);
            info.text=recovery?"하트 추가 소모 없이 복귀해요":"같은 행성을 선택해 주세요";
            MidnightLobbyTheme.Typography(info,42);
            ShopCatalogView.Stretch(info.rectTransform,.045f,recovery?.36f:.44f,.955f,recovery?.45f:.515f);
        }

        static void StyleAction(Button button,float left,float bottom,float right,float top,int size,bool primary=false)
        {
            MidnightSecondaryPresentation.Place(button,left,bottom,right,top);
            MidnightSecondaryPresentation.Button(button,primary);
            if(primary)button.GetComponent<LobbyNeonGraphic>().UseMidnightMainCta();
            var label=button.GetComponentInChildren<Text>();
            MidnightLobbyTheme.DisplayTypography(label,primary?size+8:size);
            label.resizeTextMinSize=26;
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
            var info = Open(planet + "  ·  친구와 플레이", "친구와 같은 행성을 선택해 주세요.", illustrate:true);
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
            var close=ActionButton("AlphaInviteClose", "닫기", .07f, .45f, Close);
            var create=ActionButton("AlphaCreate", "초대 코드 만들기", .48f, .93f, () => queue("CREATE", ""), !illustrated);
            if(!illustrated)return;
            CoopBanner(planet,info,false);
            ShopCatalogView.Stretch(field,.12f,.34f,.88f,.425f);
            background.color=new Color(.015f,.034f,.07f);
            MidnightLobbyTheme.Typography(label,66);
            MidnightLobbyTheme.Typography(placeholder,38,FontStyle.Normal);
            // Unity's native InputField owns editing, selection and paste. The slot hint
            // disappears with its placeholder as soon as any digit is entered.
            placeholder.text="";
            label.alignment=TextAnchor.MiddleCenter;
            var slots=ShopCatalogView.Rect("CodeSlots",field);
            ShopCatalogView.Stretch(slots,.02f,.05f,.98f,.95f);
            slots.SetAsFirstSibling();
            for(int i=0;i<6;i++)
            {
                var slot=ShopCatalogView.Rect("CodeSlot"+i,slots);
                ShopCatalogView.Stretch(slot,i/6f+.007f,0,(i+1)/6f-.007f,1);
                ShopCatalogView.Frame(slot,LobbyNeonGraphic.FrameStyle.Panel);
                var mark=ShopCatalogView.Label(slot,"Empty","–",49,0,0,1,1);
                mark.color=MidnightLobbyTheme.Muted;
            }
            slots.gameObject.SetActive(string.IsNullOrEmpty(input.text));
            input.onValueChanged.AddListener(value=>slots.gameObject.SetActive(string.IsNullOrEmpty(value)));
            info.text="같은 행성의 초대 코드 6자리를 입력하세요";
            info.resizeTextMinSize=24;
            StyleAction(join,.08f,.215f,.92f,.315f,74,true);
            StyleAction(create,.12f,.04f,.88f,.125f,47);
            ShopCatalogView.Label(panel,"Or","또는",40,.22f,.125f,.78f,.208f).color=MidnightLobbyTheme.Muted;
            close.GetComponentInChildren<Text>().text="×";
            StyleAction(close,.85f,.891f,.96f,.972f,58);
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
            if(illustrated)StyleResult(receipt.result=="VICTORY",record,totals,reveal,unlockedMapId);
        }

        void StyleResult(bool victory, Text record, long[] totals, bool reveal, string unlocked)
        {
            var title=panel.Find("Title").GetComponent<Text>();
            ShopCatalogView.Stretch(title.rectTransform,.03f,.89f,.88f,.987f);
            MidnightLobbyTheme.DisplayTypography(title,104);
            title.resizeTextMinSize=50;
            title.color=victory?new Color(1,.87f,.5f):MidnightLobbyTheme.Ink;
            MidnightPanelArt.Place(panel,"ResultIllustration","coop",victory?2:1,
                victory?new Rect(45,228,430,143):new Rect(51,257,409,213),.025f,.68f,.975f,.89f);
            ShopCatalogView.Stretch(record.rectTransform,.05f,.627f,.95f,.688f);
            MidnightLobbyTheme.DisplayTypography(record,52);
            record.color=MidnightLobbyTheme.Ink;
            var sources=panel.Find("RewardSources");
            if(sources!=null)
            {
                MidnightSecondaryPresentation.Place(sources,.035f,.56f,.965f,.622f);
                var label=sources.GetComponent<Text>();
                MidnightLobbyTheme.DisplayTypography(label,44);label.resizeTextMinSize=25;
            }
            for(int i=0;i<totals.Length;i++)
            {
                if(totals[i]<=0)continue;
                var rect=(RectTransform)panel.Find("RewardCard"+i);
                float x=rect.anchorMin.x;
                ShopCatalogView.Stretch(rect,x,.377f,x+.26f,.545f);
                MidnightSecondaryPresentation.Place(rect.Find("Icon"),.035f,.346f,.965f,1.007f);
                MidnightSecondaryPresentation.Place(panel.Find("Currency"+i),x,.414f,x+.26f,.447f);
                MidnightSecondaryPresentation.Place(panel.Find("Amount"+i),x,.376f,x+.26f,.416f);
            }
            if(reveal)
            {
                var banner=panel.Find("UnlockBanner");
                MidnightSecondaryPresentation.Place(banner,.055f,.234f,.945f,.337f);
                var world=banner.Find("UnlockName").GetComponent<Text>();
                if(unlocked=="URANUS")
                {
                    MidnightPanelArt.Place(banner,"Planet","coop",2,new Rect(66,612,166,67),.01f,.05f,.42f,.95f);
                    world.text=Name(unlocked)+" 해금";
                    ShopCatalogView.Stretch(world.rectTransform,.43f,0,.99f,1);
                }
                MidnightLobbyTheme.DisplayTypography(world,54); world.resizeTextMinSize=26;
                StyleAction(panel.Find("AlphaShowUnlocked").GetComponent<Button>(),.075f,.12f,.925f,.208f,61,true);
            }
            var warning=panel.Find("RefreshWarning");
            if(warning!=null)MidnightSecondaryPresentation.Place(warning,.04f,.338f,.96f,.377f);
            var close=panel.Find("AlphaResultClose").GetComponent<Button>();
            if(reveal)StyleAction(close,.15f,.03f,.85f,.101f,46);
            else StyleAction(close,.09f,.08f,.91f,.18f,62,true);
            var dismiss=ActionButton("ResultDismiss","×",.87f,.97f,Close);
            StyleAction(dismiss,.87f,.913f,.97f,.978f,54);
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
