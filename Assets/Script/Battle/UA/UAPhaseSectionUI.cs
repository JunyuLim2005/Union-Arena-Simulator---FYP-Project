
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
        if (UARuleManager.Instance == null)
            return;

        UARuleManager.Instance.NextPhase();
    }

    private void Refresh(UAPhase phase)
    {
        if (phaseText == null || UARuleManager.Instance == null)
            return;

        phaseText.text = UARuleManager.Instance.GetPhaseDisplayText();
    }
}