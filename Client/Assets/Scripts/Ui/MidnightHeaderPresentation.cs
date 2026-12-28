using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Runtime-only compact status row. Reuses bound texts/buttons; never owns account values.</summary>
public static class MidnightHeaderPresentation
{
    public const float PlusSize=44f;
    public const float PlusHitWidth=68f;
    public const float PlusHitHeight=88f;
    public static void Apply(LobbyManager lobby)
    {
        if(lobby==null||lobby.text_UserName==null)return;
        var canvas=lobby.text_UserName.GetComponentInParent<Canvas>();
        var bar=canvas!=null?canvas.transform.Find("tab_bar"):null;if(bar==null)return;
        var profile=bar.Find("LobbyProfileStatus") as RectTransform;
        if(profile!=null)
        {
            HideFrame(profile);LobbyFinalPresentation.Place(profile,.025f,.04f,.35f,.96f);
            var avatar=LobbyFinalPresentation.Child(profile,"MidnightAvatar");
            avatar.anchorMin=avatar.anchorMax=new Vector2(0,.5f);avatar.pivot=new Vector2(0,.5f);avatar.sizeDelta=new Vector2(96,96);avatar.anchoredPosition=Vector2.zero;
            MidnightIconAtlas.Place(avatar,MidnightIconAtlas.Icon.Avatar);
            lobby.text_UserName.transform.SetParent(profile,false);
            LobbyFinalPresentation.Place(lobby.text_UserName.rectTransform,.255f,.48f,.98f,.94f);TextStyle(lobby.text_UserName,28,18,TextAlignmentOptions.MidlineLeft);
            if(lobby.text_UserLevel!=null)
            {
                Transform old=lobby.text_UserLevel.transform.parent;
                lobby.text_UserLevel.transform.SetParent(profile,false);
                if(old!=profile)old.gameObject.SetActive(false);
                LobbyFinalPresentation.Place(lobby.text_UserLevel.rectTransform,.335f,.08f,.98f,.48f);TextStyle(lobby.text_UserLevel,23,17,TextAlignmentOptions.MidlineLeft);
                var prefix=LobbyFinalPresentation.TextChild(profile,"MidnightLevelPrefix","Lv.",23);
                LobbyFinalPresentation.Place(prefix.rectTransform,.255f,.08f,.335f,.48f);prefix.color=MidnightLobbyTheme.Muted;prefix.alignment=TextAnchor.MiddleLeft;
            }
            // Lobby DTO has no XP fields. Preserve the existing object/value/listeners but do
            // not present the authored 75/500 or slider fraction as live account data.
            var slider=profile.GetComponentInChildren<Slider>(true);if(slider!=null)slider.gameObject.SetActive(false);
            var experience=profile.GetComponent<MidnightExperiencePlaceholder>();
            if(experience==null)experience=profile.gameObject.AddComponent<MidnightExperiencePlaceholder>();
            experience.Bind(lobby.text_UserLevel);
        }
        TMP_Text[] values={lobby.text_Heart,lobby.text_Gold,lobby.text_Diamond};
        string[] icons={"Heart","Coin","Gem"};
        for(int i=0;i<values.Length;i++)
        {
            var value=values[i];if(value==null)continue;
            var panel=value.transform.parent as RectTransform;if(panel==null)continue;
            HideFrame(panel);float left=.365f+i*.208f;
            LobbyFinalPresentation.Place(panel,left,.20f,left+.202f,.80f);
            var icon=panel.Find(icons[i]) as RectTransform;
            if(icon!=null)
            {
                var oldImage=icon.GetComponent<Image>();if(oldImage!=null)oldImage.enabled=false;
                icon.anchorMin=icon.anchorMax=new Vector2(0,.5f);icon.pivot=new Vector2(0,.5f);icon.anchoredPosition=new Vector2(-7,0);icon.sizeDelta=new Vector2(62,62);
                MidnightIconAtlas.Place(icon,(MidnightIconAtlas.Icon)i);
            }
            var r=value.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            TextStyle(value,30,13,TextAlignmentOptions.MidlineRight);
            var plus=panel.Find("Plus Button") as RectTransform;if(plus==null)continue;
            var aspect=plus.GetComponent<AspectRatioFitter>();if(aspect!=null)aspect.enabled=false;
            plus.anchorMin=plus.anchorMax=new Vector2(1,.5f);plus.pivot=new Vector2(1,.5f);plus.sizeDelta=new Vector2(PlusSize,PlusHitHeight);plus.anchoredPosition=Vector2.zero;
            var frame=LobbyFinalPresentation.Frame(plus.gameObject);frame.UseMidnightStyle();
            var visual=(RectTransform)frame.transform;visual.anchorMin=visual.anchorMax=visual.pivot=new Vector2(.5f,.5f);visual.sizeDelta=new Vector2(PlusSize,PlusSize);visual.anchoredPosition=Vector2.zero;
            frame.Configure(LobbyNeonGraphic.FrameStyle.Panel);frame.raycastTarget=false;
            frame.UseMidnightButtonGloss();
            var hit=LobbyFinalPresentation.Get<Image>(plus.gameObject);hit.enabled=true;hit.color=Color.clear;hit.raycastTarget=true;
            var button=plus.GetComponent<Button>();if(button!=null)button.targetGraphic=frame;
            MidnightLobbyPresentation.StyleCurrencyPlus(plus);
        }
        FitWallet(lobby);
    }
    public static void SetHome(LobbyManager lobby,RectTransform bar,bool home)
    {
        if(bar.Find("LobbyProfileStatus") is RectTransform profile)
        {
            if(home) LobbyFinalPresentation.Place(profile,.012f,.21f,.35f,.99f);
            else LobbyFinalPresentation.Place(profile,.025f,.04f,.35f,.96f);
            if(profile.Find("MidnightAvatar") is RectTransform avatar)
                avatar.sizeDelta=Vector2.one*(home?108:96);
            if(lobby.text_UserName!=null)
            {
                lobby.text_UserName.fontSizeMax=home?37:28;
                LobbyFinalPresentation.Place(lobby.text_UserName.rectTransform,home?.33f:.255f,.48f,.98f,.94f);
            }
            if(lobby.text_UserLevel!=null)
            {
                lobby.text_UserLevel.fontSizeMax=home?30:23;
                LobbyFinalPresentation.Place(lobby.text_UserLevel.rectTransform,home?.44f:.335f,.08f,.98f,.48f);
            }
            if(profile.Find("MidnightLevelPrefix") is RectTransform prefix)
            {
                LobbyFinalPresentation.Place(prefix,home?.33f:.255f,.08f,home?.44f:.335f,.48f);
                var prefixText=prefix.GetComponent<Text>();
                prefixText.resizeTextMaxSize=prefixText.fontSize=home?29:23;
            }
            var experience=profile.GetComponent<MidnightExperiencePlaceholder>();
            if(experience!=null)experience.SetHome(home);
        }
        TMP_Text[] values={lobby.text_Heart,lobby.text_Gold,lobby.text_Diamond};
        for(int i=0;i<values.Length;i++)
        {
            var value=values[i];
            if(value==null || !(value.transform.parent is RectTransform panel))continue;
            float left=.365f+i*.208f;
            if(home) LobbyFinalPresentation.Place(panel,i==0?.356f:i==1?.55f:.787f,.32f,i==0?.54f:i==1?.77f:.985f,.92f);
            else LobbyFinalPresentation.Place(panel,left,.20f,left+.202f,.80f);
            value.fontSizeMax=home?35:30;
            value.fontSizeMin=home?10:13;
            value.alignment=home?TextAlignmentOptions.Midline:TextAlignmentOptions.MidlineRight;
            var plus=panel.Find("Plus Button");
            if(plus==null)continue;
            var frame=plus.Find("LobbyNeonFrame")?.GetComponent<LobbyNeonGraphic>();
            if(frame!=null)frame.SetHomeSurface(home?LobbyNeonGraphic.HomeFinish.Wallet:LobbyNeonGraphic.HomeFinish.None);
            var label=plus.Find("NeonPlusLabel")?.GetComponent<Text>()??plus.GetComponentInChildren<Text>(true);
            if(label!=null)label.resizeTextMaxSize=label.fontSize=home?33:22;
        }
        FitWallet(lobby,home);
    }
    public static void FitWallet(LobbyManager lobby,bool home=false)
    {
        FitCurrency(lobby.text_Heart,"Heart",home);
        FitCurrency(lobby.text_Gold,"Coin",home);
        FitCurrency(lobby.text_Diamond,"Gem",home);
    }
    private static void FitCurrency(TMP_Text value,string iconName,bool home)
    {
        if(value==null || !(value.transform.parent is RectTransform panel))return;
        float width=panel.rect.width;
        float hitWidth=home?Mathf.Clamp(width*.32f,PlusSize,56):Mathf.Clamp(width*.31f,PlusSize,PlusHitWidth);
        float iconWidth=home?Mathf.Clamp(width*.26f,34,51):Mathf.Clamp(width*.205f,32,47);
        // Reserve enough room for a grouped nine-digit amount on very narrow screens.
        if(home)iconWidth=Mathf.Min(iconWidth,Mathf.Max(29,width-hitWidth-5-76));
        var icon=panel.Find(iconName) as RectTransform;
        if(icon!=null)
        {
            // The atlas has transparent margins. Keep the visible glyph inside its own column.
            icon.sizeDelta=Vector2.one*(iconWidth*1.24f);
            icon.anchoredPosition=new Vector2(-iconWidth*.12f,0);
        }
        var plus=panel.Find("Plus Button") as RectTransform;
        if(plus!=null)plus.sizeDelta=new Vector2(hitWidth,PlusHitHeight);
        // Compute both values directly; successive offset assignments accumulate
        // sub-pixel roundoff when switching between the two profiles repeatedly.
        var rect=value.rectTransform;
        float reserved=iconWidth+hitWidth+5;
        rect.sizeDelta=new Vector2(-reserved,0);
        rect.anchoredPosition=new Vector2(iconWidth-reserved*rect.pivot.x,0);
    }
    private static void TextStyle(TMP_Text text,float max,float min,TextAlignmentOptions alignment)
    {
        text.color=MidnightLobbyTheme.Ink;text.alignment=alignment;text.enableAutoSizing=true;text.fontSizeMax=max;text.fontSizeMin=min;
        text.textWrappingMode=TextWrappingModes.NoWrap;text.overflowMode=TextOverflowModes.Ellipsis;text.raycastTarget=false;
    }
    private static void HideFrame(Transform root)
    {
        var graphic=root.GetComponent<LobbyNeonGraphic>();if(graphic!=null)graphic.enabled=false;
        var image=root.GetComponent<Image>();if(image!=null)image.enabled=false;
        var frame=root.Find("LobbyNeonFrame");if(frame!=null)frame.gameObject.SetActive(false);
    }
}
