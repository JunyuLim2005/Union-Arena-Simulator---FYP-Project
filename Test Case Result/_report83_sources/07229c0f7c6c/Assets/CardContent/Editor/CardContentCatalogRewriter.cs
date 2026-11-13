using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;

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

            CardContentManifestBundleInput[] rewritten = bundles.Select(bundle => new CardContentManifestBundleInput(
                bundle.SourcePath,
                bundle.Hash128,
                PlatformBundleName(platform, Path.GetFileName(bundle.SourcePath)))).ToArray();
            File.WriteAllText(catalogPath, catalog.ToString(Formatting.None), new UTF8Encoding(false));
            RewriteBundleCacheNames(
                catalogPath,
                rewritten.Select(bundle => new CardBundleRecord
                {
                    Name = bundle.PublishedName,
                    Url = releaseBaseUrl + bundle.PublishedName
                }));
            return rewritten;
        }

        public static CardContentCatalogRewriteResult RewriteRemoteBundleInternalIds(
            string catalogPath,
            string platform,
            string releaseBaseUrl,
            IEnumerable<CardContentManifestBundleInput> remoteBundles,
            CardContentManifest previousManifest)
        {
            if (string.IsNullOrWhiteSpace(catalogPath) || !File.Exists(catalogPath))
                throw new InvalidOperationException("remote catalog file is missing.");
            if (string.IsNullOrWhiteSpace(releaseBaseUrl) ||
                !releaseBaseUrl.EndsWith("/", StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "remote release base URL must end with a slash.");
            if (previousManifest == null ||
                !string.Equals(
                    previousManifest.Platform,
                    platform,
                    StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "a matching predecessor manifest is required.");

            CardContentManifestBundleInput[] bundles =
                (remoteBundles ?? throw new InvalidOperationException(
                    "remote bundle results are required."))
                .OrderBy(bundle => bundle.PublishedName, StringComparer.Ordinal)
                .ToArray();
            var bySourceName = new Dictionary<string, CardContentManifestBundleInput>(
                StringComparer.Ordinal);
            foreach (CardContentManifestBundleInput bundle in bundles)
            {
                if (bundle == null ||
                    string.IsNullOrWhiteSpace(bundle.SourcePath) ||
                    !File.Exists(bundle.SourcePath))
                    throw new InvalidOperationException(
                        "remote bundle result has no source file.");
                string sourceName = Path.GetFileName(bundle.SourcePath);
                if (!bySourceName.TryAdd(sourceName, bundle))
                    throw new InvalidOperationException(
                        "ambiguous remote bundle build result file name: " + sourceName);
            }

            var previousByName = previousManifest.Bundles.ToDictionary(
                bundle => bundle.Name,
                StringComparer.Ordinal);
            var previousByUrl = previousManifest.Bundles.ToDictionary(
                bundle => bundle.Url,
                StringComparer.Ordinal);
            JObject catalog;
            try
            {
                catalog = JObject.Parse(File.ReadAllText(catalogPath, Encoding.UTF8));
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException(
                    "remote catalog JSON is invalid.", exception);
            }

            JArray internalIds = catalog.GetValue(
                "m_InternalIds",
                StringComparison.Ordinal) as JArray;
            if (internalIds == null ||
                internalIds.Any(token => token.Type != JTokenType.String))
                throw new InvalidOperationException(
                    "remote catalog m_InternalIds must be a string array.");

            var referencedInputs = new HashSet<CardContentManifestBundleInput>();
            var plansByName = new Dictionary<string, CardContentManifestBundlePlan>(
                StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < internalIds.Count; index++)
            {
                string internalId = (string)internalIds[index];
                CardContentManifestBundlePlan plan = null;
                if (TryGetRemoteAssetName(
                        internalId,
                        releaseBaseUrl,
                        out string remoteName))
                {
                    if (bySourceName.TryGetValue(
                            remoteName,
                            out CardContentManifestBundleInput input))
                    {
                        plan = CreatePlan(
                            input,
                            platform,
                            releaseBaseUrl,
                            previousByName);
                        referencedInputs.Add(input);
                    }
                    else
                    {
                        string publishedName = EnsurePlatformBundleName(
                            platform,
                            remoteName);
                        if (!previousByName.TryGetValue(
                                publishedName,
                                out CardBundleRecord previous))
                            throw new InvalidOperationException(
                                "remote catalog references an unknown remote bundle: " +
                                remoteName);
                        plan = new CardContentManifestBundlePlan(
                            null,
                            CloneRecord(previous),
                            false);
                    }
                }
                else if (previousByUrl.TryGetValue(
                             internalId,
                             out CardBundleRecord inherited))
                {
                    plan = new CardContentManifestBundlePlan(
                        null,
                        CloneRecord(inherited),
                        false);
                }
                else
                {
                    foreach (string sourceName in bySourceName.Keys)
                    {
                        if (EndsWithExactFileName(internalId, sourceName))
                            throw new InvalidOperationException(
                                "remote bundle has a local or dynamic catalog internal ID: " +
                                internalId);
                    }
                }

                if (plan == null)
                    continue;
                if (!plansByName.TryAdd(plan.Record.Name, plan))
                    throw new InvalidOperationException(
                        "remote catalog references a remote bundle ambiguously: " +
                        plan.Record.Name);
                internalIds[index] = plan.Record.Url;
            }

            foreach (CardContentManifestBundleInput bundle in bundles)
            {
                if (!referencedInputs.Contains(bundle))
                    throw new InvalidOperationException(
                        "remote catalog is missing bundle build result: " +
                        Path.GetFileName(bundle.SourcePath));
            }

            File.WriteAllText(
                catalogPath,
                catalog.ToString(Formatting.None),
                new UTF8Encoding(false));
            RewriteBundleCacheNames(
                catalogPath,
                plansByName.Values.Select(plan => plan.Record));
            return new CardContentCatalogRewriteResult(
                plansByName.Values.OrderBy(
                    plan => plan.Record.Name,
                    StringComparer.Ordinal));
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

        private static CardContentManifestBundlePlan CreatePlan(
            CardContentManifestBundleInput input,
            string platform,
            string releaseBaseUrl,
            IReadOnlyDictionary<string, CardBundleRecord> previousByName)
        {
            string publishedName = PlatformBundleName(
                platform,
                Path.GetFileName(input.SourcePath));
            long size = new FileInfo(input.SourcePath).Length;
            string sha256 = CardContentManifestBuilder.Sha256File(input.SourcePath);
            if (previousByName.TryGetValue(
                    publishedName,
                    out CardBundleRecord previous) &&
                previous.SizeBytes == size &&
                string.Equals(
                    previous.Hash128,
                    input.Hash128,
                    StringComparison.Ordinal) &&
                string.Equals(previous.Sha256, sha256, StringComparison.Ordinal))
            {
                return new CardContentManifestBundlePlan(
                    input,
                    CloneRecord(previous),
                    false);
            }

            return new CardContentManifestBundlePlan(
                input,
                new CardBundleRecord
                {
                    Name = publishedName,
                    Url = releaseBaseUrl + publishedName,
                    SizeBytes = size,
                    Hash128 = input.Hash128,
                    Sha256 = sha256
                },
                true);
        }

        private static string EnsurePlatformBundleName(
            string platform,
            string remoteName)
        {
            string prefix;
            if (string.Equals(platform, "WindowsPlayer", StringComparison.Ordinal))
                prefix = "windows-";
            else if (string.Equals(platform, "Android", StringComparison.Ordinal))
                prefix = "android-";
            else
                throw new InvalidOperationException(
                    "unsupported content platform: " + platform);
            return remoteName.StartsWith(prefix, StringComparison.Ordinal)
                ? remoteName
                : PlatformBundleName(platform, remoteName);
        }

        private static CardBundleRecord CloneRecord(CardBundleRecord source)
        {
            return new CardBundleRecord
            {
                Name = source.Name,
                Url = source.Url,
                SizeBytes = source.SizeBytes,
                Hash128 = source.Hash128,
                Sha256 = source.Sha256
            };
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

        private static void RewriteBundleCacheNames(
            string catalogPath,
            IEnumerable<CardBundleRecord> records)
        {
            string json = File.ReadAllText(catalogPath, Encoding.UTF8);
            JObject root = JObject.Parse(json);
            if (root["m_ExtraDataString"] == null)
                return;

            var byUrl = records.ToDictionary(
                record => record.Url,
                StringComparer.Ordinal);
            ContentCatalogData catalog =
                JsonUtility.FromJson<ContentCatalogData>(json);
            ResourceLocationMap locator = catalog.CreateLocator();
            Dictionary<string, string> unresolvedIds =
                BuildUnresolvedInternalIdMap(root);
            var keysByLocation =
                new Dictionary<IResourceLocation, List<object>>(
                    LocationReferenceComparer.Instance);
            foreach (object key in locator.Keys)
            {
                if (!locator.Locate(
                        key,
                        null,
                        out IList<IResourceLocation> locations) ||
                    locations == null)
                    continue;
                foreach (IResourceLocation location in locations)
                {
                    if (!keysByLocation.TryGetValue(
                            location,
                            out List<object> keys))
                    {
                        keys = new List<object>();
                        keysByLocation.Add(location, keys);
                    }
                    keys.Add(key);
                }
            }

            var matched = new HashSet<string>(StringComparer.Ordinal);
            var entries = new List<ContentCatalogDataEntry>(
                keysByLocation.Count);
            foreach (KeyValuePair<IResourceLocation, List<object>> pair in
                     keysByLocation)
            {
                IResourceLocation location = pair.Key;
                string internalId = unresolvedIds.TryGetValue(
                    location.InternalId,
                    out string unresolved)
                    ? unresolved
                    : location.InternalId;
                if (location.Data is AssetBundleRequestOptions options &&
                    byUrl.TryGetValue(internalId, out CardBundleRecord record))
                {
                    if (!matched.Add(record.Url))
                        throw new InvalidOperationException(
                            "remote catalog has duplicate bundle cache metadata: " +
                            record.Url);
                    options.BundleName = record.Name;
                }

                entries.Add(new ContentCatalogDataEntry(
                    location.ResourceType,
                    internalId,
                    location.ProviderId,
                    pair.Value,
                    location.Dependencies == null
                        ? null
                        : location.Dependencies
                            .Select(dependency => (object)dependency.PrimaryKey),
                    location.Data));
            }

            string missing = byUrl.Keys.FirstOrDefault(url =>
                !matched.Contains(url));
            if (missing != null)
                throw new InvalidOperationException(
                    "remote catalog is missing bundle cache metadata: " +
                    missing);

            catalog.SetData(entries);
            File.WriteAllText(
                catalogPath,
                JsonUtility.ToJson(catalog),
                new UTF8Encoding(false));
        }

        private static Dictionary<string, string>
            BuildUnresolvedInternalIdMap(JObject root)
        {
            JArray prefixTokens = root["m_InternalIdPrefixes"] as JArray;
            string[] prefixes = prefixTokens == null
                ? Array.Empty<string>()
                : prefixTokens.Values<string>().ToArray();
            JArray internalIdTokens = root["m_InternalIds"] as JArray;
            string[] internalIds = internalIdTokens == null
                ? Array.Empty<string>()
                : internalIdTokens.Values<string>().ToArray();
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string raw in internalIds)
            {
                string unresolved = ExpandInternalId(prefixes, raw);
                string resolved = Addressables.ResolveInternalId(unresolved);
                if (result.TryGetValue(resolved, out string existing) &&
                    !string.Equals(existing, unresolved, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "catalog internal IDs resolve ambiguously: " + resolved);
                result[resolved] = unresolved;
            }
            return result;
        }

        private static string ExpandInternalId(
            IReadOnlyList<string> prefixes,
            string value)
        {
            if (prefixes.Count == 0 || value == null)
                return value;
            int separator = value.LastIndexOf('#');
            if (separator < 0 ||
                !int.TryParse(value.Substring(0, separator), out int index) ||
                index < 0 || index >= prefixes.Count)
                return value;
            return prefixes[index] + value.Substring(separator + 1);
        }

        private sealed class LocationReferenceComparer :
            IEqualityComparer<IResourceLocation>
        {
            internal static readonly LocationReferenceComparer Instance =
                new LocationReferenceComparer();

            public bool Equals(
                IResourceLocation left,
                IResourceLocation right)
            {
                return ReferenceEquals(left, right);
            }

            public int GetHashCode(IResourceLocation location)
            {
                return RuntimeHelpers.GetHashCode(location);
            }
        }
    }
}
