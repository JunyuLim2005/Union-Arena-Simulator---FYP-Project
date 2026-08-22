using FYP.CardContent;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public abstract class BaseCardUI<T> : MonoBehaviour, IPointerClickHandler where T : CardTemplate
{
    [Header("»ù´¡ UI °ó¶¨")]
    public Image CardArtImage;

    protected T currentData;
    protected BaseDeckBuilderUI<T> manager;

    public virtual void SetupCard(T cardData, BaseDeckBuilderUI<T> uiManager)
    {
        currentData = cardData;
        manager = uiManager;

        if (CardArtImage != null)
        {
            CardArtImage.color = Color.white;
            CardArtBinder binder = GetComponent<CardArtBinder>() ??
                gameObject.AddComponent<CardArtBinder>();
            binder.Bind(CardArtImage, cardData.ImageUrl);
            gameObject.name = "Card_" + cardData.CardId;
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
