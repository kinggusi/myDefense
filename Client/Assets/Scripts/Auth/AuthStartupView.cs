using UnityEngine;
using UnityEngine.UI;
namespace MyDefense.Auth
{
    public sealed class AuthStartupView : MonoBehaviour
    {
        public StartupTheme theme;
        public RectTransform safeArea;
        public RawImage background;
        public Image logo, mascot;
        public Text title, subtitle, status, notice, startLabel, googleLabel, appleLabel;
        public Button startButton, googleButton, appleButton;
        public Text[] stages;
        private Rect previousSafe;
        private Vector2 previousSize;
        private Button providerChooser;
        private bool linking, choosingProvider, waiting;
        private void Awake() { ApplyTheme(); ApplySafeArea(); }
        private void Update()
        {
            if (previousSafe != Screen.safeArea || previousSize != new Vector2(Screen.width, Screen.height)) ApplySafeArea();
        }
        public void ApplyTheme()
        {
            if (theme == null) return;
            background.texture = theme.background; background.raycastTarget = false;
            if (theme.background != null)
            {
                var fit = background.GetComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)theme.background.width / theme.background.height;
            }
            logo.sprite = theme.logo; logo.gameObject.SetActive(theme.logo != null);
            title.gameObject.SetActive(theme.logo == null); title.text = theme.title;
            mascot.sprite = theme.mascot; mascot.gameObject.SetActive(theme.mascot != null);
            subtitle.text = theme.subtitle; notice.text = theme.guestNotice; startLabel.text = theme.startLabel;
            foreach (var label in GetComponentsInChildren<Text>(true))
            { if (theme.font != null) label.font = theme.font; label.color = theme.text; }
            title.color = theme.accent; subtitle.color = notice.color = theme.muted;
            if(MidnightLobbyTheme.Enabled)MidnightLobbyPresentation.StyleAuth(this);
        }
        public void SetState(string message, bool busy, int stage = -1, bool failure = false)
        {
            status.text = message;
            status.color = failure && theme != null ? theme.error : theme != null ? theme.text : Color.white;
            startButton.interactable = !busy && theme != null && theme.entryPolicy == AccountEntryPolicy.GuestFirst;
            startLabel.text = failure ? "다시 시도" : theme != null ? theme.startLabel : "게임 시작";
            googleButton.interactable = appleButton.interactable = false;
            for (int i = 0; i < stages.Length; i++) stages[i].color = theme == null ? Color.white : i <= stage ? theme.accent : theme.muted;
            waiting=busy;
            if(providerChooser!=null&&!linking)
            {
                providerChooser.interactable=!busy;
                if(!failure&&theme!=null&&theme.entryPolicy==AccountEntryPolicy.GuestFirst)startLabel.text="게스트로 시작";
                foreach(var stageLabel in stages)stageLabel.gameObject.SetActive(busy&&stage>=0);
                status.gameObject.SetActive(busy||failure||stage>=0||message!="탑승 준비 완료");
                RefreshEntry();
            }
        }
        public void SetProviderAvailability(bool google, bool apple)
        {
            googleButton.interactable = google; appleButton.interactable = apple;
            googleLabel.text = google ? "Google 계정" : "Google · 준비 중";
            appleLabel.text = apple ? "Apple 계정" : "Apple · 준비 중";
        }
        public void ApplyMidnightPresentation()
        {
            var panel=startButton.transform.parent;
            MidnightSecondaryPresentation.Panel(panel.gameObject,true);
            MidnightSecondaryPresentation.Place(panel,.065f,.15f,.935f,.47f);
            MidnightSecondaryPresentation.Text(title,92,true);
            MidnightSecondaryPresentation.Place(title,.06f,.75f,.94f,.86f);
            MidnightSecondaryPresentation.Place(logo,.12f,.765f,.88f,.89f);
            MidnightSecondaryPresentation.Place(mascot,.30f,.56f,.70f,.74f);
            MidnightSecondaryPresentation.Text(subtitle,30);
            MidnightSecondaryPresentation.Place(subtitle,.07f,.485f,.93f,.545f);
            var statusColor=status.color;
            MidnightSecondaryPresentation.Text(status,31);status.color=statusColor;
            MidnightSecondaryPresentation.Place(status,.06f,.73f,.94f,.97f);
            for(int i=0;i<stages.Length;i++)
            {
                var stageColor=stages[i].color;
                MidnightSecondaryPresentation.Text(stages[i],25);stages[i].color=stageColor;
                MidnightSecondaryPresentation.Place(stages[i],.035f+i*.32f,.61f,.325f+i*.32f,.71f);
            }
            MidnightSecondaryPresentation.Place(startButton,.065f,.32f,.935f,.56f);
            MidnightSecondaryPresentation.Place(googleButton,.065f,.07f,.485f,.26f);
            MidnightSecondaryPresentation.Place(appleButton,.515f,.07f,.935f,.26f);
            MidnightSecondaryPresentation.Button(startButton,true);
            MidnightSecondaryPresentation.Button(googleButton);
            MidnightSecondaryPresentation.Button(appleButton);
            MidnightSecondaryPresentation.Text(notice,26);
            MidnightSecondaryPresentation.Place(notice,.08f,.04f,.92f,.13f);
            var ship=safeArea.Find("ShipLabel");if(ship!=null)ship.gameObject.SetActive(false);
            if(MidnightLobbyTheme.Enabled&&!linking)BuildEntry(panel);
        }

