using UnityEngine;
using UnityEngine.UI;

public enum ActionableOutlineState
{
    None,
    Playable,
    ActivatableMain
}

public sealed class UAActionableCardOutline : MonoBehaviour
{
    private static readonly Color PlayableBlue =
        new Color32(40, 150, 255, 255);
    private static readonly Color ActivatableGold =
        new Color32(255, 196, 64, 255);
    private Outline ownedOutline;

    public void SetState(ActionableOutlineState state)
    {
        Transform face = transform.Find("Front") ?? transform.Find("Image");
        Graphic graphic = face == null ? null : face.GetComponent<Graphic>();
        if (graphic == null)
        {
            if (ownedOutline != null)
                ownedOutline.enabled = false;
            return;
        }

        if (ownedOutline == null)
            ownedOutline = graphic.GetComponent<Outline>() ??
                graphic.gameObject.AddComponent<Outline>();
        ownedOutline.effectColor = state == ActionableOutlineState.Playable
            ? PlayableBlue : ActivatableGold;
        ownedOutline.enabled = state != ActionableOutlineState.None;
    }
}
