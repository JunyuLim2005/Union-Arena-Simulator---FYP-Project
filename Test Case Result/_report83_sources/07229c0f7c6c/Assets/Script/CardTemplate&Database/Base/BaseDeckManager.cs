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
            if (saveData.CardIds == null || saveData.CardIds.Any(string.IsNullOrWhiteSpace))
            {
                errorMessage = "Deck data is invalid: the saved card list is missing or contains an empty card ID.";
                return false;
            }
            if (!string.Equals(saveData.GameType, GameType, System.StringComparison.Ordinal))
            {
                errorMessage = "This deck belongs to a different game and cannot be loaded here.";
                return false;
            }
            deckList = saveData.CardIds;
            Debug.Log($"[读档] 卡组 {deckName} 读取成功，共 {deckList.Count} 张");
            return true;
        }
        return false;
    }

    public virtual void DeleteDeck(string deckName)
    {
        TryDeleteDeck(deckName, out _);
    }

    public virtual bool TryDeleteDeck(string deckName, out string errorMessage)
    {
        return UADeckFileStore.TryDelete(deckName, out errorMessage);
    }
}
