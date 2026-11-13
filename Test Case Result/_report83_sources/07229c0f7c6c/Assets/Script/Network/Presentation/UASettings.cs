using System;
using UnityEngine;

namespace FYP.UA.Presentation
{
    public enum UADisplayMode { Windowed = 0, Borderless = 1 }
    public enum UACardLanguage { Japanese = 0, English = 1 }

    public readonly struct UADisplaySettings : IEquatable<UADisplaySettings>
    {
        public UADisplaySettings(UADisplayMode mode, int width, int height)
        {
            Mode = mode;
            Width = width;
            Height = height;
        }

        public UADisplayMode Mode { get; }
        public int Width { get; }
        public int Height { get; }
        public bool Equals(UADisplaySettings other) =>
            Mode == other.Mode && Width == other.Width && Height == other.Height;
        public override bool Equals(object obj) =>
            obj is UADisplaySettings other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Mode, Width, Height);
        public static bool operator ==(UADisplaySettings left, UADisplaySettings right) => left.Equals(right);
        public static bool operator !=(UADisplaySettings left, UADisplaySettings right) => !left.Equals(right);
    }

    public static class UASettings
    {
        internal const string BgmVolumeKey = "ua.settings.bgmVolume";
        internal const string CardLanguageKey = "ua.settings.cardLanguage";
        public static UACardLanguage CardLanguage
        {
            get => PlayerPrefs.GetInt(CardLanguageKey, 0) == 1 ? UACardLanguage.English : UACardLanguage.Japanese;
            set
            {
                if (value != UACardLanguage.Japanese && value != UACardLanguage.English)
                    throw new ArgumentOutOfRangeException(nameof(value));
                PlayerPrefs.SetInt(CardLanguageKey, (int)value);
                PlayerPrefs.Save();
            }
        }
        internal const string SfxVolumeKey = "ua.settings.sfxVolume";
        internal const string DisplayModeKey = "ua.settings.displayMode";
        internal const string ResolutionWidthKey = "ua.settings.resolutionWidth";
        internal const string ResolutionHeightKey = "ua.settings.resolutionHeight";
        public const float DefaultBgmVolume = 0.25f;
        public const float DefaultSfxVolume = 0.80f;
        public static readonly UADisplaySettings DefaultDisplay =
            new UADisplaySettings(UADisplayMode.Borderless, 1920, 1080);

        public static event Action<float> BgmVolumeChanged;
        public static event Action<float> SfxVolumeChanged;

        public static float BgmVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumeKey, DefaultBgmVolume));
            set => SaveVolume(BgmVolumeKey, value, BgmVolumeChanged);
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume));
            set => SaveVolume(SfxVolumeKey, value, SfxVolumeChanged);
        }

        public static UADisplaySettings ConfirmedDisplay
        {
            get
            {
                var value = new UADisplaySettings(
                    (UADisplayMode)PlayerPrefs.GetInt(DisplayModeKey, (int)DefaultDisplay.Mode),
                    PlayerPrefs.GetInt(ResolutionWidthKey, DefaultDisplay.Width),
                    PlayerPrefs.GetInt(ResolutionHeightKey, DefaultDisplay.Height));
                return IsSupported(value) ? value : DefaultDisplay;
            }
        }

        public static void SaveDisplay(UADisplaySettings value)
        {
            if (!IsSupported(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            PlayerPrefs.SetInt(DisplayModeKey, (int)value.Mode);
            PlayerPrefs.SetInt(ResolutionWidthKey, value.Width);
            PlayerPrefs.SetInt(ResolutionHeightKey, value.Height);
            PlayerPrefs.Save();
        }

        public static FullScreenMode ToFullScreenMode(UADisplayMode mode) =>
            mode == UADisplayMode.Windowed
                ? FullScreenMode.Windowed
                : FullScreenMode.FullScreenWindow;

        public static bool IsSupported(UADisplaySettings value) =>
            (value.Mode == UADisplayMode.Windowed || value.Mode == UADisplayMode.Borderless) &&
            (value.Width == 1280 && value.Height == 720 ||
             value.Width == 1600 && value.Height == 900 ||
             value.Width == 1920 && value.Height == 1080);

        internal static void ResetForTests()
        {
            foreach (string key in new[] { BgmVolumeKey, SfxVolumeKey, DisplayModeKey,
                         ResolutionWidthKey, ResolutionHeightKey, CardLanguageKey })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            BgmVolumeChanged = null;
            SfxVolumeChanged = null;
        }

        private static void SaveVolume(string key, float value, Action<float> changed)
        {
            float clamped = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(key, clamped);
            PlayerPrefs.Save();
            changed?.Invoke(clamped);
        }
    }
}
