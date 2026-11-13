using UnityEngine;
using System.Collections.Generic;

public class TCGTestRunner : MonoBehaviour
{
    void Start()
    {
        Debug.Log("========== TCG 引擎测试开始 ==========");

        // 1. 初始化游戏状态
        GameState state = new GameState();

        // 2. 初始化玩家
        PlayerState p1 = new PlayerState { PlayerId = "P1" };
        state.Players.Add(p1.PlayerId, p1);

        // 3. 初始化区域 (构建 P1 的牌库和手牌区)
        Zone p1Deck = new Zone { ZoneId = "DECK_P1", OwnerPlayerId = "P1" };
        Zone p1Hand = new Zone { ZoneId = "HAND_P1", OwnerPlayerId = "P1" };

        // 给牌库塞入两张假卡 (仅仅是 ID)
        p1Deck.CardIds.Add("card_1001");
        p1Deck.CardIds.Add("card_1002");

        state.Zones.Add(p1Deck.ZoneId, p1Deck);
        state.Zones.Add(p1Hand.ZoneId, p1Hand);

        // 4. 初始化核心系统
        EffectResolver resolver = new EffectResolver();
        EffectSystem effectSystem = new EffectSystem(resolver);
        TriggerSystem triggerSystem = new TriggerSystem();

        Debug.Log($"[结算前] 牌库卡牌数: {state.Zones["DECK_P1"].CardIds.Count} | 手牌数: {state.Zones["HAND_P1"].CardIds.Count}");

        // 5. 模拟一个动作：创建“抽牌”效果并压入堆栈
        // 参数: 效果类型, 来源玩家, 来源实体(这里没有实体触发，所以填 null)
        EffectContext drawEffect = new EffectContext("draw", "P1", null);
        effectSystem.AddEffect(state, drawEffect);

        Debug.Log("[执行] 开始结算效果堆栈...");

        // 6. 执行结算
        effectSystem.Resolve(state);

        // 7. 验证结算后的状态
        Debug.Log($"[结算后] 牌库卡牌数: {state.Zones["DECK_P1"].CardIds.Count} | 手牌数: {state.Zones["HAND_P1"].CardIds.Count}");

        // 8. 检查事件队列是否正常抛出了 "card_drawn" 事件
        while (state.EventQueue.Count > 0)
        {
            var evt = state.EventQueue.Dequeue();
            Debug.Log($"[事件抛出] 捕获到事件: {evt.EventType}, 抽到的卡牌 ID: {evt.Payload["card_id"]}");

            // 如果你有挂载触发器，这里可以调用 triggerSystem.ProcessEvent(state, evt);
        }

        Debug.Log("========== TCG 引擎测试结束 ==========");
    }
}