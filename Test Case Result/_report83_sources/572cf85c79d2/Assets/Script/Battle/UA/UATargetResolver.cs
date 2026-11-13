using System.Collections.Generic;
using UnityEngine;

public class UATargetResolver : MonoBehaviour
{
    public static UATargetResolver Instance { get; private set; }

    [SerializeField] private UABattleManager battleManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public List<UABattleCardUI> GetCandidates(UATargetRule rule, UABattleCardUI sourceCard)
    {
        List<UABattleCardUI> result = new();

        if (rule == null || battleManager == null)
            return result;

        if (rule.Zone != UATargetZone.Field &&
            rule.Zone != UATargetZone.FrontLine &&
            rule.Zone != UATargetZone.EnergyLine)
        {
            return result;
        }

        // 获取场上所有卡牌
        List<UABattleCardUI> fieldCards = battleManager.GetFieldCards(rule.Owner);
        Debug.Log($"[检索测试] UABattleManager 返回了 {fieldCards.Count} 张场上卡牌。"); // 🔥 新增监控

        foreach (UABattleCardUI card in fieldCards)
        {
            if (card == null || card.CardData == null)
                continue;

            Debug.Log($"[检索测试] 正在检查卡牌: {card.CardData.Name}, 其卡牌类型为: '{card.CardData.CardType}'"); // 🔥 新增监控

            if (rule.ExcludeSource && card == sourceCard)
            {
                Debug.Log($"[检索测试] 拦截: {card.CardData.Name} 是源卡牌(ExcludeSource=true)，被排除。"); // 🔥 新增监控
                continue;
            }

            if (!PassCardType(rule, card))
            {
                Debug.Log($"[检索测试] 拦截: {card.CardData.Name} 未通过卡牌类型检测！"); // 🔥 新增监控
                continue;
            }

            if (!PassBP(rule, card))
                continue;

            Debug.Log($"[检索测试] 成功！{card.CardData.Name} 已加入候选目标列表。"); // 🔥 新增监控
            result.Add(card);
        }

        return result;
    }
    private bool PassCardType(UATargetRule rule, UABattleCardUI card)
    {
        if (rule.CardType == UATargetCardType.Any)
            return true;

        if (rule.CardType == UATargetCardType.Character)
        {
            return card.CardData.CardType == "Character" ||
                   card.CardData.CardType == "キャラクター";
        }

        return true;
    }

    private bool PassBP(UATargetRule rule, UABattleCardUI card)
    {
        if (rule.MinBP.HasValue && card.CurrentBP < rule.MinBP.Value)
            return false;

        if (rule.MaxBP.HasValue && card.CurrentBP > rule.MaxBP.Value)
            return false;

        return true;
    }
}