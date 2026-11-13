using FYP.CardContent;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UAZoneViewerCardUI : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private Image cardImage;

    private UACardTemplate cardData;

    public void Init(UACardTemplate data)
    {
        cardData = data;

        if (cardImage != null && data != null)
        {
            CardArtBinder binder = GetComponent<CardArtBinder>() ??
                gameObject.AddComponent<CardArtBinder>();
            binder.Bind(cardImage, data.ImageUrl);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (cardData == null)
            return;

        if (UABattleDetailPanel.Instance != null)
        {
            UABattleDetailPanel.Instance.ShowDetail(cardData);
        }
    }
}