        void BuildEntry(Transform panel)
        {
            var scene=MidnightPanelArt.Place(safeArea,"EntryScene","start",0,new Rect(0,286,510,502),0,.231f,1,.721f);
            if(!scene.enabled)return;
            scene.transform.SetAsFirstSibling();
            var roof=MidnightPanelArt.Place(safeArea,"EntryRoof","start",0,new Rect(0,0,510,145),0,.858f,1,1);
            roof.transform.SetAsFirstSibling();
            mascot.gameObject.SetActive(false);subtitle.gameObject.SetActive(false);
            MidnightSecondaryPresentation.Place(title,.04f,.725f,.96f,.857f);
            MidnightLobbyTheme.DisplayTypography(title,146);
            var shadow=LobbyFinalPresentation.Get<Shadow>(title.gameObject);
            shadow.effectColor=new Color(.09f,.47f,.85f,.95f);shadow.effectDistance=new Vector2(1,-6);
            MidnightSecondaryPresentation.Place(panel,0,0,1,.328f);
            panel.Find("LobbyNeonFrame").gameObject.SetActive(false);
            panel.Find("MidnightOpaqueBackdrop").gameObject.SetActive(false);
            MidnightSecondaryPresentation.Place(status,.035f,.75f,.965f,.997f);
            status.resizeTextMinSize=21;
            MidnightSecondaryPresentation.Place(startButton,.08f,.43f,.93f,.685f);
            startButton.GetComponent<LobbyNeonGraphic>().UseMidnightMainCta();
            MidnightLobbyTheme.DisplayTypography(startLabel,83);
            MidnightSecondaryPresentation.Place(notice,.015f,.002f,.985f,.062f);
            MidnightLobbyTheme.Typography(notice,23,FontStyle.Normal);
            if(providerChooser==null)
            {
                providerChooser=ShopCatalogView.Button(panel,"ChooseProvider","기존 계정으로 로그인",.165f,.2f,.835f,.37f);
                providerChooser.onClick.AddListener(()=>{choosingProvider=!choosingProvider;RefreshEntry();});
            }
            MidnightLobbyTheme.Typography(providerChooser.GetComponentInChildren<Text>(),43,FontStyle.BoldAndItalic);
            MidnightSecondaryPresentation.Place(googleButton,.075f,.43f,.492f,.68f);
            MidnightSecondaryPresentation.Place(appleButton,.508f,.43f,.925f,.68f);
            RefreshEntry();
        }

        void RefreshEntry()
        {
            bool providers=choosingProvider||theme!=null&&theme.entryPolicy!=AccountEntryPolicy.GuestFirst;
            startButton.gameObject.SetActive(!providers);
            googleButton.gameObject.SetActive(providers);
            appleButton.gameObject.SetActive(providers);
            providerChooser.gameObject.SetActive(theme!=null&&theme.entryPolicy==AccountEntryPolicy.GuestFirst);
            providerChooser.GetComponentInChildren<Text>().text=providers?"돌아가기":"기존 계정으로 로그인";
            foreach(var stage in stages)
                if(stage.gameObject.activeSelf)MidnightSecondaryPresentation.Place(stage,
                    stage.rectTransform.anchorMin.x,.685f,stage.rectTransform.anchorMax.x,.753f);
        }

