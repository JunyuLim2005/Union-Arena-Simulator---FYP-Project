using UnityEngine;

public static class UADeckEditorNavigation
{
    public const string CollectionSceneName = "UA My Decks";
    private static bool pending;
    private static string selectedFile;

    public static void Select(string fileName)
    {
        selectedFile = fileName;
        pending = true;
    }

    public static bool TryTake(out string fileName)
    {
        fileName = selectedFile;
        bool requested = pending;
        selectedFile = null;
        pending = false;
        return requested;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        pending = false;
        selectedFile = null;
    }
}
