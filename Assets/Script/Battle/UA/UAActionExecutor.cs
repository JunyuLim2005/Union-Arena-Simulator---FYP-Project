using UnityEngine;
using System.Collections.Generic;
public class UAActionExecutor : MonoBehaviour
{
    public static UAActionExecutor Instance { get; private set; }

    [SerializeField] private UABattleManager battleManager;
    [SerializeField] private UACardSelectionModalUI selectionModal;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void ExecuteAction(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (targetResolver == null)
        {
            Debug.LogError("[UAActionExecutor] Missing UATargetResolver.");
            return;
        }

        if (selectionModal == null)
        {
            Debug.LogError("[UAActionExecutor] Missing UACardSelectionModalUI.");
            return;
        }
        
        if (action == null)
            return;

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

            default:
                Debug.LogWarning($"[UAActionExecutor] 尚未支持的 Action: {action.Type}");
                break;
        }
    }

    private void ExecuteDrawCard(UAEffectAction action)
    {
        if (battleManager == null)
        {
            Debug.LogError("[UAActionExecutor] 未绑定 UABattleManager，无法抽卡。");
            return;
        }

        int amount = Mathf.Max(1, action.Amount);

        for (int i = 0; i < amount; i++)
        {
            battleManager.DrawSingleCard();
        }

        Debug.Log($"[UAActionExecutor] 执行抽卡: {amount} 张");
    }

    private void ExecuteSendToOutside(UAEffectAction action)
    {
        if (battleManager == null)
        {
            Debug.LogError("[UAActionExecutor] 未绑定 UABattleManager，无法丢弃手牌。");
            return;
        }

        if (selectionModal == null)
        {
            Debug.LogError("[UAActionExecutor] 未绑定 UACardSelectionModalUI。");
            return;
        }

        int amount = Mathf.Max(1, action.Amount);
        var handCards = battleManager.GetHandCards();

        UACardSelectionRequest request = new UACardSelectionRequest
        {
            Title = "Select card to discard",
            Description = $"Select {amount} card from your hand and send it to Graveyard.",
            ConfirmText = "Discard",
            CancelText = "Cancel",
            MinSelectCount = amount,
            MaxSelectCount = amount,
            Cards = handCards,
            AllowCancel = false,
            OnConfirm = selectedCards =>
            {
                foreach (UABattleCardUI card in selectedCards)
                {
                    battleManager.DiscardHandCard(card);
                }

                Debug.Log($"[UAActionExecutor] 丢弃手牌完成: {selectedCards.Count} 张");
            },
            OnCancel = () =>
            {
                Debug.LogWarning("[UAActionExecutor] 玩家取消了丢弃选择。");
            }
        };

        selectionModal.Open(request);
    }

    private void ExecuteMoveCard(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (battleManager == null)
        {
            Debug.LogError("[UAActionExecutor] Missing UABattleManager.");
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
    [SerializeField] private UATargetResolver targetResolver;
    // 新的规则执行入口
    public void ExecuteRule(UAEffectRule rule, UABattleCardUI sourceCard)
    {
        if (rule == null) return;

        // 🔥 核心拦截：如果该规则包含多选项 (ChoiceOptions)
        if (rule.ChoiceOptions != null && rule.ChoiceOptions.Count > 0)
        {
            Debug.Log($"[UAActionExecutor] 触发多选项卡牌效果: {rule.RuleId}，准备打开选择面板。");

            // 呼叫 UI，等待玩家选择。选好后，把选中的“子规则”传回给 ExecuteSingleRule 执行
            UAOptionSelectionModalUI.Instance.Open(
                rule.DisplayText,
                rule.ChoiceOptions,
                (chosenOptionRule) =>
                {
                    ExecuteSingleRule(chosenOptionRule, sourceCard);
                }
            );
            return; // 拦截结束，直接 return 等待异步回调
        }

        // 如果没有子选项（普通效果），直接进入单一规则结算
        ExecuteSingleRule(rule, sourceCard);
    }

    // 🔥 把你原本写在 ExecuteRule 里的全部逻辑，原封不动地搬进这个新方法里！
    private void ExecuteSingleRule(UAEffectRule rule, UABattleCardUI sourceCard)
    {
        if (rule == null)
            return;

        UAEffectExecutionContext context = new UAEffectExecutionContext
        {
            SourceCard = sourceCard
        };

        if (rule.Targets == null || rule.Targets.Count == 0)
        {
            ExecuteActions(rule.Actions, context);
            return;
        }

        if (targetResolver == null)
        {
            Debug.LogError("[UAActionExecutor] Missing UATargetResolver.");
            return;
        }

        if (selectionModal == null)
        {
            Debug.LogError("[UAActionExecutor] Missing UACardSelectionModalUI.");
            return;
        }

        UATargetRule targetRule = rule.Targets[0];

        List<UABattleCardUI> candidates = targetResolver.GetCandidates(targetRule, sourceCard);

        if (targetRule.Selection == UATargetSelection.AllMatching)
        {
            context.Targets[targetRule.Id] = candidates;
            ExecuteActions(rule.Actions, context);
            return;
        }

        if (targetRule.Selection == UATargetSelection.PlayerChoice)
        {
            UACardSelectionRequest request = new UACardSelectionRequest
            {
                Title = "Select target",
                Description = "Select a character.",
                ConfirmText = "Confirm",
                CancelText = "Cancel",
                MinSelectCount = targetRule.Amount,
                MaxSelectCount = targetRule.Amount,
                AllowCancel = targetRule.Optional,
                Cards = candidates,
                OnConfirm = selectedCards =>
                {
                    context.Targets[targetRule.Id] = selectedCards;
                    ExecuteActions(rule.Actions, context);
                }
            };

            selectionModal.Open(request);
        }
    }
    

    private void ExecuteActions(List<UAEffectAction> actions, UAEffectExecutionContext context)
    {
        foreach (UAEffectAction action in actions)
        {
            ExecuteAction(action, context);
        }
    }
    private void ExecuteModifyBP(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (context == null || string.IsNullOrEmpty(action.TargetRef))
            return;

        if (!context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets))
            return;

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.AddModifier(new UABattleCardModifier
            {
                Type = UABattleCardModifierType.ModifyBP,
                Value = action.Value,
                Duration = action.Duration,
                SourceRuleId = action.TargetRef
            });

            Debug.Log($"[UAActionExecutor] ModifyBP {target.CardData.Name}: {action.Value}, CurrentBP={target.CurrentBP}");
        }
    }
}