using UnityEngine;
using UnityEngine.UI;

public sealed class MythicBreedingUiView : MonoBehaviour
{
    public CanvasGroup inputCanvasGroup;
    public Button backButton;
    public Button combinationButton;
    public Button primaryActionButton;
    public Button accelerateButton;
    public Button instantButton;
    public Text parentSelectionText;
    public Text statusText;
    public Transform slotRoot;
    public Transform candidateRoot;
    public Button slotButtonTemplate;
    public Button candidateButtonTemplate;
    public GameObject combinationPanel;
    public Button combinationCloseButton;
    public Text combinationText;
    private Canvas presentationCanvas;
    private GridLayoutGroup candidateGrid;
    private float fittedHeight;
    private void FitBreedingArea()
    {
        float height=((RectTransform)transform).rect.height;
        var pods=transform.Find("BreedingPods");
        var scroll=candidateRoot.GetComponentInParent<ScrollRect>();
        if(pods==null||scroll==null)return;
        fittedHeight=height;
        float lift=Mathf.Clamp(462f/Mathf.Max(1,height)-.256f,0,.116f);
        LobbyFinalPresentation.Place((RectTransform)pods,.022f,.518f+lift,.978f,.835f);
        MidnightSecondaryPresentation.Place(parentSelectionText,.045f,.463f+lift,.955f,.515f+lift);
        MidnightSecondaryPresentation.Place(scroll,.035f,.20f,.965f,.456f+lift);
    }
    private void LateUpdate()
    {
        if(!MidnightLobbyTheme.Enabled)return;
        MidnightSecondaryPresentation.FitOverlay((RectTransform)transform,ref presentationCanvas,24,160);
        if(!Mathf.Approximately(((RectTransform)transform).rect.height,fittedHeight))FitBreedingArea();
        FitCandidateGrid(candidateGrid);
    }
    public static void FitCandidateGrid(GridLayoutGroup grid)
    {
        if(grid==null)return;
        float width=((RectTransform)grid.transform).rect.width;
        if(width<=0)return;
        int cols=grid.constraint==GridLayoutGroup.Constraint.FixedColumnCount&&grid.constraintCount==2?2:4;
        float available=width-grid.padding.horizontal-grid.spacing.x*(cols-1);
        var size=new Vector2(Mathf.Clamp(Mathf.Floor(available/cols),1,cols==2?485:220),cols==2?385:145);
        if(grid.cellSize!=size)grid.cellSize=size;
    }
    private void OnEnable(){if(MidnightLobbyTheme.Enabled)ApplyMidnightPresentation();}
    public void ApplyMidnightPresentation()
    {
        MidnightSecondaryPresentation.Panel(gameObject,true);
        var sky=MidnightLobbyTheme.Art(transform,"BreedingSky",MidnightLobbyTheme.BackgroundResource,0,0,1,1);
        sky.transform.SetSiblingIndex(2);
        var rect=(RectTransform)transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        MidnightSecondaryPresentation.FitOverlay(rect,ref presentationCanvas,24,160);
        var header=backButton.transform.parent;
        MidnightSecondaryPresentation.Panel(header.gameObject);
        MidnightSecondaryPresentation.Place(header,0,.928f,1,1);
        MidnightSecondaryPresentation.Place(backButton,.015f,.09f,.124f,.91f);
        var title=header.Find("Title")?.GetComponent<Text>();
        MidnightSecondaryPresentation.Text(title,77,true);MidnightSecondaryPresentation.Place(title,.15f,.06f,.89f,.94f);
        if(title!=null)title.alignment=TextAnchor.MiddleLeft;
        MidnightSecondaryPresentation.Place(slotRoot,.035f,.842f,.965f,.918f);
        var pods=LobbyFinalPresentation.Child(transform,"BreedingPods");
        MidnightPanelArt.Place(pods,"Link","growth",2,new Rect(211,253,90,208),.398f,.19f,.602f,.9f);
        for(int i=0;i<2;i++)
        {
            float x=i==0?.015f:.60f;
            var pod=LobbyFinalPresentation.Child(pods,"Pod"+i);
            LobbyFinalPresentation.Place(pod,x,0,x+.385f,1);
            MidnightPanelArt.Place(pod,"Glass","growth",2,new Rect(40,302,170,9),.025f,.30f,.975f,.745f);
            MidnightPanelArt.Place(pod,"Canopy","growth",2,new Rect(40,218,170,89),.025f,.733f,.975f,1);
            MidnightPanelArt.Place(pod,"Deck","growth",2,new Rect(41,451,168,30),.025f,.205f,.975f,.31f);
            var body=LobbyFinalPresentation.Child(pod,"Unit");
            LobbyFinalPresentation.Place(body,.11f,.24f,.89f,.775f);
            var image=LobbyFinalPresentation.Get<Image>(body.gameObject);image.preserveAspect=true;image.raycastTarget=false;
            image.enabled=image.sprite!=null;
            var caption=LobbyFinalPresentation.TextChild(pod,"Name","선택 대기",28);
            LobbyFinalPresentation.Place(caption.rectTransform,.035f,.01f,.965f,.19f);
            caption.raycastTarget=false;
        }
        FitBreedingArea();
        MidnightSecondaryPresentation.Text(parentSelectionText,28);
        parentSelectionText.alignment=TextAnchor.MiddleCenter;
        var scroll=candidateRoot.GetComponentInParent<ScrollRect>();
        if(scroll!=null)
        {
            var frame=scroll.transform.Find("LobbyNeonFrame");
            if(frame!=null)frame.GetComponent<LobbyNeonGraphic>()?.UseMidnightAccent(new Color32(5,16,37,255));
        }
        candidateGrid=candidateRoot.GetComponent<GridLayoutGroup>();
        if(candidateGrid!=null)
        {
            candidateGrid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            candidateGrid.constraintCount=4;candidateGrid.spacing=new Vector2(14,14);
            FitCandidateGrid(candidateGrid);
        }
        var action=primaryActionButton.transform.parent;
        MidnightSecondaryPresentation.Panel(action.gameObject,true);
        MidnightSecondaryPresentation.Place(action,0,0,1,.20f);
        MidnightSecondaryPresentation.Place(primaryActionButton,.083f,.39f,.917f,.8f);
        MidnightSecondaryPresentation.Place(accelerateButton,.035f,.39f,.49f,.8f);
        MidnightSecondaryPresentation.Place(instantButton,.51f,.39f,.965f,.8f);
        MidnightSecondaryPresentation.Place(statusText,.04f,.81f,.96f,.997f);MidnightSecondaryPresentation.Text(statusText,26);
        combinationButton.transform.SetParent(action,false);
        MidnightSecondaryPresentation.Place(combinationButton,.215f,.035f,.785f,.345f);
        foreach(var button in new[]{backButton,combinationButton,combinationCloseButton,accelerateButton,instantButton})MidnightSecondaryPresentation.Button(button);
        var back=backButton.GetComponentInChildren<Text>(true);if(back!=null){back.text="‹";MidnightLobbyTheme.Typography(back,65);}
        MidnightSecondaryPresentation.Button(primaryActionButton,true);
        MidnightLobbyTheme.DisplayTypography(primaryActionButton.GetComponentInChildren<Text>(true),79);
        MidnightSecondaryPresentation.Button(slotButtonTemplate);
        MidnightSecondaryPresentation.Button(candidateButtonTemplate);
        combinationPanel.transform.SetAsLastSibling();
        MidnightSecondaryPresentation.Panel(combinationPanel,true);
        var tableTitle=combinationPanel.transform.Find("Title")?.GetComponent<Text>();
        MidnightSecondaryPresentation.Text(tableTitle,52,true);
        MidnightSecondaryPresentation.Place(tableTitle,.04f,.88f,.76f,.98f);
        MidnightSecondaryPresentation.Place(combinationCloseButton,.79f,.90f,.96f,.97f);
        var tableScroll=combinationText.GetComponentInParent<ScrollRect>(true);
        if(tableScroll!=null)MidnightSecondaryPresentation.Place(tableScroll,.035f,.035f,.965f,.86f);
        MidnightSecondaryPresentation.Text(combinationText,27);
        combinationText.horizontalOverflow=HorizontalWrapMode.Wrap;
    }
    public void StyleSelection(Button button,bool selected)
    {
        MidnightSecondaryPresentation.Button(button);
        if(button.targetGraphic is LobbyNeonGraphic frame)
            frame.SetHomeSurface(selected?LobbyNeonGraphic.HomeFinish.Selected:LobbyNeonGraphic.HomeFinish.Steel);
        var text=button.GetComponentInChildren<Text>(true);if(text!=null)text.color=selected?MidnightLobbyTheme.Accent:MidnightLobbyTheme.Ink;
    }

