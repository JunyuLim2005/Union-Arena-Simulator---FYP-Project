using UnityEngine;
using System.Collections.Generic;

public class UAActionExecutor : MonoBehaviour
{
    public static UAActionExecutor Instance { get; private set; }

    [SerializeField] private UABattleManager battleManager;
    [SerializeField] private UACardSelectionModalUI selectionModal;
    [SerializeField] private UATargetResolver targetResolver; // 统一放到顶部

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void ExecuteTriggerRules(UABattleCardUI sourceCard, UAEffectTrigger trigger)
    {
        if (sourceCard == null || sourceCard.CardData == null) return;

        var rules = UAEffectRuleDatabase.Instance.GetRulesByTrigger(sourceCard.CardData.CardId, trigger);
        if (rules == null || rules.Count == 0) return;

        foreach (var rule in rules)
        {
            ExecuteRule(rule, sourceCard);
        }
    }
    // 新的规则执行入口
    public void ExecuteRule(UAEffectRule rule, UABattleCardUI sourceCard)
    {
        if (rule == null) return;

        // 多选项拦截
        if (rule.ChoiceOptions != null && rule.ChoiceOptions.Count > 0)
        {
            Debug.Log($"[UAActionExecutor] 触发多选项: {rule.RuleId}");
            UAOptionSelectionModalUI.Instance.Open(
                rule.DisplayText,
                rule.ChoiceOptions,
                (chosenOptionRule) =>
                {
                    ExecuteSingleRule(chosenOptionRule, sourceCard);
                }
            );
            return;
        }

        ExecuteSingleRule(rule, sourceCard);
    }

    private void ExecuteSingleRule(UAEffectRule rule, UABattleCardUI sourceCard)
    {
        if (rule == null) return;

        UAEffectExecutionContext context = new UAEffectExecutionContext
        {
            SourceCard = sourceCard,
            Targets = new Dictionary<string, List<UABattleCardUI>>()
        };

        // 从第 0 个 Target 开始链式解析
        ResolveTargetsAndExecute(rule, context, 0);
    }

    private void ResolveTargetsAndExecute(UAEffectRule rule, UAEffectExecutionContext context, int targetIndex)
    {
        // 目标全部解析完成，开始执行 Actions
        if (rule.Targets == null || targetIndex >= rule.Targets.Count)
        {
            ExecuteActions(rule.Actions, context);
            return;
        }

        if (targetResolver == null || selectionModal == null)
        {
            Debug.LogError("[UAActionExecutor] 缺少 UATargetResolver 或 UACardSelectionModalUI 绑定！");
            return;
        }

        UATargetRule targetRule = rule.Targets[targetIndex];
        List<UABattleCardUI> candidates = targetResolver.GetCandidates(targetRule, context.SourceCard);

        // 如果找不到符合条件的目标，跳过当前目标，进行下一个目标的解析
        if (candidates == null || candidates.Count == 0)
        {
            Debug.LogWarning($"[UAActionExecutor] 找不到目标 {targetRule.Id}，跳过该选择。");
            ResolveTargetsAndExecute(rule, context, targetIndex + 1);
            return;
        }

        // 自动选择符合条件的所有卡牌
        if (targetRule.Selection == UATargetSelection.AllMatching)
        {
            context.Targets[targetRule.Id] = candidates;
            ResolveTargetsAndExecute(rule, context, targetIndex + 1);
            return;
        }

        // 玩家手动选择卡牌
        if (targetRule.Selection == UATargetSelection.PlayerChoice)
        {
            UACardSelectionRequest request = new UACardSelectionRequest
            {
                Title = "选择目标",
                Description = $"请选择 {targetRule.Amount} 张卡牌",
                ConfirmText = "确认",
                CancelText = "取消",
                MinSelectCount = targetRule.Optional ? 0 : targetRule.Amount,
                MaxSelectCount = targetRule.Amount,
                AllowCancel = targetRule.Optional,
                Cards = candidates,
                OnConfirm = selectedCards =>
                {
                    context.Targets[targetRule.Id] = selectedCards;
                    // 当前目标选完后，继续解析下一个目标
                    ResolveTargetsAndExecute(rule, context, targetIndex + 1);
                }
            };

            selectionModal.Open(request);
        }
    }

    private void ExecuteActions(List<UAEffectAction> actions, UAEffectExecutionContext context)
    {
        if (actions == null) return;
        foreach (UAEffectAction action in actions)
        {
            ExecuteAction(action, context);
        }
    }

