using System;
using System.IO;

namespace FYP.CardContent.Editor
{
    public static class CardContentNaming
    {
        public const string SourceRoot = "Assets/RemoteContent/UA-Cards/images";
        public const string LegacySourceRoot = "Assets/Resources/UA-Cards";
        public const string Label = "ua-card-images";
        public const string DataSourcePath =
            "Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json";
        public const string DataAddress = "data/ua_cards_unity";
        public const string DataGroup = "cards-data";
        public const string DataLabel = "ua-card-data";

        public static string GetPrefix(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);
            int split = name.IndexOf('_');
            if (split <= 0)
            {
                throw new ArgumentException($"Invalid card image name: {fileName}", nameof(fileName));
            }

            return name.Substring(0, split).ToUpperInvariant();
        }

        public static string GetAddress(string assetPath)
        {
            return "images/" + Path.GetFileNameWithoutExtension(assetPath);
        }

        public static string GetGroupName(string prefix)
        {
            return "cards-" + prefix.ToLowerInvariant();
        }

        public static bool IsCardImageAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string normalized = assetPath.Replace('\\', '/');
            return IsUnderRoot(normalized, LegacySourceRoot) || IsUnderRoot(normalized, SourceRoot);
        }

        private static bool IsUnderRoot(string assetPath, string root)
        {
            return assetPath.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
