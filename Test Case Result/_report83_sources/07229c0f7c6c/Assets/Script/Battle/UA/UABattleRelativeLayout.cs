using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class UABattleRelativeLayout : MonoBehaviour
{
    [SerializeField] private RectTransform battleField;
    [SerializeField] private RectTransform opponentEnergy;
    [SerializeField] private RectTransform opponentAp;
    [SerializeField] private RectTransform playerFront;
    [SerializeField] private RectTransform playerEnergy;
    [SerializeField] private RectTransform playerHand;
    [SerializeField] private float opponentApGap = 8f;
    [SerializeField] private float handBottomMargin = 12f;
    [SerializeField] private float handBottomClearance = 16f;
    [SerializeField] private float handRowGap = 8f;
    [SerializeField] private float handHoverClearance = 40f;
    private bool applyingLayout;
    private bool hasPlayerHandPreferredSize;
    private Vector2 playerHandPreferredSize;
    private bool hasPlayerHandPreferredSpacing;
    private float playerHandPreferredSpacing;
    private int lastPlayerHandVisibleCount = -1;

    private void OnEnable()
    {
        if (Application.isPlaying)
            ApplyLayout();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (Application.isPlaying)
            ApplyLayout();
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || playerHand == null)
            return;
        int visibleCount = CountVisibleChildren(playerHand);
        if (visibleCount != lastPlayerHandVisibleCount)
            ApplyLayout();
    }

    public void ApplyLayout() => ApplyLayout(true);

    public void ApplyAuthoredLayout() => ApplyLayout(false);

    private void ApplyLayout(bool adaptive)
    {
        if (applyingLayout)
            return;
        if (battleField == null || opponentEnergy == null ||
            opponentAp == null || playerFront == null ||
            playerEnergy == null || playerHand == null)
            return;

        applyingLayout = true;
        try
        {
            ApplyLayoutCore(adaptive);
        }
        finally
        {
            applyingLayout = false;
        }
    }

    private void ApplyLayoutCore(bool adaptive)
    {
        RectTransform rowsRoot = playerFront.parent == playerEnergy.parent
            ? playerFront.parent as RectTransform
            : null;
        if (rowsRoot != null)
            rowsRoot.anchoredPosition = Vector2.zero;
        Canvas canvas = battleField.GetComponentInParent<Canvas>();
        if (canvas != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(
                canvas.transform as RectTransform);
        Canvas.ForceUpdateCanvases();
        Bounds opponent = RectTransformUtility
            .CalculateRelativeRectTransformBounds(
                battleField, opponentEnergy);
        opponentAp.anchorMin = opponentAp.anchorMax =
            new Vector2(0.5f, 0.5f);
        opponentAp.pivot = new Vector2(0.5f, 1f);
        Vector3 opponentPosition = opponentAp.localPosition;
        opponentPosition.x = opponent.center.x;
        opponentPosition.y = opponent.min.y - opponentApGap;
        opponentAp.localPosition = opponentPosition;

        Bounds front = RectTransformUtility
            .CalculateRelativeRectTransformBounds(battleField, playerFront);
        Bounds energy = RectTransformUtility
            .CalculateRelativeRectTransformBounds(battleField, playerEnergy);
        float rowsBottom = Mathf.Min(front.min.y, energy.min.y);
        const float minimumHandHeight = 80f;
        float minimumRowsBottom = battleField.rect.yMin + handBottomMargin +
            handBottomClearance + minimumHandHeight + handRowGap +
            handHoverClearance;
        if (rowsBottom < minimumRowsBottom && rowsRoot != null)
        {
            Vector3 rowsPosition = rowsRoot.localPosition;
            rowsPosition.y += minimumRowsBottom - rowsBottom;
            rowsRoot.localPosition = rowsPosition;
            front = RectTransformUtility.CalculateRelativeRectTransformBounds(
                battleField, playerFront);
            energy = RectTransformUtility.CalculateRelativeRectTransformBounds(
                battleField, playerEnergy);
            rowsBottom = Mathf.Min(front.min.y, energy.min.y);
        }
        float availableHeight = Mathf.Max(80f,
            rowsBottom - handRowGap - handHoverClearance -
            battleField.rect.yMin - handBottomMargin - handBottomClearance);
        playerHand.anchorMin = playerHand.anchorMax =
            new Vector2(0.5f, 0.5f);
        playerHand.pivot = new Vector2(0.5f, 0f);
        if (!hasPlayerHandPreferredSize)
        {
            playerHandPreferredSize = playerHand.sizeDelta;
            hasPlayerHandPreferredSize = true;
        }
        playerHand.sizeDelta = new Vector2(playerHandPreferredSize.x,
            Mathf.Min(160f, availableHeight));
        float centerX = (front.center.x + energy.center.x) * 0.5f;
        Vector3 handPosition = playerHand.localPosition;
        handPosition.x = centerX;
        handPosition.y = battleField.rect.yMin + handBottomMargin +
            handBottomClearance;
        playerHand.localPosition = handPosition;
        if (adaptive)
        {
            FitHandSpacing();
        }
        else
        {
            HorizontalLayoutGroup layout =
                playerHand.GetComponent<HorizontalLayoutGroup>();
            if (layout != null && hasPlayerHandPreferredSpacing)
                layout.spacing = playerHandPreferredSpacing;
        }
    }

    private void FitHandSpacing()
    {
        HorizontalLayoutGroup layout =
            playerHand.GetComponent<HorizontalLayoutGroup>();
        if (layout == null)
            return;
        if (!hasPlayerHandPreferredSpacing)
        {
            playerHandPreferredSpacing = layout.spacing;
            hasPlayerHandPreferredSpacing = true;
        }
        RectTransform[] children = EnumerableChildren(playerHand);
        lastPlayerHandVisibleCount = children.Length;
        if (children.Length <= 1)
        {
            layout.spacing = playerHandPreferredSpacing;
            return;
        }
        float contentWidth = children.Sum(child => Mathf.Max(
            LayoutUtility.GetPreferredWidth(child), child.rect.width));
        float availableWidth = Mathf.Max(0f, playerHand.rect.width -
            layout.padding.left - layout.padding.right);
        layout.spacing = Mathf.Min(playerHandPreferredSpacing,
            (availableWidth - contentWidth) / (children.Length - 1));
        LayoutRebuilder.ForceRebuildLayoutImmediate(playerHand);
    }

    private static RectTransform[] EnumerableChildren(RectTransform parent)
    {
        var children = new System.Collections.Generic.List<RectTransform>();
        for (int index = 0; index < parent.childCount; index++)
        {
            if (parent.GetChild(index) is RectTransform child &&
                child.gameObject.activeSelf)
                children.Add(child);
        }
        return children.ToArray();
    }

    private static int CountVisibleChildren(RectTransform parent)
    {
        int count = 0;
        for (int index = 0; index < parent.childCount; index++)
        {
            if (parent.GetChild(index).gameObject.activeSelf)
                count++;
        }
        return count;
    }

}
