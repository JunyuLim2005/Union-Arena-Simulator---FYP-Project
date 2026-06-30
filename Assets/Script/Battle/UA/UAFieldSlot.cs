using UnityEngine;
using UnityEngine.EventSystems;

public class UAFieldSlot : MonoBehaviour, IDropHandler
{
    public void OnDrop(PointerEventData eventData)
    {
        GameObject droppedObj = eventData.pointerDrag;
        if (droppedObj == null) return;

        UABattleCardUI draggedCard = droppedObj.GetComponent<UABattleCardUI>();

        if (draggedCard != null)
        {
            if (transform.childCount > 0)
            {
                Debug.LogWarning("��������Ѿ��п����ˣ�");
                return; 
            }

            UACardTemplate cardData = draggedCard.CardData;


            if (UARuleManager.Instance.CanPlayCard(cardData))
            {
                UARuleManager.Instance.PayCostForCard(cardData);

                draggedCard.transform.SetParent(this.transform);
                draggedCard.transform.localPosition = Vector3.zero;
                draggedCard.transform.localScale = Vector3.one;
                draggedCard.transform.localRotation = Quaternion.identity;

                UARuleManager.Instance.AddEnergyFromCard(cardData);
            }
            else
            {

                Debug.LogWarning("����У��δͨ�������Ƶ������ơ�");
            }

            if (UAEffectRuleDatabase.Instance != null)
            {
            var onPlayRules = UAEffectRuleDatabase.Instance.GetRulesByTrigger(cardData.CardId, UAEffectTrigger.OnPlay);
            Debug.Log($"[规则测试] 卡牌 {cardData.CardId} 找到 OnPlay 规则数量: {onPlayRules.Count}");

            foreach (var rule in onPlayRules)
            {
                Debug.Log($"[规则测试] RuleId={rule.RuleId}, Action数量={rule.Actions.Count}");

                foreach (var action in rule.Actions)
                {
                    UAActionExecutor.Instance.ExecuteAction(action);
                }
            }
            }
            else
            {
                Debug.LogError("[规则测试] UAEffectRuleDatabase.Instance 是 null，请检查是否挂在场景物体上。");
            }
        }
    }
}