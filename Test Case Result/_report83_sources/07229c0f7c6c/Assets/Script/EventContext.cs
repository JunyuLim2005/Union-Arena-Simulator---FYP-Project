using System;
using System.Collections.Generic;

[Serializable]
public class EventContext
{
    public string EventId = Guid.NewGuid().ToString();
    public string EventType;

    public string SourcePlayerId;
    public string SourceEntityId;

    public List<string> TargetEntityIds = new();

    public string ZoneFrom;
    public string ZoneTo;
    public string PhaseAtEvent;
    public int TurnNumberAtEvent;

    public Dictionary<string, int> NumericData = new();
    public HashSet<string> Tags = new();
    public Dictionary<string, object> Payload = new();

    public bool IsCancelled = false;
    public bool IsInterruptible = true;

    public EventContext(string eventType, string sourcePlayerId, string sourceEntityId = null)
    {
        EventType = eventType;
        SourcePlayerId = sourcePlayerId;
        SourceEntityId = sourceEntityId;
    }
}