using AlienUpgrade.Core;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Upgrade laboratory presentation. Server values and existing commands are authoritative.</summary>
public static class UpgradeLabPresentation
{
    public const string BackgroundResource = "Lobby/Midnight/upgrade-lab-background-v1";
    public static readonly Color Cyan = new Color(.38f,.96f,.96f);
    private static readonly string[] StatLabels={"공격력","공격 속도","사거리","MP"};
    private static readonly string[] MaterialLabels={"유닛 조각","골드","성장세포"};

    public static void Apply(AlienDetailController view)
    {
        if(view==null||view.alienDetailScreen==null)return;
        var root=(RectTransform)view.alienDetailScreen.transform;
        root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
        view.FitUpgradeOverlay();
        // Keep serialized objects; relocate before hiding legacy decorative containers.
        Component[] fields={view.backButton,view.upgradeButton,view.alienImage,view.alienNameText,view.gradeText,view.levelText,
            view.attackText,view.attackSpeedText,view.rangeText,view.mpText,view.piecesText,view.goldText,view.growthCellText,view.universalPieceText,view.errorText};
        foreach(var field in fields)if(field!=null)field.transform.SetParent(root,false);
        foreach(string name in new[]{"TopBar","VisualPanel","StatsPanel","UpgradePanel","LobbyNeonFrame"})
        {var old=root.Find(name);if(old!=null)old.gameObject.SetActive(false);}
        foreach(var graphic in root.GetComponents<Graphic>())graphic.enabled=false;
        var backdrop=Child(root,"MidnightOpaqueBackdrop",0,0,1,1);backdrop.SetAsFirstSibling();
        var fill=LobbyFinalPresentation.Get<Image>(backdrop.gameObject);fill.color=new Color(.018f,.035f,.069f,1);fill.raycastTarget=true;

        var hero=MidnightLobbyTheme.Art(root,"UpgradeLabHero",BackgroundResource,0,.575f,1,.945f);
        hero.transform.SetSiblingIndex(1);
        Surface(root,"UpgradeLabHeader",UpgradeLabGraphic.Surface.Header,0,.945f,1,1);
        Label(root,"UpgradeLabTitle","유닛 강화",82,.15f,.948f,.82f,.995f,TextAnchor.MiddleLeft,true);
        Place(view.backButton,.02f,.951f,.12f,.992f);StyleButton(view.backButton,false,"‹");
        // One exit control retains the original close guard. No second independent close route.
        Place(view.alienNameText,.569f,.815f,.975f,.873f);StyleText(view.alienNameText,72,TextAnchor.MiddleCenter,true);
        view.alienNameText.horizontalOverflow=HorizontalWrapMode.Wrap;
        Surface(root,"UpgradeLabGradePlate",UpgradeLabGraphic.Surface.Chip,.58f,.752f,.84f,.794f);
        Place(view.gradeText,.595f,.754f,.83f,.791f);StyleText(view.gradeText,26,TextAnchor.MiddleCenter);
        Surface(root,"UpgradeLabLevelPlate",UpgradeLabGraphic.Surface.Chip,.55f,.674f,.97f,.738f);
        Place(view.levelText,.57f,.681f,.95f,.729f);StyleText(view.levelText,52,TextAnchor.MiddleCenter,true);
        Place(view.alienImage,.02f,.636f,.56f,.926f);
        if(view.alienImage!=null){view.alienImage.preserveAspect=true;view.alienImage.raycastTarget=false;}
        var fallback=Label(root,"UpgradeLabPortraitFallback","?",120,.17f,.70f,.45f,.87f,TextAnchor.MiddleCenter,true);
        fallback.color=Cyan;fallback.gameObject.SetActive(false);
        Label(root,"UpgradeLabPortraitNotice","일러스트 준비 중",20,.11f,.66f,.51f,.69f,TextAnchor.MiddleCenter).gameObject.SetActive(false);

        var stats=Surface(root,"UpgradeLabStats",UpgradeLabGraphic.Surface.Panel,.025f,.410f,.975f,.575f).transform;
        SectionHeading(root,"UpgradeLabStatsHeading","강화 효과",.025f,.553f,.37f,.59f);
        Label(stats,"ColumnCurrent","현재",21,.53f,.80f,.69f,.93f,TextAnchor.MiddleCenter).color=MidnightLobbyTheme.Muted;
        Label(stats,"ColumnNext","다음 레벨",21,.76f,.80f,.96f,.93f,TextAnchor.MiddleCenter).color=MidnightLobbyTheme.Muted;
        Text[] statFields={view.attackText,view.attackSpeedText,view.rangeText,view.mpText};
        for(int i=0;i<4;i++)
        {
            float y=.64f-i*.185f;
            Label(stats,"StatName"+i,StatLabels[i],36,.08f,y,.49f,y+.15f,TextAnchor.MiddleLeft);
            statFields[i]?.transform.SetParent(stats,false);Place(statFields[i],.50f,y,.68f,y+.15f);StyleText(statFields[i],36,TextAnchor.MiddleRight);
            Label(stats,"StatArrow"+i,"→",28,.69f,y,.77f,y+.15f,TextAnchor.MiddleCenter).color=Cyan;
            Label(stats,"StatNext"+i,"—",36,.78f,y,.95f,y+.15f,TextAnchor.MiddleRight).color=Cyan;
            if(i<3)Line(stats,"StatDivider"+i,.065f,y-.018f,.95f,y-.014f);
        }

        var materials=Surface(root,"UpgradeLabMaterials",UpgradeLabGraphic.Surface.Panel,.025f,.140f,.975f,.345f).transform;
        SectionHeading(root,"UpgradeLabMaterialsHeading","필요 재료",.025f,.323f,.37f,.360f);
        Text[] costs={view.piecesText,view.goldText,view.growthCellText};
        var icons=new[]{MidnightShopIconAtlas.Icon.Shards,MidnightShopIconAtlas.Icon.Coin,MidnightShopIconAtlas.Icon.Cells};
        for(int i=0;i<3;i++)
        {
            float x=.035f+i*.32f;
            var tile=Surface(materials,"MaterialCard"+i,UpgradeLabGraphic.Surface.MaterialCard,x,.085f,x+.29f,.82f).transform;
            var icon=MidnightShopIconAtlas.Place(tile,icons[i]);Place(icon,.12f,.35f,.88f,.95f);
            Label(tile,"MaterialName",MaterialLabels[i],25,.03f,.20f,.97f,.36f,TextAnchor.MiddleCenter);
            costs[i]?.transform.SetParent(tile,false);Place(costs[i],.03f,.045f,.97f,.205f);StyleText(costs[i],25,TextAnchor.MiddleCenter);
        }
        var holdings=Child(root,"UpgradeLabHoldings",.04f,.365f,.96f,.406f);
        Surface(holdings,"PiecesPlate",UpgradeLabGraphic.Surface.Panel,0,0,.49f,1);
        Surface(holdings,"DnaPlate",UpgradeLabGraphic.Surface.Panel,.51f,0,1,1);
        HoldingIcon(holdings,"UnitPiecesIcon",MidnightShopIconAtlas.Icon.Shards,.01f,.09f);
        Label(holdings,"UnitPiecesOwned","",29,.10f,0,.48f,1,TextAnchor.MiddleLeft);
        HoldingIcon(holdings,"DnaIcon",MidnightShopIconAtlas.Icon.Dna,.52f,.60f);
        view.universalPieceText?.transform.SetParent(holdings,false);
        Place(view.universalPieceText,.61f,0,.99f,1);StyleText(view.universalPieceText,29,TextAnchor.MiddleLeft);
        var pieceCard=materials.Find("MaterialCard0");
        Label(pieceCard,"SubstitutionText","",22,.04f,.025f,.96f,.38f,TextAnchor.MiddleCenter).gameObject.SetActive(false);
        Label(materials,"MaterialEmptyState","",29,.06f,.25f,.94f,.70f,TextAnchor.MiddleCenter).gameObject.SetActive(false);
        var oldDnaCard=materials.Find("MaterialCard3");if(oldDnaCard!=null)oldDnaCard.gameObject.SetActive(false);
        ArrangeMaterials(view,false);
        if(view.universalPieceText!=null)view.universalPieceText.gameObject.SetActive(true);
        Place(view.upgradeButton,.105f,.035f,.895f,.122f);StyleButton(view.upgradeButton,true,"강화하기");
        Place(view.errorText,.04f,.002f,.96f,.032f);StyleText(view.errorText,22,TextAnchor.MiddleCenter);
        if(view.errorText!=null)view.errorText.color=new Color(1,.67f,.55f);
        // Decorations can be created after serialized content on the first application.
        // Keep each original field above its plate (without changing its new parent).
        foreach(var field in fields)if(field!=null)field.transform.SetAsLastSibling();
        if(view.loadingObject!=null)view.loadingObject.transform.SetAsLastSibling();
    }

