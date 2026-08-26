using UnityEngine;

internal static class WindowsPlayerResolution
{
    internal const int Width = 1920;
    internal const int Height = 1080;
    internal static readonly FullScreenMode Mode =
        FullScreenMode.ExclusiveFullScreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        Screen.SetResolution(Width, Height, Mode);
#endif
    }
}
