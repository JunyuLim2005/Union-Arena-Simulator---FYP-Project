using System;
using System.Collections.Generic;

[Serializable]
public class EffectContext
{
    public string EffectId;
    public string EffectType;

    public string SourcePlayerId;
    public string SourceEntityId;

    public List<string> TargetEntityIds = new();
    public Dictionary<string, object> Params = new();

    public int Priority = 0;
    public bool IsInterruptible = true;
    public bool IsCancelled = false;

    public string ConditionKey;
    public string CreatedFromEventId;

    public EffectContext(string type, string sourcePlayer, string sourceEntity)
    {
        EffectId = Guid.NewGuid().ToString();
        EffectType = type;
        SourcePlayerId = sourcePlayer;
        SourceEntityId = sourceEntity;
    }
}