using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UACardSelectionOptionUI : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private Image cardImage;
    [SerializeField] private GameObject selectedFrame;
    [SerializeField] private Button button;

    private UABattleCardUI sourceCard;
    private UACardSelectionModalUI owner;

    public UABattleCardUI SourceCard => sourceCard;

    public void Init(UABattleCardUI card, UACardSelectionModalUI modal)
    {
        sourceCard = card;
        owner = modal;
        viewCardData = null;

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
    }
    public void SetSelected(bool selected)
    {
        if (selectedFrame != null)
            selectedFrame.SetActive(selected);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        UACardTemplate data = null;

        if (sourceCard != null)
            data = sourceCard.CardData;
        else
            data = viewCardData;

        if (data != null && UABattleDetailPanel.Instance != null)
        {
            UABattleDetailPanel.Instance.ShowDetail(data);
        }
    }

    private UACardTemplate viewCardData;

    public void InitView(UACardTemplate cardData)
    {
        sourceCard = null;
        owner = null;
        viewCardData = cardData;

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