using GachaShop.Core;
using UnityEngine;
using UnityEngine.UI;

public sealed class GachaResultCardView : MonoBehaviour
{
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Outline outline;
    [SerializeField] private Text gradeText;
    [SerializeField] private Text alienIdText;
    [SerializeField] private Text statusText;
    private Image portrait;
    private LobbyUnitPortraitCatalog portraits;

    public RectTransform RectTransform => (RectTransform)transform;

    public void Bind(GachaDraw draw, GachaReward reward)
    {
        BindPortrait(draw);
        gradeText.text = draw.grade;
        alienIdText.text = $"Alien {draw.alienId}";

        if (reward == null)
        {
            statusText.text = string.Empty;
        }
        else
        {
            string unlock = reward.newlyUnlocked ? "신규 획득\n" : string.Empty;
            statusText.text =
                $"{unlock}획득 {reward.occurrenceCount}회 / 조각 +{reward.piecesAdded}\n" +
                $"Lv.{reward.currentLevel} / 조각 {reward.currentPieces}";
        }

        Color gradeColor = GradeColor(draw.grade);
        backgroundImage.color = new Color(gradeColor.r * 0.28f, gradeColor.g * 0.28f, gradeColor.b * 0.28f, 0.96f);
        outline.effectColor = gradeColor;
        gradeText.color = gradeColor;
        gameObject.SetActive(true);
    }

    private void BindPortrait(GachaDraw draw)
    {
        if (portrait == null)
        {
            portraits = Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath);
            portrait = new GameObject("UnitPortrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            portrait.transform.SetParent(transform, false);
            portrait.raycastTarget = false;
            portrait.preserveAspect = true;
            SetBand(portrait.rectTransform, .48f, .84f);

            // The ten-draw grid controls its 155 x 205 cells. Only the standalone
            // card has a 100 x 100 placeholder inside its 520 x 360 container.
            if (transform.parent is RectTransform container && !container.TryGetComponent<GridLayoutGroup>(out _))
            {
                RectTransform.anchorMin = new Vector2(.24f, 0f);
                RectTransform.anchorMax = new Vector2(.76f, 1f);
                RectTransform.sizeDelta = Vector2.zero;
            }
            statusText.resizeTextMaxSize = statusText.fontSize;
            statusText.resizeTextForBestFit = true;
        }

        portrait.sprite = portraits != null ? portraits.Find(draw.alienId, draw.grade) : null;
        portrait.enabled = portrait.sprite != null;
        SetBand(gradeText.rectTransform, portrait.enabled ? .84f : .68f, 1f);
        SetBand(alienIdText.rectTransform, portrait.enabled ? .35f : .43f, portrait.enabled ? .48f : .68f);
        SetBand(statusText.rectTransform, 0f, portrait.enabled ? .35f : .43f);
    }

    private static void SetBand(RectTransform rect, float bottom, float top)
    {
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        rect.offsetMin = new Vector2(5f, 1f);
        rect.offsetMax = new Vector2(-5f, -1f);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
        RectTransform.localScale = Vector3.one;
    }

    private static Color GradeColor(string grade)
    {
        return LobbyNeonGraphic.GradeBorderColor(grade);
    }
}
