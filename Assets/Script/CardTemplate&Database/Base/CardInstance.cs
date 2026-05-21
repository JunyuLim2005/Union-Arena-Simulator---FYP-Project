using System;
using System.Collections.Generic;

[Serializable]
public class CardInstance
{
    public string InstanceId;
    public string CardId;

    public string OwnerPlayerId;
    public string ControllerPlayerId;

    public HashSet<string> Tags = new();
    public Dictionary<string, int> Stats = new();
    public Dictionary<string, int> Counters = new();

    public List<string> AttachedEffectIds = new();
    public List<Trigger> AttachedTriggers = new();

    public Dictionary<string, object> RuntimeData = new();
}