    private void ExecuteAction(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (action == null) return;

        // 🔥 修复3: 移除了这里不讲理的 targetResolver/modal 强制判空，不再误杀 DrawCard 等无目标效果

        switch (action.Type)
        {
            case UAEffectActionType.DrawCard:
                ExecuteDrawCard(action);
                break;
            case UAEffectActionType.SendToOutside:
                ExecuteSendToOutside(action);
                break;
            case UAEffectActionType.ModifyBP:
                ExecuteModifyBP(action, context);
                break;
            case UAEffectActionType.MoveCard:
                ExecuteMoveCard(action, context);
                break;
            case UAEffectActionType.Active:
                ExecuteSetActive(action, context);
                break;
            case UAEffectActionType.Rest:
                ExecuteSetRest(action, context);
                break;
            case UAEffectActionType.Retire:
                ExecuteRetire(action, context);
                break;

            // 🔥 【修复1补全】：弹回手牌
            case UAEffectActionType.ReturnToHand:
                ExecuteReturnToHand(action, context);
                break;

            // 🔥 【修复1补全】：移出游戏（除外）
            case UAEffectActionType.RemoveFromGame:
                ExecuteRemoveFromGame(action, context);
                break;

            default:
                Debug.LogWarning($"[UAActionExecutor] 尚未支持的 Action: {action.Type}");
                break;
        }
    }

    private void ExecuteDrawCard(UAEffectAction action)
    {
        if (battleManager == null) return;

        int amount = Mathf.Max(1, action.Amount);
        for (int i = 0; i < amount; i++)
        {
            battleManager.DrawSingleCard();
        }
        Debug.Log($"[UAActionExecutor] 执行抽卡: {amount} 张");
    }

    private void ExecuteSendToOutside(UAEffectAction action)
    {
        if (battleManager == null || selectionModal == null) return;

        var handCards = battleManager.GetHandCards();

        // 🔥 修复5: 如果玩家手里没牌，就不打开丢牌面板，防止软死锁
        if (handCards.Count == 0)
        {
            Debug.Log("[UAActionExecutor] 手牌为0，无法执行丢弃。");
            return;
        }

        int amount = Mathf.Max(1, action.Amount);

        UACardSelectionRequest request = new UACardSelectionRequest
        {
            Title = "丢弃手牌",
            Description = $"请选择 {amount} 张手牌送入场外(墓地)。",
            ConfirmText = "丢弃",
            CancelText = "取消",
            MinSelectCount = amount,
            MaxSelectCount = amount,
            Cards = handCards,
            AllowCancel = false, // 强制丢弃不能取消
            OnConfirm = selectedCards =>
            {
                foreach (UABattleCardUI card in selectedCards)
                {
                    battleManager.DiscardHandCard(card);
                }
                Debug.Log($"[UAActionExecutor] 丢弃手牌完成: {selectedCards.Count} 张");
            }
        };

        selectionModal.Open(request);
    }

    private void ExecuteModifyBP(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context == null || string.IsNullOrEmpty(action.TargetRef)) return;
        if (!context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets)) return;

        foreach (UABattleCardUI target in targets)
        {
            if (target == null) continue;

            target.AddModifier(new UABattleCardModifier
            {
                Type = UABattleCardModifierType.ModifyBP,
                Value = action.Value,
                Duration = action.Duration,
                SourceRuleId = action.TargetRef
            });
            Debug.Log($"[UAActionExecutor] 给 {target.CardData.Name} 加 BP: {action.Value}, 当前BP={target.CurrentBP}");
        }
    }

    private void ExecuteMoveCard(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (battleManager == null)
            return;

        if (action.TargetRef == "Self")
        {
            if (context != null && context.SourceCard != null)
                battleManager.TryMoveCardToOtherLine(context.SourceCard);

            return;
        }

        if (context == null || string.IsNullOrEmpty(action.TargetRef))
            return;

        if (!context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets))
            return;

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            battleManager.TryMoveCardToOtherLine(target);
        }
    }

    private void ExecuteSetActive(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context != null && context.SourceCard != null)
        {
            context.SourceCard.SetRestedVisual(false); // 恢复未行动(竖置)状态
            Debug.Log($"[UAActionExecutor] {context.SourceCard.CardData.Name} 变为 Active");
        }
    }

    private void ExecuteSetRest(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets))
        {
            foreach (var target in targets)
            {
                if (target != null) target.SetRestedVisual(true);
            }
        }
    }

    private void ExecuteRetire(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context == null || string.IsNullOrEmpty(action.TargetRef)) return;
        if (!context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets)) return;

        foreach (UABattleCardUI target in targets)
        {
            if (target != null) battleManager.MoveFieldCardToGraveyard(target);
        }
    }
    
    private void ExecuteReturnToHand(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context == null || string.IsNullOrEmpty(action.TargetRef)) return;
        if (!context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets)) return;

        foreach (UABattleCardUI target in targets)
        {
            if (target != null) battleManager.ReturnFieldCardToHand(target);
        }
    }
    
    private void ExecuteRemoveFromGame(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context == null || string.IsNullOrEmpty(action.TargetRef)) return;
        if (!context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets)) return;

        foreach (UABattleCardUI target in targets)
        {
            if (target != null && target.CardData != null)
            {
                battleManager.MoveCardToRemoveArea(target.CardData);
                Destroy(target.gameObject);
            }
        }


    }
}