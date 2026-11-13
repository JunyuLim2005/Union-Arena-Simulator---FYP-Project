using System;
using System.Collections.Generic;

[Serializable]
public class Trigger
{
    public string TriggerId;
    public string EventType;       // 监听什么事件
    public string ConditionKey;    // 条件过滤
    public string SourceCardId;

    // 触发后生成的效果模板
    public List<EffectContext> Effects = new();
}