using FYP.CardContent;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public abstract class BaseBattleCardUI<T> : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler where T : CardTemplate
{
    [Header("基础 UI 绑定")]
    public Image cardImage;
    protected T currentData;

    public virtual void Init(T data)
    {
        currentData = data;
        if (cardImage != null)
        {
            CardArtBinder binder = GetComponent<CardArtBinder>() ??
                gameObject.AddComponent<CardArtBinder>();
            binder.Bind(cardImage, data.ImageUrl);
        }
        OnCustomInit(data);
    }

    // 留给子类做特定卡牌的初始化（比如初始化背面的卡背、特定框架等）
    protected virtual void OnCustomInit(T data) { }

    public virtual void OnPointerEnter(PointerEventData eventData)
    {
        // 通用放大上浮动效
        transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
        transform.localPosition += new Vector3(0, 20f, 0);

        NotifyDetailPanel(currentData); // 通知面板显示详情
    }

    public virtual void OnPointerExit(PointerEventData eventData)
    {
        // 恢复原状
        transform.localScale = Vector3.one;
        transform.localPosition -= new Vector3(0, 20f, 0);
    }

    // 抽象方法：因为具体通知哪个游戏的 DetailPanel，由子类决定
    protected abstract void NotifyDetailPanel(T data);
}
