using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build;
using UnityEngine;

namespace FYP.CardContent.Editor
{
    /// <summary>Batch entry point for an immutable, two-platform GitHub Release payload.</summary>
    public static class CardContentPublisher
    {
        private const string Repository = "JunyuLim2005/FYP-CardContent";
        private const string JsonCatalogDefine = "ENABLE_JSON_CATALOG";
        private static readonly int[] PublishMoveBackoffMilliseconds =
            { 100, 250, 500, 1000, 2000 };

        [MenuItem("Tools/Card Content/Build All Release Content")]
        public static void BuildAll()
        {
            string tag = RequiredCommandLineValue("-cardContentTag");
            string baselineRoot = RequiredCommandLineValue(
                "-cardContentBaselineRoot");
            CardContentManifestBuilder.ValidateTag(tag);
            string projectRoot = Directory.GetCurrentDirectory();
            string publishRoot = Path.Combine(projectRoot, "CardContentPublish", tag);
            if (Directory.Exists(publishRoot))
                throw new InvalidOperationException("The immutable publish root already exists and cannot be overwritten: " + publishRoot);
            if (!Directory.Exists(CardContentNaming.SourceRoot))
                throw new InvalidOperationException("Card image source root is missing; refusing to publish empty content: " + CardContentNaming.SourceRoot);

            CardContentManifest windowsPrevious = LoadBaselineManifest(
                baselineRoot,
                "WindowsPlayer");
            CardContentManifest androidPrevious = LoadBaselineManifest(
                baselineRoot,
                "Android");
            if (!string.Equals(
                    windowsPrevious.ContentVersion,
                    androidPrevious.ContentVersion,
                    StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Windows and Android baseline manifests do not name the same predecessor version.");
            if (string.Equals(
                    tag,
                    windowsPrevious.ContentVersion,
                    StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "The candidate tag must differ from the predecessor version.");

            string publishParent = Path.GetDirectoryName(publishRoot);
            Directory.CreateDirectory(publishParent);
            string stagingRoot = Path.Combine(publishParent, "." + tag + ".staging-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stagingRoot);

            BuildTarget originalTarget = EditorUserBuildSettings.activeBuildTarget;
            BuildTargetGroup originalTargetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            string originalProfileId = settings.activeProfileId;
            string originalRemoteBuildPath = settings.profileSettings.GetValueByName(originalProfileId, AddressableAssetSettings.kRemoteBuildPath);
            string originalRemoteLoadPath = settings.profileSettings.GetValueByName(originalProfileId, AddressableAssetSettings.kRemoteLoadPath);
            ProfileValueReference originalRemoteCatalogBuildPath = settings.RemoteCatalogBuildPath;
            ProfileValueReference originalRemoteCatalogLoadPath = settings.RemoteCatalogLoadPath;
            string originalContentStateBuildPath = settings.ContentStateBuildPath;
            try
            {
                BuildAll(
                    settings,
                    JsonCatalogCompiled,
                    GetScriptingDefineSymbols,
                    () => CardIdentityPublishGate.ValidateProductionCatalogs(projectRoot),
                    () =>
                    {
                        CardContentGroupConfigurator.Configure(settings, CardContentNaming.SourceRoot,
                            CardContentGroupConfigurator.CardJsonPath, CardContentNaming.DataSourcePath,
                            CardContentGroupConfigurator.EnglishCardTextPath, CardContentNaming.EnglishDataSourcePath);
                        RunPlatformBuilds(
                            () => BuildPlatform(
                                settings,
                                tag,
                                BuildTarget.StandaloneWindows64,
                                BuildTargetGroup.Standalone,
                                "WindowsPlayer",
                                stagingRoot,
                                baselineRoot,
                                windowsPrevious),
                            () => BuildPlatform(
                                settings,
                                tag,
                                BuildTarget.Android,
                                BuildTargetGroup.Android,
                                "Android",
                                stagingRoot,
                                baselineRoot,
                                androidPrevious));
                        PublishStagingAtomically(stagingRoot, publishRoot);
                        Debug.Log("Card content release payload is ready: " + publishRoot);
                    });
            }
            finally
            {
                try
                {
                    settings.activeProfileId = originalProfileId;
                    settings.RemoteCatalogBuildPath = originalRemoteCatalogBuildPath;
                    settings.RemoteCatalogLoadPath = originalRemoteCatalogLoadPath;
                    settings.ContentStateBuildPath = originalContentStateBuildPath;
                    settings.profileSettings.SetValue(originalProfileId, AddressableAssetSettings.kRemoteBuildPath, originalRemoteBuildPath);
                    settings.profileSettings.SetValue(originalProfileId, AddressableAssetSettings.kRemoteLoadPath, originalRemoteLoadPath);
                    AssetDatabase.SaveAssets();
                    if (EditorUserBuildSettings.activeBuildTarget != originalTarget)
                    {
                        if (!EditorUserBuildSettings.SwitchActiveBuildTarget(originalTargetGroup, originalTarget))
                            Debug.LogError("Failed to restore the original active build target: " + originalTarget);
                    }
                }
                finally
                {
                    if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, true);
                }
            }
        }

        private static void BuildAll(
            AddressableAssetSettings settings,
            bool jsonCatalogCompiled,
            Func<NamedBuildTarget, string[]> getSymbols,
            Action validateCardData,
            Action build)
        {
            ValidateJsonCatalogConfiguration(settings, jsonCatalogCompiled, getSymbols);
            validateCardData();
            bool originalBuildRemoteCatalog = settings.BuildRemoteCatalog;
            try
            {
                ConfigureRemoteCatalog(settings);
                build();
            }
            finally
            {
                settings.BuildRemoteCatalog = originalBuildRemoteCatalog;
            }
        }

        private static void RunPlatformBuild(string phase, string platform, Action build)
        {
            Debug.Log(
                "[CardContentProgress] [" + phase + "] Building " +
                platform + " Addressables...");
            build();
            Debug.Log(
                "[CardContentProgress] [" + phase + "] " +
                platform + " Addressables build complete.");
        }

        private static void RunPlatformBuilds(Action windowsBuild, Action androidBuild)
        {
            RunPlatformBuild("4/7", "Windows", windowsBuild);
            RunPlatformBuild("5/7", "Android", androidBuild);
        }

        private static void ValidateJsonCatalogConfiguration(
            AddressableAssetSettings settings,
            bool jsonCatalogCompiled,
            Func<NamedBuildTarget, string[]> getSymbols)
        {
            if (!settings.EnableJsonCatalog)
                throw new InvalidOperationException(
                    "Addressables EnableJsonCatalog must be enabled by Configure Groups before BuildAll.");
            if (!jsonCatalogCompiled)
                throw new InvalidOperationException(
                    "The current Editor assembly was not compiled with ENABLE_JSON_CATALOG. Run Configure Groups and restart BuildAll after Unity recompiles.");

            foreach (NamedBuildTarget target in new[]
                     {
                         NamedBuildTarget.Standalone,
                         NamedBuildTarget.Android
                     })
            {
                string[] symbols = getSymbols(target) ?? Array.Empty<string>();
                if (!symbols.Contains(JsonCatalogDefine, StringComparer.Ordinal))
                    throw new InvalidOperationException(
                        target.TargetName + " PlayerSettings is missing ENABLE_JSON_CATALOG. Run Configure Groups before BuildAll.");
            }
        }

        private static void BuildPlatform(
            AddressableAssetSettings settings,
            string tag,
            BuildTarget target,
            BuildTargetGroup targetGroup,
            string platform,
            string stagingRoot,
            string baselineRoot,
            CardContentManifest previousManifest)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(targetGroup, target))
                throw new InvalidOperationException("Failed to switch active build target to " + target + ".");

            settings.profileSettings.SetValue(
                settings.activeProfileId,
                AddressableAssetSettings.kRemoteLoadPath,
                "https://github.com/" + Repository + "/releases/download/" + tag + "/");
            string stateBuildRoot = Path.Combine(stagingRoot, "state-" + platform);
            settings.ContentStateBuildPath = stateBuildRoot;
            AssetDatabase.SaveAssets();
            AddressablesPlayerBuildResult result = BuildAddressablesContent(
                settings,
                previousManifest,
                baselineRoot,
                platform,
                currentSettings =>
                {
                    AddressableAssetSettings.BuildPlayerContent(
                        out AddressablesPlayerBuildResult fullResult);
                    return fullResult;
                },
                ContentUpdateScript.BuildContentUpdate);
            if (result == null || !string.IsNullOrEmpty(result.Error))
                throw new InvalidOperationException("Addressables content build failed for " + platform + ": " + (result == null ? "no result" : result.Error));
            string remoteCatalogJsonPath = RequireRemoteCatalogJsonPath(settings, result);

            string releaseBaseUrl = ReleaseBaseUrl(tag);
            CardContentManifestBundleInput[] bundles = result.AssetBundleBuildResults
                .Where(bundle => IsRemoteBundle(settings, bundle, releaseBaseUrl))
                .Select(bundle => new CardContentManifestBundleInput(bundle.FilePath, bundle.Hash))
                .ToArray();
            if (previousManifest.SchemaVersion == 1 && bundles.Length == 0)
                throw new InvalidOperationException("Addressables build produced no remote bundle results for " + platform + ".");
            CardContentCatalogRewriteResult rewrite =
                CardContentCatalogRewriter.RewriteRemoteBundleInternalIds(
                remoteCatalogJsonPath,
                platform,
                releaseBaseUrl,
                bundles,
                previousManifest);

            ValidateBuiltDataCatalog(remoteCatalogJsonPath,
                File.Exists(CardContentGroupConfigurator.EnglishCardTextPath), platform);

            string platformStage = Path.Combine(stagingRoot, platform);
            CardContentManifestBuilder.BuildAndCopy(new CardContentManifestBuildRequest(
                tag,
                platform,
                remoteCatalogJsonPath,
                rewrite.Plans,
                previousManifest,
                platformStage));
            string stateSource = previousManifest.SchemaVersion == 1
                ? Path.Combine(stateBuildRoot, "addressables_content_state.bin")
                : Path.Combine(baselineRoot, StateAssetName(platform));
            if (!File.Exists(stateSource))
                throw new InvalidOperationException(
                    "Addressables content state file is missing: " + stateSource);
            File.Copy(
                stateSource,
                Path.Combine(platformStage, StateAssetName(platform)),
                false);
        }

        private static void ValidateBuiltDataCatalog(string catalogPath, bool englishExpected, string platform)
        {
            var catalog = JsonUtility.FromJson<UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogData>(
                File.ReadAllText(catalogPath));
            if (catalog == null)
                throw new InvalidOperationException(platform + " built catalog is invalid.");
            var locator = catalog.CreateLocator();
            string[] required = englishExpected
                ? new[] { CardContentNaming.DataAddress, CardContentNaming.EnglishDataAddress }
                : new[] { CardContentNaming.DataAddress };
            foreach (string address in required)
                if (!locator.Locate(address, typeof(TextAsset), out var locations) || locations == null || locations.Count != 1)
                    throw new InvalidOperationException(platform + " built catalog requires exactly one TextAsset at " + address);
        }

        private static AddressablesPlayerBuildResult BuildAddressablesContent(
            AddressableAssetSettings settings,
            CardContentManifest previousManifest,
            string baselineRoot,
            string platform,
            Func<AddressableAssetSettings, AddressablesPlayerBuildResult> fullBuild,
            Func<AddressableAssetSettings, string, AddressablesPlayerBuildResult> updateBuild)
        {
            if (previousManifest == null ||
                !string.Equals(
                    previousManifest.Platform,
                    platform,
                    StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "A matching predecessor manifest is required for " + platform + ".");
            if (previousManifest.SchemaVersion == 1)
                return fullBuild(settings);
            if (previousManifest.SchemaVersion != 2)
                throw new InvalidOperationException(
                    "Unsupported predecessor manifest schema: " +
                    previousManifest.SchemaVersion);

            string statePath = Path.Combine(
                baselineRoot,
                StateAssetName(platform));
            if (!File.Exists(statePath))
                throw new InvalidOperationException(
                    "Required predecessor state file is missing: " + statePath);
            return updateBuild(settings, statePath);
        }

        private static string RequireRemoteCatalogJsonPath(
            AddressableAssetSettings settings,
            AddressablesPlayerBuildResult result)
        {
            string remoteBuildRoot = settings.RemoteCatalogBuildPath.GetValue(settings);
            if (string.IsNullOrWhiteSpace(remoteBuildRoot))
                throw new InvalidOperationException("Addressables remote catalog build path is empty.");
            if (result?.FileRegistry == null)
                throw new InvalidOperationException("Addressables did not report a file registry for the JSON remote catalog.");

            // Content updates use the baseline's player version; only this build's registry
            // identifies its output without selecting a stale catalog from another version.
            string fullRoot = Path.GetFullPath(remoteBuildRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string[] catalogs = result.FileRegistry.GetFilePaths()
                .Select(Path.GetFullPath)
                .Where(path => Path.GetFileName(path).StartsWith("catalog_", StringComparison.Ordinal) &&
                    string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetDirectoryName(path)
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                        fullRoot, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (catalogs.Length != 1)
                throw new InvalidOperationException(
                    "Addressables must register exactly one JSON remote catalog for this build in " +
                    remoteBuildRoot + "; found " + catalogs.Length + ".");
            string expectedPath = catalogs[0];
            if (!File.Exists(expectedPath))
                throw new InvalidOperationException(
                    "Addressables did not produce the required JSON remote catalog: " + expectedPath);
            return expectedPath;
        }

        private static void ConfigureRemoteCatalog(AddressableAssetSettings settings)
        {
            settings.BuildRemoteCatalog = true;
            settings.RemoteCatalogBuildPath = new ProfileValueReference();
            settings.RemoteCatalogBuildPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteBuildPath);
            CardContentGroupConfigurator.ConfigureCatalogLineage(settings);
        }

        private static CardContentManifest LoadBaselineManifest(
            string baselineRoot,
            string platform)
        {
            if (string.IsNullOrWhiteSpace(baselineRoot) ||
                !Directory.Exists(baselineRoot))
                throw new InvalidOperationException(
                    "Card content baseline root is missing: " + baselineRoot);
            string path = Path.Combine(
                baselineRoot,
                CardContentManifestBuilder.ManifestAssetName(platform));
            if (!File.Exists(path))
                throw new InvalidOperationException(
                    "Baseline manifest is missing: " + path);
            RuntimePlatform runtimePlatform = string.Equals(
                platform,
                "WindowsPlayer",
                StringComparison.Ordinal)
                ? RuntimePlatform.WindowsPlayer
                : RuntimePlatform.Android;
            return CardContentManifest.ParseAndValidate(
                File.ReadAllText(path),
                runtimePlatform);
        }

        private static string StateAssetName(string platform)
        {
            if (string.Equals(platform, "WindowsPlayer", StringComparison.Ordinal))
                return "addressables-content-state-windows.bin";
            if (string.Equals(platform, "Android", StringComparison.Ordinal))
                return "addressables-content-state-android.bin";
            throw new InvalidOperationException(
                "unsupported content platform: " + platform);
        }

        private static string[] GetScriptingDefineSymbols(NamedBuildTarget target)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] symbols);
            return symbols;
        }

