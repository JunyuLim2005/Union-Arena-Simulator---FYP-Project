using System;
using System.Linq;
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
    [SerializeField] private UAInputCommandAdapter inputAdapter;
    [SerializeField] private MonoBehaviour readOnlyInspectorProvider;
    [SerializeField] private UABattlePresenter battlePresenter;
    private UAPublicZonePanelView current;
    private Outline graveyardOutline;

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
        current = view ?? new UAPublicZonePanelView(0, 0, 0,
            Array.Empty<string>(), Array.Empty<string>());
        SetText(deckCountText, current.DeckCount.ToString());
        SetText(graveyardCountText,
            current.GraveyardCount.ToString());
        SetText(removeAreaCountText,
            current.RemovedCount.ToString());
        SetGraveyardOutline(panelKey == "Player" &&
            current.GraveyardCards.Any(card => card.CanActivate));
        string viewerKey = battlePresenter != null &&
            battlePresenter.IsReadOnlyInspectionMode
                ? (readOnlyInspectorProvider as IUAReadOnlyCardInspector)
                    ?.ViewerKey
                : modalUI == null ? null : modalUI.CurrentViewerKey;
        if (viewerKey == panelKey + ":graveyard")
            OpenGraveyard();
        else if (viewerKey == panelKey + ":removed")
            OpenRemoved();
    }

    private void OpenGraveyard()
    {
        if (battlePresenter != null && battlePresenter.IsReadOnlyInspectionMode)
        {
            (readOnlyInspectorProvider as IUAReadOnlyCardInspector)
                ?.OpenDefinitions(panelKey + ":graveyard",
                    panelKey + " Graveyard",
                    (current?.GraveyardCards ??
                     Array.Empty<UAPublicZoneCardView>())
                    .Select(card => card.DefinitionId).ToArray());
            return;
        }
        if (modalUI == null)
            return;
        string viewerKey = panelKey + ":graveyard";
        if (modalUI.CurrentViewerKey == viewerKey)
            modalUI.CloseAuthoritative();
        UAPublicZoneCardView[] cards = (current?.GraveyardCards ??
                Array.Empty<UAPublicZoneCardView>())
            .Select((card, index) => (card, index))
            .OrderByDescending(item => item.card.CanActivate)
            .ThenBy(item => item.index)
            .Select(item => item.card).ToArray();
        if (panelKey == "Player" && cards.Any(card => card.CanActivate))
        {
            modalUI.OpenDefinitionSelectionViewer(viewerKey,
                panelKey + " Graveyard", cards,
                instanceId => inputAdapter?.RequestActivateMain(instanceId));
            return;
        }
        modalUI.OpenDefinitionViewer(viewerKey, panelKey + " Graveyard",
            cards.Select(card => card.DefinitionId).ToArray());
    }

    private void OpenRemoved()
    {
        if (battlePresenter != null && battlePresenter.IsReadOnlyInspectionMode)
        {
            (readOnlyInspectorProvider as IUAReadOnlyCardInspector)
                ?.OpenDefinitions(panelKey + ":removed",
                    panelKey + " Remove Area",
                    current?.RemovedDefinitionIds ?? Array.Empty<string>());
            return;
        }
        modalUI?.OpenDefinitionViewer(panelKey + ":removed",
            panelKey + " Remove Area",
            current?.RemovedDefinitionIds ?? Array.Empty<string>());
    }

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value;
    }

    private void SetGraveyardOutline(bool enabled)
    {
        Graphic graphic = graveyardButton == null
            ? null
            : graveyardButton.targetGraphic;
        if (graveyardOutline == null && graphic != null)
            graveyardOutline = graphic.GetComponent<Outline>() ??
                graphic.gameObject.AddComponent<Outline>();
        if (graveyardOutline == null)
            return;
        graveyardOutline.effectColor = new Color32(255, 196, 64, 255);
        graveyardOutline.effectDistance = new Vector2(5f, -5f);
        graveyardOutline.enabled = enabled;
    }
}
