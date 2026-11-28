using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Visual feedback only; Button remains the sole click/availability authority.</summary>
public sealed class UpgradeLabButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Button button;
    private UpgradeLabGraphic surface;
    private Text label;
    private Color enabledLabelColor;
    private bool held;
    public void Bind(Button owner,UpgradeLabGraphic graphic)
    {
        button=owner;surface=graphic;label=owner==null?null:owner.GetComponentInChildren<Text>(true);
        if(label!=null)enabledLabelColor=label.color;
        Refresh();
    }
    private void LateUpdate()=>Refresh();
    private void OnDisable(){held=false;Refresh();}
    public void OnPointerDown(PointerEventData e){held=e.button==PointerEventData.InputButton.Left&&button!=null&&button.IsInteractable();Refresh();}
    public void OnPointerUp(PointerEventData e){held=false;Refresh();}
    public void OnPointerExit(PointerEventData e){held=false;Refresh();}
    public void Refresh()
    {
        bool disabled=button==null||!button.IsInteractable();
        if(surface!=null)surface.SetInteraction(held&&!disabled,disabled);
        if(label!=null&&surface!=null&&surface.Kind==UpgradeLabGraphic.Surface.PrimaryButton)
            label.color=disabled?new Color(.86f,.93f,.96f):enabledLabelColor;
    }
}