        private static bool JsonCatalogCompiled
        {
            get
            {
#if ENABLE_JSON_CATALOG
                return true;
#else
                return false;
#endif
            }
        }

        private static bool IsRemoteBundle(AddressableAssetSettings settings, AddressablesPlayerBuildResult.BundleBuildResult bundle, string releaseBaseUrl)
        {
            if (bundle == null || bundle.SourceAssetGroup == null || string.IsNullOrWhiteSpace(bundle.FilePath) || !File.Exists(bundle.FilePath)) return false;
            BundledAssetGroupSchema schema = bundle.SourceAssetGroup.GetSchema<BundledAssetGroupSchema>();
            if (schema == null) return false;
            string loadPath = schema.LoadPath.GetValue(settings);
            return loadPath != null && string.Equals(loadPath, releaseBaseUrl, StringComparison.Ordinal);
        }

        private static string ReleaseBaseUrl(string tag)
        {
            return "https://github.com/" + Repository + "/releases/download/" + tag + "/";
        }

        private static void PublishStagingAtomically(string stagingRoot, string publishRoot)
        {
            string releaseStage = Path.Combine(stagingRoot, "release");
            Directory.CreateDirectory(releaseStage);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string platform in new[] { "WindowsPlayer", "Android" })
            {
                string platformStage = Path.Combine(stagingRoot, platform);
                if (!Directory.Exists(platformStage)) throw new InvalidOperationException("Missing platform staging output: " + platform);
                foreach (string source in Directory.GetFiles(platformStage, "*", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.Ordinal))
                {
                    string name = Path.GetFileName(source);
                    if (!names.Add(name)) throw new InvalidOperationException("Release asset name collision: " + name);
                    File.Copy(source, Path.Combine(releaseStage, name), false);
                }
            }

