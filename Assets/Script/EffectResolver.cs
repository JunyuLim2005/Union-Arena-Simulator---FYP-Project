using System;
using System.Collections.Generic;

public class EffectResolver
{
    private Dictionary<string, IEffectHandler> handlers = new();

    public EffectResolver()
    {
        // 注册所有支持的效果
        handlers.Add("draw", new DrawEffectHandler());
        handlers.Add("damage", new DamageEffectHandler());
        handlers.Add("destroy", new DestroyEffectHandler());
        // handlers.Add("move", new MoveEffectHandler());
    }

    public void ResolveAll(GameState state)
    {
        while (state.EffectStack.Count > 0)
        {
            var effect = state.EffectStack.Pop();

            if (effect == null || effect.IsCancelled)
                continue;

            if (handlers.TryGetValue(effect.EffectType, out var handler))
            {
                handler.Execute(state, effect);
                GeneratePostEvents(state, effect);
            }
            else
            {
                Console.WriteLine($"[Warning] Unknown effect type: {effect.EffectType}");
            }
        }
    }

    private void GeneratePostEvents(GameState state, EffectContext effect)
    {
        // 此处可添加执行效果完毕后的通用抛出事件
    }
}