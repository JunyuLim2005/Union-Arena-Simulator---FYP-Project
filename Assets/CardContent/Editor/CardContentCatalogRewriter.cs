using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FYP.CardContent.Editor
{
    /// <summary>Maps only actual remote catalog bundle locations to the immutable release assets.</summary>
    public static class CardContentCatalogRewriter
    {
        public static IReadOnlyList<CardContentManifestBundleInput> RewriteRemoteBundleInternalIds(
            string catalogPath,
            string platform,
            string releaseBaseUrl,
            IEnumerable<CardContentManifestBundleInput> remoteBundles)
        {
            if (string.IsNullOrWhiteSpace(catalogPath) || !File.Exists(catalogPath))
                throw new InvalidOperationException("remote catalog file is missing.");
            if (string.IsNullOrWhiteSpace(releaseBaseUrl) || !releaseBaseUrl.EndsWith("/", StringComparison.Ordinal))
                throw new InvalidOperationException("remote release base URL must end with a slash.");

            CardContentManifestBundleInput[] bundles = (remoteBundles ?? throw new InvalidOperationException("remote bundle results are required."))
                .OrderBy(bundle => bundle.PublishedName, StringComparer.Ordinal)
                .ToArray();
            var bySourceName = new Dictionary<string, CardContentManifestBundleInput>(StringComparer.Ordinal);
            foreach (CardContentManifestBundleInput bundle in bundles)
            {
                if (bundle == null || string.IsNullOrWhiteSpace(bundle.SourcePath) || !File.Exists(bundle.SourcePath))
                    throw new InvalidOperationException("remote bundle result has no source file.");
                string sourceName = Path.GetFileName(bundle.SourcePath);
                if (!bySourceName.TryAdd(sourceName, bundle))
                    throw new InvalidOperationException("ambiguous remote bundle build result file name: " + sourceName);
            }

            JObject catalog;
            try { catalog = JObject.Parse(File.ReadAllText(catalogPath, Encoding.UTF8)); }
            catch (JsonException exception) { throw new InvalidOperationException("remote catalog JSON is invalid.", exception); }
            JArray internalIds = catalog.GetValue("m_InternalIds", StringComparison.Ordinal) as JArray;
            if (internalIds == null || internalIds.Any(token => token.Type != JTokenType.String))
                throw new InvalidOperationException("remote catalog m_InternalIds must be a string array.");

            var references = new Dictionary<CardContentManifestBundleInput, int>();
            for (int index = 0; index < internalIds.Count; index++)
            {
                string internalId = (string)internalIds[index];
                if (TryGetRemoteAssetName(internalId, releaseBaseUrl, out string remoteName))
                {
                    if (!bySourceName.TryGetValue(remoteName, out CardContentManifestBundleInput bundle))
                        throw new InvalidOperationException("remote catalog references an unknown remote bundle: " + remoteName);
                    if (references.ContainsKey(bundle))
                        throw new InvalidOperationException("remote catalog references a remote bundle ambiguously: " + remoteName);
                    references.Add(bundle, index);
                    continue;
                }

                foreach (string sourceName in bySourceName.Keys)
                {
                    if (EndsWithExactFileName(internalId, sourceName))
                        throw new InvalidOperationException("remote bundle has a local or dynamic catalog internal ID: " + internalId);
                }
            }

            foreach (CardContentManifestBundleInput bundle in bundles)
            {
                if (!references.TryGetValue(bundle, out int index))
                    throw new InvalidOperationException("remote catalog is missing bundle build result: " + Path.GetFileName(bundle.SourcePath));
                internalIds[index] = releaseBaseUrl + PlatformBundleName(platform, Path.GetFileName(bundle.SourcePath));
            }

            File.WriteAllText(catalogPath, catalog.ToString(Formatting.None), new UTF8Encoding(false));
            return bundles.Select(bundle => new CardContentManifestBundleInput(
                bundle.SourcePath,
                bundle.Hash128,
                PlatformBundleName(platform, Path.GetFileName(bundle.SourcePath)))).ToArray();
        }

        public static string PlatformBundleName(string platform, string sourceFileName)
        {
            if (!CardContentManifestBuilder.IsSafeFileName(sourceFileName))
                throw new InvalidOperationException("bundle has an unsafe source file name: " + sourceFileName);
            string prefix;
            if (string.Equals(platform, "WindowsPlayer", StringComparison.Ordinal)) prefix = "windows-";
            else if (string.Equals(platform, "Android", StringComparison.Ordinal)) prefix = "android-";
            else throw new InvalidOperationException("unsupported content platform: " + platform);
            return prefix + sourceFileName;
        }

        private static bool TryGetRemoteAssetName(string internalId, string releaseBaseUrl, out string name)
        {
            name = null;
            if (string.IsNullOrWhiteSpace(internalId) || !internalId.StartsWith(releaseBaseUrl, StringComparison.Ordinal)) return false;
            string suffix = internalId.Substring(releaseBaseUrl.Length);
            if (suffix.Length == 0 || suffix.IndexOf('/') >= 0 || suffix.IndexOf('\\') >= 0 || suffix.IndexOf('{') >= 0 || suffix.IndexOf('}') >= 0 ||
                !CardContentManifestBuilder.IsSafeFileName(suffix))
                throw new InvalidOperationException("remote catalog contains an unsafe or dynamic remote bundle internal ID: " + internalId);
            name = suffix;
            return true;
        }

        private static bool EndsWithExactFileName(string internalId, string fileName)
        {
            return internalId != null && (internalId.EndsWith("/" + fileName, StringComparison.Ordinal) || internalId.EndsWith("\\" + fileName, StringComparison.Ordinal));
        }
    }
}
