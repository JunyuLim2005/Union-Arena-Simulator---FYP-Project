using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FYP.CardContent
{
    [Serializable]
    public sealed class CardBundleRecord
    {
        public string Name;
        public string Url;
        public long SizeBytes;
        public string Hash128;
        public string Sha256;
    }

    [Serializable]
    public sealed class CardContentManifest
    {
        public int SchemaVersion;
        public string ContentVersion;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string PreviousContentVersion;
        public string Platform;
        public string CatalogUrl;
        public string CatalogHash;
        public long TotalBytes;
        public List<CardBundleRecord> Bundles;

        private static readonly Regex Hash128Pattern = new Regex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant);
        private static readonly Regex Sha256Pattern = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        private static readonly Regex VersionPattern = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> ManifestV1Fields = new HashSet<string>(StringComparer.Ordinal)
        {
            "SchemaVersion", "ContentVersion", "Platform", "CatalogUrl", "CatalogHash", "TotalBytes", "Bundles"
        };
        private static readonly HashSet<string> ManifestV2Fields = new HashSet<string>(ManifestV1Fields, StringComparer.Ordinal)
        {
            "PreviousContentVersion"
        };
        private static readonly HashSet<string> BundleFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "Name", "Url", "SizeBytes", "Hash128", "Sha256"
        };

        public static CardContentManifest ParseAndValidate(string json, RuntimePlatform platform)
        {
            string expectedPlatform = PlatformName(platform);
            try
            {
                JObject root = ParseObject(json, "manifest");
                int schemaVersion = RequireInt32(root, "SchemaVersion");
                if (schemaVersion != 1 && schemaVersion != 2)
                {
                    throw Invalid("SchemaVersion", "must be 1 or 2.");
                }

                EnsureExactFields(
                    root,
                    schemaVersion == 1 ? ManifestV1Fields : ManifestV2Fields,
                    "manifest");

                var manifest = new CardContentManifest
                {
                    SchemaVersion = schemaVersion,
                    ContentVersion = RequireString(root, "ContentVersion"),
                    PreviousContentVersion = schemaVersion == 2
                        ? RequireString(root, "PreviousContentVersion")
                        : null,
                    Platform = RequireString(root, "Platform"),
                    CatalogUrl = RequireString(root, "CatalogUrl"),
                    CatalogHash = RequireString(root, "CatalogHash"),
                    TotalBytes = RequireInt64(root, "TotalBytes"),
                    Bundles = ReadBundles(root)
                };

                Validate(manifest, expectedPlatform);
                return manifest;
            }
            catch (CardContentManifestException)
            {
                throw;
            }
            catch (Exception exception) when (exception is JsonException || exception is FormatException || exception is InvalidCastException || exception is OverflowException || exception is ArgumentException)
            {
                throw new CardContentManifestException("manifest JSON is invalid: " + exception.Message, exception);
            }
        }

        private static List<CardBundleRecord> ReadBundles(JObject root)
        {
            JToken bundlesToken = RequireToken(root, "Bundles");
            if (bundlesToken.Type != JTokenType.Array)
            {
                throw Invalid("Bundles", "must be an array.");
            }

            var bundles = new List<CardBundleRecord>();
            int index = 0;
            foreach (JToken token in bundlesToken.Children())
            {
                if (token.Type != JTokenType.Object)
                {
                    throw Invalid("Bundles[" + index + "]", "must be an object.");
                }

                JObject bundle = (JObject)token;
                EnsureExactFields(bundle, BundleFields, "Bundles[" + index + "]");
                bundles.Add(new CardBundleRecord
                {
                    Name = RequireString(bundle, "Name", index),
                    Url = RequireString(bundle, "Url", index),
                    SizeBytes = RequireInt64(bundle, "SizeBytes", index),
                    Hash128 = RequireString(bundle, "Hash128", index),
                    Sha256 = RequireString(bundle, "Sha256", index)
                });
                index++;
            }

            return bundles;
        }

        private static void Validate(CardContentManifest manifest, string expectedPlatform)
        {
            if (manifest.SchemaVersion != 1 && manifest.SchemaVersion != 2)
            {
                throw Invalid("SchemaVersion", "must be 1 or 2.");
            }

            if (!string.Equals(manifest.Platform, expectedPlatform, StringComparison.Ordinal))
            {
                throw Invalid("Platform", "does not match the current runtime platform.");
            }

            ValidateImmutableReleaseUrl(manifest.CatalogUrl, "CatalogUrl", manifest.ContentVersion);

            if (manifest.SchemaVersion == 2 &&
                (!VersionPattern.IsMatch(manifest.PreviousContentVersion) ||
                 string.Equals(
                     manifest.PreviousContentVersion,
                     manifest.ContentVersion,
                     StringComparison.Ordinal)))
            {
                throw Invalid(
                    "PreviousContentVersion",
                    "must be a safe immutable tag different from ContentVersion.");
            }

            if (!Hash128Pattern.IsMatch(manifest.CatalogHash))
            {
                throw Invalid("CatalogHash", "must be a 32-character lowercase hexadecimal Hash128.");
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long computedTotal = 0;
            for (int index = 0; index < manifest.Bundles.Count; index++)
            {
                CardBundleRecord bundle = manifest.Bundles[index];
                string prefix = "Bundles[" + index + "].";
                if (!IsSafeBundleFileName(bundle.Name))
                {
                    throw Invalid(prefix + "Name", "must be a safe single file name.");
                }

                if (!names.Add(bundle.Name))
                {
                    throw Invalid("Bundles", "contains duplicate bundle names under Windows/Android case-insensitive semantics.");
                }

                ValidateImmutableReleaseUrl(
                    bundle.Url,
                    prefix + "Url",
                    manifest.SchemaVersion == 1 ? manifest.ContentVersion : null,
                    bundle.Name);
                if (bundle.SizeBytes < 0)
                {
                    throw Invalid(prefix + "SizeBytes", "cannot be negative.");
                }

                if (!Hash128Pattern.IsMatch(bundle.Hash128))
                {
                    throw Invalid(prefix + "Hash128", "must be a 32-character lowercase hexadecimal Hash128.");
                }

                if (!Sha256Pattern.IsMatch(bundle.Sha256))
                {
                    throw Invalid(prefix + "Sha256", "must be a 64-character lowercase hexadecimal SHA-256.");
                }

                try
                {
                    computedTotal = checked(computedTotal + bundle.SizeBytes);
                }
                catch (OverflowException exception)
                {
                    throw new CardContentManifestException(prefix + "SizeBytes causes the checked total size to overflow.", exception);
                }
            }

            if (manifest.TotalBytes < 0)
            {
                throw Invalid("TotalBytes", "cannot be negative.");
            }

            if (manifest.TotalBytes != computedTotal)
            {
                throw Invalid("TotalBytes", "does not equal the checked sum of Bundles.SizeBytes.");
            }
        }

        private static string PlatformName(RuntimePlatform platform)
        {
            switch (platform)
            {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return "WindowsPlayer";
                case RuntimePlatform.Android:
                    return "Android";
                default:
                    throw Invalid("platform", "is unsupported; only WindowsPlayer and Android are allowed.");
            }
        }

        private static JObject ParseObject(string json, string field)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw Invalid(field, "cannot be null or empty.");
            }

            JObject root = Rfc8259JsonGate.ParseObject(json);
            return root;
        }

        private static void EnsureExactFields(JObject value, ISet<string> expectedFields, string context)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JProperty property in value.Properties())
            {
                if (!expectedFields.Contains(property.Name))
                {
                    throw Invalid(context + "." + property.Name, "is unknown.");
                }

                seen.Add(property.Name);
            }

            foreach (string expected in expectedFields)
            {
                if (!seen.Contains(expected))
                {
                    throw Invalid(context + "." + expected, "is required.");
                }
            }
        }

        private static string RequireString(JObject value, string field, int? bundleIndex = null)
        {
            JToken token = RequireToken(value, field, bundleIndex);
            string qualifiedField = Qualify(field, bundleIndex);
            if (token.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
            {
                throw Invalid(qualifiedField, "must be a non-empty string.");
            }

            return (string)token;
        }

        private static int RequireInt32(JObject value, string field)
        {
            JToken token = RequireToken(value, field);
            if (token.Type != JTokenType.Integer)
            {
                throw Invalid(field, "must be an integer.");
            }

            try
            {
                return checked(token.Value<int>());
            }
            catch (Exception exception) when (exception is OverflowException || exception is FormatException || exception is InvalidCastException)
            {
                throw new CardContentManifestException(field + " is outside the Int32 range.", exception);
            }
        }

        private static long RequireInt64(JObject value, string field, int? bundleIndex = null)
        {
            JToken token = RequireToken(value, field, bundleIndex);
            string qualifiedField = Qualify(field, bundleIndex);
            if (token.Type != JTokenType.Integer)
            {
                throw Invalid(qualifiedField, "must be an integer.");
            }

            try
            {
                return checked(token.Value<long>());
            }
            catch (Exception exception) when (exception is OverflowException || exception is FormatException || exception is InvalidCastException)
            {
                throw new CardContentManifestException(qualifiedField + " is outside the Int64 range.", exception);
            }
        }

        private static JToken RequireToken(JObject value, string field, int? bundleIndex = null)
        {
            JToken token;
            if (!value.TryGetValue(field, StringComparison.Ordinal, out token) || token.Type == JTokenType.Null)
            {
                throw Invalid(Qualify(field, bundleIndex), "is required.");
            }

            return token;
        }

        private static string Qualify(string field, int? bundleIndex)
        {
            return bundleIndex.HasValue ? "Bundles[" + bundleIndex.Value + "]." + field : field;
        }

        private static void ValidateImmutableReleaseUrl(string url, string field, string requiredContentVersion, string expectedFileName = null)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(uri.Host) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                throw Invalid(field, "must be an absolute HTTPS immutable release URL without user info, query, or fragment.");
            }

            string escapedPath = uri.GetComponents(UriComponents.Path, UriFormat.UriEscaped);
            if (uri.AbsolutePath.IndexOf('%') >= 0 || escapedPath.IndexOf('%') >= 0)
            {
                throw Invalid(field, "cannot contain percent-encoded path content.");
            }

            bool hasContentVersion = false;
            foreach (string escapedSegment in escapedPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string segment = escapedSegment;
                if (string.Equals(segment, "latest", StringComparison.OrdinalIgnoreCase))
                {
                    throw Invalid(field, "must be an immutable tag URL and cannot contain /latest/.");
                }

                if (requiredContentVersion != null &&
                    string.Equals(segment, requiredContentVersion, StringComparison.Ordinal))
                {
                    hasContentVersion = true;
                }
            }

            if (requiredContentVersion != null && !hasContentVersion)
            {
                throw Invalid(field, "must contain ContentVersion as an exact path segment.");
            }

            if (expectedFileName != null)
            {
                string[] segments = escapedPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length == 0 || !string.Equals(segments[segments.Length - 1], expectedFileName, StringComparison.Ordinal))
                {
                    throw Invalid(field, "must end with the exact case-sensitive bundle file name.");
                }
            }
        }

        private static bool IsSafeBundleFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                Path.IsPathRooted(name) ||
                name.IndexOf('/') >= 0 ||
                name.IndexOf('\\') >= 0 ||
                name.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                name.EndsWith(".", StringComparison.Ordinal) ||
                name.EndsWith(" ", StringComparison.Ordinal))
            {
                return false;
            }

            foreach (char character in name)
            {
                if (character < 32 || "<>:\"|?*".IndexOf(character) >= 0)
                {
                    return false;
                }
            }

            string baseName = name.Split('.')[0];
            return !IsWindowsReservedDeviceName(baseName);
        }

        private static bool IsWindowsReservedDeviceName(string baseName)
        {
            string upper = baseName.ToUpperInvariant();
            if (upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL")
            {
                return true;
            }

            if ((upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)) && upper.Length == 4)
            {
                char suffix = upper[3];
                return (suffix >= '1' && suffix <= '9') || suffix == '¹' || suffix == '²' || suffix == '³';
            }

            return false;
        }

        private static CardContentManifestException Invalid(string field, string message)
        {
            return new CardContentManifestException(field + " " + message);
        }
    }

    public sealed class CardContentManifestException : Exception
    {
        public CardContentManifestException(string message)
            : base(message)
        {
        }

        public CardContentManifestException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
