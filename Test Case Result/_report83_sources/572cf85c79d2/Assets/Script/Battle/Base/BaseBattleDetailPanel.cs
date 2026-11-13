using FYP.CardContent;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public abstract class BaseBattleDetailPanel<T> : MonoBehaviour where T : CardTemplate
{
    [Header("通用详情 UI 绑定")]
    public Image bigCardImage;
    public TextMeshProUGUI effectText;

    public virtual void ShowDetail(T data)
    {
        if (data == null) return;

        // 1. 获取并设置通用大图
        if (bigCardImage != null)
        {
            CardArtBinder binder = GetComponent<CardArtBinder>() ??
                gameObject.AddComponent<CardArtBinder>();
            binder.Bind(bigCardImage, data.ImageUrl);
        }

        // 2. 调用子类的特定文本排版
        UpdateTextDisplay(data);
    }

    // 抽象方法：不同游戏获取图片和排版文字的方式不同
    protected abstract void UpdateTextDisplay(T data);
}
