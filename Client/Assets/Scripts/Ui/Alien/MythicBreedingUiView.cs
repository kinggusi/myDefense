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
    private void LateUpdate()
    {
        if(!MidnightLobbyTheme.Enabled)return;
        MidnightSecondaryPresentation.FitOverlay((RectTransform)transform,ref presentationCanvas,24,160);
        FitCandidateGrid(candidateGrid);
    }
    public static void FitCandidateGrid(GridLayoutGroup grid)
    {
        if(grid==null)return;
        float width=((RectTransform)grid.transform).rect.width;
        if(width<=0)return;
        float available=width-grid.padding.horizontal-grid.spacing.x*3;
        var size=new Vector2(Mathf.Clamp(Mathf.Floor(available/4f),1,220),145);
        if(grid.cellSize!=size)grid.cellSize=size;
    }
    private void OnEnable(){if(MidnightLobbyTheme.Enabled)ApplyMidnightPresentation();}
    public void ApplyMidnightPresentation()
    {
        MidnightSecondaryPresentation.Panel(gameObject,true);
        var rect=(RectTransform)transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        MidnightSecondaryPresentation.FitOverlay(rect,ref presentationCanvas,24,160);
        var header=backButton.transform.parent;
        MidnightSecondaryPresentation.Panel(header.gameObject);
        MidnightSecondaryPresentation.Place(header,0,.86f,1,1);
        MidnightSecondaryPresentation.Place(backButton,.025f,.37f,.19f,.84f);
        MidnightSecondaryPresentation.Place(combinationButton,.76f,.37f,.975f,.84f);
        var title=header.Find("Title")?.GetComponent<Text>();
        MidnightSecondaryPresentation.Text(title,62,true);MidnightSecondaryPresentation.Place(title,.21f,.27f,.74f,.93f);
        MidnightSecondaryPresentation.Place(slotRoot,.035f,.70f,.965f,.85f);
        MidnightSecondaryPresentation.Place(parentSelectionText,.045f,.635f,.955f,.695f);
        MidnightSecondaryPresentation.Text(parentSelectionText,28);
        var scroll=candidateRoot.GetComponentInParent<ScrollRect>();
        if(scroll!=null)MidnightSecondaryPresentation.Place(scroll,.035f,.22f,.965f,.625f);
        candidateGrid=candidateRoot.GetComponent<GridLayoutGroup>();
        if(candidateGrid!=null)
        {
            candidateGrid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            candidateGrid.constraintCount=4;candidateGrid.spacing=new Vector2(14,14);
            FitCandidateGrid(candidateGrid);
        }
        var action=primaryActionButton.transform.parent;
        MidnightSecondaryPresentation.Panel(action.gameObject,true);
        MidnightSecondaryPresentation.Place(action,0,0,1,.21f);
        MidnightSecondaryPresentation.Place(primaryActionButton,.17f,.43f,.83f,.90f);
        MidnightSecondaryPresentation.Place(accelerateButton,.035f,.43f,.49f,.90f);
        MidnightSecondaryPresentation.Place(instantButton,.51f,.43f,.965f,.90f);
        MidnightSecondaryPresentation.Place(statusText,.04f,.06f,.96f,.39f);MidnightSecondaryPresentation.Text(statusText,27);
        foreach(var button in new[]{backButton,combinationButton,combinationCloseButton,accelerateButton,instantButton})MidnightSecondaryPresentation.Button(button);
        MidnightSecondaryPresentation.Button(primaryActionButton,false,true);
        MidnightSecondaryPresentation.Button(slotButtonTemplate,false,true);
        MidnightSecondaryPresentation.Button(candidateButtonTemplate,false,true);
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
        MidnightSecondaryPresentation.Button(button,false,true);
        var text=button.GetComponentInChildren<Text>(true);if(text!=null)text.color=selected?MidnightLobbyTheme.Accent:MidnightLobbyTheme.Ink;
    }
}
