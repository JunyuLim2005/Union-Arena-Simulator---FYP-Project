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
#elif UNITY_STANDALONE_WIN
        return Path.Combine(Path.GetDirectoryName(Application.dataPath), "Save Decks");
#else
        return Path.Combine(Application.persistentDataPath, "Decks", "UA");
#endif
    }

    public static List<string> GetAllDeckNames()
    {
        string folder = ResolveFolder();
        Directory.CreateDirectory(folder);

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

    public static bool TrySaveEditedDeck(string originalName, string deckName,
        DeckSaveData data, out string error)
    {
        if (!TryGetPath(deckName, out string destination, out error))
            return false;

        string source = null;
        if (originalName != null && !TryGetPath(originalName, out source, out error))
            return false;

        string staged = null;
        bool createdDestination = false;
        try
        {
            Directory.CreateDirectory(ResolveFolder());
            if (source != null && !File.Exists(source))
            {
                error = "The original deck no longer exists. Return to My decks and create a new deck.";
                return false;
            }

            bool sameName = string.Equals(originalName, deckName, StringComparison.OrdinalIgnoreCase);
            bool collision = GetAllDeckNames().Any(name =>
                string.Equals(name, deckName, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(name, originalName, StringComparison.OrdinalIgnoreCase));
            if (collision)
            {
                error = "A deck with this name already exists. Choose a different name.";
                return false;
            }

            staged = Path.Combine(ResolveFolder(), Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllText(staged, JsonConvert.SerializeObject(data, Formatting.Indented));
            if (sameName)
            {
                File.Replace(staged, source, null);
            }
            else
            {
                // Move refuses an existing destination even if another save created it after the check.
                File.Move(staged, destination);
                createdDestination = true;
                if (source != null)
                    File.Delete(source);
            }
            return true;
        }
        catch (Exception exception)
        {
            if (createdDestination)
            {
                try { File.Delete(destination); }
                catch (Exception cleanupException)
                {
                    error = "The original deck was preserved, but a second copy could not be removed. " + cleanupException.Message;
                    return false;
                }
            }
            error = "Deck could not be saved: " + exception.Message;
            return false;
        }
        finally
        {
            if (staged != null && File.Exists(staged))
            {
                try { File.Delete(staged); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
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
