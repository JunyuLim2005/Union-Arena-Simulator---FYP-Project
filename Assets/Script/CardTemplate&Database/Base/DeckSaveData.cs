using System;
using System.Collections.Generic;

[Serializable]
public class DeckSaveData
{
    public string DeckName;
    public string GameType;        // "UA", "XX" 等，方便区分不同游戏的卡组
    public List<string> CardIds;
    public string LastModified;
    public string CoverCardId;

    public DeckSaveData(string deckName, string gameType, List<string> cardIds)
    {
        DeckName = deckName;
        GameType = gameType;
        CardIds = new List<string>(cardIds);
        LastModified = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    }
}