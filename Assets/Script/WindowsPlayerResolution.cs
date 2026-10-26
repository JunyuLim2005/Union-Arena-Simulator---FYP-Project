using System;
using FYP.UA.Presentation;
using UnityEngine;

internal static class WindowsPlayerResolution
{
    internal static void ApplyForTests(Action<int, int, FullScreenMode> setter)
    {
        if (setter == null) throw new ArgumentNullException(nameof(setter));
        UADisplaySettings settings = UASettings.ConfirmedDisplay;
        setter(settings.Width, settings.Height,
            UASettings.ToFullScreenMode(settings.Mode));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        ApplyForTests((width, height, mode) =>
            Screen.SetResolution(width, height, mode));
#endif
    }
}
