using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace FYP.CardContent.Editor
{
    public sealed class CardContentPlayerCatalogGuard :
        IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));

            string[] invalid = FindUndefinedCatalogEntries(
                report.summary.platform,
                report.summary.outputPath);
            if (invalid.Length == 0) return;

            throw new BuildFailedException(
                "Player Addressables catalog contains <undefined> internal " +
                "IDs:\n" + string.Join("\n", invalid));
        }

        public static string[] FindUndefinedCatalogEntries(
            BuildTarget target,
            string outputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException(
                    "A player output path is required.", nameof(outputPath));

            IEnumerable<CatalogEntry> entries = target == BuildTarget.Android
                ? ReadAndroidCatalogs(outputPath)
                : ReadDesktopCatalogs(outputPath);
            return entries
                .Where(entry => entry.Text.IndexOf(
                    "<undefined>", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(entry => entry.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        private static IEnumerable<CatalogEntry> ReadDesktopCatalogs(
            string outputPath)
        {
            string outputRoot = Path.GetDirectoryName(
                Path.GetFullPath(outputPath));
            string playerName = Path.GetFileNameWithoutExtension(outputPath);
            string dataRoot = Path.Combine(outputRoot,
                playerName + "_Data");
            string catalogRoot = Path.Combine(
                dataRoot, "StreamingAssets", "aa");
            if (!Directory.Exists(catalogRoot)) yield break;

            foreach (string path in Directory.GetFiles(
                         catalogRoot,
                         "catalog*.json",
                         SearchOption.AllDirectories))
            {
                yield return new CatalogEntry(
                    RelativePath(outputRoot, path),
                    File.ReadAllText(path));
            }
        }

        private static IEnumerable<CatalogEntry> ReadAndroidCatalogs(
            string outputPath)
        {
            if (!File.Exists(outputPath)) yield break;

            using (ZipArchive archive = ZipFile.OpenRead(outputPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    string fileName = Path.GetFileName(name);
                    if (!name.StartsWith(
                            "assets/aa/", StringComparison.OrdinalIgnoreCase) ||
                        !fileName.StartsWith(
                            "catalog", StringComparison.OrdinalIgnoreCase) ||
                        !fileName.EndsWith(
                            ".json", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string text;
                    using (var reader = new StreamReader(entry.Open()))
                        text = reader.ReadToEnd();
                    yield return new CatalogEntry("apk:" + name, text);
                }
            }
        }

        private static string RelativePath(string root, string path)
        {
            string prefix = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(path);
            string relative = fullPath.StartsWith(
                prefix, StringComparison.OrdinalIgnoreCase)
                ? fullPath.Substring(prefix.Length)
                : fullPath;
            return relative.Replace('\\', '/');
        }

        private readonly struct CatalogEntry
        {
            public CatalogEntry(string name, string text)
            {
                Name = name;
                Text = text ?? string.Empty;
            }

            public string Name { get; }
            public string Text { get; }
        }
    }
}
