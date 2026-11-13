using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityEngine
{
    public static class Application
    {
        public static string dataPath;
        public static string persistentDataPath;
    }
}

public static class Program
{
    public static void Main()
    {
        string root = Path.Combine(Directory.GetCurrentDirectory(), "tmp", "save-decks-check", "run-" + Guid.NewGuid().ToString("N"));
        UnityEngine.Application.dataPath = Path.Combine(root, "FYP_Data");
        UnityEngine.Application.persistentDataPath = Path.Combine(root, "AppData");
#if UNITY_EDITOR
        string expected = Path.Combine(root, "FYP_Data", "Decks", "UA");
#elif UNITY_STANDALONE_WIN
        string expected = Path.Combine(root, "Save Decks");
#else
        string expected = Path.Combine(root, "AppData", "Decks", "UA");
#endif
        Check(UADeckFileStore.ResolveFolder() == expected, "Resolved folder must be " + expected + ", got " + UADeckFileStore.ResolveFolder());
        Check(UADeckFileStore.GetAllDeckNames().Count == 0, "New folder must be empty");
        Check(Directory.Exists(expected), "Listing must create folder");
        foreach (string name in new[] { "Eva Red", "卡组名称" })
        {
            var data = new DeckSaveData(name, "UA", new List<string> { "card-1", "card-2" });
            Check(UADeckFileStore.TryWrite(name, data, out string error), error);
            Check(File.Exists(Path.Combine(expected, name + ".json")), "JSON must be in resolved folder");
            Check(UADeckFileStore.TryRead(name, out DeckSaveData saved, out error), error);
            Check(saved.DeckName == name && saved.CardIds.SequenceEqual(data.CardIds), "Deck round trip must preserve data");
        }
        Check(UADeckFileStore.GetAllDeckNames().Count == 2, "Both decks must be listed");
        Check(!UADeckFileStore.TryWrite("../escape", null, out _), "Traversal must be rejected");
        foreach (string name in UADeckFileStore.GetAllDeckNames())
            Check(UADeckFileStore.TryDelete(name, out string error), error);
        Check(UADeckFileStore.GetAllDeckNames().Count == 0, "Deleting must update list");
        Directory.Delete(expected);
        Console.WriteLine("PASS: folder resolution, auto-create, JSON write/read, Chinese names, listing, validation and deletion");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
