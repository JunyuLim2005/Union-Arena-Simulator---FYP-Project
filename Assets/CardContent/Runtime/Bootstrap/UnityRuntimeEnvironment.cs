using System;
using System.IO;
using UnityEngine;

namespace FYP.CardContent
{
    public sealed class UnityRuntimeEnvironment : IRuntimeEnvironment
    {
        private const string WindowsManifest = "https://github.com/JunyuLim2005/FYP/releases/latest/download/content-manifest-windows.json";
        private const string AndroidManifest = "https://github.com/JunyuLim2005/FYP/releases/latest/download/content-manifest-android.json";

        public Uri GetManifestUri()
        {
            return new Uri(Application.platform == RuntimePlatform.Android ? AndroidManifest : WindowsManifest);
        }

        public bool IsCarrierDataNetwork
        {
            get { return Application.platform == RuntimePlatform.Android && Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork; }
        }

        public bool TryGetAvailableBytes(out long bytes)
        {
            bytes = 0;
            try
            {
                string root = Path.GetPathRoot(Application.persistentDataPath);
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
        }
    }
}
