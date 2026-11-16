using UnityEngine;
using UnityEngine.UI;

public enum ActionableOutlineState
{
    None,
    Playable,
    ActivatableMain,
    PlayableEvent,
    Attacking
}

public sealed class UAActionableCardOutline : MonoBehaviour
{
    private const string BorderName = "ActionableOutline";
    private static readonly Color PlayableBlue =
        new Color32(0, 200, 255, 255);
    private static readonly Color ActivatableGold =
        new Color32(255, 196, 64, 255);
    private static readonly Color PlayableEventGreen =
        new Color32(64, 220, 120, 255);
    private static readonly Color AttackingOrange =
        new Color32(255, 96, 64, 255);
    private static readonly Vector2 BorderInset = new Vector2(5f, 5f);
    private Image ownedBorder;

    public void SetState(ActionableOutlineState state)
    {
        Transform face = transform.Find("Front") ?? transform.Find("Image");
        if (face == null || face.GetComponent<Graphic>() == null)
        {
            if (ownedBorder != null)
                ownedBorder.enabled = false;
            return;
        }

        if (state == ActionableOutlineState.None)
        {
            if (ownedBorder != null)
                ownedBorder.enabled = false;
            return;
        }

        EnsureBorder();
        ownedBorder.color = state switch
        {
            ActionableOutlineState.Playable => PlayableBlue,
            ActionableOutlineState.PlayableEvent => PlayableEventGreen,
            ActionableOutlineState.Attacking => AttackingOrange,
            _ => ActivatableGold
        };
        ownedBorder.enabled = true;
    }

    private void EnsureBorder()
    {
        if (ownedBorder != null)
        {
            ownedBorder.transform.SetAsFirstSibling();
            return;
        }

        Transform existing = transform.Find(BorderName);
        if (existing != null)
            ownedBorder = existing.GetComponent<Image>();
        if (ownedBorder == null)
        {
            var border = new GameObject(BorderName, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            border.transform.SetParent(transform, false);
            ownedBorder = border.GetComponent<Image>();
        }

        RectTransform rect = (RectTransform)ownedBorder.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = -BorderInset;
        rect.offsetMax = BorderInset;
        rect.SetAsFirstSibling();
        ownedBorder.raycastTarget = false;
    }
}
