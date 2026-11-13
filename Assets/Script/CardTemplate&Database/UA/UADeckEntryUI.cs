using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class UADeckEntryUI : BaseDeckEntryUI<UACardTemplate>
{
    public TMP_Text cardNumberText;
    public Button increaseButton;
    public Button decreaseButton;

    public override void Setup(UACardTemplate data, int count, BaseDeckBuilderUI<UACardTemplate> ui)
    {
        if (cardImage != null) cardImage.enabled = true;
        base.Setup(data, count, ui);
        if (cardNumberText != null) cardNumberText.text = data.GetBaseCardId().Split('/')[^1];
        ConfigureQuantity(count);
    }

    public void SetupUnavailable(string id, int count, BaseDeckBuilderUI<UACardTemplate> ui)
    {
        cardId = id;
        currentData = null;
        deckBuilderUI = ui;
        if (cardImage != null) cardImage.enabled = false;
        if (cardNameText != null) cardNameText.text = id;
        if (cardNumberText != null) cardNumberText.text = "Unavailable card";
        ConfigureQuantity(count);
    }

    private void ConfigureQuantity(int count)
    {
        if (cardCountText != null)
        {
            cardCountText.gameObject.SetActive(true);
            cardCountText.text = count.ToString();
        }
        if (increaseButton != null)
        {
            increaseButton.interactable = currentData != null;
            increaseButton.onClick.RemoveListener(AddCopy);
            increaseButton.onClick.AddListener(AddCopy);
        }
        if (decreaseButton != null)
        {
            decreaseButton.onClick.RemoveListener(RemoveCopy);
            decreaseButton.onClick.AddListener(RemoveCopy);
        }
    }

    private void AddCopy() => deckBuilderUI?.AddCardToDeck(cardId);
    private void RemoveCopy() => deckBuilderUI?.RemoveCardFromDeck(cardId);

    protected override void OnSetupCustomUI(UACardTemplate data)
    {
        if (cardNameText != null) cardNameText.text = UACardDisplayText.Resolve(data).Name;
        // UA专属UI逻辑，比如显示BP、颜色等，暂时留空
    }

    public override void OnPointerClick(PointerEventData eventData)
    {
        // 左键单击 → 显示卡牌详情
        if (eventData.button == PointerEventData.InputButton.Left && currentData != null)
        {
            deckBuilderUI?.ShowCardDetail(currentData);
        }

        // 右键 → 从卡组移除一张
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            deckBuilderUI?.RemoveCardFromDeck(cardId);
        }
    }
}
