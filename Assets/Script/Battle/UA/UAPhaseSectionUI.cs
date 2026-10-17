
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UAPhaseSectionUI : MonoBehaviour
{
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private Button nextPhaseButton;
    private UAYesNoConfirmationDialog phaseConfirmationDialog;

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

        DestroyPhaseConfirmationDialog();
    }

    private void OnDisable()
    {
        if (phaseConfirmationDialog != null)
            phaseConfirmationDialog.CollapsiblePanel?.ResetForLifecycle();
        phaseConfirmationDialog?.Hide();
    }

    private void DestroyPhaseConfirmationDialog()
    {
        if (phaseConfirmationDialog == null)
            return;

        phaseConfirmationDialog.Hide();
        GameObject ownedDialog = phaseConfirmationDialog.gameObject;
        phaseConfirmationDialog = null;
        if (Application.isPlaying)
            Destroy(ownedDialog);
        else
            DestroyImmediate(ownedDialog);
    }

    private void OnNextPhaseClicked()
    {
        if (!isActiveAndEnabled)
            return;

        if (phaseConfirmationDialog == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>() ??
                FindFirstObjectByType<Canvas>();
            Transform host = canvas != null ? canvas.transform : transform;
            phaseConfirmationDialog = UAYesNoConfirmationDialog.Create(
                host, "Phase advance confirmation");
        }

        UABattleManager battleManager = FindFirstObjectByType<UABattleManager>();
        string operationId = battleManager != null &&
            battleManager.IsAuthoritativePresentation
            ? $"phase:{battleManager.InputCommandAdapter.LocalPlayer.Value}:{phaseText?.text}"
            : $"phase:local:{UARuleManager.Instance?.CurrentPhase}";
        phaseConfirmationDialog.Show(operationId,
            "Phase confirmation", "Proceed to the next phase?", "Yes", "No",
            AdvanceConfirmed, null);
    }

    private void AdvanceConfirmed()
    {
        UABattleManager battleManager =
            FindFirstObjectByType<UABattleManager>();
        if (battleManager != null &&
            battleManager.IsAuthoritativePresentation)
        {
            battleManager.InputCommandAdapter.RequestAdvancePhase();
            return;
        }

        if (UARuleManager.Instance == null)
            return;

        UARuleManager.Instance.NextPhase();
        if (battleManager == null)
            return;
        if (UARuleManager.Instance.CurrentPhase == UAPhase.Draw)
            battleManager.DrawSingleCard();
        if (UARuleManager.Instance.CurrentPhase == UAPhase.End)
            battleManager.RefreshAllFieldCardsAtEndPhase();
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
