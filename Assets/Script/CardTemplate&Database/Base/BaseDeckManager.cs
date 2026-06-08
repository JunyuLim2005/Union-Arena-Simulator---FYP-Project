using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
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

    private string GetSavePath(string deckName)
    {
        // 在编辑器下存到 Assets/Decks，打包后自动切回系统的 persistentDataPath
#if UNITY_EDITOR
        string folder = Path.Combine(Application.dataPath, "Decks", GameType);
#else
    string folder = Path.Combine(Application.persistentDataPath, "Decks", GameType);
#endif

        if (!Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
        }
        return Path.Combine(folder, deckName + ".json");
    }

    // 获取所有已存卡组名称（必须和上面的路径完全同步！）
    public List<string> GetAllDeckNames()
    {
#if UNITY_EDITOR
        string folder = Path.Combine(Application.dataPath, "Decks", GameType);
#else
    string folder = Path.Combine(Application.persistentDataPath, "Decks", GameType);
#endif

        if (!Directory.Exists(folder)) return new List<string>();

        List<string> names = new List<string>();
        foreach (string file in Directory.GetFiles(folder, "*.json"))
        {
            names.Add(Path.GetFileNameWithoutExtension(file));
        }
        return names;
    }
    public virtual bool SaveDeck(string deckName, out string errorMessage)
    {
        errorMessage = "";
        if (string.IsNullOrEmpty(deckName))
        {
            errorMessage = "卡组名称不能为空";
            return false;
        }

        try
        {
            DeckSaveData saveData = new DeckSaveData(deckName, GameType, deckList);
            string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
            File.WriteAllText(GetSavePath(deckName), json);
            Debug.Log($"[存档] 卡组 {deckName} 保存成功");

            // 【加上这行】：让 Unity 编译器立刻感知到新文件的加入
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif

            return true;
        }
        catch (Exception e)
        {
            errorMessage = $"保存失败: {e.Message}";
            return false;
        }
    }

    public virtual bool LoadDeck(string deckName, out string errorMessage)
    {
        errorMessage = "";
        string path = GetSavePath(deckName);

        if (!File.Exists(path))
        {
            errorMessage = $"找不到卡组: {deckName}";
            return false;
        }

        try
        {
            string json = File.ReadAllText(path);
            DeckSaveData saveData = JsonConvert.DeserializeObject<DeckSaveData>(json);
            deckList = saveData.CardIds;
            Debug.Log($"[读档] 卡组 {deckName} 读取成功，共 {deckList.Count} 张");
            return true;
        }
        catch (Exception e)
        {
            errorMessage = $"读取失败: {e.Message}";
            return false;
        }
    }

    public virtual void DeleteDeck(string deckName)
    {
        string path = GetSavePath(deckName);
        if (File.Exists(path)) File.Delete(path);
        Debug.Log($"[删除] 卡组 {deckName} 已删除");
    }
}