using UnityEngine;
using UnityEngine.UI;

/// <summary>Presentation only. Never changes transactions, listeners, selection, or availability.</summary>
public static class MidnightSecondaryPresentation
{
    public static readonly Color Navy = new Color(.045f,.07f,.12f,1f);
    public static float SafeBottom(Component view)
    {
        var canvas=view.GetComponentInParent<Canvas>();
        return Application.isPlaying?Screen.safeArea.yMin/Mathf.Max(.01f,canvas==null?1:canvas.scaleFactor):0;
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
