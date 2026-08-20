
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UAPhaseSectionUI : MonoBehaviour
{
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private Button nextPhaseButton;

    private void Start()
    {
        if (nextPhaseButton != null)
        {
            nextPhaseButton.onClick.AddListener(OnNextPhaseClicked);
        }

        if (UARuleManager.Instance != null)
        {
            UARuleManager.Instance.OnPhaseChanged += Refresh;
            Refresh(UARuleManager.Instance.CurrentPhase);
        }
    }

    private void OnDestroy()
    {
        if (UARuleManager.Instance != null)
        {
            UARuleManager.Instance.OnPhaseChanged -= Refresh;
        }

        if (nextPhaseButton != null)
        {
            nextPhaseButton.onClick.RemoveListener(OnNextPhaseClicked);
        }
    }

    private void OnNextPhaseClicked()
    {
        var battleManager = FindFirstObjectByType<UABattleManager>();
        if (battleManager != null &&
            battleManager.IsAuthoritativePresentation)
        {
            battleManager.InputCommandAdapter
                .RequestAdvancePhaseSkippingExtraDraw();
            return;
        }

        if (UARuleManager.Instance == null)
            return;

        UARuleManager.Instance.NextPhase();

        if (battleManager == null)
            return;

        if (UARuleManager.Instance.CurrentPhase == UAPhase.Draw)
        {
            battleManager.DrawSingleCard();
        }

        if (UARuleManager.Instance.CurrentPhase == UAPhase.End)
        {
            battleManager.RefreshAllFieldCardsAtEndPhase();
        }
    }

    private void Refresh(UAPhase phase)
    {
        UABattleManager battleManager =
            FindFirstObjectByType<UABattleManager>();
        if (battleManager != null &&
            battleManager.IsAuthoritativePresentation)
            return;

        if (phaseText == null || UARuleManager.Instance == null)
            return;

        phaseText.text = UARuleManager.Instance.GetPhaseDisplayText();
    }
}
