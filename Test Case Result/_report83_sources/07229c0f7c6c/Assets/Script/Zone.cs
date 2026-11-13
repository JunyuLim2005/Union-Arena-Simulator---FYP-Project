using System;
using System.Collections.Generic;

[Serializable]
public class Zone
{
    public string ZoneId;
    public string OwnerPlayerId;

    public List<string> CardIds = new();
    public Dictionary<string, object> Properties = new();
}