            MoveDirectoryAtomicallyWithRetry(
                releaseStage,
                publishRoot,
                Directory.Move,
                Thread.Sleep,
                PublishMoveBackoffMilliseconds);
        }

        private static void MoveDirectoryAtomicallyWithRetry(
            string source,
            string destination,
            Action<string, string> moveDirectory,
            Action<int> delay,
            int[] backoffMilliseconds)
        {
            for (int attempt = 0; ; attempt++)
            {
                if (!Directory.Exists(source))
                    throw new InvalidOperationException(
                        "Atomic publish staging source is missing: " + source);
                if (Directory.Exists(destination))
                    throw new InvalidOperationException(
                        "The immutable publish root appeared while building and will not be overwritten: " + destination);

                try
                {
                    moveDirectory(source, destination);
                    return;
                }
                catch (IOException exception)
                {
                    if (Directory.Exists(destination))
                        throw new InvalidOperationException(
                            "The immutable publish root appeared while building and will not be overwritten: " + destination,
                            exception);
                    if (!Directory.Exists(source))
                        throw new InvalidOperationException(
                            "Atomic publish staging source disappeared after a failed move: " + source,
                            exception);
                    if (attempt >= backoffMilliseconds.Length)
                        throw new IOException(
                            "Atomic publish directory move failed after " + (attempt + 1) +
                            " attempts while the staging source remained and the immutable destination was absent.",
                            exception);

                    delay(backoffMilliseconds[attempt]);
                }
            }
        }

        private static string RequiredCommandLineValue(string option)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            for (int index = 0; index + 1 < arguments.Length; index++)
            {
                if (string.Equals(arguments[index], option, StringComparison.Ordinal)) return arguments[index + 1];
            }

            throw new InvalidOperationException("BuildAll requires " + option + " <value>.");
        }
    }
}
