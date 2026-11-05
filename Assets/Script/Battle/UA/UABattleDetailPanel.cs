using UnityEngine;

public class UABattleDetailPanel : BaseBattleDetailPanel<UACardTemplate>
{
    // UA专用的单例
    public static UABattleDetailPanel Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    // UABattleDetailPanel 
    // UABattleDetailPanel 
    // UABattleDetailPanel 
    protected override void UpdateTextDisplay(UACardTemplate data)
    {
        if (effectText != null)
        {
            effectText.text = UACardDisplayText.FormatDetails(data);

            // 4. 强制 TextMeshPro 立刻重新计算最新高度
            effectText.ForceMeshUpdate();

            // 5. 强行让父物体（Content）重新排版，撑开滚动区域
            RectTransform contentRT = effectText.transform.parent as RectTransform;
            if (contentRT != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(effectText.rectTransform);
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(contentRT);

                // 每次切换新卡牌，滚动条自动重置回到最顶端
                contentRT.anchoredPosition = new Vector2(contentRT.anchoredPosition.x, 0);
            }
        }
    }
}
