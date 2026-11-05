using System;
using System.IO;
using System.Linq;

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
        public const string EnglishDataSourcePath = "Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json";
        public const string EnglishDataAddress = "data/ua_card_text_en";
        public const string EnglishDataLabel = "ua-card-text-en";
        public const string CatalogLineageLoadPathVariable =
            "CardContent.CatalogLineageLoadPath";
        public const string CatalogLineageLoadPath =
            "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/STEIN_GATE/";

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

        public static string GetGroupKey(string fileName)
        {
            string prefix = GetPrefix(fileName);
            if (!string.Equals(prefix, "UAPR", StringComparison.Ordinal))
            {
                return prefix;
            }

            string stem = Path.GetFileNameWithoutExtension(fileName);
            const string marker = "UAPR_";
            string remainder = stem.Substring(marker.Length);
            int separator = remainder.IndexOfAny(new[] { '-', '_' });
            string work = separator < 0
                ? remainder
                : remainder.Substring(0, separator);
            if (string.IsNullOrEmpty(work) || work.Any(character =>
                    !((character >= 'A' && character <= 'Z') ||
                      (character >= 'a' && character <= 'z') ||
                      (character >= '0' && character <= '9'))))
            {
                throw new ArgumentException(
                    $"Invalid UAPR work code: {fileName}", nameof(fileName));
            }

            return "UAPR-" + work.ToUpperInvariant();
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
