using UnityEngine;

public class UABattleDetailPanel : BaseBattleDetailPanel<UACardTemplate>
{
    // UA专用的单例
    public static UABattleDetailPanel Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    protected override Sprite GetCardSprite(UACardTemplate data)
    {
        // 对接你已有的完美 Database
        return UACardDatabase.Instance.GetCardSprite(data.ImageUrl);
    }

    // UABattleDetailPanel 
    // UABattleDetailPanel 
    // UABattleDetailPanel 
    protected override void UpdateTextDisplay(UACardTemplate data)
    {
        if (effectText != null)
        {
            // 1. 【放弃反射，回归最稳固的直接读取】：一条一条检查，绝不漏掉
            string fullEffect = "";

            if (!string.IsNullOrEmpty(data.EffectText1)) fullEffect += data.EffectText1 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText2)) fullEffect += data.EffectText2 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText3)) fullEffect += data.EffectText3 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText4)) fullEffect += data.EffectText4 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText5)) fullEffect += data.EffectText5 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText6)) fullEffect += data.EffectText6 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText7)) fullEffect += data.EffectText7 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText8)) fullEffect += data.EffectText8 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText9)) fullEffect += data.EffectText9 + "\n";
            if (!string.IsNullOrEmpty(data.EffectText10)) fullEffect += data.EffectText10 + "\n";

            // 2. 拼接 Trigger 效果
            if (!string.IsNullOrEmpty(data.TriggerEffect))
            {
                fullEffect += "\n[Trigger] " + data.TriggerEffect;
            }

            // 清理末尾多余的空行
            fullEffect = fullEffect.TrimEnd();

            // 3. 展现最终组装的文本数据
            effectText.text = $"<b>【{data.Name}】</b>\n" +
                              $"BP: {data.BP} | 能量需求: {data.EnergyReq} | 消耗: {data.APConsumption}\n\n" +
                              $"[效果]\n{fullEffect}";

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