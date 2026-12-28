using UnityEngine;
using UnityEngine.UI;

/// <summary>Decoration only. Source pixels use the upper left of a 512x1024 panel.</summary>
public static class MidnightPanelArt
{
    public static RawImage Place(Transform parent,string name,string sheet,int column,Rect source,float x0,float y0,float x1,float y1)
    {
        if(column<0||column>2||source.xMin<0||source.yMin<0||source.xMax>512||source.yMax>1024||source.width<=0||source.height<=0)
            throw new System.ArgumentOutOfRangeException(nameof(source));
        var rect=LobbyFinalPresentation.Child(parent,name);
        LobbyFinalPresentation.Place(rect,x0,y0,x1,y1);
        var image=LobbyFinalPresentation.Get<MidnightPanelImage>(rect.gameObject);
        image.raycastTarget=false;
        image.texture=Resources.Load<Texture2D>("Lobby/Midnight/PanelArt/"+sheet);
        image.enabled=image.texture!=null;
        if(!image.enabled)Debug.LogWarning("Missing Midnight art: "+sheet);
        image.uvRect=new Rect((512*column+source.x)/1536f,1-source.yMax/1024f,source.width/1536f,source.height/1024f);
        return image;
    }
}

/// <summary>Opt-in runtime presentation. No serialized asset, account or gameplay state is changed.</summary>
public static class MidnightLobbyTheme
{
    public const string PreferenceKey = "mydefense.ui.midnight.enabled";
    public const string BackgroundResource = "Lobby/Midnight/observatory-background";
    public const string GachaResource = "Lobby/Midnight/gacha-prism";
    public const string PlanetResource = "Lobby/Midnight/neptune-observatory";
    public const string MainResource = "Lobby/Midnight/main-observatory-v4";
    public const string GachaCutoutResource = "Lobby/Midnight/gacha-prism-cutout-v5";
    public const string DisplayFontResource = "Lobby/Midnight/Fonts/BlackHanSans-Regular";
    public const float NavigationHeight=225f;
    public const float ContentBottom=245f;
    private static Font displayFont;
    public static readonly Color Ink = new Color(.93f,.96f,1f);
    public static readonly Color Muted = new Color(.58f,.66f,.78f);
    public static readonly Color Accent = new Color(.30f,.88f,.97f);
    public static readonly Color Surface = new Color(.075f,.105f,.17f,.96f);
    private static bool? sessionEnabled;
    private static Canvas lobbyCanvas;
    public static bool Enabled
    {
        get
        {
            if(!Application.isPlaying)return false;
            if(!sessionEnabled.HasValue)sessionEnabled=PlayerPrefs.GetInt(PreferenceKey,1)!=0;
            return sessionEnabled.Value;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() { sessionEnabled = null;lobbyCanvas=null; }
    public static void RegisterCanvas(Canvas canvas) { lobbyCanvas=canvas; }
    public static bool IsPresentationTarget(Transform target) => Enabled&&lobbyCanvas!=null&&target.IsChildOf(lobbyCanvas.transform)&&!IsProtectedProfile(target);
    public static Sprite CurrencySprite(string name)
    {
        if(lobbyCanvas==null)return null;
        var bar=lobbyCanvas.transform.Find("tab_bar");if(bar==null)return null;
        foreach(var image in bar.GetComponentsInChildren<Image>(true))if(image.name==name&&image.sprite!=null)return image.sprite;
        return null;
    }
    public static void Typography(Text text,int size,FontStyle style=FontStyle.Bold)
    {
        if(text==null)return;text.fontSize=size;text.resizeTextForBestFit=true;
        text.resizeTextMinSize=Mathf.Max(22,size-8);text.resizeTextMaxSize=size;text.fontStyle=style;
    }
    public static void DisplayTypography(Text text,int size,bool italic=true)
    {
        if(text==null)return;
        if(displayFont==null)displayFont=Resources.Load<Font>(DisplayFontResource);
        if(displayFont!=null)text.font=displayFont;
        Typography(text,size,italic?FontStyle.Italic:FontStyle.Normal);
    }

    public static void SelectForNextSession(bool enabled)
    {
        PlayerPrefs.SetInt(PreferenceKey,enabled?1:0);
        PlayerPrefs.Save();
    }

    public static bool IsProtectedProfile(Transform target)
    {
        // Generic popup/frame passes must skip authored profile children. The explicit compact
        // header presentation now owns their style; this is not a profile-immutability policy.
        for(var node=target;node!=null;node=node.parent)
            if(node.name=="LobbyProfileStatus") return true;
        return false;
    }

    public static RawImage Art(Transform parent,string name,string resource,float x0,float y0,float x1,float y1)
    {
        var rect=LobbyFinalPresentation.Child(parent,name);
        LobbyFinalPresentation.Place(rect,x0,y0,x1,y1);
        var image=LobbyFinalPresentation.Get<RawImage>(rect.gameObject);
        image.texture=Resources.Load<Texture2D>(resource);
        image.color=image.texture!=null?Color.white:new Color(.025f,.04f,.085f,1f);
        image.raycastTarget=false;
        var crop=LobbyFinalPresentation.Get<MidnightArtworkCrop>(rect.gameObject);
        crop.Refresh();
        return image;
    }

    public static void Frame(GameObject owner)
    {
        var frame=owner.GetComponent<LobbyNeonGraphic>();
        if(frame!=null&&!IsProtectedProfile(owner.transform)) frame.UseMidnightStyle();
    }

    public static void StyleCard(UnitCardUI card)
    {
        if(card==null)return;
        if(card.neonFrame!=null)card.neonFrame.UseMidnightAccent(card.neonFrame.IsOwned?new Color(.085f,.125f,.20f,.97f):new Color(.045f,.065f,.105f,.97f));
        Place(card.text_Grade,.07f,.88f,.73f,.98f,23,TextAnchor.MiddleLeft);
        if(card.text_Grade!=null)
        {
            var label=card.text_Grade;
            label.color=Color.white;label.fontStyle=FontStyle.BoldAndItalic;
            switch(label.text)
            {
                case "NORMAL":label.text="일반";break;
                case "EPIC":label.text="에픽";break;
                case "UNIQUE":label.text="유니크";break;
                case "LEGEND":case "LEGENDARY":label.text="레전더리";break;
                case "MYTHIC":label.text="신화";break;
            }
        }
        Place(card.text_Name,.04f,.15f,.96f,.29f,28,TextAnchor.MiddleCenter);
        if(card.text_Name!=null)card.text_Name.resizeTextMinSize=17;
        float split=card.text_Pieces!=null&&card.text_Pieces.text.Length>6?.39f:.51f;
        Place(card.text_Level,.07f,.025f,split-.02f,.14f,25,TextAnchor.MiddleLeft);
        Place(card.text_Pieces,split+.02f,.025f,.94f,.14f,25,TextAnchor.MiddleCenter);
        if(card.text_Level!=null)card.text_Level.resizeTextMinSize=16;
        if(card.text_Pieces!=null)card.text_Pieces.resizeTextMinSize=14;
        var countPlate=LobbyFinalPresentation.Child(card.transform,"MidnightQuantityPlate");
        LobbyFinalPresentation.Place(countPlate,split,.028f,.95f,.13f);
        var plate=LobbyFinalPresentation.Get<Image>(countPlate.gameObject);plate.color=new Color(.36f,.44f,.56f,.30f);plate.raycastTarget=false;
        countPlate.SetAsLastSibling();if(card.text_Pieces!=null)card.text_Pieces.transform.SetAsLastSibling();
        var well=card.transform.Find("PortraitWell") as RectTransform;
        if(well!=null)
        {
            LobbyFinalPresentation.Place(well,.06f,.30f,.94f,.88f);
            foreach(var frame in well.GetComponentsInChildren<LobbyNeonGraphic>(true))frame.enabled=false;
        }
        if(card.portraitImage!=null) { card.portraitImage.preserveAspect=true;card.portraitImage.raycastTarget=false; }
        if(card.ownershipStatusText!=null)card.ownershipStatusText.gameObject.SetActive(false);
    }

    private static void Place(Text text,float x0,float y0,float x1,float y1,int size,TextAnchor alignment)
    {
        if(text==null)return;
        LobbyFinalPresentation.Place(text.rectTransform,x0,y0,x1,y1);
        Typography(text,size);
        text.alignment=alignment;text.raycastTarget=false;
    }
}
