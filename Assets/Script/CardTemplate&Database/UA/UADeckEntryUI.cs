using UnityEngine.EventSystems;

public class UADeckEntryUI : BaseDeckEntryUI<UACardTemplate>
{
    protected override void OnSetupCustomUI(UACardTemplate data)
    {
        if (cardNameText != null) cardNameText.text = UACardDisplayText.Resolve(data).Name;
        // UA专属UI逻辑，比如显示BP、颜色等，暂时留空
    }

    public override void OnPointerClick(PointerEventData eventData)
    {
        // 左键单击 → 显示卡牌详情
        if (eventData.button == PointerEventData.InputButton.Left)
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
