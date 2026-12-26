using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Non-destructive lobby skin. Only instantiated scene objects are styled; disabling the preference
/// and restarting Play restores the authored legacy scene/prefabs. No game requests originate here.
/// </summary>
public sealed class MidnightLobbyPresentation : MonoBehaviour
{
    private LobbyManager lobby;
    private Canvas canvas;
    private int selected=-1;
    private bool installed;
    private RectTransform mainBody;
    private RectTransform contentBody,contentMenu;
    private Button tutorialEntry,breedingEntry,dailyShortcut;
    private float previousBottom=-1;
    private Vector2 previousBodySize;
    private RectTransform headerBar,navigation,headerTrim;
    private Vector2 headerMin,headerMax;
    private float navigationLeft,navigationRight;
    private Vector2[] tabMin,tabMax;
    private Vector3 previousInsets;
    private float previousHeaderWidth=-1;
    private readonly MidnightNavGraphic[] midnightSymbols=new MidnightNavGraphic[5];
    public static void Install(LobbyManager manager)
    {
        if(manager==null||manager.GetComponent<MidnightLobbyPresentation>()!=null)return;
        var skin=manager.gameObject.AddComponent<MidnightLobbyPresentation>();skin.lobby=manager;
        if(manager.text_UserName!=null)MidnightLobbyTheme.RegisterCanvas(manager.text_UserName.GetComponentInParent<Canvas>());
    }
    private void LateUpdate()
    {
        if(lobby==null||!MidnightLobbyTheme.Enabled)return;
        if(!installed)
        {
            canvas=lobby.text_UserName!=null?lobby.text_UserName.GetComponentInParent<Canvas>():null;
            if(canvas==null||lobby.viewObjects==null||lobby.viewObjects.Length<5)return;
            BuildShell();installed=true;
        }
        // The shell can be built before guest login creates the account controllers.
        if(tutorialEntry!=null&&lobby.TryGetComponent<MyDefense.Tutorial.TutorialController>(out var guide))
        {
            tutorialEntry.onClick.AddListener(guide.Open);
            tutorialEntry.interactable=true;
            tutorialEntry=null;
            if(dailyShortcut!=null)dailyShortcut.interactable=true;
        }
        if(breedingEntry!=null&&lobby.TryGetComponent<MythicBreedingController>(out var lab))
        {
            breedingEntry.onClick.AddListener(lab.Open);
            breedingEntry.interactable=true;
            breedingEntry=null;
        }
        int tab=System.Array.FindIndex(lobby.viewObjects,v=>v!=null&&v.activeSelf);
        if(tab!=4&&contentMenu!=null&&!contentMenu.gameObject.activeSelf)resetContent?.Invoke();
        if(tab!=selected) { selected=tab;StyleNavigation(); }
        if(headerTrim!=null)
        {
            var detail=lobby.alienDetailController;
            bool show=UsesDeckChrome && (navigation==null||navigation.gameObject.activeInHierarchy)
                && (detail==null||detail.alienDetailScreen==null||!detail.alienDetailScreen.activeInHierarchy);
            if(headerTrim.gameObject.activeSelf!=show)headerTrim.gameObject.SetActive(show);
        }
        var safe=MidnightSafeInsets.Read(canvas);
        FitShell(safe);
        float bottom=safe.Bottom;
        if(mainBody!=null&&Mathf.Abs(previousBottom-bottom)>.1f)
        {
            previousBottom=bottom;mainBody.offsetMin=new Vector2(0,MidnightLobbyTheme.NavigationHeight+Mathf.Max(0,bottom));
            if(contentBody!=null)contentBody.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom+Mathf.Max(0,bottom));
            if(contentMenu!=null)contentMenu.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom+Mathf.Max(0,bottom));
        }
        if(mainBody!=null&&previousBodySize!=mainBody.rect.size)
        {previousBodySize=mainBody.rect.size;LayoutMainControls(mainBody);}
    }
    private void FitShell(MidnightSafeInsets safe)
    {
        // Each view already reserves its own bottom area. The background stays full bleed.
        var current=new Vector3(safe.Left,safe.Right,safe.Top);
        if(current!=previousInsets)
        {
            previousInsets=current;
            if(headerBar!=null)
            {
                headerBar.offsetMin=headerMin+new Vector2(safe.Left,-safe.Top);
                headerBar.offsetMax=headerMax-new Vector2(safe.Right,safe.Top);
            }
            if(navigation!=null)
            {
                navigation.offsetMin=new Vector2(navigationLeft+safe.Left,navigation.offsetMin.y);
                navigation.offsetMax=new Vector2(navigationRight-safe.Right,navigation.offsetMax.y);
            }
            for(int i=0;i<tabMin.Length;i++)
            {
                if(lobby.viewObjects[i]==null)continue;
                var rect=(RectTransform)lobby.viewObjects[i].transform;
                rect.offsetMin=tabMin[i]+new Vector2(safe.Left,0);
                rect.offsetMax=tabMax[i]-new Vector2(safe.Right,safe.Top);
            }
        }
        if(headerBar!=null&&Mathf.Abs(headerBar.rect.width-previousHeaderWidth)>.1f)
        {
            previousHeaderWidth=headerBar.rect.width;
            MidnightHeaderPresentation.FitWallet(lobby,UsesDeckChrome);
        }
    }
    private void BuildShell()
    {
        // Canvas/tab_bar ancestors remain unchanged. The profile itself is now explicitly
        // approved for compact restyling; bound text/button/Slider objects are preserved.
        MidnightLobbyTheme.RegisterCanvas(canvas);
        var oldBackground=canvas.transform.Find("LobbySpaceshipBackground");
        if(oldBackground!=null)oldBackground.gameObject.SetActive(false);
        var bg=MidnightLobbyTheme.Art(canvas.transform,"MidnightBackground",MidnightLobbyTheme.BackgroundResource,0,0,1,1);
        bg.transform.SetAsFirstSibling();
        var shade=LobbyFinalPresentation.Child(canvas.transform,"MidnightContentShade");
        ShopCatalogView.Stretch(shade,0,0,1,1);shade.offsetMax=new Vector2(0,-140);
        var shadeImage=LobbyFinalPresentation.Get<Image>(shade.gameObject);shadeImage.color=new Color(.015f,.025f,.055f,.37f);shadeImage.raycastTarget=false;
        shade.SetSiblingIndex(bg.transform.GetSiblingIndex()+1);
        foreach(var view in lobby.viewObjects)
        {
            if(view==null)continue;
            var image=view.GetComponent<Image>();if(image!=null) { image.color=Color.clear;image.raycastTarget=false; }
        }
        BuildCollection();BuildMain();BuildContent();MidnightHeaderPresentation.Apply(lobby);
        headerBar=canvas.transform.Find("tab_bar") as RectTransform;
        if(headerBar!=null){headerMin=headerBar.offsetMin;headerMax=headerBar.offsetMax;}
        tabMin=new Vector2[lobby.viewObjects.Length];tabMax=new Vector2[tabMin.Length];
        for(int i=0;i<tabMin.Length;i++)
        {
            if(lobby.viewObjects[i]==null)continue;
            var rect=(RectTransform)lobby.viewObjects[i].transform;
            tabMin[i]=rect.offsetMin;tabMax[i]=rect.offsetMax;
        }
        // One initial pass for authored legacy frames. Future popup instances opt in on OnEnable.
        foreach(var frame in canvas.GetComponentsInChildren<LobbyNeonGraphic>(true))
            if(!MidnightLobbyTheme.IsProtectedProfile(frame.transform))frame.UseMidnightStyle();
        var nav=lobby.GetComponent<LobbyFinalPresentation>();
        if(nav!=null&&nav.navigation!=null)
        {
            navigation=nav.navigation;
            navigationLeft=navigation.offsetMin.x;navigationRight=navigation.offsetMax.x;
            var image=nav.navigation.GetComponent<Image>();if(image!=null)image.color=new Color(.035f,.055f,.095f,.98f);
            var line=ShopCatalogView.Rect("MidnightNavDivider",nav.navigation);ShopCatalogView.Stretch(line,0,.99f,1,1);
            var divider=line.gameObject.AddComponent<Image>();divider.color=new Color(.32f,.43f,.60f,.5f);divider.raycastTarget=false;
            string[] names={"Button_Shop","Button_Unit","Button_Main","Button_Clan","Button_Etc"};
            for(int i=0;i<names.Length;i++)
            {
                var button=nav.navigation.Find(names[i]);if(button==null)continue;
                var oldIcon=button.Find("FinalIcon");if(oldIcon!=null)oldIcon.gameObject.SetActive(false);
                foreach(var oldSymbol in button.GetComponentsInChildren<LobbyNavIconGraphic>(true))oldSymbol.enabled=false;
                if(i==1&&nav.mascot!=null)nav.mascot.enabled=false;
                var icon=LobbyFinalPresentation.Child(button,"MidnightIcon");
                icon.anchorMin=icon.anchorMax=new Vector2(.5f,.57f);icon.pivot=new Vector2(.5f,.5f);icon.sizeDelta=new Vector2(106,106);icon.anchoredPosition=Vector2.zero;
                var symbol=LobbyFinalPresentation.Get<MidnightNavGraphic>(icon.gameObject);symbol.Configure(i);midnightSymbols[i]=symbol;
                var underline=button.Find("SelectedUnderline") as RectTransform;
                if(underline!=null)LobbyFinalPresentation.Place(underline,.20f,.22f,.80f,.25f);
            }
            nav.ApplySafeBottom(Screen.safeArea.yMin/Mathf.Max(.01f,canvas.scaleFactor));
        }
        StyleNavigation();
    }
    private void BuildCollection()
    {
        var root=lobby.viewObjects[1].transform;
        var old=root.Find("CollectionTitle");if(old!=null)old.gameObject.SetActive(false);
        Header(root,"내 유닛");
        var scroll=lobby.unitGridContent!=null?lobby.unitGridContent.GetComponentInParent<ScrollRect>(true):null;
        if(scroll!=null)
        {
            var r=(RectTransform)scroll.transform;r.anchorMin=new Vector2(.015f,0);r.anchorMax=new Vector2(.985f,1);r.offsetMax=new Vector2(0,-455);r.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom);
            var grid=lobby.unitGridContent.GetComponent<LobbySectionGridLayout>();
            if(grid!=null){grid.spacing=new Vector2(16,18);grid.padding=new RectOffset(18,18,8,50);}
            lobby.unitGridContent.GetComponent<LobbyCollectionGrid>()?.RefreshLayout();
        }
    }
    private static void Header(Transform root,string title)
    {
        var eyebrow=root.Find("MidnightEyebrow");if(eyebrow!=null)eyebrow.gameObject.SetActive(false);
        var label=LobbyFinalPresentation.TextChild(root,"MidnightTitle",title,120);
        Top(label.rectTransform,-.136f,.672f,161,509);label.alignment=TextAnchor.MiddleLeft;
        label.rectTransform.localScale=new Vector3(.5f,.5f,1);
        HomeLabel(label,262,true);
    }
    private void BuildMain()
    {
        var root=lobby.viewObjects[2].transform;Header(root,"메인");
        var title=root.Find("MidnightTitle").GetComponent<Text>();
        // Rasterize large type at 2x, then draw at native layout size on small phones.
        Top(title.rectTransform,-.136f,.672f,161,509);
        title.rectTransform.localScale=new Vector3(.5f,.5f,1);
        HomeLabel(title,262,true);
        title.GetComponent<Shadow>().effectDistance=new Vector2(2,-12);
        mainBody=ShopCatalogView.Rect("MidnightMainBody",root);mainBody.anchorMin=Vector2.zero;mainBody.anchorMax=Vector2.one;
        mainBody.SetAsFirstSibling();
        mainBody.offsetMin=new Vector2(0,MidnightLobbyTheme.NavigationHeight);mainBody.offsetMax=new Vector2(0,-230);
        var art=MidnightLobbyTheme.Art(mainBody,"MidnightPlanet",MidnightLobbyTheme.MainResource,.04f,.31f,.96f,1);
        art.transform.SetAsFirstSibling();
        var planet=ShopCatalogView.Label(mainBody,"MidnightPlanetName","해왕성",64,.25f,.65f,.75f,.73f);
        HomeLabel(planet,178,true);
        planet.rectTransform.localScale=new Vector3(.5f,.5f,1);
        var previous=ShopCatalogView.Button(mainBody,"AlphaPreviousPlanet","‹",.19f,.655f,.325f,.735f);
        var next=ShopCatalogView.Button(mainBody,"AlphaNextPlanet","›",.675f,.655f,.81f,.735f);
        foreach(var arrow in new[]{previous,next})
        {
            arrow.interactable=false;
            arrow.targetGraphic.color=Color.clear;
            var glyph=arrow.GetComponentInChildren<Text>();
            arrow.targetGraphic=glyph;
            HomeLabel(glyph,85);
        }
        var progressPlate=ShopCatalogView.Rect("MidnightProgressPlate",mainBody);
        ShopCatalogView.Stretch(progressPlate,.26f,.595f,.74f,.643f);
        HomePanel(progressPlate,LobbyNeonGraphic.HomeFinish.Record);
        var progress=ShopCatalogView.Label(progressPlate,"MidnightProgress","협동 전투 준비 중",32,.025f,0,.975f,1);
        HomeLabel(progress,42);
        progress.color=MidnightLobbyTheme.Ink;
        art.gameObject.AddComponent<MyDefense.Lobby.LobbyPlanetArt>().Initialize(mainBody,progressPlate);
        var mode=ShopCatalogView.Rect("MidnightMode",mainBody);
        HomePanel(mode,LobbyNeonGraphic.HomeFinish.Selected);
        var notice=ShopCatalogView.Label(mode,"MidnightBattleNotice","자동 매칭",48,.04f,0,.96f,1);
        HomeCaption(notice,47,.065f,.1f,.935f,.9f,true);
        var friend=ShopCatalogView.Button(mainBody,"AlphaFriendMatch","친구와 플레이",.58f,.29f,.92f,.35f);
        friend.GetComponent<LobbyNeonGraphic>().SetHomeSurface(LobbyNeonGraphic.HomeFinish.Steel);
        HomeCaption(friend.GetComponentInChildren<Text>(),47,.06f,.06f,.94f,.94f,true);
        friend.interactable=false;
        var battle=ShopCatalogView.Button(mainBody,"MidnightBattleUnavailable","전투 시작",.08f,.14f,.92f,.275f);
        battle.GetComponent<LobbyNeonGraphic>().UseMidnightMainCta();
        battle.GetComponent<LobbyNeonGraphic>().SetHomeSurface(LobbyNeonGraphic.HomeFinish.Battle);
        var action=battle.GetComponentInChildren<Text>();
        HomeLabel(action,256,true,false);
        action.color=new Color32(0,12,19,255);
        var cost=ShopCatalogView.Rect("MatchCost",battle.transform);
        ShopCatalogView.Stretch(cost,.718f,.26f,.89f,.76f);
        var heart=ShopCatalogView.Rect("Heart",cost);
        ShopCatalogView.Stretch(heart,0,-.04f,.61f,1.04f);
        MidnightIconAtlas.Place(heart,MidnightIconAtlas.Icon.Heart);
        var count=ShopCatalogView.Label(cost,"Amount","1",66,.53f,0,.94f,1);
        HomeLabel(count,68,true,false);
        count.color=action.color;
        SetMatchCost(battle,false);
        battle.interactable=false;
        var disabled=battle.colors;disabled.disabledColor=new Color(.68f,.76f,.82f,.78f);battle.colors=disabled;
        var tutorial=root.Find("TutorialEntry") as RectTransform;
        var daily=ShopCatalogView.Button(mainBody,"MidnightDailyUnavailable","일일 콘텐츠",.08f,0,.49f,.085f);
        daily.GetComponent<LobbyNeonGraphic>().SetHomeSurface(LobbyNeonGraphic.HomeFinish.Steel);
        var dailyColors=daily.colors;dailyColors.disabledColor=new Color(.90f,.94f,1,1);daily.colors=dailyColors;
        HomeCaption(daily.GetComponentInChildren<Text>(),43,.305f,.06f,.94f,.94f);
        UtilityIcon(daily.transform,6,"MidnightUtilityIcon",.095f,.305f);
        daily.interactable=false;
        if(tutorial!=null)PositionTutorial(tutorial);
        foreach(var shortcut in root.GetComponentsInChildren<QuestShortcutView>(true))PositionQuest(shortcut);
        var account=root.Find("AccountLinkShortcut") as RectTransform;if(account!=null)PositionAccountLink(account);
        LayoutMainControls(mainBody);
        if(Application.isPlaying && lobby.gameObject.scene.name=="SampleScene")
            lobby.gameObject.AddComponent<MyDefense.Lobby.LobbyBattleFlow>().Bind(
                lobby,canvas,planet,progress,notice,previous,next,battle,friend);
    }
    private static void HomePanel(RectTransform rect,LobbyNeonGraphic.HomeFinish finish)
    {
        var panel=LobbyFinalPresentation.Get<LobbyNeonGraphic>(rect.gameObject);
        panel.Configure(LobbyNeonGraphic.FrameStyle.Panel);
        panel.SetHomeSurface(finish);
        panel.raycastTarget=false;
    }
    private static void HomeLabel(Text label,int size,bool display=false,bool shadow=true)
    {
        if(display) MidnightLobbyTheme.DisplayTypography(label,size);
        else MidnightLobbyTheme.Typography(label,size);
        label.resizeTextMinSize=19;
        label.alignByGeometry=true;
        label.raycastTarget=false;
        if(!shadow)return;
        var depth=LobbyFinalPresentation.Get<Shadow>(label.gameObject);
        depth.effectColor=new Color(0,.015f,.04f,.8f);
        depth.effectDistance=new Vector2(1,-Mathf.Clamp(size*.055f,2,6));
    }
    private static void HomeCaption(Text text,int size,float left,float bottom,float right,float top,bool italic=false)
    {
        HomeLabel(text,size*2);
        if(italic)text.fontStyle=FontStyle.BoldAndItalic;
        // Expand the font rasterization rect symmetrically; its visible dimensions
        // and the independent button hit area are unchanged.
        float dx=(right-left)*.5f,dy=(top-bottom)*.5f;
        LobbyFinalPresentation.Place(text.rectTransform,left-dx,bottom-dy,right+dx,top+dy);
        text.rectTransform.localScale=new Vector3(.5f,.5f,1);
    }
    public static void SetMatchCost(Button battle,bool visible)
    {
        var cost=battle.transform.Find("MatchCost");
        if(cost==null)return;
        cost.gameObject.SetActive(visible);
        var label=(RectTransform)battle.transform.Find("Label");
        float center=visible?.455f:.5f;
        LobbyFinalPresentation.Place(label,center-.59f,-.44f,center+.59f,1.48f);
        label.localScale=new Vector3(.48f,.515f,1);
    }
    public static void LayoutMainControls(RectTransform body)
    {
        body.Find("MidnightPlanet")?.GetComponent<MyDefense.Lobby.LobbyPlanetArt>()?.Fit(body.rect.size);
        // At 512 x 1024 the action deck ends just above the navigation at y=911.
        float s=HomeDeckScale(body.rect.height);
        BottomBox(body.Find("MidnightBattleUnavailable") as RectTransform,.048f,.95f,131*s,200*s);
        BottomBox(body.Find("MidnightMode") as RectTransform,.068f,.517f,359*s,94*s);
        BottomBox(body.Find("AlphaFriendMatch") as RectTransform,.52f,.948f,359*s,94*s);
        BottomBox(body.Find("MidnightDailyUnavailable") as RectTransform,.047f,.487f,0,100*s);
        BottomBox(body.Find("TutorialEntry") as RectTransform,.518f,.951f,0,100*s);
    }
    public static float HomeDeckScale(float height) => Mathf.Clamp(height/1560f,.68f,1);
    public static void BottomBox(RectTransform rect,float left,float right,float bottom,float height)
    {
        if(rect==null)return;rect.anchorMin=new Vector2(left,0);rect.anchorMax=new Vector2(right,0);
        rect.offsetMin=new Vector2(0,bottom);rect.offsetMax=new Vector2(0,bottom+height);
    }
    private System.Action resetContent;
    private void BuildContent()
    {
        var root=lobby.viewObjects[4].transform;Header(root,"콘텐츠");
        var title=root.Find("MidnightTitle").GetComponent<Text>();
        contentMenu=ShopCatalogView.Rect("MidnightContentMenu",root);
        contentMenu.anchorMin=new Vector2(.025f,0);contentMenu.anchorMax=new Vector2(.975f,1);
        contentMenu.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom);contentMenu.offsetMax=new Vector2(0,-380);
        contentBody=BuildContentCards(root);
        var back=ShopCatalogView.Button(root,"MidnightDailyBack","‹",0,0,1,1);
        Top((RectTransform)back.transform,.039f,.14f,207,301);
        HomeLabel(back.GetComponentInChildren<Text>(),80);
        void ShowDaily(bool daily)
        {
            contentBody.gameObject.SetActive(daily);contentMenu.gameObject.SetActive(!daily);
            back.gameObject.SetActive(daily);
            title.text=daily?"일일 콘텐츠":"콘텐츠";
            Top(title.rectTransform,daily?-.16f:-.336f,daily?1.20f:1.264f,161,509);
            if(daily)contentBody.GetComponent<ScrollRect>().verticalNormalizedPosition=1;
        }
        back.onClick.AddListener(()=>ShowDaily(false));
        var daily=ContentEntry(contentMenu,"MidnightDailyEntry","일일 콘텐츠",.728f,1,193,383,272,270,new Rect(48,224,42,43));
        var tutorial=ContentEntry(contentMenu,"MidnightTutorialEntry","튜토리얼",.402f,.698f,405,611,247,487,new Rect(43,438,54,43));
        var breeding=ContentEntry(contentMenu,"MidnightBreedingEntry","신화 교배",.081f,.374f,631,835,250,708,new Rect(46,661,46,48));
        daily.onClick.AddListener(()=>ShowDaily(true));
        tutorialEntry=tutorial;breedingEntry=breeding;
        tutorial.interactable=breeding.interactable=false;
        resetContent=()=>ShowDaily(false);
        dailyShortcut=mainBody?.Find("MidnightDailyUnavailable")?.GetComponent<Button>();
        if(dailyShortcut!=null)dailyShortcut.onClick.AddListener(()=>{lobby.OpenTab(4);ShowDaily(true);});
        ShowDaily(false);
    }
    private static Button ContentEntry(Transform parent,string id,string caption,float bottom,float top,int y,int end,int split,int band,Rect icon)
    {
        var button=ShopCatalogView.Button(parent,id,caption,.001f,bottom,.999f,top);
        var card=button.transform;
        var frame=card.GetComponent<LobbyNeonGraphic>();frame.UseMidnightShopPanel();
        // Cut around the source headline and arrow. Only the scene, prop and icon are sampled.
        float seam=(split-16f)/444f;
        MidnightPanelArt.Place(card,"Landscape","social",0,new Rect(16,band,split-16,end-band-3),.01f,.016f,seam,(end-band)/(float)(end-y));
        MidnightPanelArt.Place(card,"Prop","social",0,new Rect(split,y+3,460-split,end-y-6),seam,.016f,.989f,.984f);
        MidnightPanelArt.Place(card,"Glyph","social",0,icon,.065f,.61f,.166f,.84f);
        var label=card.Find("Label").GetComponent<Text>();
        LobbyFinalPresentation.Place(label.rectTransform,.188f,.565f,.54f,.91f);
        label.alignment=TextAnchor.MiddleLeft;HomeLabel(label,80,true);
        label.transform.SetAsLastSibling();
        HomeLabel(ShopCatalogView.Label(card,"Arrow","›",94,.91f,.20f,.985f,.80f),94);
        return button;
    }
    public static RectTransform BuildContentCards(Transform root)
    {
        var existing=root.Find("MidnightContentViewport") as RectTransform;if(existing!=null)return existing;
        var viewport=ShopCatalogView.Rect("MidnightContentViewport",root);
        viewport.anchorMin=new Vector2(.015f,0);viewport.anchorMax=new Vector2(.985f,1);viewport.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom);viewport.offsetMax=new Vector2(0,-366);
        viewport.gameObject.AddComponent<Image>().color=new Color(0,0,0,.001f);viewport.gameObject.AddComponent<RectMask2D>();
        var rows=ShopCatalogView.Rect("ContentCards",viewport);rows.anchorMin=new Vector2(0,1);rows.anchorMax=new Vector2(1,1);rows.pivot=new Vector2(.5f,1);rows.sizeDelta=Vector2.zero;
        var layout=rows.gameObject.AddComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(8,8,8,30);layout.spacing=28;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;
        rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=rows;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=38;
        string[] titles={"배양 구역","변이 연구소"};string[] detail={"성장세포를 연구하는 배양 시설","생체변이의 가능성을 탐사하는 연구소"};
        for(int i=0;i<2;i++)
        {
            var card=ShopCatalogView.Rect(i==0?"CultivationCard":"MutationCard",rows);card.gameObject.AddComponent<LayoutElement>().preferredHeight=i==0?690:636;
            ShopCatalogView.Frame(card,LobbyNeonGraphic.FrameStyle.Panel);var frame=card.GetComponent<LobbyNeonGraphic>();frame.UseMidnightAccent(new Color(.09f,.13f,.21f,.98f));frame.raycastTarget=true;
            MidnightPanelArt.Place(card,"Facility","social",1,i==0?new Rect(16,252,480,205):new Rect(16,618,480,177),.008f,.212f,.992f,.812f);
            MidnightPanelArt.Place(card,"ContentIcon","social",1,i==0?new Rect(34,208,49,43):new Rect(36,574,48,40),.047f,.825f,.144f,.955f);
            var title=ShopCatalogView.Label(card,"Title",titles[i],80,.165f,.816f,.93f,.965f,TextAnchor.MiddleLeft);HomeLabel(title,80,true);
            ShopCatalogView.Label(card,"Description",detail[i],29,.035f,.035f,.56f,.18f,TextAnchor.MiddleLeft).color=MidnightLobbyTheme.Ink;
            var button=ShopCatalogView.Button(card,"Unavailable","준비 중",.58f,.043f,.965f,.179f);
            button.GetComponent<LobbyNeonGraphic>().UseMidnightPrimary();button.interactable=false;
            var caption=button.GetComponentInChildren<Text>();HomeLabel(caption,50,true,false);caption.color=new Color32(2,15,24,255);
            // This is presentation only: no entry counts, fabricated rewards, or launch callback.
        }
        return viewport;
    }
    private void StyleCurrencies()
    {
        var values=new[]{lobby.text_Heart,lobby.text_Gold,lobby.text_Diamond};
        foreach(var value in values)
        {
            if(value==null||MidnightLobbyTheme.IsProtectedProfile(value.transform))continue;
            value.alignment=TMPro.TextAlignmentOptions.MidlineRight;
            value.enableAutoSizing=true;value.fontSizeMin=16;value.fontSizeMax=30;
            LobbyFinalPresentation.Place(value.rectTransform,.22f,.14f,.77f,.86f);
            var plus=value.transform.parent.Find("Plus Button") as RectTransform;
            if(plus!=null){LobbyFinalPresentation.Place(plus,.84f,.5f,.97f,.5f);StyleCurrencyPlus(plus);}
            foreach(var frame in value.transform.parent.GetComponentsInChildren<LobbyNeonGraphic>(true)) frame.UseMidnightStyle();
        }
    }
    public static void PositionQuest(QuestShortcutView shortcut)
    {
        Top((RectTransform)shortcut.transform,.723f,.961f,219,306);
        shortcut.transform.Find("LobbyNeonFrame")?.GetComponent<LobbyNeonGraphic>()?.SetHomeSurface(LobbyNeonGraphic.HomeFinish.Steel);
        if(shortcut.statusText!=null)shortcut.statusText.gameObject.SetActive(false);
        var title=shortcut.transform.Find("Title")?.GetComponent<Text>();
        if(title!=null){LobbyFinalPresentation.Place(title.rectTransform,.27f,.03f,.94f,.97f);HomeLabel(title,40);title.alignment=TextAnchor.MiddleCenter;}
        UtilityIcon(shortcut.transform,5,"MidnightUtilityIcon",.075f,.315f);
        if(shortcut.badgeObject!=null)LobbyFinalPresentation.Place((RectTransform)shortcut.badgeObject.transform,.86f,.70f,1f,1.05f);
    }
    public static void StyleCurrencyPlus(RectTransform plus)
    {
        var label=plus.Find("NeonPlusLabel")?.GetComponent<Text>()??plus.GetComponentInChildren<Text>(true);
        if(label==null)return;
        LobbyFinalPresentation.Place(label.rectTransform,0,0,1,1);
        label.gameObject.SetActive(true);label.enabled=true;label.text="+";label.color=MidnightLobbyTheme.Ink;
        label.fontSize=22;label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=22;
        label.horizontalOverflow=HorizontalWrapMode.Overflow;label.verticalOverflow=VerticalWrapMode.Overflow;
        label.alignment=TextAnchor.MiddleCenter;label.alignByGeometry=true;label.raycastTarget=false;
        label.transform.SetAsLastSibling();
    }
    public static void PositionAccountLink(RectTransform rect)
    {
        Top(rect,.5f,.71f,219,306);
        rect.GetComponent<LobbyNeonGraphic>()?.SetHomeSurface(LobbyNeonGraphic.HomeFinish.Steel);
        var label=rect.GetComponentInChildren<Text>();if(label!=null){label.text="계정 연동";HomeLabel(label,39);}
    }
    public static void PositionTutorial(RectTransform entry)
    {
        var root=entry.parent;
        var body=root.name=="MidnightMainBody"?root:root.Find("MidnightMainBody");
        if(body==null)return;
        entry.SetParent(body,false);LobbyFinalPresentation.Place(entry,.52f,0,.92f,.085f);
        entry.GetComponent<LobbyNeonGraphic>()?.SetHomeSurface(LobbyNeonGraphic.HomeFinish.Steel);
        var label=entry.GetComponentInChildren<Text>();if(label!=null){label.text="튜토리얼";HomeCaption(label,43,.31f,.06f,.94f,.94f);}
        var cap=UtilityIcon(entry,7,"MidnightUtilityIcon",.095f,.31f);
        LobbyFinalPresentation.Place(cap.rectTransform,.095f,.09f,.31f,.91f);
        LayoutMainControls((RectTransform)body);
    }
    public static void StyleAuth(MyDefense.Auth.AuthStartupView auth)
    {
        auth.ApplyMidnightPresentation();
        var texture=Resources.Load<Texture2D>(MidnightLobbyTheme.BackgroundResource);
        if(auth.background!=null&&texture!=null)
        {
            auth.background.texture=texture;auth.background.raycastTarget=false;
            var fit=auth.background.GetComponent<AspectRatioFitter>();
            if(fit!=null)fit.aspectRatio=(float)texture.width/texture.height;
        }
        if(auth.title!=null)auth.title.color=MidnightLobbyTheme.Ink;
        if(auth.subtitle!=null)auth.subtitle.color=MidnightLobbyTheme.Muted;
        if(auth.notice!=null)auth.notice.color=MidnightLobbyTheme.Muted;
    }
    public static void StyleMaterials(Transform panel)
    {
        Top((RectTransform)panel,.03f,.653f,320,436);
        var frame=panel.Find("LobbyNeonFrame");if(frame!=null)frame.gameObject.SetActive(false);
        var divider=panel.Find("RowDivider");if(divider!=null)divider.gameObject.SetActive(false);
        string[] names={"WakjeoDnaCard","GrowthCellCard"};string[] labels={"왹져DNA","성장세포"};
        for(int i=0;i<2;i++)
        {
            var row=panel.Find(names[i]) as RectTransform;if(row==null)continue;
            LobbyFinalPresentation.Place(row,i*.51f,0,i*.51f+.49f,1);
            var border=LobbyFinalPresentation.Frame(row.gameObject);border.gameObject.SetActive(true);border.UseMidnightStyle();
            var icon=row.Find("MaterialIcon") as RectTransform;if(icon!=null)
            {
                LobbyFinalPresentation.Place(icon,.015f,.08f,.31f,.92f);
                var old=icon.GetComponent<Graphic>();if(old!=null)old.enabled=false;
                MidnightIconAtlas.Place(icon,i==0?MidnightIconAtlas.Icon.Dna:MidnightIconAtlas.Icon.Cells);
            }
            var name=LobbyFinalPresentation.TextChild(row,"MaterialName",labels[i],28);LobbyFinalPresentation.Place(name.rectTransform,.31f,.53f,.79f,.90f);name.alignment=TextAnchor.MiddleLeft;MidnightLobbyTheme.Typography(name,28);
            var value=row.Find("Value") as RectTransform;if(value!=null){LobbyFinalPresentation.Place(value,.31f,.10f,.78f,.52f);var text=value.GetComponent<Text>();text.alignment=TextAnchor.MiddleLeft;MidnightLobbyTheme.Typography(text,34);}
            var plus=row.Find("PurchasePlus") as RectTransform;if(plus!=null)LobbyFinalPresentation.Place(plus,.80f,.5f,.95f,.5f);
        }
    }
    public static void StyleBreeding(MythicBreedingShortcutView view)
    {
        Top((RectTransform)view.transform,.666f,.977f,320,436);
        LobbyFinalPresentation.Frame(view.gameObject).UseMidnightAccent(new Color(.23f,.14f,.30f,.98f));
        var dna=LobbyFinalPresentation.Child(view.transform,"MidnightDnaIcon");LobbyFinalPresentation.Place(dna,.055f,.40f,.26f,.93f);
        var oldDna=dna.GetComponent<MyDefense.Lobby.LobbyMaterialIconGraphic>();if(oldDna!=null)oldDna.enabled=false;
        MidnightIconAtlas.Place(dna,MidnightIconAtlas.Icon.Dna);
        LobbyFinalPresentation.Place(view.titleText.rectTransform,.30f,.49f,.72f,.90f);MidnightLobbyTheme.Typography(view.titleText,32);
        LobbyFinalPresentation.Place(view.statusText.rectTransform,.09f,.07f,.88f,.39f);MidnightLobbyTheme.Typography(view.statusText,24,FontStyle.Normal);
        var arrow=view.transform.Find("EntryArrow") as RectTransform;if(arrow!=null)LobbyFinalPresentation.Place(arrow,.85f,.26f,.98f,.80f);
    }
    private bool UsesDeckChrome=>selected>=0&&selected<5;
    private void StyleNavigation()
    {
        bool home=UsesDeckChrome;
        if(headerBar!=null)
        {
            MidnightHeaderPresentation.SetHome(lobby,headerBar,home);
            var trim=LobbyFinalPresentation.Child(headerBar,"HomeHeaderRail");
            trim.SetAsFirstSibling();
            BottomBox(trim,0,1,-17,153);
            HomePanel(trim,LobbyNeonGraphic.HomeFinish.Header);
            headerTrim=MidnightPanelArt.Place(trim,"HeaderTrim","home",1,new Rect(2,61,508,33),0,-.22f,1,.21f).rectTransform;
            trim.gameObject.SetActive(home);
        }
        var nav=lobby.GetComponent<LobbyFinalPresentation>();if(nav==null)return;
        if(navigation!=null)
        {
            var background=navigation.GetComponent<Image>();
            if(background!=null)background.color=home?new Color32(11,22,42,255):new Color(.035f,.055f,.095f,.98f);
            var rail=LobbyFinalPresentation.Child(navigation,"HomeDeckRail");
            BottomBox(rail,0,1,182,15);
            HomePanel(rail,LobbyNeonGraphic.HomeFinish.Rail);
            MidnightPanelArt.Place(rail,"RailLight","home",1,new Rect(2,913,508,21),0,-.45f,1,2.35f);
            rail.gameObject.SetActive(home);
            navigation.Find("MidnightNavDivider")?.gameObject.SetActive(!home);
        }
        if(nav.navigationImages!=null)
            for(int i=0;i<nav.navigationImages.Length;i++)
            {
                var image=nav.navigationImages[i];if(image==null)continue;
                image.color=i==selected?MidnightLobbyTheme.Accent:MidnightLobbyTheme.Muted;image.preserveAspect=true;
            }
        if(nav.mascot!=null)nav.mascot.color=selected==1?MidnightLobbyTheme.Accent:MidnightLobbyTheme.Muted;
        for(int i=0;i<midnightSymbols.Length;i++)
        {
            var symbol=midnightSymbols[i];
            if(symbol==null)continue;
            symbol.SetSelected(i==selected);
            symbol.StyleHome(home);
            if(home)symbol.color=i==selected?new Color32(110,255,246,255):new Color32(167,185,215,255);
            symbol.rectTransform.sizeDelta=Vector2.one*(home?121:106);
            symbol.rectTransform.anchoredPosition=new Vector2(0,home?-29:0);
            // Keep selection and the hit target live. Only the individual glyph comes
            // from the sheet, never the underline or another tab's state.
            bool active=i==selected;
            string sheet=active&&i==3?"clan":active&&i==4?"social":"home";
            int column=active&&i==0?1:active&&i==1?2:!active&&i==2?1:0;
            int x=i==0?60:i==1?159:i==2?257:i==3?354:453;
            int y=sheet=="home"?973:959;
            var glyph=MidnightPanelArt.Place(symbol.transform,"Glyph",sheet,column,new Rect(x-28,y-26,56,52),.04f,.075f,.96f,.925f);
            symbol.enabled=!glyph.enabled;
            if(symbol.transform.parent.Find("SelectedUnderline") is RectTransform underline)
            {
                if(home)LobbyFinalPresentation.Place(underline,.18f,.115f,.82f,.155f);
                else LobbyFinalPresentation.Place(underline,.20f,.22f,.80f,.25f);
            }
        }
    }
    public void RefreshNavigation(int index) {selected=index;StyleNavigation();}
    public static MidnightNavGraphic UtilityIcon(Transform parent,int index,string name="MidnightUtilityIcon",float left=.06f,float right=.23f)
    {
        var rect=LobbyFinalPresentation.Child(parent,name);LobbyFinalPresentation.Place(rect,left,.19f,right,.81f);
        var graphic=LobbyFinalPresentation.Get<MidnightNavGraphic>(rect.gameObject);graphic.Configure(index);graphic.color=MidnightLobbyTheme.Ink;return graphic;
    }
    public static void Top(RectTransform rect,float left,float right,float top,float bottom)
    {
        rect.anchorMin=new Vector2(left,1);rect.anchorMax=new Vector2(right,1);rect.pivot=new Vector2(.5f,1);
        rect.offsetMin=new Vector2(0,-bottom);rect.offsetMax=new Vector2(0,-top);
    }
}
