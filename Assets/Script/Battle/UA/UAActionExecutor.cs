using UnityEngine;
using System;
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
                "Choose an effect",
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
                Title = "Choose a target",
                Description = $"Choose {targetRule.Amount} card(s)",
                ConfirmText = "Confirm selection",
                CancelText = "Cancel",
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
        ExecuteActions(actions, context, 0);
    }

    private void ExecuteActions(
        List<UAEffectAction> actions,
        UAEffectExecutionContext context,
        int actionIndex)
    {
        if (actions == null || actionIndex >= actions.Count)
            return;

        UAEffectAction action = actions[actionIndex];
        if (action == null)
        {
            ExecuteActions(actions, context, actionIndex + 1);
            return;
        }

        Action continueWithNext =
            () => ExecuteActions(actions, context, actionIndex + 1);

        if (action.Type == UAEffectActionType.SendToOutside)
        {
            ExecuteSendToOutside(action, continueWithNext);
            return;
        }

        if (action.Type == UAEffectActionType.LookTopDeck)
        {
            ExecuteLookTopDeck(action, continueWithNext);
            return;
        }

        if (action.Type == UAEffectActionType.SearchFromTopDeck)
        {
            ExecuteSearchFromTopDeck(action, continueWithNext);
            return;
        }

        ExecuteAction(action, context);
        continueWithNext();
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
                ExecuteSendToOutside(action, null);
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
            case UAEffectActionType.ReturnToHand:
                ExecuteReturnToHand(action, context);
                break;
            case UAEffectActionType.RemoveFromGame:
                ExecuteRemoveFromGame(action, context);
                break;
            case UAEffectActionType.GainKeyword:
                ExecuteGainKeyword(action, context);
                break;
            case UAEffectActionType.LoseKeyword:
                ExecuteLoseKeyword(action, context);
                break;
            case UAEffectActionType.BlockRestriction:
                ExecuteBlockRestriction(action, context);
                break;
            case UAEffectActionType.PreventNextActive:
                ExecutePreventNextActive(action, context);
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

    private void ExecuteSendToOutside(
        UAEffectAction action,
        Action onComplete)
    {
        if (battleManager == null || selectionModal == null)
        {
            onComplete?.Invoke();
            return;
        }

        var handCards = battleManager.GetHandCards();

        if (handCards.Count == 0)
        {
            Debug.Log("[UAActionExecutor] 手牌为0，无法执行丢弃。");
            onComplete?.Invoke();
            return;
        }

        int amount = Mathf.Min(
            Mathf.Max(1, action.Amount),
            handCards.Count);

        UACardSelectionRequest request = new UACardSelectionRequest
        {
            Title = "Discard cards",
            Description = $"Choose {amount} card(s) to move to the sideline",
            ConfirmText = "Discard",
            CancelText = "Cancel",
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
                onComplete?.Invoke();
            }
        };

        selectionModal.Open(request);
    }

    private void ExecuteLookTopDeck(
        UAEffectAction action,
        Action onComplete)
    {
        if (battleManager == null || selectionModal == null)
        {
            Debug.LogError(
                "[UAActionExecutor] LookTopDeck 缺少 BattleManager 或选择窗口绑定。");
            onComplete?.Invoke();
            return;
        }

        UATopDeckLookSession session;

        try
        {
            session = battleManager.BeginTopDeckLook(
                Mathf.Max(0, action.Amount));
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"[UAActionExecutor] 无法开始查看牌库顶部: {exception.Message}");
            onComplete?.Invoke();
            return;
        }

        List<UATopDeckSelectionItem> viewedCards = new();

        foreach (UATopDeckCardRef cardRef in session.Cards)
        {
            UACardTemplate cardData =
                battleManager.GetRuntimeCardData(cardRef.CardId);

            if (cardData == null)
            {
                battleManager.CancelTopDeckLook(session);
                Debug.LogError(
                    $"[UAActionExecutor] 找不到牌库卡牌数据: {cardRef.CardId}");
                onComplete?.Invoke();
                return;
            }

            viewedCards.Add(
                new UATopDeckSelectionItem(cardRef, cardData));
        }

        if (viewedCards.Count == 0)
        {
            CommitTopDeckLook(
                session,
                new List<UATopDeckCardRef>(),
                new List<UATopDeckCardRef>(),
                onComplete);
            return;
        }

        int maxOutsideCount =
            Mathf.Clamp(action.Value, 0, viewedCards.Count);

        if (maxOutsideCount == 0)
        {
            ChooseTopDeckOrder(
                session,
                viewedCards,
                new List<UATopDeckCardRef>(),
                new List<UATopDeckCardRef>(),
                onComplete);
            return;
        }

        UATopDeckSelectionRequest request =
            new UATopDeckSelectionRequest
            {
                Title = "Choose cards from the top of the deck",
                Description =
                    $"Choose up to {maxOutsideCount} card(s) for the removal area",
                ConfirmText = "Confirm selection",
                CancelText = "Cancel",
                MinSelectCount = 0,
                MaxSelectCount = maxOutsideCount,
                AllowCancel = false,
                ShowSelectionOrder = false,
                Cards = new List<UATopDeckSelectionItem>(viewedCards),
                OnConfirm = selectedItems =>
                {
                    List<UATopDeckCardRef> outsideCards = new();
                    List<UATopDeckSelectionItem> remainingCards =
                        new List<UATopDeckSelectionItem>(viewedCards);

                    foreach (UATopDeckSelectionItem item in selectedItems)
                    {
                        outsideCards.Add(item.CardRef);
                        remainingCards.Remove(item);
                    }

                    ChooseTopDeckOrder(
                        session,
                        remainingCards,
                        outsideCards,
                        new List<UATopDeckCardRef>(),
                        onComplete);
                }
            };

        selectionModal.Open(request);
    }

    private void ChooseTopDeckOrder(
        UATopDeckLookSession session,
        List<UATopDeckSelectionItem> remainingCards,
        List<UATopDeckCardRef> outsideCards,
        List<UATopDeckCardRef> orderedTopCards,
        Action onComplete)
    {
        if (remainingCards.Count == 0)
        {
            CommitTopDeckLook(
                session,
                outsideCards,
                orderedTopCards,
                onComplete);
            return;
        }

        if (remainingCards.Count == 1)
        {
            orderedTopCards.Add(remainingCards[0].CardRef);
            CommitTopDeckLook(
                session,
                outsideCards,
                orderedTopCards,
                onComplete);
            return;
        }

        UATopDeckSelectionRequest request =
            new UATopDeckSelectionRequest
            {
                Title = "Order cards on top of the deck",
                Description =
                    "Select cards in top-to-bottom order",
                ConfirmText = "Confirm order",
                CancelText = "Cancel",
                MinSelectCount = remainingCards.Count,
                MaxSelectCount = remainingCards.Count,
                AllowCancel = false,
                ShowSelectionOrder = true,
                Cards = new List<UATopDeckSelectionItem>(remainingCards),
                OnConfirm = selectedItems =>
                {
                    orderedTopCards.Clear();

                    foreach (UATopDeckSelectionItem selected in selectedItems)
                        orderedTopCards.Add(selected.CardRef);

                    CommitTopDeckLook(
                        session,
                        outsideCards,
                        orderedTopCards,
                        onComplete);
                }
            };

        selectionModal.Open(request);
    }

    private void CommitTopDeckLook(
        UATopDeckLookSession session,
        List<UATopDeckCardRef> outsideCards,
        List<UATopDeckCardRef> orderedTopCards,
        Action onComplete)
    {
        if (!battleManager.TryCommitTopDeckLook(
                session,
                outsideCards,
                orderedTopCards,
                out string error))
        {
            battleManager.CancelTopDeckLook(session);
            Debug.LogError(
                $"[UAActionExecutor] 提交牌库顶部选择失败: {error}");
        }
        else
        {
            Debug.Log(
                $"[UAActionExecutor] 牌库顶部处理完成，场外 {outsideCards.Count} 张，" +
                $"牌库顶 {orderedTopCards.Count} 张。");
        }

        onComplete?.Invoke();
    }

    private void ExecuteSearchFromTopDeck(
        UAEffectAction action,
        Action onComplete)
    {
        bool hasCompleted = false;
        Action completeOnce = () =>
        {
            if (hasCompleted)
                return;

            hasCompleted = true;
            onComplete?.Invoke();
        };

        if (action == null ||
            battleManager == null ||
            selectionModal == null)
        {
            Debug.LogError(
                "[UAActionExecutor] SearchFromTopDeck is missing required bindings.");
            completeOnce();
            return;
        }

        UATopDeckLookSession session;

        try
        {
            session = battleManager.BeginTopDeckLook(
                Mathf.Max(0, action.Amount));
        }
        catch (Exception exception)
        {
            Debug.LogError(
                $"[UAActionExecutor] Could not begin SearchFromTopDeck: {exception.Message}");
            completeOnce();
            return;
        }

        List<UATopDeckSelectionItem> viewedCards = new();

        try
        {
            foreach (UATopDeckCardRef cardRef in session.Cards)
            {
                UACardTemplate cardData =
                    battleManager.GetRuntimeCardData(cardRef.CardId);

                if (cardData == null)
                {
                    FailTopDeckSearch(
                        session,
                        $"[UAActionExecutor] SearchFromTopDeck could not resolve card: {cardRef.CardId}",
                        completeOnce);
                    return;
                }

                bool selectable = UACardSearchFilter.Matches(
                    cardData,
                    action.CardType,
                    action.NameContainsAny);

                viewedCards.Add(
                    new UATopDeckSelectionItem(
                        cardRef,
                        cardData,
                        selectable));
            }
        }
        catch (Exception exception)
        {
            FailTopDeckSearch(
                session,
                $"[UAActionExecutor] SearchFromTopDeck resolve failed: {exception.Message}",
                completeOnce);
            return;
        }

        if (viewedCards.Count == 0)
        {
            CommitTopDeckSearch(
                action,
                session,
                new List<UATopDeckCardRef>(),
                new List<UATopDeckCardRef>(),
                completeOnce);
            return;
        }

        UATopDeckSelectionRequest request =
            new UATopDeckSelectionRequest
            {
                Title = $"Look at the top {action.Amount} cards of the deck",
                Description =
                    $"Choose up to {Mathf.Max(0, action.Value)} matching card(s) to add to your hand",
                ConfirmText = "Confirm selection",
                CancelText = "Cancel",
                MinSelectCount = 0,
                MaxSelectCount =
                    Mathf.Clamp(action.Value, 0, viewedCards.Count),
                AllowCancel = false,
                ShowSelectionOrder = false,
                Cards = new List<UATopDeckSelectionItem>(viewedCards),
                OnConfirm = selectedItems =>
                {
                    try
                    {
                        if (selectedItems == null ||
                            selectedItems.Count >
                                Mathf.Max(0, action.Value))
                        {
                            FailTopDeckSearch(
                                session,
                                "[UAActionExecutor] SearchFromTopDeck returned an invalid selection count.",
                                completeOnce);
                            return;
                        }

                        foreach (UATopDeckSelectionItem selected in
                                 selectedItems)
                        {
                            if (selected == null ||
                                !selected.IsSelectable ||
                                !UACardSearchFilter.Matches(
                                    selected.CardData,
                                    action.CardType,
                                    action.NameContainsAny))
                            {
                                FailTopDeckSearch(
                                    session,
                                    "[UAActionExecutor] SearchFromTopDeck returned an ineligible card.",
                                    completeOnce);
                                return;
                            }
                        }

                        List<UATopDeckCardRef> handCards = new();
                        List<UATopDeckSelectionItem> remainingCards =
                            new(viewedCards);

                        foreach (UATopDeckSelectionItem selected in
                                 selectedItems)
                        {
                            handCards.Add(selected.CardRef);
                            remainingCards.Remove(selected);
                        }

                        ChooseBottomDeckOrder(
                            action,
                            session,
                            remainingCards,
                            handCards,
                            completeOnce);
                    }
                    catch (Exception exception)
                    {
                        FailTopDeckSearch(
                            session,
                            $"[UAActionExecutor] SearchFromTopDeck confirmation failed: {exception.Message}",
                            completeOnce);
                    }
                }
            };

        try
        {
            selectionModal.Open(request);
        }
        catch (Exception exception)
        {
            FailTopDeckSearch(
                session,
                $"[UAActionExecutor] Could not open SearchFromTopDeck selection: {exception.Message}",
                completeOnce);
        }
    }

    private void ChooseBottomDeckOrder(
        UAEffectAction action,
        UATopDeckLookSession session,
        List<UATopDeckSelectionItem> remainingCards,
        List<UATopDeckCardRef> handCards,
        Action onComplete)
    {
        if (remainingCards == null || handCards == null)
        {
            FailTopDeckSearch(
                session,
                "[UAActionExecutor] SearchFromTopDeck has an invalid bottom-order state.",
                onComplete);
            return;
        }

        List<UATopDeckCardRef> bottomCards = new();

        if (remainingCards.Count <= 1)
        {
            if (remainingCards.Count == 1)
            {
                UATopDeckSelectionItem remaining = remainingCards[0];

                if (remaining == null || remaining.CardRef == null)
                {
                    FailTopDeckSearch(
                        session,
                        "[UAActionExecutor] SearchFromTopDeck has an invalid remaining card.",
                        onComplete);
                    return;
                }

                bottomCards.Add(remaining.CardRef);
            }

            CommitTopDeckSearch(
                action,
                session,
                handCards,
                bottomCards,
                onComplete);
            return;
        }

        List<UATopDeckSelectionItem> orderableCards = new();

        foreach (UATopDeckSelectionItem remaining in remainingCards)
        {
            if (remaining == null ||
                remaining.CardRef == null ||
                remaining.CardData == null)
            {
                FailTopDeckSearch(
                    session,
                    "[UAActionExecutor] SearchFromTopDeck has an invalid remaining card.",
                    onComplete);
                return;
            }

            orderableCards.Add(
                new UATopDeckSelectionItem(
                    remaining.CardRef,
                    remaining.CardData));
        }

        UATopDeckSelectionRequest request =
            new UATopDeckSelectionRequest
            {
                Title = "Order cards on the bottom of the deck",
                Description =
                    "Select cards in top-to-bottom order",
                ConfirmText = "Confirm order",
                CancelText = "Cancel",
                MinSelectCount = orderableCards.Count,
                MaxSelectCount = orderableCards.Count,
                AllowCancel = false,
                ShowSelectionOrder = true,
                Cards =
                    new List<UATopDeckSelectionItem>(orderableCards),
                OnConfirm = selectedItems =>
                {
                    try
                    {
                        if (selectedItems == null ||
                            selectedItems.Count != orderableCards.Count)
                        {
                            FailTopDeckSearch(
                                session,
                                "[UAActionExecutor] SearchFromTopDeck returned an invalid bottom order.",
                                onComplete);
                            return;
                        }

                        List<UATopDeckSelectionItem> unmatchedCards =
                            new(orderableCards);
                        bottomCards.Clear();

                        foreach (UATopDeckSelectionItem selected in
                                 selectedItems)
                        {
                            if (selected == null ||
                                !unmatchedCards.Remove(selected))
                            {
                                FailTopDeckSearch(
                                    session,
                                    "[UAActionExecutor] SearchFromTopDeck returned an invalid bottom card.",
                                    onComplete);
                                return;
                            }

                            bottomCards.Add(selected.CardRef);
                        }

                        CommitTopDeckSearch(
                            action,
                            session,
                            handCards,
                            bottomCards,
                            onComplete);
                    }
                    catch (Exception exception)
                    {
                        FailTopDeckSearch(
                            session,
                            $"[UAActionExecutor] SearchFromTopDeck bottom confirmation failed: {exception.Message}",
                            onComplete);
                    }
                }
            };

        try
        {
            selectionModal.Open(request);
        }
        catch (Exception exception)
        {
            FailTopDeckSearch(
                session,
                $"[UAActionExecutor] Could not open bottom-order selection: {exception.Message}",
                onComplete);
        }
    }

    private void CommitTopDeckSearch(
        UAEffectAction action,
        UATopDeckLookSession session,
        List<UATopDeckCardRef> handCards,
        List<UATopDeckCardRef> bottomCards,
        Action onComplete)
    {
        try
        {
            if (action == null ||
                handCards == null ||
                bottomCards == null ||
                handCards.Count > Mathf.Max(0, action.Value))
            {
                FailTopDeckSearch(
                    session,
                    "[UAActionExecutor] SearchFromTopDeck has an invalid commit count.",
                    onComplete);
                return;
            }

            foreach (UATopDeckCardRef handCard in handCards)
            {
                UACardTemplate cardData =
                    handCard == null
                        ? null
                        : battleManager.GetRuntimeCardData(handCard.CardId);

                if (!UACardSearchFilter.Matches(
                        cardData,
                        action.CardType,
                        action.NameContainsAny))
                {
                    FailTopDeckSearch(
                        session,
                        "[UAActionExecutor] SearchFromTopDeck has an ineligible commit card.",
                        onComplete);
                    return;
                }
            }

            UATopDeckSearchCommitRequest request = new(
                session,
                handCards,
                bottomCards,
                Mathf.Max(0, action.Value),
                action.CardType,
                action.NameContainsAny);

            if (!battleManager.TryCommitTopDeckSearch(
                    request,
                    out string error))
            {
                FailTopDeckSearch(
                    session,
                    $"[UAActionExecutor] SearchFromTopDeck commit failed: {error}",
                    onComplete);
                return;
            }

            Debug.Log(
                $"[UAActionExecutor] SearchFromTopDeck completed: " +
                $"hand {handCards.Count}, bottom {bottomCards.Count}.");
            onComplete?.Invoke();
        }
        catch (Exception exception)
        {
            FailTopDeckSearch(
                session,
                $"[UAActionExecutor] SearchFromTopDeck commit threw: {exception.Message}",
                onComplete);
        }
    }

    private void FailTopDeckSearch(
        UATopDeckLookSession session,
        string message,
        Action onComplete)
    {
        try
        {
            if (battleManager != null &&
                battleManager.IsTopDeckLookActive)
            {
                battleManager.CancelTopDeckLook(session);
            }

            Debug.LogError(message);
        }
        finally
        {
            onComplete?.Invoke();
        }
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
        List<UABattleCardUI> targets = GetActionTargets(action, context, true);

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.SetRestedVisual(false);
            Debug.Log($"[UAActionExecutor] {target.CardData.Name} becomes Active.");
        }
    }

    private void ExecuteSetRest(UAEffectAction action, UAEffectExecutionContext context)
    {
        List<UABattleCardUI> targets = GetActionTargets(action, context, true);

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.SetRestedVisual(true);
            Debug.Log($"[UAActionExecutor] {target.CardData.Name} becomes Rested.");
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

    private List<UABattleCardUI> GetActionTargets(UAEffectAction action, UAEffectExecutionContext context, bool defaultToSource = false)
    {
        List<UABattleCardUI> result = new();

        if (context == null)
            return result;

        if (action.TargetRef == "Self")
        {
            if (context.SourceCard != null)
                result.Add(context.SourceCard);

            return result;
        }

        if (!string.IsNullOrEmpty(action.TargetRef) &&
            context.Targets != null &&
            context.Targets.TryGetValue(action.TargetRef, out List<UABattleCardUI> targets))
        {
            result.AddRange(targets);
            return result;
        }

        if (defaultToSource && context.SourceCard != null)
            result.Add(context.SourceCard);

        return result;
    }

    private void ExecuteGainKeyword(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(action.Keyword))
            return;

        List<UABattleCardUI> targets = GetActionTargets(action, context, true);

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.GainKeyword(action.Keyword, action.Duration, action.TargetRef);
            Debug.Log($"[UAActionExecutor] {target.CardData.Name} gains keyword: {action.Keyword}");
        }
    }

    private void ExecuteLoseKeyword(UAEffectAction action, UAEffectExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(action.Keyword))
            return;

        List<UABattleCardUI> targets = GetActionTargets(action, context, true);

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.LoseKeyword(action.Keyword, action.Duration, action.TargetRef);
            Debug.Log($"[UAActionExecutor] {target.CardData.Name} loses keyword: {action.Keyword}");
        }
    }

    private void ExecuteBlockRestriction(UAEffectAction action, UAEffectExecutionContext context)
    {
        List<UABattleCardUI> targets = GetActionTargets(action, context, true);

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.AddModifier(new UABattleCardModifier
            {
                Type = UABattleCardModifierType.BlockRestriction,
                MinBP = action.MinBP,
                MaxBP = action.MaxBP,
                BlockRestrictionType = action.BlockRestrictionType,
                Duration = action.Duration,
                SourceRuleId = action.TargetRef
            });

            Debug.Log($"[UAActionExecutor] Added block restriction to {target.CardData.Name}");
        }
    }

    private void ExecutePreventNextActive(UAEffectAction action, UAEffectExecutionContext context)
    {
        List<UABattleCardUI> targets = GetActionTargets(action, context, true);

        foreach (UABattleCardUI target in targets)
        {
            if (target == null)
                continue;

            target.AddModifier(new UABattleCardModifier
            {
                Type = UABattleCardModifierType.PreventNextActive,
                Duration = UAEffectDuration.NextActiveTiming,
                SourceRuleId = action.TargetRef
            });

            Debug.Log($"[UAActionExecutor] {target.CardData.Name} cannot active at next active timing.");
        }
    }

}

