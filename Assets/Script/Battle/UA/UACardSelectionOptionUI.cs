using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UACardSelectionOptionUI : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private Image cardImage;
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

    public UABattleCardUI SourceCard => sourceCard;
    public UATopDeckSelectionItem TopDeckItem => topDeckItem;
    public string AuthoritativeToken => authoritativeToken;

    public void Init(UABattleCardUI card, UACardSelectionModalUI modal)
    {
        sourceCard = card;
        owner = modal;
        topDeckItem = null;
        viewCardData = card?.CardData;
        authoritativeToken = null;
        authoritativeDefinitionId = null;
        SetSelectionOrder(0);

        // 🔥 修复点：抛弃 card.cardImage.sprite，直接从万能的数据库中拿原图！
        if (cardImage != null && card != null && card.CardData != null)
        {
            cardImage.sprite = UACardDatabase.Instance.GetCardSprite(card.CardData.ImageUrl);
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
            cardImage.sprite =
                UACardDatabase.Instance.GetCardSprite(viewCardData.ImageUrl);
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
            selectedFrame.SetActive(selected);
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
        string token, UACardSelectionModalUI modal)
    {
        sourceCard = null;
        owner = modal;
        topDeckItem = null;
        viewCardData = cardData;
        authoritativeToken = token;
        authoritativeDefinitionId = definitionId;
        SetSelectionOrder(0);
        Sprite sprite = cardData == null || UACardDatabase.Instance == null
            ? null
            : UACardDatabase.Instance.GetCardSprite(cardData.ImageUrl);
        if (cardImage != null)
            cardImage.sprite = sprite;
        SetFallback(sprite == null ? definitionId : string.Empty);
        SetSelected(false);
        if (button == null)
            button = GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => owner.ToggleSelection(this));
            button.interactable = true;
        }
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
            cardImage.sprite = UACardDatabase.Instance.GetCardSprite(cardData.ImageUrl);
        }

        SetSelected(false);
        SetFallback(string.Empty);

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.interactable = false;
        }
    }
}
