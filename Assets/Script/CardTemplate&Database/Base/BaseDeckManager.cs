using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public abstract class BaseDeckManager : MonoBehaviour
{
    [Header("Deck Data")]
    public List<string> deckList = new List<string>();

    protected abstract string GameType { get; }
    public abstract int MaxDeckSize { get; }
    public abstract int MaxCopiesPerCard { get; }

    protected abstract string GetCardIdentity(string cardId);

    public virtual bool TryAddCard(string cardId)
    {
        if (deckList.Count >= MaxDeckSize) return false;

        string identity = GetCardIdentity(cardId);
        int currentCount = deckList.Count(id => GetCardIdentity(id) == identity);

        if (currentCount >= MaxCopiesPerCard) return false;

        deckList.Add(cardId);
        return true;
    }

    public virtual void RemoveCard(string cardId)
    {
        deckList.Remove(cardId);
    }

    public abstract bool ValidateDeck(out string errorMessage);

    public List<string> GetAllDeckNames()
    {
        return UADeckFileStore.GetAllDeckNames();
    }
    public virtual bool SaveDeck(string deckName, out string errorMessage)
    {
        DeckSaveData saveData = new DeckSaveData(deckName, GameType, deckList);
        if (UADeckFileStore.TryWrite(deckName, saveData, out errorMessage))
        {
            Debug.Log($"[存档] 卡组 {deckName} 保存成功");
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif
            return true;
        }
        return false;
    }

    public virtual bool LoadDeck(string deckName, out string errorMessage)
    {
        if (UADeckFileStore.TryRead(deckName, out DeckSaveData saveData,
            out errorMessage))
        {
            deckList = saveData.CardIds;
            Debug.Log($"[读档] 卡组 {deckName} 读取成功，共 {deckList.Count} 张");
            return true;
        }
        return false;
    }

    public virtual void DeleteDeck(string deckName)
    {
        if (UADeckFileStore.TryDelete(deckName, out _))
            Debug.Log($"[删除] 卡组 {deckName} 已删除");
    }
}
