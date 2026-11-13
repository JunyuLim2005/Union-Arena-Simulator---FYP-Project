using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

public static class UADeckFileStore
{
    private static string FolderOverrideForTests;

    public static string ResolveFolder()
    {
        if (!string.IsNullOrWhiteSpace(FolderOverrideForTests))
            return FolderOverrideForTests;

#if UNITY_EDITOR
        return Path.Combine(Application.dataPath, "Decks", "UA");
#else
        return Path.Combine(Application.persistentDataPath, "Decks", "UA");
#endif
    }

    public static List<string> GetAllDeckNames()
    {
        string folder = ResolveFolder();
        if (!Directory.Exists(folder))
            return new List<string>();

        return Directory.EnumerateFiles(folder)
            .Where(path => string.Equals(Path.GetExtension(path), ".json",
                StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    public static bool TryWrite(string deckName, DeckSaveData data,
        out string error)
    {
        error = string.Empty;
        if (!TryGetPath(deckName, out string path, out error))
            return false;

        try
        {
            Directory.CreateDirectory(ResolveFolder());
            File.WriteAllText(path, JsonConvert.SerializeObject(data,
                Formatting.Indented));
            return true;
        }
        catch (Exception exception)
        {
            error = "Deck could not be saved: " + exception.Message;
            return false;
        }
    }

    public static bool TryRead(string deckName, out DeckSaveData data,
        out string error)
    {
        data = null;
        error = string.Empty;
        if (!TryGetPath(deckName, out string path, out error))
            return false;

        if (!File.Exists(path))
        {
            error = "Deck was not found: " + deckName;
            return false;
        }

        try
        {
            data = JsonConvert.DeserializeObject<DeckSaveData>(
                File.ReadAllText(path));
            if (data == null)
            {
                error = "Deck data is invalid.";
                return false;
            }
            return true;
        }
        catch (Exception exception)
        {
            error = "Deck could not be loaded: " + exception.Message;
            return false;
        }
    }

    public static bool TryDelete(string deckName, out string error)
    {
        error = string.Empty;
        if (!TryGetPath(deckName, out string path, out error))
            return false;

        try
        {
            if (File.Exists(path))
                File.Delete(path);
            return true;
        }
        catch (Exception exception)
        {
            error = "Deck could not be deleted: " + exception.Message;
            return false;
        }
    }

    private static bool TryGetPath(string deckName, out string path,
        out string error)
    {
        path = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(deckName) ||
            Path.IsPathRooted(deckName) ||
            deckName.IndexOf('/') >= 0 ||
            deckName.IndexOf('\\') >= 0 ||
            deckName.IndexOf(Path.DirectorySeparatorChar) >= 0 ||
            deckName.IndexOf(Path.AltDirectorySeparatorChar) >= 0 ||
            deckName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "Deck name is invalid.";
            return false;
        }

        path = Path.Combine(ResolveFolder(), deckName + ".json");
        return true;
    }
}
