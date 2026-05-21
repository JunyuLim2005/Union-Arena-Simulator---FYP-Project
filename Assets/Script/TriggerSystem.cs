using System.Collections.Generic;

public class TriggerSystem
{
    public void ProcessEvent(GameState state, EventContext gameEvent)
    {
        // O(1) 查找
        if (!state.ActiveTriggers.TryGetValue(gameEvent.EventType, out var relevantTriggers))
        {
            return;
        }

        foreach (var trigger in relevantTriggers)
        {
            if (!IsMatch(trigger, gameEvent))
                continue;

            var effects = GenerateEffects(trigger, gameEvent);
            foreach (var effect in effects)
            {
                state.EffectStack.Push(effect);
            }
        }
    }

    private bool IsMatch(Trigger trigger, EventContext gameEvent)
    {
        // TODO: 这里写具体的条件匹配（如：是否是我方回合，目标是否是自己等）
        return true;
    }

    private List<EffectContext> GenerateEffects(Trigger trigger, EventContext gameEvent)
    {
        // TODO: 深拷贝 trigger.Effects，并注入 gameEvent 里的运行时数据
        return new List<EffectContext>(trigger.Effects);
    }
}