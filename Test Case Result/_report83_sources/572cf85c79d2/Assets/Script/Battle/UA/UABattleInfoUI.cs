using TMPro;
using UnityEngine;

public class UABattleInfoUI : MonoBehaviour
{
    [SerializeField] public UARuleManager ruleManager;

    [Header("Texts")]
    [SerializeField] public TMP_Text apText;
    [SerializeField] public TMP_Text energyText;

    private int lastAP = int.MinValue;
    private int lastEnergy = int.MinValue;

    private void Awake()
    {
        if (ruleManager == null)
            ruleManager = UARuleManager.Instance;
    }

    private void OnEnable()
    {
        Refresh(true);
    }

    private void Update()
    {
        Refresh(false);
    }

    private void Refresh(bool force)
    {
        UABattleManager battleManager =
            FindFirstObjectByType<UABattleManager>();
        if (battleManager != null &&
            battleManager.IsAuthoritativePresentation)
            return;

        if (ruleManager == null)
            return;

        int currentAP = ruleManager.currentAP;
        int currentEnergy = ruleManager.currentEnergy;

        if (!force && currentAP == lastAP && currentEnergy == lastEnergy)
            return;

        lastAP = currentAP;
        lastEnergy = currentEnergy;

        if (apText != null)
            apText.text = $"AP: {currentAP}";

        if (energyText != null)
            energyText.text = $"ENERGY: {currentEnergy}";
    }
}
