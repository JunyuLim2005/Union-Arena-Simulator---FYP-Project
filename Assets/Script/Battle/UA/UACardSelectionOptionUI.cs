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

    public UABattleCardUI SourceCard => sourceCard;
    public UATopDeckSelectionItem TopDeckItem => topDeckItem;

    public void Init(UABattleCardUI card, UACardSelectionModalUI modal)
    {
        sourceCard = card;
        owner = modal;
        topDeckItem = null;
        viewCardData = null;
        SetSelectionOrder(0);

        // 🔥 修复点：抛弃 card.cardImage.sprite，直接从万能的数据库中拿原图！
        if (cardImage != null && card != null && card.CardData != null)
        {
            cardImage.sprite = UACardDatabase.Instance.GetCardSprite(card.CardData.ImageUrl);
        }

        SetSelected(false);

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
        SetSelectionOrder(0);

        if (cardImage != null && viewCardData != null)
        {
            cardImage.sprite =
                UACardDatabase.Instance.GetCardSprite(viewCardData.ImageUrl);
        }

        SetSelected(false);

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
        UACardTemplate data = null;

        if (sourceCard != null)
            data = sourceCard.CardData;
        else if (topDeckItem != null)
            data = topDeckItem.CardData;
        else
            data = viewCardData;

        if (data != null && UABattleDetailPanel.Instance != null)
        {
            UABattleDetailPanel.Instance.ShowDetail(data);
        }
    }

    public void InitView(UACardTemplate cardData)
    {
        sourceCard = null;
        owner = null;
        topDeckItem = null;
        viewCardData = cardData;
        SetSelectionOrder(0);

        if (cardImage != null && cardData != null)
        {
            cardImage.sprite = UACardDatabase.Instance.GetCardSprite(cardData.ImageUrl);
        }

        SetSelected(false);

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.interactable = false;
        }
    }
}
