using UnityEngine;

public class UARuleManager : MonoBehaviour
{
    public static UARuleManager Instance;

    [Header("玩家当前资源")]
    public int currentAP = 3;        // 当前行动点数（AP）
    public int currentEnergy = 0;    // 当前场上提供的总发生力（Energy）

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    /// <summary>
    /// 核心裁决：这张卡当前能不能打出？
    /// </summary>
    public bool CanPlayCard(UACardTemplate cardData)
    {
        if (currentPhase != UAPhase.Main)
        {
            Debug.LogWarning("[Rule] Cards can only be played during MAIN PHASE.");
            return false;
        }
        if (cardData == null) return false;

        // 1. 校验 AP 消耗 (使用你定义的 APConsumption)
        if (currentAP < cardData.APConsumption)
        {
            Debug.LogWarning($"[规则拦截] AP不足！需要 {cardData.APConsumption}，当前只有 {currentAP}");
            return false;
        }

        // 2. 校验必要发生力 (使用你解析出来的 BaseEnergyReq)
        if (currentEnergy < cardData.BaseEnergyReq)
        {
            Debug.LogWarning($"[规则拦截] 发生力不足！需要 {cardData.BaseEnergyReq}，当前只有 {currentEnergy}");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 执行出牌的 AP 扣除
    /// </summary>
    public void PayCostForCard(UACardTemplate cardData)
    {
        currentAP -= cardData.APConsumption;
        Debug.Log($"[规则执行] 支付了 {cardData.APConsumption} AP。剩余 AP: {currentAP}");
    }

    /// <summary>
    /// 新增：卡牌登场后，增加场上的发生力
    /// </summary>
    public void AddEnergyFromCard(UACardTemplate cardData)
    {
        // 打印出这张卡原始的文本和解析后的数字，看看是不是正则解析失败了
        Debug.Log($"[数据排查] 卡牌【{cardData.Name}】原始的 GeneratedEnergy 文本是: '{cardData.GeneratedEnergy}'，解析出的数值是: {cardData.GeneratedEnergyValue}");

        if (cardData.GeneratedEnergyValue > 0)
        {
            currentEnergy += cardData.GeneratedEnergyValue;
            Debug.Log($"[规则执行] 成功！卡牌提供了 {cardData.GeneratedEnergyValue} 点发生力。当前总发生力: {currentEnergy}");
        }
        else
        {
            Debug.LogWarning($"[规则拦截] 卡牌【{cardData.Name}】的发生力解析结果为 0，因此没有增加发生力！(请检查 JSON 数据格式)");
        }
    }

    public System.Action<UAPhase> OnPhaseChanged;

    [Header("Phase")]
    [SerializeField] private UAPhase currentPhase = UAPhase.Draw;

    public UAPhase CurrentPhase => currentPhase;

    public bool IsMovePhase()
    {
        return currentPhase == UAPhase.Move;
    }

    public bool CanManualMoveFieldCard()
    {
        return currentPhase == UAPhase.Move;
    }

    public void NextPhase()
    {
        currentPhase = currentPhase switch
        {
            UAPhase.Draw => UAPhase.Move,
            UAPhase.Move => UAPhase.Main,
            UAPhase.Main => UAPhase.Battle,
            UAPhase.Battle => UAPhase.End,
            UAPhase.End => UAPhase.Draw,
            _ => UAPhase.Draw
        };

        Debug.Log($"[Phase] Current phase: {currentPhase}");
        OnPhaseChanged?.Invoke(currentPhase);
    }

    public string GetPhaseDisplayText()
    {
        return currentPhase switch
        {
            UAPhase.Draw => "DRAW PHASE",
            UAPhase.Move => "MOVE PHASE",
            UAPhase.Main => "MAIN PHASE",
            UAPhase.Battle => "BATTLE PHASE",
            UAPhase.End => "END PHASE",
            _ => "DRAW PHASE"
        };
    }

    public void SetCurrentEnergy(int value)
    {
        currentEnergy = Mathf.Max(0, value);
    }

    public bool CanDrawCard()
    {
        return currentPhase == UAPhase.Draw;
    }

    public bool CanAttack()
    {
        return currentPhase == UAPhase.Battle;
    }

    public bool CanUseMainAction()
    {
        return currentPhase == UAPhase.Main;
    }
}