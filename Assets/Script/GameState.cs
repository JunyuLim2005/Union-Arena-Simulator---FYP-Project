using System;
using System.Collections.Generic;

[Serializable]
public class GameState
{
    public Dictionary<string, PlayerState> Players = new();
    public List<string> PlayerOrder = new();

    public Dictionary<string, CardInstance> Entities = new();
    public Dictionary<string, Zone> Zones = new();

    // 统一使用 EventContext 代替原来的 GameEvent
    public Queue<EventContext> EventQueue = new();
    public Stack<EffectContext> EffectStack = new();

    // O(1) 触发器查询字典：Key 是 EventType，Value 是监听了该事件的触发器列表
    public Dictionary<string, List<Trigger>> ActiveTriggers = new();

    public int CurrentPlayerIndex;
    public string CurrentPhase;
    public int TurnNumber;

    // 辅助方法：快速获取实体
    public CardInstance GetEntity(string entityId)
    {
        if (Entities.TryGetValue(entityId, out var entity))
            return entity;
        return null;
    }
}