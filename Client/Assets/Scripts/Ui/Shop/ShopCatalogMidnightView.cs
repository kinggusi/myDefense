using System;
using System.Linq;
using MyDefense.Lobby;
using MyDefense.Shop;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class ShopCatalogView
{
    private bool midnightLayout;
    private float midnightSafeBottom=-1;
    private Canvas midnightCanvas;
    private bool adInHeader;
    private string lastMidnightStatus;
    private RectTransform midnightHeroClip;
    private MidnightHeroArtworkFollower heroFollower;
    private bool recoveryRefreshVisible;
    private LayoutElement gachaLayout;
    private Vector2 lastShopSize;
    private readonly System.Collections.Generic.List<Text> shopPrices=new();
    public void ShowRecoveryRefresh(bool visible)
    {
        recoveryRefreshVisible=visible;
        if(midnightLayout&&refreshButton!=null)refreshButton.gameObject.SetActive(visible);
    }
    private void OnTransformParentChanged(){midnightCanvas=null;}
    private void LateUpdate()
    {
        if(!midnightLayout)return;
        if(midnightCanvas==null)midnightCanvas=GetComponentInParent<Canvas>();
        float bottom=Screen.safeArea.yMin/Mathf.Max(.01f,midnightCanvas==null?1:midnightCanvas.scaleFactor);
        if(Mathf.Abs(midnightSafeBottom-bottom)>.1f)ApplyMidnightSafeBottom(bottom);
        RefreshMidnightStatus();
        FitShop();
    }
    private void ApplyMidnightSafeBottom(float bottom)
    {
        midnightSafeBottom=Mathf.Max(0,bottom);
        if(scroll!=null){var rect=(RectTransform)scroll.transform;rect.offsetMin=new Vector2(rect.offsetMin.x,(adInHeader?MidnightLobbyTheme.ContentBottom:355)+midnightSafeBottom);}
        if(rerollButton!=null&&!adInHeader){var rect=(RectTransform)rerollButton.transform;rect.offsetMin=new Vector2(rect.offsetMin.x,277+midnightSafeBottom);rect.offsetMax=new Vector2(rect.offsetMax.x,337+midnightSafeBottom);}
        if(midnightHeroClip!=null)midnightHeroClip.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom+midnightSafeBottom);
    }
    private static ShopCatalogView BuildMidnight(Transform parent)
    {
        var root=Rect("ShopCatalog",parent);Stretch(root,0,0,1,1);
        var view=root.gameObject.AddComponent<ShopCatalogView>();
        Label(root,"Title","상점",72,.055f,.845f,.65f,.90f,TextAnchor.MiddleLeft).fontStyle=FontStyle.BoldAndItalic;
        view.statusText=Label(root,"Status","상품을 불러오는 중...",21,.06f,.104f,.94f,.13f,TextAnchor.MiddleLeft);
        view.walletText=Label(root,"Wallet","",1,0,0,0,0);view.walletText.gameObject.SetActive(false);
        view.discountText=Label(root,"Discount","",24,.06f,.803f,.70f,.835f,TextAnchor.MiddleLeft);
        view.refreshButton=Button(root,"Refresh","새로고침",.75f,.803f,.94f,.84f);
        var viewport=Rect("Viewport",root);Stretch(viewport,.04f,.15f,.96f,.80f);
        viewport.gameObject.AddComponent<Image>().color=new Color(0,0,0,.001f);viewport.gameObject.AddComponent<RectMask2D>();
        view.content=Rect("Products",viewport);view.content.anchorMin=new Vector2(0,1);view.content.anchorMax=new Vector2(1,1);view.content.pivot=new Vector2(.5f,1);view.content.sizeDelta=Vector2.zero;
        var layout=view.content.gameObject.AddComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(8,8,8,35);layout.spacing=20;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;
        view.content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        view.scroll=viewport.gameObject.AddComponent<ScrollRect>();view.scroll.viewport=viewport;view.scroll.content=view.content;
        view.scroll.horizontal=false;view.scroll.vertical=true;view.scroll.movementType=ScrollRect.MovementType.Clamped;view.scroll.scrollSensitivity=32;
        view.rerollButton=Button(root,"AdReroll","광고 리롤",.51f,.135f,.94f,.175f);
        view.rerollText=view.rerollButton.GetComponentInChildren<Text>(true);
        view.midnightLayout=true;
        view.EnsureMidnightLayout();
        return view;
    }

    // Resources prefabs were authored before Midnight. Restyle existing references instead of
    // replacing them, so controller event bindings, busy state and JWT retry behavior survive.
    private void EnsureMidnightLayout()
    {
        if(midnightLayout&&content==null)return;
        midnightLayout=true;
        var title=transform.Find("Title")?.GetComponent<Text>();
        if(title!=null)
        {
            MidnightLobbyPresentation.Top(title.rectTransform,-.117f,.683f,161,509);
            title.rectTransform.localScale=new Vector3(.5f,.5f,1);
            MidnightLobbyTheme.DisplayTypography(title,262);
            title.color=new Color32(253,251,250,255);
            title.alignByGeometry=true;
            ShopShadow(title,15);
        }
        var eyebrow=transform.Find("MidnightEyebrow");if(eyebrow!=null)eyebrow.gameObject.SetActive(false);
        if(walletText!=null)walletText.gameObject.SetActive(false);
        if(statusText!=null){MidnightLobbyPresentation.Top(statusText.rectTransform,.06f,.94f,350,435);statusText.color=MidnightLobbyTheme.Muted;MidnightLobbyTheme.Typography(statusText,30,FontStyle.Normal);}
        if(discountText!=null)discountText.gameObject.SetActive(false);
        if(refreshButton!=null)
        {
            refreshButton.gameObject.SetActive(recoveryRefreshVisible);
            MidnightLobbyPresentation.Top((RectTransform)refreshButton.transform,.88f,.96f,250,320);
            var refreshFrame=refreshButton.GetComponent<LobbyNeonGraphic>();if(refreshFrame!=null)refreshFrame.color=new Color(1,1,1,0);
            var refreshLabel=refreshButton.GetComponentInChildren<Text>(true);if(refreshLabel!=null){refreshLabel.text="↻";MidnightLobbyTheme.Typography(refreshLabel,40);refreshLabel.color=MidnightLobbyTheme.Muted;}
        }
        if(scroll!=null)
        {
            var rect=(RectTransform)scroll.transform;rect.anchorMin=new Vector2(.025f,0);rect.anchorMax=new Vector2(.975f,1);
            rect.offsetMin=new Vector2(0,355);rect.offsetMax=new Vector2(0,-350);
            var image=scroll.GetComponent<Image>();if(image!=null)image.color=new Color(0,0,0,.001f);
        }
        if(rerollButton!=null&&!adInHeader)rerollButton.gameObject.SetActive(false);
        var reset=transform.Find("ResetNotice");if(reset!=null)reset.gameObject.SetActive(false);
        var layout=content.GetComponent<VerticalLayoutGroup>();if(layout!=null){layout.spacing=20;layout.padding=new RectOffset(8,8,8,35);}
        if(midnightCanvas==null)midnightCanvas=GetComponentInParent<Canvas>();
        ApplyMidnightSafeBottom(Screen.safeArea.yMin/Mathf.Max(.01f,midnightCanvas==null?1:midnightCanvas.scaleFactor));
    }

    private void RenderMidnight(ShopCatalog catalog,Action<ShopOffer> purchase)
    {
        if(heroFollower!=null)heroFollower.Bind(null);
        if(rerollButton!=null&&rerollButton.transform.IsChildOf(content))rerollButton.transform.SetParent(transform,false);
        adInHeader=false;
        for(int i=content.childCount-1;i>=0;i--){var child=content.GetChild(i).gameObject;child.SetActive(false);if(Application.isPlaying)Destroy(child);else DestroyImmediate(child);}
        buyButtons.Clear();cards.Clear();shopPrices.Clear();gachaLayout=null;
        walletText.text=catalog.wallet==null?"":$"골드 {catalog.wallet.gold:N0} | 다이아 {catalog.wallet.diamond:N0}";
        var offers=(catalog.offers??Array.Empty<ShopOffer>()).Where(o=>o!=null).ToArray();
        var ten=offers.FirstOrDefault(o=>o.rewardType=="GACHA"&&o.rewardAmount==10);
        discountText.text=ten==null?"":$"10회 뽑기 · 주간 할인 {ten.discountRemaining}회 남음";
        var gachas=offers.Where(o=>o.rewardType=="GACHA").ToArray();
        if(gachas.Length>0)
        {
            var hero=Row("GachaObservatory",806);
            gachaLayout=hero.GetComponent<LayoutElement>();
            var artBox=Rect("CrystalArtworkBox",hero);Stretch(artBox,.462f,.253f,1.005f,1.199f);
            EnsureHeroArtworkLayer(artBox);
            var title=Label(hero,"HeroTitle","왹져 뽑기",110,.048f,.736f,.423f,.925f,TextAnchor.MiddleLeft);
            ShopDisplay(title,110,.55f);
            var intro=Label(hero,"HeroDescription","새로운 왹져를\n만나보세요!",38,.057f,.572f,.445f,.727f,TextAnchor.MiddleLeft);
            ShopCopy(intro,39);
            int tenIndex=Array.IndexOf(gachas,ten);
            for(int i=0;i<gachas.Length;i++)
            {
                var offer=gachas[i];float width=1f/gachas.Length;
                float left=i*width+.008f,right=(i+1)*width-(i==gachas.Length-1?0:.008f);
                var button=Button(hero,"Offer_"+offer.offerId,$"{offer.rewardAmount}회 {offer.price:N0}",left,.012f,right,.203f);
                PriceButton(button,offer.currencyType,57,offer.rewardAmount);
                button.GetComponent<LobbyNeonGraphic>().UseMidnightShopButton(LobbyNeonGraphic.ShopButtonShape.Gacha);
                button.onClick.AddListener(()=>purchase(offer));button.interactable=offer.CanBuy&&!busy;
                buyButtons.Add(button);cards[offer.offerId]=(RectTransform)button.transform;
                if(offer.rewardAmount==10)AccentButton(button);
                else ShopShadow(button.GetComponentInChildren<Text>(true),7);
            }
            // Draw the badge last, over the actual 10-pull offer, even if the API reorders it.
            if(tenIndex>=0)
            {
                float width=1f/gachas.Length;
                float right=(tenIndex+1)*width;
                var chip=Rect("DiscountBadge",hero);
                Stretch(chip,right-width*.60f,.169f,right,.249f);
                Frame(chip,LobbyNeonGraphic.FrameStyle.Button);
                var frame=chip.GetComponent<LobbyNeonGraphic>();
                frame.UseMidnightDiscountChip();
                bool active=ten.discountRemaining>0&&ten.regularPrice>ten.price;
                frame.UseMidnightAccent(active?new Color32(215,17,71,255):new Color32(42,58,80,255));
                var caption=Label(chip,"Label",$"주간 할인 {ten.discountRemaining}회",36,.06f,.02f,.94f,.98f);
                ShopCopy(caption,37,FontStyle.BoldAndItalic);
            }
        }
        // Presentation grouping only: the original ShopOffer, category, limit and callback are
        // retained. RESOURCE plus actual DAILY offers share a four-column supply shelf.
        foreach(var group in offers.Where(o=>o.rewardType!="GACHA").GroupBy(o=>o.category=="RESOURCE"||o.category=="DAILY"?"SUPPLY":o.category))
        {
            var heading=Row("Section_"+group.Key,101);
            string label=group.Key=="LUCKY"?"럭키 골드 특가":"오늘의 보급";
            var section=Label(heading,"SectionTitle",label,72,.028f,0,adInHeader?.99f:.59f,.9f,TextAnchor.MiddleLeft);
            ShopDisplay(section,68);
            if(!adInHeader)
            {
                rerollButton.transform.SetParent(heading,false);
                Stretch((RectTransform)rerollButton.transform,.674f,catalog.adAvailable?.15f:.01f,.996f,catalog.adAvailable?.86f:.76f);
                rerollButton.GetComponent<LobbyNeonGraphic>().UseMidnightShopButton(LobbyNeonGraphic.ShopButtonShape.Compact);
                var adColors=rerollButton.colors;adColors.disabledColor=new Color(.88f,.9f,.96f,1);rerollButton.colors=adColors;
                var symbol=MidnightLobbyPresentation.UtilityIcon(rerollButton.transform,9,"MidnightRefreshIcon",.05f,.295f);
                LobbyFinalPresentation.Place(symbol.rectTransform,.05f,0,.295f,1);
                LobbyFinalPresentation.Place(rerollText.rectTransform,.275f,.02f,.96f,.98f);
                ShopCopy(rerollText,36);
                var scope=Label(heading,"RerollScope","일일·럭키 상품만 변경",19,.674f,-.15f,.996f,.14f);
                scope.color=MidnightLobbyTheme.Muted;
                scope.gameObject.SetActive(catalog.adAvailable);
                adInHeader=true;
            }
            var entries=group.ToArray();
            for(int start=0;start<entries.Length;start+=4)
            {
                var row=Row("ProductRow_"+group.Key+"_"+start,400);
                int columns=4;
                for(int column=0;column<columns&&start+column<entries.Length;column++)
                {
                    float width=1f/columns;
                    var offer=entries[start+column];var card=Rect("Offer_"+offer.offerId,row);Stretch(card,column*width+.007f,0,(column+1)*width-.007f,1);
                    Frame(card,LobbyNeonGraphic.FrameStyle.Panel);card.GetComponent<LobbyNeonGraphic>().raycastTarget=true;
                    card.GetComponent<LobbyNeonGraphic>().UseMidnightShopPanel();
                    if(!string.IsNullOrEmpty(offer.grade))card.GetComponent<LobbyNeonGraphic>().SetGrade(offer.grade);
                    var icon=Rect("Icon",card);Stretch(icon,.015f,.529f,.985f,.978f);
                    bool material=offer.rewardType=="DNA"||offer.rewardType=="GROWTH_CELL"||offer.rewardType=="GOLD";
                    if(material)
                        MidnightShopIconAtlas.Place(icon,offer.rewardType=="DNA"?MidnightShopIconAtlas.Icon.Dna:offer.rewardType=="GROWTH_CELL"?MidnightShopIconAtlas.Icon.Cells:MidnightShopIconAtlas.Icon.ShopGoldStack);
                    else
                    {
                        var sprite=Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath)?.Find(offer.alienId,offer.grade);
                        if(sprite!=null){Stretch(icon,.06f,.529f,.94f,.929f);var image=icon.gameObject.AddComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;}
                        else MidnightShopIconAtlas.Place(icon,MidnightShopIconAtlas.Icon.Shards);
                    }
                    bool discounted=offer.regularPrice>offer.price;
                    string product=offer.rewardType=="GOLD"?"골드":offer.rewardType=="DNA"?"왹져 DNA":offer.rewardType=="GROWTH_CELL"?"성장세포":AlienName?.Invoke(offer.alienId)??"유닛 조각";
                    bool limited=!offer.purchased&&group.Key!="SUPPLY"&&offer.remainingPurchases>=0;
                    bool extra=discounted||limited;
                    if(extra)Stretch(icon,.02f,.57f,.98f,.99f);
                    // Only the material atlas tiles have padded transparent margins.
                    // Leave the actual Alien portraits at their native fitted size.
                    if(icon.Find("ShopAtlasIcon") is RectTransform spriteBox)
                    {
                        // Align the visible artwork, not the uneven transparent tile borders.
                        float scale=offer.rewardType=="GOLD"?1.33f:offer.rewardType=="DNA"?1.21f:1.26f;
                        float drop=offer.rewardType=="GOLD"?3:offer.rewardType=="DNA"?5:14;
                        var artwork=spriteBox.GetComponent<Image>();
                        var sprite=artwork.sprite;
                        if(offer.rewardType=="GOLD"&&sprite!=null&&sprite.rect.width==sprite.texture.width)
                        {
                            // The standalone gold stack fills more of its frame than the atlas fallback.
                            scale=Mathf.Max(.93f,1.10f*sprite.rect.height/sprite.rect.width);
                        }
                        spriteBox.localScale=Vector3.one*(extra?scale*.9f:scale);
                        spriteBox.anchoredPosition=Vector2.down*(extra?drop*.65f:drop);
                        if(!material)
                        {
                            spriteBox.anchoredPosition+=Vector2.right*(extra?10:12);
                            artwork.color=new Color32(195,231,255,255);
                        }
                        IconShadow(spriteBox,6);
                    }
                    if(offer.category=="DAILY")Label(card,"DailyBadge","일일",19,.06f,.90f,.94f,.98f,TextAnchor.MiddleLeft).color=MidnightLobbyTheme.Muted;
                    var name=Label(card,"Name",$"{product}\nx{offer.rewardAmount:N0}",36,.04f,extra?.35f:.27f,.96f,extra?.56f:.52f);
                    ShopCopy(name,37);
                    if(discounted)Label(card,"RegularPrice",$"정상가 {offer.regularPrice:N0}",20,.05f,.285f,.95f,.35f).color=MidnightLobbyTheme.Muted;
                    if(limited)
                        Label(card,"Limit",$"남은 {offer.remainingPurchases}회",20,.04f,.22f,.96f,.285f).color=MidnightLobbyTheme.Muted;
                    var buy=Button(card,"Buy",offer.purchased?"구매 완료":$"{offer.price:N0}",.055f,.04f,.945f,.215f);
                    if(offer.purchased)MidnightLobbyTheme.Typography(buy.GetComponentInChildren<Text>(true),27);
                    else PriceButton(buy,offer.currencyType,40);
                    buy.GetComponent<LobbyNeonGraphic>().UseMidnightShopButton(LobbyNeonGraphic.ShopButtonShape.Compact);
                    buy.onClick.AddListener(()=>purchase(offer));buy.interactable=offer.CanBuy&&!busy;buyButtons.Add(buy);cards[offer.offerId]=card;
                }
                if(start==0 && group.Key=="SUPPLY" && entries.Length>4)Row("SupplyDeckGap",68);
            }
        }
        rerollButton.gameObject.SetActive(adInHeader);
        rerollText.text=catalog.adAvailable?$"광고 리롤 {catalog.rerollsRemaining}회":"광고 준비 중";
        rerollButton.interactable=!busy&&catalog.adAvailable&&catalog.rerollsRemaining>0;
        ShowRecoveryRefresh(false);statusText.text="";RefreshMidnightStatus();ApplyMidnightSafeBottom(Mathf.Max(0,midnightSafeBottom));
        lastShopSize=Vector2.zero;
        FitShop();
    }
    private RectTransform Row(string name,float height)
    {
        var row=Rect(name,content);row.gameObject.AddComponent<LayoutElement>().preferredHeight=height;return row;
    }
    private void EnsureHeroArtworkLayer(RectTransform placeholder)
    {
        if(midnightHeroClip==null)
        {
            midnightHeroClip=Rect("MidnightHeroArtworkClip",transform);
            midnightHeroClip.anchorMin=new Vector2(.025f,0);midnightHeroClip.anchorMax=new Vector2(.975f,1);
            midnightHeroClip.offsetMin=new Vector2(0,MidnightLobbyTheme.ContentBottom+Mathf.Max(0,midnightSafeBottom));midnightHeroClip.offsetMax=new Vector2(0,-145);
            midnightHeroClip.gameObject.AddComponent<RectMask2D>();
            midnightHeroClip.SetSiblingIndex(scroll.transform.GetSiblingIndex());
            var group=midnightHeroClip.gameObject.AddComponent<CanvasGroup>();group.interactable=false;group.blocksRaycasts=false;
            var box=Rect("ArtworkBox",midnightHeroClip);
            // Only the illustration beside the headline and the floor below the caption.
            var crystal=MidnightPanelArt.Place(box,"CrystalArtwork","home",1,new Rect(237,99,262,383),0,0,1,1);
            if(crystal.enabled)
                MidnightPanelArt.Place(box,"Floor","home",1,new Rect(13,346,224,136),-224f/262,0,0,136f/383);
            else
            {
                var art=MidnightLobbyTheme.Art(box,"FallbackCrystal",MidnightLobbyTheme.GachaCutoutResource,0,0,1,1);
                art.GetComponent<MidnightArtworkCrop>().enabled=false;art.uvRect=new Rect(0,0,1,1);
                var contain=art.gameObject.AddComponent<AspectRatioFitter>();contain.aspectMode=AspectRatioFitter.AspectMode.FitInParent;contain.aspectRatio=art.texture!=null?(float)art.texture.width/art.texture.height:.75f;
            }
            heroFollower=midnightHeroClip.gameObject.AddComponent<MidnightHeroArtworkFollower>();heroFollower.artworkBox=box;heroFollower.visibility=group;
        }
        heroFollower.Bind(placeholder);
    }
    private static void AccentButton(Button button)
    {
        var frame=button.GetComponent<LobbyNeonGraphic>();if(frame!=null){frame.UseMidnightPrimary();frame.color=Color.white;}
        var label=button.GetComponentInChildren<Text>(true);if(label!=null)label.color=new Color32(2,10,15,255);
    }
    private void RefreshMidnightStatus()
    {
        if(statusText==null||scroll==null)return;
        string message=statusText.text??"";
        if(lastMidnightStatus==message)return;lastMidnightStatus=message;
        bool visible=!string.IsNullOrWhiteSpace(message);
        statusText.gameObject.SetActive(visible);
        var rect=(RectTransform)scroll.transform;rect.offsetMax=new Vector2(rect.offsetMax.x,visible?-450:-350);
    }
    private static void ShopShadow(Text text,float drop)
    {
        var depth=LobbyFinalPresentation.Get<Shadow>(text.gameObject);
        depth.effectColor=new Color(0,.01f,.04f,.79f);
        depth.effectDistance=new Vector2(1,-drop);
    }
    private static void IconShadow(RectTransform icon,float drop)
    {
        var shadow=LobbyFinalPresentation.Get<Shadow>(icon.gameObject);
        shadow.effectColor=new Color32(1,5,17,132);
        shadow.effectDistance=new Vector2(0,-drop);
    }
    // Render at twice the resolution within the same visual bounds. Especially
    // important for Hangul strokes on compact product cards and the sale chip.
    private static void DoubleShopRaster(Text text)
    {
        var rect=text.rectTransform;
        var growth=(rect.anchorMax-rect.anchorMin)*.5f;
        LobbyFinalPresentation.Place(rect,rect.anchorMin.x-growth.x,rect.anchorMin.y-growth.y,
            rect.anchorMax.x+growth.x,rect.anchorMax.y+growth.y);
        rect.localScale=new Vector3(.5f,.5f,1);
        text.alignByGeometry=true;
    }
    private static void ShopCopy(Text text,int size,FontStyle style=FontStyle.Normal)
    {
        DoubleShopRaster(text);
        MidnightLobbyTheme.Typography(text,size*2,style);
        text.resizeTextMinSize=34;
        text.color=new Color32(253,253,255,255);
        ShopShadow(text,6);
    }
    private static void ShopDisplay(Text text,int size,float verticalScale=.5f)
    {
        DoubleShopRaster(text);
        text.rectTransform.localScale=new Vector3(.5f,verticalScale,1);
        MidnightLobbyTheme.DisplayTypography(text,size*2);
        text.resizeTextMinSize=size;
        text.color=new Color32(253,251,250,255);
        ShopShadow(text,size*.18f);
    }
    private void FitShop()
    {
        if(scroll==null||scroll.viewport==null)return;
        var size=scroll.viewport.rect.size;
        if(size==lastShopSize || size.x<=0 || size.y<=0)return;
        // Shorter phones need a little less headroom for the first complete supply row.
        if(gachaLayout!=null)gachaLayout.preferredHeight=Mathf.Clamp(size.y-560,705,806);
        foreach(var price in shopPrices)
        {
            var button=(RectTransform)price.transform.parent;
            var group=button.GetComponent<HorizontalLayoutGroup>();
            var icon=button.Find("CurrencyIcon").GetComponent<LayoutElement>();
            float available=button.rect.width-group.padding.horizontal-group.spacing-icon.preferredWidth;
            if(available<=0)return; // Parent layout has not run yet. Retry next frame.
            price.fontSize=price.resizeTextMaxSize;
            float needed=price.preferredWidth*price.rectTransform.localScale.x;
            if(needed>available)price.fontSize=Mathf.Max(2,Mathf.FloorToInt(price.fontSize*available/needed));
        }
        lastShopSize=size;
    }
    private void PriceButton(Button button,string currency,int fontSize,int pulls=0)
    {
        var label=button.GetComponentInChildren<Text>(true);
        bool gacha=pulls>0;
        MidnightLobbyTheme.Typography(label,fontSize*2,gacha?FontStyle.BoldAndItalic:FontStyle.Bold);
        if(!gacha)ShopShadow(label,5);
        label.color=new Color32(253,253,255,255);
        label.rectTransform.localScale=new Vector3(.5f,gacha?.53f:.5f,1);
        label.alignByGeometry=true;
        label.resizeTextForBestFit=false;
        label.horizontalOverflow=HorizontalWrapMode.Overflow;
        // The 2x raster is taller than a compact price control before the local
        // scale is applied. Do not discard its only line in the text generator.
        label.verticalOverflow=VerticalWrapMode.Overflow;
        shopPrices.Add(label);
        // Keep the currency and actual price centered as one group, including short amounts.
        var group=button.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.childAlignment=TextAnchor.MiddleCenter;group.spacing=gacha?6:4;
        group.childScaleWidth=group.childScaleHeight=true;
        group.childForceExpandWidth=false;group.childControlWidth=true;group.childControlHeight=true;
        int inset=gacha?22:9;group.padding=new RectOffset(inset,inset,0,0);
        var icon=Rect("CurrencyIcon",button.transform);icon.SetAsFirstSibling();
        var size=icon.gameObject.AddComponent<LayoutElement>();size.minWidth=size.preferredWidth=gacha?110:60;
        var image=MidnightIconAtlas.Place(icon,currency=="GOLD"?MidnightIconAtlas.Icon.Coin:MidnightIconAtlas.Icon.Diamond);
        IconShadow(image.rectTransform,gacha?5:3);
    }
}