        public void ShowLinkPresentation(AuthUser user)
        {
            if(!MidnightLobbyTheme.Enabled||providerChooser==null)return;
            linking=true;
            providerChooser.gameObject.SetActive(false);
            foreach(string part in new[]{"EntryScene","EntryRoof"})safeArea.Find(part).gameObject.SetActive(false);
            foreach(var stage in stages)stage.gameObject.SetActive(false);
            startButton.gameObject.SetActive(true);googleButton.gameObject.SetActive(true);appleButton.gameObject.SetActive(true);
            notice.gameObject.SetActive(false);
            var panel=startButton.transform.parent;
            MidnightSecondaryPresentation.Place(panel,.032f,.082f,.968f,.882f);
            panel.Find("LobbyNeonFrame").gameObject.SetActive(true);
            panel.Find("MidnightOpaqueBackdrop").gameObject.SetActive(true);
            MidnightPanelArt.Place(panel,"LinkArt","start",1,new Rect(20,228,472,261),.009f,.55f,.991f,.868f);
            title.transform.SetAsLastSibling();
            MidnightSecondaryPresentation.Place(title,.115f,.775f,.77f,.856f);
            title.alignment=TextAnchor.MiddleLeft;MidnightLobbyTheme.DisplayTypography(title,117);
            title.GetComponent<Shadow>().enabled=false;
            var identity=ShopCatalogView.Rect("Identity",panel);
            ShopCatalogView.Stretch(identity,.106f,.47f,.894f,.545f);
            ShopCatalogView.Frame(identity,LobbyNeonGraphic.FrameStyle.Panel);
            MidnightPanelArt.Place(identity,"Avatar","start",1,new Rect(100,496,61,58),.083f,.03f,.24f,.97f);
            var nameLabel=ShopCatalogView.Label(identity,"Name",user==null?"":user.isGuest?"Guest-"+user.userId:user.username,52,.29f,.015f,.96f,.985f,TextAnchor.MiddleLeft);
            nameLabel.supportRichText=false;nameLabel.resizeTextMinSize=21;nameLabel.fontStyle=FontStyle.Bold;
            MidnightSecondaryPresentation.Place(status,.04f,.392f,.96f,.462f);
            MidnightLobbyTheme.Typography(status,39);status.resizeTextMinSize=21;status.gameObject.SetActive(true);
            MidnightSecondaryPresentation.Place(googleButton,.05f,.278f,.95f,.365f);
            MidnightSecondaryPresentation.Place(appleButton,.05f,.167f,.95f,.254f);
            ProviderLabel(googleButton,googleLabel,646);
            ProviderLabel(appleButton,appleLabel,735);
            MidnightSecondaryPresentation.Place(startButton,.21f,.045f,.79f,.117f);
            startButton.GetComponent<LobbyNeonGraphic>().SetHomeSurface(LobbyNeonGraphic.HomeFinish.Steel);
            MidnightLobbyTheme.DisplayTypography(startLabel,56);startLabel.color=Color.white;
            var close=ShopCatalogView.Button(panel,"LinkClose","×",.852f,.918f,.964f,.978f);
            close.onClick.AddListener(()=>{if(!waiting&&startButton.interactable)startButton.onClick.Invoke();});
        }

        static void ProviderLabel(Button button,Text label,float top)
        {
            MidnightPanelArt.Place(button.transform,"Badge","start",1,new Rect(126,top,57,57),.20f,.104f,.332f,.896f);
            MidnightSecondaryPresentation.Place(label,.39f,.015f,.985f,.985f);
            label.alignment=TextAnchor.MiddleLeft;
            MidnightLobbyTheme.Typography(label,51);label.resizeTextMinSize=30;
        }
        private void ApplySafeArea()
        {
            previousSafe = Screen.safeArea; previousSize = new Vector2(Screen.width, Screen.height);
            if (safeArea == null || Screen.width <= 0 || Screen.height <= 0) return;
            safeArea.anchorMin = new Vector2(previousSafe.xMin / Screen.width, previousSafe.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(previousSafe.xMax / Screen.width, previousSafe.yMax / Screen.height);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }
    }
}
