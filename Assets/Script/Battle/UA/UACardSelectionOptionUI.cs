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

        if (cardImage != null && card != null && card.cardImage != null)
        {
            cardImage.sprite = card.cardImage.sprite;
        }

        SetSelected(false);

        if (button != null)
        {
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
        if (sourceCard != null && sourceCard.CardData != null && UABattleDetailPanel.Instance != null)
        {
            UABattleDetailPanel.Instance.ShowDetail(sourceCard.CardData);
        }
    }
}