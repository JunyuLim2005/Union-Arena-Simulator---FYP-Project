using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UABoardBpBadge : MonoBehaviour
{
    public static readonly Color EqualColor = new Color32(65, 145, 255, 255);
    public static readonly Color IncreasedColor = new Color32(55, 190, 95, 255);
    public static readonly Color DecreasedColor = new Color32(235, 75, 75, 255);
    public static readonly Color NeutralColor = new Color32(175, 185, 200, 255);

    private TMP_Text label;

    public static UABoardBpBadge Ensure(Transform slot)
    {
        UABoardBpBadge badge = slot.GetComponentInChildren<UABoardBpBadge>(true);
        if (badge != null)
            return badge;

        var root = new GameObject("BP Badge", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(UABoardBpBadge));
        root.transform.SetParent(slot, false);
        RectTransform rect = (RectTransform)root.transform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -4f);
        rect.sizeDelta = new Vector2(96f, 28f);
        Image background = root.GetComponent<Image>();
        background.color = new Color32(10, 18, 30, 220);
        background.raycastTarget = false;
        return root.GetComponent<UABoardBpBadge>();
    }

    public void Apply(int? printedBP, int? currentBP)
    {
        EnsureLabel();
        transform.SetAsLastSibling();
        transform.localRotation = Quaternion.identity;
        label.text = currentBP.HasValue
            ? currentBP.Value.ToString(CultureInfo.InvariantCulture)
            : "-";
        label.color = !printedBP.HasValue || !currentBP.HasValue
            ? NeutralColor
            : currentBP.Value > printedBP.Value
                ? IncreasedColor
                : currentBP.Value < printedBP.Value
                    ? DecreasedColor
                    : EqualColor;
    }

    private void EnsureLabel()
    {
        if (label != null)
            return;
        label = GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
        {
            var text = new GameObject("BP", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            text.transform.SetParent(transform, false);
            label = text.GetComponent<TextMeshProUGUI>();
            RectTransform rect = (RectTransform)text.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 20f;
        label.fontStyle = FontStyles.Bold;
        label.raycastTarget = false;
    }
}
