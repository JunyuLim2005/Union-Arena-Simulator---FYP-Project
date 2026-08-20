using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAAuthoritativeZonePanelUI : MonoBehaviour,
    IUAAuthoritativeZonePanelView
{
    [SerializeField] private string panelKey;
    [SerializeField] private UACardSelectionModalUI modalUI;
    [SerializeField] private TMP_Text deckCountText;
    [SerializeField] private TMP_Text graveyardCountText;
    [SerializeField] private TMP_Text removeAreaCountText;
    [SerializeField] private Button graveyardButton;
    [SerializeField] private Button removeAreaButton;
    private UAPublicZonePanelView current;

    private void Awake()
    {
        graveyardButton?.onClick.AddListener(OpenGraveyard);
        removeAreaButton?.onClick.AddListener(OpenRemoved);
    }

    private void OnDestroy()
    {
        graveyardButton?.onClick.RemoveListener(OpenGraveyard);
        removeAreaButton?.onClick.RemoveListener(OpenRemoved);
    }

    public void Apply(UAPublicZonePanelView view)
    {
        current = view ?? new UAPublicZonePanelView(0,
            Array.Empty<string>(), Array.Empty<string>());
        SetText(deckCountText, current.DeckCount.ToString());
        SetText(graveyardCountText,
            current.GraveyardDefinitionIds.Count.ToString());
        SetText(removeAreaCountText,
            current.RemovedDefinitionIds.Count.ToString());
        string viewerKey = modalUI == null ? null : modalUI.CurrentViewerKey;
        if (viewerKey == panelKey + ":graveyard")
            OpenGraveyard();
        else if (viewerKey == panelKey + ":removed")
            OpenRemoved();
    }

    private void OpenGraveyard() => modalUI?.OpenDefinitionViewer(
        panelKey + ":graveyard", panelKey + " Graveyard",
        current?.GraveyardDefinitionIds ?? Array.Empty<string>());

    private void OpenRemoved() => modalUI?.OpenDefinitionViewer(
        panelKey + ":removed", panelKey + " Remove Area",
        current?.RemovedDefinitionIds ?? Array.Empty<string>());

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value;
    }
}
