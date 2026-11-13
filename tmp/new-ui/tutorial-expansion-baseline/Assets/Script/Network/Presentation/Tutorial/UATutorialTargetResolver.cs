using System;
using System.Linq;
using FYP.UA.MatchCore;
using UnityEngine;

public sealed class UATutorialTargetResolver : MonoBehaviour
{
    [SerializeField] private RectTransform continueButton;
    [SerializeField] private RectTransform phaseBar;
    [SerializeField] private RectTransform energyLine;
    [SerializeField] private RectTransform frontLine;
    [SerializeField] private RectTransform nextPhaseButton;
    [SerializeField] private RectTransform opponentLife;
    [SerializeField] private RectTransform passBlockButton;
    [SerializeField] private RectTransform localLife;
    [SerializeField] private RectTransform handArea;
    [SerializeField] private RectTransform actionPoints;
    [SerializeField] private RectTransform effectCardPanel;
    [SerializeField] private RectTransform effectOptionPanel;
    [SerializeField] private RectTransform anatomyCard;
    [SerializeField] private RectTransform[] anatomyParts;

    public void BindContinueButton(RectTransform button) => continueButton = button;

    public RectTransform Resolve(UATutorialViewState view, UABattlePresenter presenter)
    {
        if (view == null) throw new ArgumentNullException(nameof(view));
        switch (view.TargetKind)
        {
            case UATutorialTargetKind.None: return null;
            case UATutorialTargetKind.HandCard:
            case UATutorialTargetKind.LocalFrontCard:
                return presenter != null && presenter.TryGetCardRect("instance:" + view.TargetInstanceId, out RectTransform card) ? card : null;
            case UATutorialTargetKind.ContinueButton: return Required(continueButton);
            case UATutorialTargetKind.PhaseBar: return Required(phaseBar);
            case UATutorialTargetKind.EnergyLine: return Required(energyLine);
            case UATutorialTargetKind.FrontLine: return Required(frontLine);
            case UATutorialTargetKind.FrontAndEnergyLines: return Required(frontLine);
            case UATutorialTargetKind.CardAnatomy: return anatomyCard;
            case UATutorialTargetKind.NextPhaseButton: return Required(nextPhaseButton);
            case UATutorialTargetKind.OpponentLife: return Required(opponentLife);
            case UATutorialTargetKind.PassBlockButton: return Required(passBlockButton);
            case UATutorialTargetKind.LocalLife: return Required(localLife);
            case UATutorialTargetKind.HandArea: return Required(handArea);
            case UATutorialTargetKind.ActionPoints: return Required(actionPoints);
            case UATutorialTargetKind.EffectCardPanel: return PlacePanel(effectCardPanel);
            case UATutorialTargetKind.EffectOptionPanel: return PlacePanel(effectOptionPanel);
            case UATutorialTargetKind.BlockConfirmationPanel:
                foreach (UAYesNoConfirmationDialog dialog in FindObjectsByType<UAYesNoConfirmationDialog>(FindObjectsSortMode.None))
                    if (dialog.name == "Block Confirmation") return PlacePanel(dialog.CollapsiblePanel.ContentRect);
                return null;
            default: throw new ArgumentOutOfRangeException(nameof(view.TargetKind));
        }
    }

    public RectTransform ResolveSecondary(UATutorialViewState view)
    {
        if (view == null) throw new ArgumentNullException(nameof(view));
        if (view.TargetKind == UATutorialTargetKind.FrontAndEnergyLines)
            return Required(energyLine);
        if (view.TargetKind == UATutorialTargetKind.CardAnatomy)
            return anatomyParts != null && view.CardAnatomyPart >= 0 && view.CardAnatomyPart < anatomyParts.Length
                ? anatomyParts[view.CardAnatomyPart] : null;
        if (view.TargetKind == UATutorialTargetKind.EffectCardPanel && effectCardPanel != null)
        {
            UACollapsiblePanel collapsible = effectCardPanel.GetComponentInParent<UACollapsiblePanel>();
            if (collapsible != null && collapsible.IsCollapsed) return null;
            IUAEffectCardSelectionAnimationSource modal = effectCardPanel.GetComponentsInParent<MonoBehaviour>()
                .OfType<IUAEffectCardSelectionAnimationSource>().FirstOrDefault();
            if (modal != null && modal.TryGetCandidateVisual(view.TargetInstanceId, out GameObject visual))
                return visual.transform as RectTransform;
        }
        return null;
    }

    private RectTransform PlacePanel(RectTransform panel)
    {
        if (panel == null) return null;
        UACollapsiblePanel collapsible = panel.GetComponentInParent<UACollapsiblePanel>();
        if (collapsible != null && collapsible.IsCollapsed)
            return collapsible.InteractionRect;
        if (!panel.gameObject.activeInHierarchy) return null;
        // Reserve the left Coach column while the player operates the real modal.
        Vector3 local = transform.InverseTransformPoint(panel.position);
        local.x = 260f;
        panel.position = transform.TransformPoint(local);
        return panel;
    }

    private static RectTransform Required(RectTransform target) => target != null ? target :
        throw new InvalidOperationException("Tutorial target reference is missing.");
}
