using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FYP.CardContent.Editor
{
    public static class CardContentPlayerBuildVerifier
    {
        private const string OutputRoot = "Build/CardContentVerification";

        [MenuItem("Tools/Card Content/Build and Verify Players")]
        public static void BuildAndVerifyAll()
        {
            BuildAndVerifyWindows();
            BuildAndVerifyAndroid();
        }

        public static void BuildAndVerifyWindows()
        {
            BuildAndVerify(
                BuildTargetGroup.Standalone,
                BuildTarget.StandaloneWindows64,
                "Windows",
                "CardContentVerification.exe");
        }

        public static void BuildAndVerifyAndroid()
        {
            BuildAndVerify(
                BuildTargetGroup.Android,
                BuildTarget.Android,
                "Android",
                "CardContentVerification.apk");
        }

        public static IEnumerable<string> FindForbiddenEntries(
            IEnumerable<string> sourceAssetPaths,
            IEnumerable<string> packedContentPaths,
            IEnumerable<string> buildFilePaths)
        {
            return TaggedForbidden("sourceAssetPath", sourceAssetPaths)
                .Concat(TaggedForbidden("packedContentPath", packedContentPaths))
                .Concat(TaggedForbidden("buildFilePath", buildFilePaths))
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
        }

        private static void BuildAndVerify(
            BuildTargetGroup targetGroup,
            BuildTarget target,
            string platformName,
            string outputFileName)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputRoot = Path.GetFullPath(Path.Combine(projectRoot, OutputRoot));
            RequireChildOfProject(projectRoot, outputRoot);
            string platformRoot = Path.Combine(outputRoot, platformName);
            Directory.CreateDirectory(platformRoot);
            string outputPath = Path.Combine(platformRoot, outputFileName);

            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(targetGroup, target))
            {
                throw new InvalidOperationException("Could not switch the active build target to " + target + ".");
            }

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();
            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("Player verification requires at least one enabled build scene.");
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                targetGroup = targetGroup,
                target = target,
                options = BuildOptions.Development | BuildOptions.DetailedBuildReport | BuildOptions.StrictMode
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            PlayerBuildAudit audit = CreateAudit(report, platformName, outputPath, projectRoot, platformRoot);
            string reportRoot = Path.Combine(outputRoot, "Reports");
            Directory.CreateDirectory(reportRoot);
            string reportPath = Path.Combine(reportRoot, platformName.ToLowerInvariant() + "-build-audit.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(audit, true));

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    platformName + " player build failed with " + report.summary.totalErrors +
                    " errors. Audit: " + reportPath);
            }

            if (audit.ForbiddenEntries.Length > 0)
            {
                throw new InvalidOperationException(
                    platformName + " player contains forbidden card content:\n" +
                    string.Join("\n", audit.ForbiddenEntries) + "\nAudit: " + reportPath);
            }

            Debug.Log(
                "Card content player verification passed for " + platformName +
                ": sourceAssetPaths=" + audit.SourceAssetPaths.Length +
                ", packedContentPaths=" + audit.PackedContentPaths.Length +
                ", buildFilePaths=" + audit.BuildFilePaths.Length +
                ", audit=" + reportPath);
        }

        private static PlayerBuildAudit CreateAudit(
            BuildReport report,
            string platformName,
            string outputPath,
            string projectRoot,
            string platformRoot)
        {
            string[] sourceAssetPaths = report.packedAssets
                .SelectMany(packed => packed.contents)
                .Select(info => info.sourceAssetPath)
                .Where(path => !string.IsNullOrEmpty(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            string[] packedContentPaths = report.packedAssets
                .Select(packed => packed.shortPath)
                .Where(path => !string.IsNullOrEmpty(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            var buildFilePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BuildFile buildFile in report.GetFiles())
            {
                AddRelativePath(buildFilePaths, projectRoot, buildFile.path);
            }

            if (Directory.Exists(platformRoot))
            {
                foreach (string path in Directory.GetFiles(platformRoot, "*", SearchOption.AllDirectories))
                {
                    AddRelativePath(buildFilePaths, projectRoot, path);
                }
            }

            if (File.Exists(outputPath) &&
                string.Equals(Path.GetExtension(outputPath), ".apk", StringComparison.OrdinalIgnoreCase))
            {
                using (ZipArchive archive = ZipFile.OpenRead(outputPath))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        buildFilePaths.Add("apk:" + entry.FullName.Replace('\\', '/'));
                    }
                }
            }

            string[] sortedBuildFilePaths = buildFilePaths.OrderBy(path => path, StringComparer.Ordinal).ToArray();
            string[] forbidden = FindForbiddenEntries(sourceAssetPaths, packedContentPaths, sortedBuildFilePaths).ToArray();
            return new PlayerBuildAudit
            {
                SchemaVersion = 1,
                Platform = platformName,
                OutputPath = Normalize(RelativeTo(projectRoot, outputPath)),
                BuildResult = report.summary.result.ToString(),
                Development = (report.summary.options & BuildOptions.Development) != 0,
                TotalErrors = report.summary.totalErrors,
                TotalWarnings = report.summary.totalWarnings,
                TotalSizeBytes = report.summary.totalSize.ToString(),
                SourceAssetPaths = sourceAssetPaths.Select(Normalize).ToArray(),
                PackedContentPaths = packedContentPaths.Select(Normalize).ToArray(),
                BuildFilePaths = sortedBuildFilePaths.Select(Normalize).ToArray(),
                ForbiddenEntries = forbidden
            };
        }

        private static IEnumerable<string> TaggedForbidden(string kind, IEnumerable<string> paths)
        {
            if (paths == null)
            {
                yield break;
            }

            foreach (string original in paths)
            {
                string path = Normalize(original);
                if (!IsForbidden(path))
                {
                    continue;
                }

                yield return kind + ":" + path;
            }
        }

        private static bool IsForbidden(string path)
        {
            string lower = path.ToLowerInvariant();
            bool cardSource = lower.Contains("assets/resources/ua-cards/images/") ||
                              lower.Contains("assets/remotecontent/ua-cards/images/");
            bool remoteBundle = lower.Contains("cards-") && lower.Contains(".bundle");
            return cardSource || remoteBundle;
        }

        private static void AddRelativePath(ISet<string> paths, string projectRoot, string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                paths.Add(Normalize(RelativeTo(projectRoot, Path.GetFullPath(path))));
            }
        }

        private static string RelativeTo(string root, string path)
        {
            string normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string normalizedPath = Path.GetFullPath(path);
            if (!normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return normalizedPath;
            }

            return normalizedPath.Substring(normalizedRoot.Length);
        }

        private static string Normalize(string path)
        {
            return (path ?? string.Empty).Replace('\\', '/');
        }

        private static void RequireChildOfProject(string projectRoot, string path)
        {
            string root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Player verification output is outside the Unity project: " + path);
            }
        }

        [Serializable]
        private sealed class PlayerBuildAudit
        {
            public int SchemaVersion;
            public string Platform;
            public string OutputPath;
            public string BuildResult;
            public bool Development;
            public int TotalErrors;
            public int TotalWarnings;
            public string TotalSizeBytes;
            public string[] SourceAssetPaths;
            public string[] PackedContentPaths;
            public string[] BuildFilePaths;
            public string[] ForbiddenEntries;
        }
    }
}
