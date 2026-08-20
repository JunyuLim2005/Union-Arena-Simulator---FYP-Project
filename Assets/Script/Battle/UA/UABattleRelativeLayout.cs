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

    private void OnEnable() => ApplyLayout();
    private void OnRectTransformDimensionsChange() => ApplyLayout();

    public void ApplyLayout()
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
            ApplyLayoutCore();
        }
        finally
        {
            applyingLayout = false;
        }
    }

    private void ApplyLayoutCore()
    {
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
        if (rowsBottom < minimumRowsBottom &&
            playerFront.parent == playerEnergy.parent &&
            playerFront.parent is RectTransform rowsRoot)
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
        playerHand.sizeDelta = new Vector2(playerHand.sizeDelta.x,
            Mathf.Min(160f, availableHeight));
        float centerX = (front.center.x + energy.center.x) * 0.5f;
        Vector3 handPosition = playerHand.localPosition;
        handPosition.x = centerX;
        handPosition.y = battleField.rect.yMin + handBottomMargin +
            handBottomClearance;
        playerHand.localPosition = handPosition;
    }
}
