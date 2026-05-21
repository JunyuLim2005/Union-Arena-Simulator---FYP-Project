using System;
using System.Collections.Generic;

[Serializable]
public class PlayerState
{
    public string PlayerId;
    public bool HasLost = false;

    // 玩家资源（如 "hp", "mana", "don" 等，不再硬编码 Life）
    public Dictionary<string, int> Resources = new();

    // 状态标签
    public HashSet<string> Tags = new();

    // 扩展数据
    public Dictionary<string, object> RuntimeData = new();
}