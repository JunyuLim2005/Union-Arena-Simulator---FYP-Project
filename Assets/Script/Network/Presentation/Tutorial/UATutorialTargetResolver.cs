using System;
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
            case UATutorialTargetKind.NextPhaseButton: return Required(nextPhaseButton);
            case UATutorialTargetKind.OpponentLife: return Required(opponentLife);
            case UATutorialTargetKind.PassBlockButton: return Required(passBlockButton);
            case UATutorialTargetKind.LocalLife: return Required(localLife);
            case UATutorialTargetKind.HandArea: return Required(handArea);
            case UATutorialTargetKind.ActionPoints: return Required(actionPoints);
            default: throw new ArgumentOutOfRangeException(nameof(view.TargetKind));
        }
    }

    private static RectTransform Required(RectTransform target) => target != null ? target :
        throw new InvalidOperationException("Tutorial target reference is missing.");
}