    public static void Render(AlienDetailController view,AlienUpgradeViewModel model)
    {
        if(view==null||view.alienDetailScreen==null||model==null)return;
        var root=view.alienDetailScreen.transform;
        if(root.Find("UpgradeLabStats")==null)Apply(view);
        if(view.alienNameText!=null)view.alienNameText.text=model.AlienName??string.Empty;
        if(view.gradeText!=null){view.gradeText.text=model.Grade??string.Empty;view.gradeText.color=LobbyNeonGraphic.GradeBorderColor(model.Grade);}
        if(view.levelText!=null)view.levelText.text=model.MaxLevelReached?$"Lv.{model.Level}  /  MAX":
            model.NextStatsAvailable?$"Lv.{model.Level}  →  Lv.{model.NextLevel}":$"Lv.{model.Level} / {model.MaxLevel}";
        double[] current={model.Attack,model.AttackSpeed,model.Range,model.Mp};
        double[] next={model.NextAttack,model.NextAttackSpeed,model.NextRange,model.NextMp};
        Text[] texts={view.attackText,view.attackSpeedText,view.rangeText,view.mpText};
        var stats=root.Find("UpgradeLabStats");
        for(int i=0;i<4;i++)
        {
            if(texts[i]!=null)texts[i].text=current[i].ToString(i==1||i==2?"0.####":"0.##");
            var value=stats.Find("StatNext"+i).GetComponent<Text>();
            value.text=model.NextStatsAvailable?next[i].ToString(i==1||i==2?"0.####":"0.##"):model.MaxLevelReached?"MAX":"—";
            value.color=model.NextStatsAvailable&&next[i]>current[i]?Cyan:MidnightLobbyTheme.Ink;
            stats.Find("StatArrow"+i).gameObject.SetActive(model.NextStatsAvailable);
        }
        RenderMaterials(view,model);
        if(view.alienImage!=null)
        {
            var sprite=LobbyUnitPortraitCatalog.ForDisplay(model.AlienId,model.Grade,Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath));
            view.alienImage.sprite=sprite!=null?sprite:view.placeholderSprite;
            if(sprite!=null)view.alienImage.color=Color.white;
            bool actual=view.alienImage.sprite!=null&&view.alienImage.sprite!=view.placeholderSprite;
            view.alienImage.enabled=actual;
            var fallback=root.Find("UpgradeLabPortraitFallback");fallback.gameObject.SetActive(!actual);
            fallback.GetComponent<Text>().text=string.IsNullOrEmpty(model.Grade)?"?":model.Grade.Substring(0,1);
            root.Find("UpgradeLabPortraitNotice").gameObject.SetActive(!actual);
        }
        view.upgradeButton?.GetComponent<UpgradeLabButtonFeedback>()?.Refresh();
    }

    private static void ArrangeMaterials(AlienDetailController view,bool needsGrowthCell)
    {
        var materials=view.alienDetailScreen.transform.Find("UpgradeLabMaterials");
        var first=materials.Find("MaterialCard0");var gold=materials.Find("MaterialCard1");var cells=materials.Find("MaterialCard2");
        Place(first,.035f,.085f,needsGrowthCell?.465f:.59f,.82f);
        Place(gold,needsGrowthCell?.49f:.62f,.085f,needsGrowthCell?.715f:.965f,.82f);
        Place(cells,.74f,.085f,.965f,.82f);cells.gameObject.SetActive(needsGrowthCell);
        Place(first.Find("ShopAtlasIcon"),.25f,.38f,.75f,.95f);
        var title=first.Find("MaterialName").GetComponent<Text>();Place(title,.05f,.22f,.95f,.40f);title.alignment=TextAnchor.MiddleCenter;
        Place(view.piecesText,.05f,.055f,.95f,.225f);
        if(!needsGrowthCell)
        {
            Place(first,.035f,.105f,.49f,.82f);Place(gold,.51f,.105f,.965f,.82f);
            foreach(var tile in new[]{first,gold})
            {
                Place(tile.Find("ShopAtlasIcon"),.015f,.12f,.43f,.88f);
                var material=tile.Find("MaterialName").GetComponent<Text>();
                Place(material,.43f,.5f,.975f,.87f);StyleText(material,36,TextAnchor.MiddleCenter);
                var cost=tile==first?view.piecesText:view.goldText;
                Place(cost,.39f,.15f,.985f,.5f);StyleText(cost,40,TextAnchor.MiddleCenter);
            }
        }
        else
        {
            Place(gold.Find("ShopAtlasIcon"),.12f,.35f,.88f,.95f);
            Place(gold.Find("MaterialName"),.03f,.20f,.97f,.36f);
            Place(view.goldText,.03f,.045f,.97f,.205f);
        }
    }

    private static void RenderMaterials(AlienDetailController view,AlienUpgradeViewModel model)
    {
        var materials=view.alienDetailScreen.transform.Find("UpgradeLabMaterials");
        bool maximum=model.MaxLevelReached;
        var holdings=view.alienDetailScreen.transform.Find("UpgradeLabHoldings");
        holdings.Find("UnitPiecesOwned").GetComponent<Text>().text=$"이 유닛 조각 {model.CurrentPieces:N0}개";
        if(view.universalPieceText!=null)
        {
            view.universalPieceText.gameObject.SetActive(true);
            view.universalPieceText.text=$"공용 왹져DNA {model.UniversalPiece:N0}개";
            view.universalPieceText.color=MidnightLobbyTheme.Ink;
        }
        ArrangeMaterials(view,!maximum&&model.RequiredGrowthCell>0);
        var first=materials.Find("MaterialCard0");var gold=materials.Find("MaterialCard1");
        first.gameObject.SetActive(!maximum);gold.gameObject.SetActive(!maximum);
        var empty=materials.Find("MaterialEmptyState").GetComponent<Text>();empty.gameObject.SetActive(maximum);
        empty.text=maximum?"최대 레벨 · 추가 강화 재료 없음":"";

        // RequiredUniversalPiece is supplied by the server. It is the substitute amount,
        // not an additional mandatory resource; presentation never recalculates that cost.
        bool substitute=!maximum&&model.RequiredUniversalPiece>0;
        bool allDna=substitute&&model.CurrentPieces==0;
        var icon=first.Find("ShopAtlasIcon").GetComponent<Image>();
        icon.sprite=MidnightShopIconAtlas.Get(allDna?MidnightShopIconAtlas.Icon.Dna:MidnightShopIconAtlas.Icon.Shards);
        icon.enabled=icon.sprite!=null;
        first.Find("MaterialName").GetComponent<Text>().text=allDna?"왹져DNA":"유닛 조각";
        var replacement=first.Find("SubstitutionText").GetComponent<Text>();
        replacement.gameObject.SetActive(false);
        replacement.text=string.Empty;
        if(view.piecesText!=null)
        {
            view.piecesText.gameObject.SetActive(true);
            long combined=(long)model.CurrentPieces+model.UniversalPiece;
            view.piecesText.text=$"{combined:N0} / {model.RequiredPieces:N0}";
            bool enough=substitute?model.UniversalPiece>=model.RequiredUniversalPiece:model.CurrentPieces>=model.RequiredPieces;
            view.piecesText.color=enough?Cyan:new Color(1,.55f,.51f);
        }
        if(view.goldText!=null){view.goldText.text=$"{model.Gold:N0} / {model.RequiredGold:N0}";view.goldText.color=model.Gold>=model.RequiredGold?Cyan:new Color(1,.55f,.51f);}
        if(view.growthCellText!=null){view.growthCellText.text=$"{model.GrowthCell:N0} / {model.RequiredGrowthCell:N0}";view.growthCellText.color=model.GrowthCell>=model.RequiredGrowthCell?Cyan:new Color(1,.55f,.51f);}
    }

    public static UpgradeLabGraphic StyleButton(Button button,bool primary,string label)
    {
        if(button==null)return null;
        foreach(var graphic in button.GetComponentsInChildren<Graphic>(true))
            if(!(graphic is Text)&&!(graphic is UpgradeLabGraphic))graphic.enabled=false;
        var surface=Surface(button.transform,"UpgradeLabButtonSurface",primary?UpgradeLabGraphic.Surface.PrimaryButton:UpgradeLabGraphic.Surface.SecondaryButton,0,0,1,1);
        surface.transform.SetAsFirstSibling();surface.raycastTarget=true;
        button.targetGraphic=surface;
        var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.white;
        colors.pressedColor=new Color(.83f,.94f,1);colors.disabledColor=new Color(.75f,.81f,.85f);colors.fadeDuration=.08f;button.colors=colors;
        button.transition=Selectable.Transition.ColorTint;
        var text=button.GetComponentInChildren<Text>(true);
        if(text==null)text=Label(button.transform,"Label",label,primary?62:60,.08f,.04f,.92f,.96f,TextAnchor.MiddleCenter,true);
        else{Place(text,.08f,.04f,.92f,.96f);StyleText(text,primary?62:60,TextAnchor.MiddleCenter,true);text.text=label;}
        if(primary)StyleText(text,105,TextAnchor.MiddleCenter,true);
        text.color=primary?new Color(.015f,.065f,.10f):MidnightLobbyTheme.Ink;text.transform.SetAsLastSibling();
        LobbyFinalPresentation.Get<UpgradeLabButtonFeedback>(button.gameObject).Bind(button,surface);
        return surface;
    }

    private static void SectionHeading(Transform root,string name,string title,float x0,float y0,float x1,float y1)
    {
        var panel=Surface(root,name,UpgradeLabGraphic.Surface.Header,x0,y0,x1,y1);
        Label(panel.transform,"Label",title,36,.08f,.08f,.90f,.94f,TextAnchor.MiddleCenter,true);
    }
    private static void HoldingIcon(Transform parent,string name,MidnightShopIconAtlas.Icon kind,float x0,float x1)
    {
        var image=LobbyFinalPresentation.Get<Image>(Child(parent,name,x0,.08f,x1,.92f).gameObject);
        image.sprite=MidnightShopIconAtlas.Get(kind);image.enabled=image.sprite!=null;
        image.color=Color.white;image.preserveAspect=true;image.raycastTarget=false;
    }
    private static UpgradeLabGraphic Surface(Transform parent,string name,UpgradeLabGraphic.Surface style,float x0,float y0,float x1,float y1)
    {
        var rect=Child(parent,name,x0,y0,x1,y1);var graphic=LobbyFinalPresentation.Get<UpgradeLabGraphic>(rect.gameObject);
        graphic.Configure(style);graphic.color=Color.white;graphic.raycastTarget=false;return graphic;
    }
    private static RectTransform Child(Transform p,string n,float x0,float y0,float x1,float y1)
    {var r=LobbyFinalPresentation.Child(p,n);LobbyFinalPresentation.Place(r,x0,y0,x1,y1);return r;}
    private static Text Label(Transform p,string n,string s,int size,float x0,float y0,float x1,float y1,TextAnchor alignment,bool display=false)
    {var t=LobbyFinalPresentation.TextChild(p,n,s,size);Place(t,x0,y0,x1,y1);StyleText(t,size,alignment,display);return t;}
    private static void StyleText(Text t,int size,TextAnchor alignment,bool display=false)
    {
        if(t==null)return;
        if(display)MidnightLobbyTheme.DisplayTypography(t,size);else MidnightLobbyTheme.Typography(t,size);
        t.alignment=alignment;t.color=MidnightLobbyTheme.Ink;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;
        t.resizeTextMinSize=Mathf.Min(size,18);t.resizeTextMaxSize=size;
    }
    private static void Place(Component c,float x0,float y0,float x1,float y1)=>MidnightSecondaryPresentation.Place(c,x0,y0,x1,y1);
    private static void Line(Transform p,string n,float x0,float y0,float x1,float y1)
    {var image=LobbyFinalPresentation.Get<Image>(Child(p,n,x0,y0,x1,y1).gameObject);image.color=new Color(.24f,.45f,.63f,.28f);image.raycastTarget=false;}
}
