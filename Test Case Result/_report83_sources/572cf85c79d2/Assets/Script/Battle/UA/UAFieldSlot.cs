using UnityEngine;
using UnityEngine.EventSystems;
using FYP.UA.MatchCore;
using System;

public class UAFieldSlot : MonoBehaviour, IDropHandler
{
    [SerializeField] private UABattleManager battleManager;
    [SerializeField] private CardZone targetZone = CardZone.FrontLine;

    public event Action<UAFieldSlot, UABattleCardUI> DropIntent;

    public void OnDrop(PointerEventData eventData)
    {
        GameObject droppedObj = eventData.pointerDrag;
        if (droppedObj == null) return;

        UABattleCardUI draggedCard = droppedObj.GetComponent<UABattleCardUI>();
        if (draggedCard == null) return;

        DropIntent?.Invoke(this, draggedCard);
        if (UAInputCommandAdapter.IsAuthoritativeScene)
        {
            UABattleCardUI occupied = GetComponentInChildren<UABattleCardUI>();
            battleManager?.InputCommandAdapter?.ReportDropIntent(
                draggedCard.PresentationKey,
                ResolveTargetZone(),
                occupied != null ? occupied.PresentationKey : null,
                transform.GetSiblingIndex());
            return;
        }

        UABattleCardUI existingCard = GetComponentInChildren<UABattleCardUI>();
        UACardTemplate cardData = draggedCard.CardData;

        if (draggedCard.IsOnField)
        {
            if (UARuleManager.Instance == null || !UARuleManager.Instance.CanManualMoveFieldCard())
            {
                Debug.LogWarning("[Move] Field cards can only be moved during MOVE PHASE.");
                return;
            }

            if (existingCard != null)
            {
                Debug.LogWarning("[Move] Target slot already has a card.");
                return;
            }

            if (battleManager == null)
            {
                Debug.LogError("[Move] BattleManager is not assigned on this field slot.");
                return;
            }

            if (battleManager != null)
            {
                battleManager.TryManualMoveCardToSlot(draggedCard, this.transform);
            }

            return;
        }
        if (existingCard != null)
        {
            if (UARuleManager.Instance == null || !UARuleManager.Instance.CanPlayCard(cardData))
            {
                Debug.LogWarning("[Raid] Cannot raid. AP or Energy is not enough.");
                return;
            }

            if (battleManager != null)
            {
                UARuleManager.Instance.PayCostForCard(cardData);

                battleManager.PerformGenericRaid(
                    draggedCard,
                    existingCard,
                    () =>
                    {
                        UAActionExecutor.Instance.ExecuteTriggerRules(draggedCard, UAEffectTrigger.OnRaid);
                    }
                );
            }

            return;
        }

        if (UARuleManager.Instance.CanPlayCard(cardData))
        {
            UARuleManager.Instance.PayCostForCard(cardData);

            battleManager.PlaceCardInSlot(draggedCard, this.transform);
            draggedCard.transform.localScale = Vector3.one;
            draggedCard.transform.localRotation = Quaternion.identity;
            draggedCard.SetOnField(true);
            draggedCard.SetRestedVisual(true);
        }
        else
        {
            Debug.LogWarning("Card cannot be played.");
            return;
        }

        if (UAEffectRuleDatabase.Instance != null)
        {
            var onPlayRules = UAEffectRuleDatabase.Instance.GetRulesByTrigger(cardData.CardId, UAEffectTrigger.OnPlay);
            Debug.Log($"[RuleTest] Card {cardData.CardId} found OnPlay rules: {onPlayRules.Count}");

            foreach (var rule in onPlayRules)
            {
                Debug.Log($"[RuleTest] RuleId={rule.RuleId}, ActionCount={rule.Actions.Count}");
                UAActionExecutor.Instance.ExecuteRule(rule, draggedCard);
            }
        }
        else
        {
            Debug.LogError("[RuleTest] UAEffectRuleDatabase.Instance is null.");
        }
    }

    private CardZone ResolveTargetZone()
    {
        if (targetZone != CardZone.FrontLine)
            return targetZone;

        Transform current = transform;
        while (current != null)
        {
            if (current.name.IndexOf("Energy", StringComparison.OrdinalIgnoreCase)
                >= 0)
                return CardZone.EnergyLine;
            current = current.parent;
        }
        return CardZone.FrontLine;
    }
}
