using UnityEngine;
using UnityEngine.UI;

/// <summary>Insets in reference-canvas units. Only foreground content is inset.</summary>
public readonly struct MidnightSafeInsets
{
    public readonly float Left, Bottom, Right, Top;
    public MidnightSafeInsets(Rect safe, float width, float height, float scale)
    {
        this=default;
        if(!(scale>0 && safe.width>0 && safe.height>0 && width>0 && height>0))return;
        // A stale rectangle can be reported for one frame during a resolution change.
        if(safe.xMin<0 || safe.yMin<0 || safe.xMax>width || safe.yMax>height)return;
        Left=safe.xMin/scale; Bottom=safe.yMin/scale;
        Right=(width-safe.xMax)/scale; Top=(height-safe.yMax)/scale;
    }
    public static MidnightSafeInsets Read(Canvas canvas) =>
        !Application.isPlaying || canvas==null || canvas.renderMode==RenderMode.WorldSpace
            ? default : new MidnightSafeInsets(Screen.safeArea,Screen.width,Screen.height,canvas.scaleFactor);

    // Apply relative to authored bounds, never to the previous frame's safe offsets.
    public void Fit(RectTransform rect, Vector2 originalMin, Vector2 originalMax)
    {
        if(rect==null)return;
        var min=originalMin+new Vector2(Left,Bottom);
        var max=originalMax-new Vector2(Right,Top);
        if((rect.offsetMin-min).sqrMagnitude>.0001f)rect.offsetMin=min;
        if((rect.offsetMax-max).sqrMagnitude>.0001f)rect.offsetMax=max;
    }
}

/// <summary>Presentation only. Never changes transactions, listeners, selection, or availability.</summary>
public static class MidnightSecondaryPresentation
{
    public static readonly Color Navy = new Color(.045f,.07f,.12f,1f);
    public static void FitOverlay(RectTransform root,ref Canvas canvas,float bottom,float top)
    {
        if(canvas==null)canvas=root.GetComponentInParent<Canvas>();
        MidnightSafeInsets.Read(canvas).Fit(root,new Vector2(0,bottom),new Vector2(0,-top));
    }
    public static void Panel(GameObject owner, bool opaque = false)
    {
        if(owner==null)return;
        var frame=LobbyFinalPresentation.Frame(owner);frame.UseMidnightStyle();
        if(opaque)
        {
            frame.UseMidnightAccent(Navy);
            // A GameObject may already own a LobbyNeonGraphic (Graphic is exclusive).
            // Keep the opaque hit-blocking backdrop on its own child, behind the frame/content.
            var backdrop=LobbyFinalPresentation.Child(owner.transform,"MidnightOpaqueBackdrop");
            LobbyFinalPresentation.Place(backdrop,0,0,1,1);backdrop.SetAsFirstSibling();
            var image=LobbyFinalPresentation.Get<Image>(backdrop.gameObject);image.enabled=true;image.sprite=null;
            image.type=Image.Type.Simple;image.color=Navy;image.raycastTarget=true;
            var existing=owner.GetComponent<Graphic>();if(existing!=null)existing.color=Color.clear;
        }
    }
    public static void Button(Button button, bool primary=false, bool purple=false)
    {
        if(button==null)return;
        var frame=button.GetComponent<LobbyNeonGraphic>();
        if(frame==null)frame=LobbyFinalPresentation.Frame(button.gameObject);
        frame.Configure(LobbyNeonGraphic.FrameStyle.Button);frame.UseMidnightButtonGloss();
        if(primary)frame.UseMidnightPrimary();
        else if(purple)frame.UseMidnightAccent(new Color(.23f,.15f,.34f,1f));
        button.targetGraphic=frame;
        var label=button.GetComponentInChildren<Text>(true);
        if(label!=null)
        {
            MidnightLobbyTheme.Typography(label,primary?42:32);
            label.color=primary?new Color(.025f,.07f,.12f):MidnightLobbyTheme.Ink;
            label.raycastTarget=false;
        }
    }
    public static void Text(Text text,int size=30,bool title=false)
    {
        if(text==null)return;
        if(title)MidnightLobbyTheme.DisplayTypography(text,size);
        else MidnightLobbyTheme.Typography(text,size);
        text.color=MidnightLobbyTheme.Ink;text.raycastTarget=false;
    }
    public static void Place(Component component,float x0,float y0,float x1,float y1)
    {if(component!=null)LobbyFinalPresentation.Place((RectTransform)component.transform,x0,y0,x1,y1);}

    public static void Detail(AlienDetailController view)
    {
        UpgradeLabPresentation.Apply(view);
    }
}
