using UnityEngine;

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

    public void ExecuteAction(UAEffectAction action)
    {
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
}