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
            CardContentManifestBuilder.ValidateTag(tag);
            string projectRoot = Directory.GetCurrentDirectory();
            string publishRoot = Path.Combine(projectRoot, "CardContentPublish", tag);
            if (Directory.Exists(publishRoot))
                throw new InvalidOperationException("The immutable publish root already exists and cannot be overwritten: " + publishRoot);
            if (!Directory.Exists(CardContentNaming.SourceRoot))
                throw new InvalidOperationException("Card image source root is missing; refusing to publish empty content: " + CardContentNaming.SourceRoot);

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
            try
            {
                BuildAll(
                    settings,
                    JsonCatalogCompiled,
                    GetScriptingDefineSymbols,
                    () => CardIdentityPublishGate.ValidateProductionCatalogs(projectRoot),
                    () =>
                    {
                        CardContentGroupConfigurator.Configure(settings, CardContentNaming.SourceRoot, CardContentGroupConfigurator.CardJsonPath);
                        RunPlatformBuilds(
                            () => BuildPlatform(
                                settings,
                                tag,
                                BuildTarget.StandaloneWindows64,
                                BuildTargetGroup.Standalone,
                                "WindowsPlayer",
                                stagingRoot),
                            () => BuildPlatform(
                                settings,
                                tag,
                                BuildTarget.Android,
                                BuildTargetGroup.Android,
                                "Android",
                                stagingRoot));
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

        private static void BuildPlatform(AddressableAssetSettings settings, string tag, BuildTarget target, BuildTargetGroup targetGroup, string platform, string stagingRoot)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(targetGroup, target))
                throw new InvalidOperationException("Failed to switch active build target to " + target + ".");

            settings.profileSettings.SetValue(
                settings.activeProfileId,
                AddressableAssetSettings.kRemoteLoadPath,
                "https://github.com/" + Repository + "/releases/download/" + tag + "/");
            AssetDatabase.SaveAssets();
            string playerVersion = settings.PlayerBuildVersion;
            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
            if (result == null || !string.IsNullOrEmpty(result.Error))
                throw new InvalidOperationException("Addressables content build failed for " + platform + ": " + (result == null ? "no result" : result.Error));
            string remoteCatalogJsonPath = RequireRemoteCatalogJsonPath(settings, playerVersion);

            string releaseBaseUrl = ReleaseBaseUrl(tag);
            CardContentManifestBundleInput[] bundles = result.AssetBundleBuildResults
                .Where(bundle => IsRemoteBundle(settings, bundle, releaseBaseUrl))
                .Select(bundle => new CardContentManifestBundleInput(bundle.FilePath, bundle.Hash))
                .ToArray();
            if (bundles.Length == 0)
                throw new InvalidOperationException("Addressables build produced no remote bundle results for " + platform + ".");
            bundles = CardContentCatalogRewriter.RewriteRemoteBundleInternalIds(
                remoteCatalogJsonPath,
                platform,
                releaseBaseUrl,
                bundles).ToArray();

            string platformStage = Path.Combine(stagingRoot, platform);
            CardContentManifestBuilder.BuildAndCopy(new CardContentManifestBuildRequest(
                tag, platform, remoteCatalogJsonPath, bundles, platformStage));
        }

        private static string RequireRemoteCatalogJsonPath(
            AddressableAssetSettings settings,
            string playerVersion)
        {
            string remoteBuildRoot = settings.RemoteCatalogBuildPath.GetValue(settings);
            if (string.IsNullOrWhiteSpace(remoteBuildRoot))
                throw new InvalidOperationException("Addressables remote catalog build path is empty.");

            string expectedPath = Path.Combine(
                remoteBuildRoot,
                "catalog_" + playerVersion + ".json");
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
            settings.RemoteCatalogLoadPath = new ProfileValueReference();
            settings.RemoteCatalogLoadPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteLoadPath);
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

            throw new InvalidOperationException("BuildAll requires " + option + " <immutable-release-tag>.");
        }
    }
}
