using FYP.CardContent;
using FYP.UA.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UACardSelectionOptionUI : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private Image cardImage;
    [SerializeField] private Sprite unresolvedCardBack;
    [SerializeField] private GameObject selectedFrame;
    [SerializeField] private TMP_Text selectionOrderText;
    [SerializeField] private Button button;

    private UABattleCardUI sourceCard;
    private UACardSelectionModalUI owner;
    private UATopDeckSelectionItem topDeckItem;
    private UACardTemplate viewCardData;
    private CanvasGroup availabilityCanvasGroup;
    private string authoritativeToken;
    private string authoritativeDefinitionId;
    private TMP_Text fallbackText;
    private TMP_Text zoneLabel;
    private Image zoneBadge;

    public UABattleCardUI SourceCard => sourceCard;
    public UATopDeckSelectionItem TopDeckItem => topDeckItem;
    public string AuthoritativeToken => authoritativeToken;
    public GameObject Visual => gameObject;

    public void Init(UABattleCardUI card, UACardSelectionModalUI modal)
    {
        sourceCard = card;
        owner = modal;
        topDeckItem = null;
        viewCardData = card?.CardData;
        authoritativeToken = null;
        authoritativeDefinitionId = null;
        SetSelectionOrder(0);

        // Always bind the public card definition art, never a transformed UI sprite.
        if (cardImage != null && card != null && card.CardData != null)
        {
            BindCardArt(card.CardData);
        }

        SetSelected(false);
        SetFallback(string.Empty);

        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
        {
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => owner.ToggleSelection(this));
        }

        SetTopDeckSelectable(true);
    }

    public void InitTopDeck(
        UATopDeckSelectionItem item,
        UACardSelectionModalUI modal)
    {
        sourceCard = null;
        owner = modal;
        topDeckItem = item;
        viewCardData = item?.CardData;
        authoritativeToken = null;
        authoritativeDefinitionId = null;
        SetSelectionOrder(0);

        if (cardImage != null && viewCardData != null)
        {
            BindCardArt(viewCardData);
        }

        SetSelected(false);
        SetFallback(string.Empty);

        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
        {
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => owner.ToggleSelection(this));
        }

        SetTopDeckSelectable(item != null && item.IsSelectable);
    }

    private void SetTopDeckSelectable(bool selectable)
    {
        if (button == null)
            button = GetComponent<Button>();

        if (availabilityCanvasGroup == null)
            availabilityCanvasGroup = GetComponent<CanvasGroup>();

        if (availabilityCanvasGroup == null)
            availabilityCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        availabilityCanvasGroup.alpha = selectable ? 1f : 0.45f;
        availabilityCanvasGroup.interactable = selectable;
        availabilityCanvasGroup.blocksRaycasts = true;

        if (button != null)
            button.interactable = selectable;
    }

    public void SetSelected(bool selected)
    {
        if (selectedFrame != null)
        {
            if (selectedFrame.TryGetComponent(out Image overlay))
            {
                overlay.color = new Color(UAModernTheme.Accent.r, UAModernTheme.Accent.g, UAModernTheme.Accent.b, .18f);
                overlay.raycastTarget = false;
                Outline outline = overlay.GetComponent<Outline>();
                if (outline == null) outline = overlay.gameObject.AddComponent<Outline>();
                outline.effectColor = UAModernTheme.Accent;
                outline.effectDistance = new Vector2(2f, -2f);
            }
            selectedFrame.SetActive(selected);
        }
    }

    public void SetSelectionOrder(int order)
    {
        if (selectionOrderText == null && selectedFrame != null)
        {
            selectionOrderText =
                selectedFrame.GetComponentInChildren<TMP_Text>(true);
        }

        if (selectionOrderText == null)
            return;

        bool visible = order > 0;
        selectionOrderText.gameObject.SetActive(visible);
        selectionOrderText.text = visible ? order.ToString() : "";
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (viewCardData != null && UABattleDetailPanel.Instance != null)
        {
            UABattleDetailPanel.Instance.ShowDetail(viewCardData);
        }
    }

    public void InitAuthoritative(UACardTemplate cardData, string definitionId,
        string token, string displayText, UACardSelectionModalUI modal,
        bool showCardBack)
    {
        sourceCard = null;
        owner = modal;
        topDeckItem = null;
        viewCardData = showCardBack ? null : cardData;
        authoritativeToken = token;
        authoritativeDefinitionId = definitionId;
        SetSelectionOrder(0);
        if (cardImage != null)
        {
            cardImage.sprite = unresolvedCardBack;
            cardImage.preserveAspect = true;
            if (!showCardBack && cardData != null)
                BindCardArt(cardData);
        }
        SetFallback(string.Empty);
        SetZoneLabel(displayText);
        SetSelected(false);
        if (button == null)
            button = GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => owner.ToggleSelection(this));
            button.interactable = !string.IsNullOrWhiteSpace(token);
        }
    }

    private void SetZoneLabel(string value)
    {
        if (zoneLabel == null)
        {
            Transform existing = transform.Find("ZoneLabel");
            zoneLabel = existing == null
                ? new GameObject("ZoneLabel", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>()
                : existing.GetComponent<TMP_Text>();
            zoneLabel.transform.SetParent(transform, false);
            RectTransform rect = zoneLabel.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 4f);
            rect.sizeDelta = new Vector2(-8f, 28f);
            zoneLabel.alignment = TextAlignmentOptions.Center;
            zoneLabel.textWrappingMode = TextWrappingModes.NoWrap;
            zoneLabel.raycastTarget = false;
        }
        if (zoneBadge == null)
        {
            zoneBadge = new GameObject("ZoneBadge", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            zoneBadge.transform.SetParent(transform, false);
            RectTransform rect = zoneBadge.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 4f);
            rect.sizeDelta = new Vector2(-8f, 28f);
            zoneBadge.color = UAModernTheme.Raised;
            zoneBadge.raycastTarget = false;
        }
        zoneBadge.transform.SetAsLastSibling();
        zoneLabel.transform.SetAsLastSibling();
        zoneLabel.font = UAModernTheme.BodyFont;
        zoneLabel.fontSize = 18;
        zoneLabel.fontStyle = FontStyles.Bold;
        zoneLabel.color = UAModernTheme.PrimaryText;
        zoneLabel.overflowMode = TextOverflowModes.Ellipsis;
        zoneLabel.text = value ?? string.Empty;
        zoneBadge.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
        zoneLabel.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
    }

    private void SetFallback(string value)
    {
        if (fallbackText == null)
        {
            Transform existing = transform.Find("MissingArtLabel");
            fallbackText = existing == null
                ? new GameObject("MissingArtLabel", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>()
                : existing.GetComponent<TextMeshProUGUI>();
            fallbackText.transform.SetParent(transform, false);
            RectTransform rect = fallbackText.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(6f, 6f);
            rect.offsetMax = new Vector2(-6f, -6f);
            fallbackText.alignment = TextAlignmentOptions.Center;
            fallbackText.enableWordWrapping = true;
            fallbackText.raycastTarget = false;
        }
        fallbackText.text = value ?? string.Empty;
        fallbackText.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
    }

    public void InitView(UACardTemplate cardData)
    {
        sourceCard = null;
        owner = null;
        topDeckItem = null;
        viewCardData = cardData;
        authoritativeToken = null;
        authoritativeDefinitionId = null;
        SetSelectionOrder(0);

        if (cardImage != null && cardData != null)
        {
            BindCardArt(cardData);
        }

        SetSelected(false);
        SetFallback(string.Empty);

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.interactable = false;
        }
    }

    private void BindCardArt(UACardTemplate data)
    {
        CardArtBinder binder = GetComponent<CardArtBinder>() ??
            gameObject.AddComponent<CardArtBinder>();
        binder.Bind(cardImage, data.ImageUrl);
    }
}
