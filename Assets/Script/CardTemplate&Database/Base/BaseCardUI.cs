using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public abstract class BaseCardUI<T> : MonoBehaviour, IPointerClickHandler where T : CardTemplate
{
    [Header("基础 UI 绑定")]
    public Image CardArtImage;

    protected T currentData;
    protected BaseDeckBuilderUI<T> manager;

    public virtual void SetupCard(T cardData, Sprite cardSprite, BaseDeckBuilderUI<T> uiManager)
    {
        currentData = cardData;
        manager = uiManager;

        if (cardSprite != null && CardArtImage != null)
        {
            CardArtImage.sprite = cardSprite;
            CardArtImage.color = Color.white;
            gameObject.name = "Card_" + cardData.CardId;
        }
        else if (cardSprite == null)
        {
            Debug.LogWarning($"卡牌 {cardData.CardId} 没有找到本地图片！");
        }
        OnSetupCustomUI(cardData);
    }

    protected virtual void OnSetupCustomUI(T cardData) { }

    public virtual void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            if (eventData.clickCount == 1) OnSingleClick();
            else if (eventData.clickCount == 2) OnDoubleClick();
        }
    }

    protected virtual void OnSingleClick()
    {
        if (manager != null && currentData != null) manager.ShowCardDetail(currentData);
    }

    protected virtual void OnDoubleClick()
    {
        if (manager != null && currentData != null) manager.AddCardToDeck(currentData.CardId);
    }
}