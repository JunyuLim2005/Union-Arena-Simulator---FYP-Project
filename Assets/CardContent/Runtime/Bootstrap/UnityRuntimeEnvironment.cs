using System;
using System.IO;
using UnityEngine;

namespace FYP.CardContent
{
    public sealed class UnityRuntimeEnvironment : IRuntimeEnvironment
    {
        private const string WindowsManifest = "https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-windows.json";
        private const string AndroidManifest = "https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-android.json";
        private readonly string storageRootPath;

        public UnityRuntimeEnvironment() : this(Application.persistentDataPath) { }

        internal UnityRuntimeEnvironment(string storageRootPath)
        {
            if (string.IsNullOrWhiteSpace(storageRootPath))
            {
                throw new ArgumentException("A storage root path is required.", nameof(storageRootPath));
            }

            this.storageRootPath = Path.GetFullPath(storageRootPath);
        }

        internal string StorageRootPath { get { return storageRootPath; } }

        public Uri GetManifestUri()
        {
            return GetManifestUri(Platform);
        }

        internal static Uri GetManifestUri(RuntimePlatform platform)
        {
            switch (NormalizePlatform(platform))
            {
                case RuntimePlatform.Android: return new Uri(AndroidManifest);
                case RuntimePlatform.WindowsPlayer: return new Uri(WindowsManifest);
                default: throw new InvalidOperationException("Normalized platform is not supported.");
            }
        }

        internal static RuntimePlatform NormalizePlatform(RuntimePlatform platform)
        {
            switch (platform)
            {
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.WindowsPlayer: return RuntimePlatform.WindowsPlayer;
                case RuntimePlatform.Android: return RuntimePlatform.Android;
                default: throw new PlatformNotSupportedException("Remote card content only supports Android and Windows.");
            }
        }

        public RuntimePlatform Platform { get { return NormalizePlatform(Application.platform); } }

        public bool IsCarrierDataNetwork
        {
            get { return Application.platform == RuntimePlatform.Android && Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork; }
        }

        public bool TryGetAvailableBytes(out long bytes)
        {
            bytes = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var stat = new AndroidJavaObject("android.os.StatFs", storageRootPath))
                {
                    bytes = stat.Call<long>("getAvailableBytes");
                    return bytes >= 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                string root = Path.GetPathRoot(storageRootPath);
                if (string.IsNullOrEmpty(root))
                {
                    return false;
                }

                var drive = new DriveInfo(root);
                bytes = drive.AvailableFreeSpace;
                return bytes >= 0;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
            {
                return false;
            }
#else
            return false;
#endif
        }
    }
}
