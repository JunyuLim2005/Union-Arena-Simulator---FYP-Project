using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace FYP.CardContent.Editor
{
    public sealed class CardSourceIndex
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; } = 1;

        [JsonProperty("archives")]
        public CardSourceArchive[] Archives { get; set; } = Array.Empty<CardSourceArchive>();
    }

    public sealed class CardSourceArchive
    {
        [JsonProperty("prefix")]
        public string Prefix { get; set; }

        [JsonProperty("fileName")]
        public string FileName { get; set; }

        [JsonProperty("url")]
        public string Url { get; set; }

        [JsonProperty("sha256")]
        public string Sha256 { get; set; }
    }

    public static class CardSourceArchiveTool
    {
        public const string DefaultIndexPath = "Assets/CardContent/Editor/card-source-index.json";
        public const string DefaultPublishRoot = "CardContentPublish/source-archives";
        public const string ReleaseBaseUrlEnvironmentVariable = "FYP_CARD_SOURCE_RELEASE_BASE_URL";

        private static readonly DateTimeOffset DeterministicTimestamp =
            new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

        [MenuItem("Tools/Card Content/Pack Source Archives")]
        public static void PackSourceArchives()
        {
            if (!Directory.Exists(CardContentNaming.SourceRoot))
            {
                Debug.LogWarning($"Card image source root does not exist yet: {CardContentNaming.SourceRoot}");
                return;
            }

            string releaseBaseUrl = Environment.GetEnvironmentVariable(ReleaseBaseUrlEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(releaseBaseUrl))
            {
                throw new InvalidOperationException(
                    $"Set {ReleaseBaseUrlEnvironmentVariable} to the immutable release asset base URL before packing.");
            }

            CardSourceIndex index = Pack(
                CardContentNaming.SourceRoot,
                DefaultPublishRoot,
                DefaultIndexPath,
                releaseBaseUrl);
            AssetDatabase.Refresh();
            Debug.Log($"Packed {index.Archives.Length} deterministic card source archives.");
        }

        [MenuItem("Tools/Card Content/Restore Source Archives")]
        public static void RestoreSourceArchives()
        {
            var downloadedPaths = new List<string>();
            try
            {
                Restore(DefaultIndexPath, CardContentNaming.SourceRoot, archive =>
                {
                    string downloadedPath = DownloadArchive(archive);
                    downloadedPaths.Add(downloadedPath);
                    return downloadedPath;
                });
                AssetDatabase.Refresh();
            }
            finally
            {
                foreach (string downloadedPath in downloadedPaths)
                {
                    if (File.Exists(downloadedPath))
                    {
                        File.Delete(downloadedPath);
                    }
                }
            }
        }

        public static CardSourceIndex Pack(
            string sourceRoot,
            string outputRoot,
            string indexPath,
            string releaseBaseUrl)
        {
            if (!Directory.Exists(sourceRoot))
            {
                throw new DirectoryNotFoundException($"Card image source root does not exist: {sourceRoot}");
            }

            if (string.IsNullOrWhiteSpace(releaseBaseUrl))
            {
                throw new ArgumentException("Release base URL is required.", nameof(releaseBaseUrl));
            }

            Directory.CreateDirectory(outputRoot);
            string[] files = Directory
                .GetFiles(sourceRoot, "*.png", SearchOption.AllDirectories)
                .OrderBy(path => GetRelativeEntryName(sourceRoot, path), StringComparer.Ordinal)
                .ToArray();

            var archives = new List<CardSourceArchive>();
            foreach (IGrouping<string, string> prefixGroup in files
                         .GroupBy(CardContentNaming.GetPrefix, StringComparer.Ordinal)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                string fileName = "source-" + prefixGroup.Key.ToLowerInvariant() + ".zip";
                string archivePath = Path.Combine(outputRoot, fileName);
                WriteDeterministicZip(sourceRoot, archivePath, prefixGroup);
                archives.Add(new CardSourceArchive
                {
                    Prefix = prefixGroup.Key,
                    FileName = fileName,
                    Url = releaseBaseUrl.TrimEnd('/') + "/" + fileName,
                    Sha256 = ComputeSha256(archivePath)
                });
            }

            var index = new CardSourceIndex
            {
                SchemaVersion = 1,
                Archives = archives.ToArray()
            };
            SaveIndex(indexPath, index);
            return index;
        }

        public static void Restore(
            string indexPath,
            string sourceRoot,
            Func<CardSourceArchive, string> archivePathResolver)
        {
            if (archivePathResolver == null)
            {
                throw new ArgumentNullException(nameof(archivePathResolver));
            }

            CardSourceIndex index = LoadIndex(indexPath);
            var resolvedArchives = new List<KeyValuePair<CardSourceArchive, string>>();

            foreach (CardSourceArchive archive in index.Archives)
            {
                string archivePath = archivePathResolver(archive);
                if (!File.Exists(archivePath))
                {
                    throw new FileNotFoundException($"Source archive was not found: {archive.FileName}", archivePath);
                }

                string actualSha256 = ComputeSha256(archivePath);
                if (!string.Equals(actualSha256, archive.Sha256, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"SHA-256 mismatch for {archive.FileName}: expected {archive.Sha256}, got {actualSha256}.");
                }

                resolvedArchives.Add(new KeyValuePair<CardSourceArchive, string>(archive, archivePath));
            }

            foreach (KeyValuePair<CardSourceArchive, string> resolved in resolvedArchives)
            {
                ValidateArchiveEntries(resolved.Value, sourceRoot);
            }

            if (resolvedArchives.Count == 0)
            {
                return;
            }

            Directory.CreateDirectory(sourceRoot);
            foreach (KeyValuePair<CardSourceArchive, string> resolved in resolvedArchives)
            {
                ExtractArchive(resolved.Value, sourceRoot);
            }
        }

        public static CardSourceIndex LoadIndex(string indexPath)
        {
            if (!File.Exists(indexPath))
            {
                throw new FileNotFoundException("Card source index was not found.", indexPath);
            }

            CardSourceIndex index = JsonConvert.DeserializeObject<CardSourceIndex>(File.ReadAllText(indexPath));
            ValidateIndex(index);
            return index;
        }

        public static void SaveIndex(string indexPath, CardSourceIndex index)
        {
            ValidateIndex(index);
            string directory = Path.GetDirectoryName(indexPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(indexPath, JsonConvert.SerializeObject(index, Formatting.Indented) + Environment.NewLine);
        }

        private static void ValidateIndex(CardSourceIndex index)
        {
            if (index == null || index.SchemaVersion != 1 || index.Archives == null)
            {
                throw new InvalidDataException("Card source index must use schemaVersion 1 and contain archives.");
            }

            foreach (CardSourceArchive archive in index.Archives)
            {
                if (archive == null ||
                    string.IsNullOrWhiteSpace(archive.Prefix) ||
                    string.IsNullOrWhiteSpace(archive.FileName) ||
                    string.IsNullOrWhiteSpace(archive.Url) ||
                    string.IsNullOrWhiteSpace(archive.Sha256) ||
                    !Regex.IsMatch(archive.Sha256, "^[0-9a-f]{64}$"))
                {
                    throw new InvalidDataException("Each card source archive must contain prefix, fileName, url, and lowercase SHA-256.");
                }
            }
        }

        private static void WriteDeterministicZip(
            string sourceRoot,
            string archivePath,
            IEnumerable<string> files)
        {
            using (var stream = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (string file in files.OrderBy(
                             path => GetRelativeEntryName(sourceRoot, path),
                             StringComparer.Ordinal))
                {
                    string entryName = GetRelativeEntryName(sourceRoot, file);
                    ZipArchiveEntry entry = zip.CreateEntry(
                        entryName,
                        System.IO.Compression.CompressionLevel.NoCompression);
                    entry.LastWriteTime = DeterministicTimestamp;
                    using (Stream input = File.OpenRead(file))
                    using (Stream output = entry.Open())
                    {
                        input.CopyTo(output);
                    }
                }
            }
        }

        private static string GetRelativeEntryName(string sourceRoot, string filePath)
        {
            string root = Path.GetFullPath(sourceRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string file = Path.GetFullPath(filePath);
            if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Source file is outside the source root: {filePath}");
            }

            return file.Substring(root.Length).Replace('\\', '/');
        }

        private static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return string.Concat(sha.ComputeHash(stream).Select(value => value.ToString("x2")));
            }
        }

        private static void ValidateArchiveEntries(string archivePath, string sourceRoot)
        {
            using (ZipArchive zip = ZipFile.OpenRead(archivePath))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    GetSafeDestinationPath(sourceRoot, entry.FullName);
                }
            }
        }

        private static void ExtractArchive(string archivePath, string sourceRoot)
        {
            using (ZipArchive zip = ZipFile.OpenRead(archivePath))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string destinationPath = GetSafeDestinationPath(sourceRoot, entry.FullName);
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
                        entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                    {
                        Directory.CreateDirectory(destinationPath);
                        continue;
                    }

                    string destinationDirectory = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrEmpty(destinationDirectory))
                    {
                        Directory.CreateDirectory(destinationDirectory);
                    }

                    using (Stream input = entry.Open())
                    using (var output = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        input.CopyTo(output);
                    }
                }
            }
        }

        private static string GetSafeDestinationPath(string sourceRoot, string entryName)
        {
            string normalized = entryName.Replace('\\', '/');
            bool containsParentSegment = normalized
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(segment => string.Equals(segment, "..", StringComparison.Ordinal));
            if (string.IsNullOrEmpty(normalized) ||
                normalized.StartsWith("/", StringComparison.Ordinal) ||
                Path.IsPathRooted(normalized) ||
                containsParentSegment)
            {
                throw new InvalidDataException($"Unsafe ZIP entry path: {entryName}");
            }

            string root = Path.GetFullPath(sourceRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string destination = Path.GetFullPath(Path.Combine(
                root,
                normalized.Replace('/', Path.DirectorySeparatorChar)));
            string rootWithSeparator = root + Path.DirectorySeparatorChar;
            if (!destination.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Unsafe ZIP entry path: {entryName}");
            }

            return destination;
        }

        private static string DownloadArchive(CardSourceArchive archive)
        {
            string tempPath = Path.Combine(
                Path.GetTempPath(),
                "fyp-card-source-" + Guid.NewGuid().ToString("N") + ".zip");
            using (var request = UnityWebRequest.Get(archive.Url))
            {
                request.downloadHandler = new DownloadHandlerFile(tempPath);
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    Thread.Sleep(10);
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }

                    throw new IOException($"Failed to download {archive.Url}: {request.error}");
                }
            }

            return tempPath;
        }
    }
}
