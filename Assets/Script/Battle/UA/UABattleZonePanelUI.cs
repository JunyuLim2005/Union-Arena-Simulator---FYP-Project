using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UABattleZonePanelUI : MonoBehaviour
{
    [SerializeField] private UABattleManager battleManager;
    [SerializeField] private UAZoneViewerUI zoneViewer;

    [Header("Count Texts")]
    [SerializeField] private TMP_Text deckCountText;
    [SerializeField] private TMP_Text graveyardCountText;
    [SerializeField] private TMP_Text removeAreaCountText;

    [Header("Buttons")]
    [SerializeField] private Button graveyardButton;
    [SerializeField] private Button removeAreaButton;

    private void Awake()
    {
        if (graveyardButton != null)
            graveyardButton.onClick.AddListener(OpenGraveyard);

        if (removeAreaButton != null)
            removeAreaButton.onClick.AddListener(OpenRemoveArea);
    }

    private void OnEnable()
    {
        if (battleManager != null)
            battleManager.OnZoneChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        if (battleManager != null)
            battleManager.OnZoneChanged -= Refresh;
    }

    public void Refresh()
    {
        if (battleManager == null)
            return;

        if (deckCountText != null)
            deckCountText.text = battleManager.DeckCount.ToString();

        if (graveyardCountText != null)
            graveyardCountText.text = battleManager.GraveyardCount.ToString();

        if (removeAreaCountText != null)
            removeAreaCountText.text = battleManager.RemoveAreaCount.ToString();
    }

    private void OpenGraveyard()
    {
        if (zoneViewer == null || battleManager == null)
            return;

        zoneViewer.Open("Graveyard", battleManager.GetGraveyardCards());
    }

    private void OpenRemoveArea()
    {
        if (zoneViewer == null || battleManager == null)
            return;

        zoneViewer.Open("Removal area", battleManager.GetRemoveAreaCards());
    }
}
