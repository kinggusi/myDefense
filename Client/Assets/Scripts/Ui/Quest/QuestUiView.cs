using UnityEngine;
using UnityEngine.UI;

public sealed class QuestUiView : MonoBehaviour
{
    public const float CycleScrollTop = 450f;
    public const float AchievementScrollTop = 210f;
    public CanvasGroup inputCanvasGroup;
    public Button closeButton;
    public Button dailyTabButton;
    public Button weeklyTabButton;
    public Button achievementTabButton;
    public Text titleText;
    public Text resetText;
    public Text activityText;
    public Slider activitySlider;
    public Transform milestoneRoot;
    public Button milestoneTemplate;
    public Transform questRoot;
    public RectTransform questScrollRect;
    public Button questTemplate;
    public Text statusText;
    public bool IsMidnightPresentation {get;private set;}
    private Canvas presentationCanvas;
    private bool cycleVisible=true;
    private void OnEnable()
    {
        if(MidnightLobbyTheme.IsPresentationTarget(transform))ApplyMidnightPresentation();
    }
    private void LateUpdate()
    {
        if(!IsMidnightPresentation)return;
        MidnightSecondaryPresentation.FitOverlay((RectTransform)transform,ref presentationCanvas,MidnightLobbyTheme.ContentBottom,160);
    }
    public void ApplyMidnightPresentation()
    {
        IsMidnightPresentation=true;
        var root=(RectTransform)transform;root.anchorMin=new Vector2(0,0);root.anchorMax=new Vector2(1,1);
        MidnightSecondaryPresentation.FitOverlay(root,ref presentationCanvas,MidnightLobbyTheme.ContentBottom,160);
        var frame=LobbyFinalPresentation.Frame(gameObject);frame.UseMidnightAccent(new Color(.023f,.044f,.097f,1f));
        var sky=MidnightLobbyTheme.Art(transform,"QuestSky",MidnightLobbyTheme.BackgroundResource,0,0,1,1);
        sky.transform.SetSiblingIndex(1);sky.color=new Color(.7f,.75f,.95f,.77f);
        // A modal must occlude the lobby, not merely catch input. The opaque root image also
        // covers the inset/corners of the decorative mesh without altering HUD/nav bounds.
        var rootHit=LobbyFinalPresentation.Get<Image>(gameObject);rootHit.enabled=true;rootHit.sprite=null;rootHit.type=Image.Type.Simple;rootHit.color=new Color(.045f,.07f,.12f,1f);rootHit.raycastTarget=true;
        var header=closeButton.transform.parent as RectTransform;
        MidnightLobbyPresentation.Top(header,0,1,0,180);
        var headerImage=header.GetComponent<Image>();if(headerImage!=null)headerImage.color=Color.clear;
        var headerFrame=header.Find("LobbyNeonFrame")?.GetComponent<LobbyNeonGraphic>();if(headerFrame!=null)headerFrame.enabled=false;
        MidnightLobbyPresentation.Top(titleText.rectTransform,.058f,.54f,13,168);MidnightLobbyTheme.DisplayTypography(titleText,111);titleText.alignment=TextAnchor.MiddleLeft;
        MidnightLobbyPresentation.Top((RectTransform)closeButton.transform,.874f,.97f,45,145);StyleButton(closeButton,49);
        closeButton.GetComponentInChildren<Text>().text="×";
        MidnightLobbyPresentation.Top(resetText.rectTransform,.47f,.85f,85,149);MidnightLobbyTheme.Typography(resetText,24,FontStyle.Normal);resetText.alignment=TextAnchor.MiddleRight;resetText.color=MidnightLobbyTheme.Muted;
        Button[] tabs={dailyTabButton,weeklyTabButton,achievementTabButton};
        for(int i=0;i<tabs.Length;i++){MidnightLobbyPresentation.Top((RectTransform)tabs[i].transform,.03f+i*.315f,.335f+i*.315f,180,278);StyleButton(tabs[i],44);}
        MidnightLobbyPresentation.Top(activityText.rectTransform,.06f,.94f,303,375);MidnightLobbyTheme.Typography(activityText,45);activityText.alignment=TextAnchor.MiddleLeft;
        MidnightLobbyPresentation.Top((RectTransform)activitySlider.transform,.065f,.935f,385,419);activitySlider.interactable=false;
        var track=LobbyFinalPresentation.Child(activitySlider.transform,"ActivityRail");
        LobbyFinalPresentation.Place(track,-.003f,-.09f,1.003f,1.09f);track.SetAsFirstSibling();
        var rail=LobbyFinalPresentation.Get<Image>(track.gameObject);rail.color=new Color(.36f,.49f,.66f);rail.raycastTarget=false;
        var inset=LobbyFinalPresentation.Child(track,"EmptyTrack");
        LobbyFinalPresentation.Place(inset,.003f,.085f,.997f,.915f);
        var empty=LobbyFinalPresentation.Get<Image>(inset.gameObject);
        empty.color=new Color32(12,26,50,255);empty.raycastTarget=false;
        var fill=activitySlider.fillRect?.GetComponent<Image>();if(fill!=null){fill.color=MidnightLobbyTheme.Accent;fill.raycastTarget=false;}
        MidnightLobbyPresentation.Top((RectTransform)milestoneRoot,.105f,.978f,450,607);
        var milestoneLayout=milestoneRoot.GetComponent<HorizontalLayoutGroup>();if(milestoneLayout!=null){milestoneLayout.spacing=18;milestoneLayout.padding=new RectOffset(0,0,0,0);}
        var layout=questRoot.GetComponent<VerticalLayoutGroup>();if(layout!=null){layout.spacing=18;layout.padding=new RectOffset(6,6,19,16);}
        LobbyFinalPresentation.Get<LayoutElement>(questTemplate.gameObject).preferredHeight=215;
        MidnightLobbyPresentation.BottomBox(statusText.rectTransform,.055f,.945f,8,55);MidnightLobbyTheme.Typography(statusText,25,FontStyle.Normal);statusText.color=MidnightLobbyTheme.Muted;
        SetMidnightCycleLayout(cycleVisible);header.SetAsLastSibling();
    }
    public void SetMidnightCycleLayout(bool visible)
    {
        cycleVisible=visible;if(!IsMidnightPresentation||questScrollRect==null)return;
        questScrollRect.anchorMin=new Vector2(.045f,0);questScrollRect.anchorMax=new Vector2(.955f,1);
        questScrollRect.offsetMin=new Vector2(0,52);questScrollRect.offsetMax=new Vector2(0,visible?-620:-310);
    }
    public void StyleMidnightTabs(int selected)
    {
        if(!IsMidnightPresentation)return;
        titleText.text="퀘스트";
        Button[] tabs={dailyTabButton,weeklyTabButton,achievementTabButton};
        for(int i=0;i<tabs.Length;i++)
        {
            var button=tabs[i];StyleButton(button,46);
            ((LobbyNeonGraphic)button.targetGraphic).UseMidnightAccent(i==selected?new Color(.045f,.28f,.32f):new Color(.085f,.13f,.23f));
            var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;
            var label=button.GetComponentInChildren<Text>();if(label!=null){label.color=i==selected?MidnightLobbyTheme.Accent:MidnightLobbyTheme.Ink;MidnightLobbyTheme.DisplayTypography(label,48);}
            var line=LobbyFinalPresentation.Child(button.transform,"MidnightSelectedLine");LobbyFinalPresentation.Place(line,.14f,.02f,.86f,.065f);
            var image=LobbyFinalPresentation.Get<Image>(line.gameObject);image.color=MidnightLobbyTheme.Accent;image.raycastTarget=false;line.gameObject.SetActive(i==selected);
        }
    }
    public void StyleMidnightQuest(Button button,string title,string description,string progress,string reward,bool claimed)
    {
        if(!IsMidnightPresentation)return;
        // Preserve the original first Text object for the controller's legacy write contract.
        var original=button.GetComponentInChildren<Text>(true);if(original!=null&&!original.name.StartsWith("Midnight")){original.enabled=false;original.raycastTarget=false;}
        var image=button.GetComponent<Image>();if(image!=null){image.color=new Color(0,0,0,.001f);image.raycastTarget=true;}
        LobbyFinalPresentation.Get<LayoutElement>(button.gameObject).preferredHeight=215;
        var surface=LobbyFinalPresentation.Child(button.transform,"MidnightRowSurface");LobbyFinalPresentation.Place(surface,0,0,1,1);surface.SetAsFirstSibling();
        var panel=LobbyFinalPresentation.Get<LobbyNeonGraphic>(surface.gameObject);panel.Configure(LobbyNeonGraphic.FrameStyle.Panel);panel.UseMidnightAccent(new Color(.053f,.09f,.16f,1));panel.raycastTarget=false;
        title=title??"";
        int imageTop=title.Contains("승리")?768:title.Contains("Monster")||title.Contains("몬스터")?651:title.Contains("Wave")||title.Contains("웨이브")?533:413;
        MidnightPanelArt.Place(surface,"QuestArt","social",2,new Rect(26,imageTop,140,98),.012f,.032f,.313f,.968f);
        var action=LobbyFinalPresentation.Frame(button.gameObject);LobbyFinalPresentation.Place((RectTransform)action.transform,.68f,.22f,.975f,.76f);action.UseMidnightPrimary();action.UseMidnightButtonGloss();action.transform.SetAsLastSibling();
        action.enabled=button.interactable;
        button.targetGraphic=action;ButtonColors(button);
        string displayTitle=title.Replace("Monster 처치","몬스터 처치").Replace("Wave 돌파","웨이브 돌파");
        var heading=TextAt(button.transform,"MidnightRowTitle",displayTitle,58,.334f,.555f,.695f,.963f,TextAnchor.MiddleLeft);
        MidnightLobbyTheme.DisplayTypography(heading,58);heading.resizeTextMinSize=21;
        var desc=TextAt(button.transform,"MidnightRowDescription",description,23,.334f,.045f,.966f,.29f,TextAnchor.MiddleLeft);
        desc.color=MidnightLobbyTheme.Muted;desc.resizeTextMinSize=18;
        TextAt(button.transform,"MidnightRowProgress",progress,42,.334f,.275f,.677f,.584f,TextAnchor.MiddleLeft).color=MidnightLobbyTheme.Accent;
        var amount=TextAt(button.transform,"MidnightRowReward",reward,34,.706f,.314f,.98f,.72f,TextAnchor.MiddleCenter);
        bool coin=reward!=null&&reward.StartsWith("Gold ")&&!reward.Contains("/");
        amount.resizeTextMinSize=19;amount.enabled=!coin;
        var icon=LobbyFinalPresentation.Child(button.transform,"RewardIcon");
        LobbyFinalPresentation.Place(icon,.756f,.363f,.838f,.685f);
        icon.gameObject.SetActive(coin);
        if(coin)MidnightIconAtlas.Place(icon,MidnightIconAtlas.Icon.Coin);
        var value=TextAt(button.transform,"RewardGold",coin?reward.Substring(5):"",42,.838f,.328f,.986f,.717f,TextAnchor.MiddleLeft);
        value.resizeTextMinSize=18;value.enabled=coin;
        if(button.interactable)
        {
            // The reward remains visible above the claim action, including multi-currency rows.
            LobbyFinalPresentation.Place(amount.rectTransform,.67f,.632f,.986f,.994f);
            LobbyFinalPresentation.Place(icon,.735f,.675f,.81f,.97f);
            LobbyFinalPresentation.Place(value.rectTransform,.815f,.636f,.986f,.989f);
            LobbyFinalPresentation.Place((RectTransform)action.transform,.68f,.084f,.975f,.611f);
            LobbyFinalPresentation.Place(desc.rectTransform,.334f,.045f,.674f,.29f);
        }
        var state=TextAt(button.transform,"MidnightRowState",claimed?"수령 완료":button.interactable?"받기":"진행 중",button.interactable?48:24,.69f,.25f,.964f,.73f,TextAnchor.MiddleCenter);
        state.enabled=button.interactable||claimed;
        if(claimed)LobbyFinalPresentation.Place(state.rectTransform,.71f,.68f,.98f,.93f);
        if(button.interactable)
        {
            LobbyFinalPresentation.Place(state.rectTransform,.69f,.094f,.964f,.60f);
            MidnightLobbyTheme.DisplayTypography(state,55);
        }
        state.color=button.interactable?new Color(.025f,.065f,.10f):MidnightLobbyTheme.Muted;
    }
    public void StyleMidnightMilestone(Button button,int points,string reward,bool claimed,bool unlocked=false)
    {
        if(!IsMidnightPresentation)return;
        var original=button.GetComponentInChildren<Text>(true);if(original!=null&&!original.name.StartsWith("Midnight")){original.enabled=false;original.raycastTarget=false;}
        var frame=LobbyFinalPresentation.Frame(button.gameObject);frame.UseMidnightButtonGloss();button.targetGraphic=frame;ButtonColors(button);
        LobbyFinalPresentation.Place((RectTransform)frame.transform,.19f,.19f,.81f,.50f);
        var chest=MidnightPanelArt.Place(button.transform,"Chest","social",2,new Rect(71,310,63,52),.20f,.47f,.80f,1);
        bool locked=!claimed&&!unlocked&&!button.interactable;
        chest.gameObject.SetActive(locked);
        var pointsLabel=TextAt(button.transform,"MidnightPoints",points.ToString(),33,.21f,.19f,.79f,.50f,TextAnchor.MiddleCenter);
        pointsLabel.color=button.interactable?MidnightLobbyTheme.Accent:MidnightLobbyTheme.Ink;
        var caption=TextAt(button.transform,"MidnightReward",(reward??"").Replace("Gold ","골드 ").Replace("Gem ","다이아 "),21,.0f,0,1,.19f,TextAnchor.MiddleCenter);
        caption.resizeTextMinSize=13;caption.color=MidnightLobbyTheme.Muted;
        var state=TextAt(button.transform,"MidnightState",claimed?"수령 완료":button.interactable?"받기":"잠김",22,.16f,.48f,.84f,.78f,TextAnchor.MiddleCenter);
        var badge=LobbyFinalPresentation.Child(button.transform,"MilestoneStatus");
        LobbyFinalPresentation.Place(badge,.05f,.51f,.95f,.96f);
        var badgeImage=LobbyFinalPresentation.Get<LobbyNeonGraphic>(badge.gameObject);
        badgeImage.Configure(LobbyNeonGraphic.FrameStyle.Panel);
        badgeImage.UseMidnightAccent(claimed?new Color(.055f,.155f,.225f):new Color(.035f,.325f,.36f));
        badgeImage.raycastTarget=false;badge.gameObject.SetActive(!locked);
        state.transform.SetAsLastSibling();LobbyFinalPresentation.Place(state.rectTransform,.06f,.52f,.94f,.95f);
        MidnightLobbyTheme.Typography(state,claimed?28:34);state.resizeTextMinSize=18;
        if(!locked&&!claimed&&!button.interactable)state.text="확인 중";
        state.enabled=!locked;state.color=claimed?MidnightLobbyTheme.Ink:new Color(.57f,1,1);
    }
    private static Text TextAt(Transform parent,string name,string value,int size,float x0,float y0,float x1,float y1,TextAnchor alignment)
    {var text=LobbyFinalPresentation.TextChild(parent,name,value,size);LobbyFinalPresentation.Place(text.rectTransform,x0,y0,x1,y1);MidnightLobbyTheme.Typography(text,size);text.alignment=alignment;text.supportRichText=false;return text;}
    private static void StyleButton(Button button,int size)
    {
        var frame=LobbyFinalPresentation.Frame(button.gameObject);frame.UseMidnightStyle();frame.UseMidnightButtonGloss();button.targetGraphic=frame;ButtonColors(button);
        var label=button.GetComponentInChildren<Text>();if(label!=null){MidnightLobbyTheme.Typography(label,size);label.color=MidnightLobbyTheme.Ink;}
    }
    private static void ButtonColors(Button button)
    {
        var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.91f,.97f,1);colors.pressedColor=new Color(.63f,.78f,.88f);colors.disabledColor=new Color(.30f,.38f,.48f,.70f);colors.fadeDuration=.09f;button.colors=colors;
    }
}
