using UnityEngine;
using UnityEngine.EventSystems;

public class UAFieldSlot : MonoBehaviour, IDropHandler
{
    [SerializeField] private UABattleManager battleManager;
    public void OnDrop(PointerEventData eventData)
    {
        GameObject droppedObj = eventData.pointerDrag;
        if (droppedObj == null) return;

        UABattleCardUI draggedCard = droppedObj.GetComponent<UABattleCardUI>();
        if (draggedCard == null) return;

        UABattleCardUI existingCard = GetComponentInChildren<UABattleCardUI>();
        UACardTemplate cardData = draggedCard.CardData;

        if (draggedCard.IsOnField)
        {
            if (existingCard != null)
            {
                Debug.LogWarning("[Move] Target slot already has a card.");
                return;
            }

            battleManager.PlaceCardInSlot(draggedCard, this.transform);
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
}