    private static Sprite Portrait(MythicBreedingCandidateDto unit)=>
        LobbyUnitPortraitCatalog.ForDisplay(unit.alienId,"MYTHIC",Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath));

    public void StyleCandidate(Button button,MythicBreedingCandidateDto candidate,bool selected)
    {
        StyleSelection(button,selected);
        var sprite=Portrait(candidate);if(sprite==null)return;
        var root=LobbyFinalPresentation.Child(button.transform,"CandidatePortrait");
        LobbyFinalPresentation.Place(root,.04f,.24f,.96f,.96f);
        var image=LobbyFinalPresentation.Get<Image>(root.gameObject);
        image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;
        var caption=button.GetComponentInChildren<Text>(true);
        LobbyFinalPresentation.Place(caption.rectTransform,.045f,.03f,.955f,.24f);
        caption.text=$"{candidate.name} Lv.{candidate.level}"+(selected?"  ✓":"");
        MidnightLobbyTheme.Typography(caption,32);caption.resizeTextMinSize=13;
    }

    public void ShowParents(MythicBreedingCandidateDto[] candidates,System.Collections.Generic.List<long> picked)
    {
        var pods=transform.Find("BreedingPods");if(pods==null)return;
        if(candidateGrid!=null)
        {
            candidateGrid.constraintCount=candidates!=null&&candidates.Length<=2?2:4;
            FitCandidateGrid(candidateGrid);
        }
        for(int i=0;i<2;i++)
        {
            var pod=pods.Find("Pod"+i);
            var selected=i<picked.Count&&candidates!=null?System.Array.Find(candidates,c=>c!=null&&c.userAlienId==picked[i]):null;
            var image=pod.Find("Unit").GetComponent<Image>();
            image.sprite=selected==null?null:Portrait(selected);image.enabled=image.sprite!=null;
            pod.Find("Name").GetComponent<Text>().text=selected==null?"선택 대기":selected.name;
        }
        if(picked.Count!=0)parentSelectionText.text=$"부모 선택 {picked.Count} / 2";
    }
}
