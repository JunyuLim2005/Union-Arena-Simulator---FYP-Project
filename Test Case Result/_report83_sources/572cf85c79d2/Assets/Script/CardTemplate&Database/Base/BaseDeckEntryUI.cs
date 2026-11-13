using FYP.CardContent;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public abstract class BaseDeckEntryUI<T> : MonoBehaviour, IPointerClickHandler
    where T : CardTemplate
{
    [Header("基础UI绑定")]
    public Image cardImage;
    public TextMeshProUGUI cardNameText;
    public TextMeshProUGUI cardCountText;

    protected string cardId;
    protected T currentData;
    protected BaseDeckBuilderUI<T> deckBuilderUI;

    public virtual void Setup(T data, int count, BaseDeckBuilderUI<T> ui)
    {
        cardId = data.CardId;
        currentData = data;                     // 新增
        deckBuilderUI = ui;

        if (cardImage != null)
        {
            cardImage.color = Color.white;
            CardArtBinder binder = GetComponent<CardArtBinder>() ??
                gameObject.AddComponent<CardArtBinder>();
            binder.Bind(cardImage, data.ImageUrl);
        }

        if (cardNameText != null) cardNameText.text = data.Name;
        if (cardCountText != null)
        {
            if (count > 0) cardCountText.text = $"x{count}";
            else cardCountText.gameObject.SetActive(false);
        }

        OnSetupCustomUI(data);
    }

    // 子类可以重写，添加额外的UI绑定逻辑
    protected virtual void OnSetupCustomUI(T data) { }

    public virtual void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            deckBuilderUI?.ShowCardDetail(currentData);   // 左键显示详情

        if (eventData.button == PointerEventData.InputButton.Right)
            deckBuilderUI?.RemoveCardFromDeck(cardId);    // 右键移除
    }
}
