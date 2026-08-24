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
        public int SchemaVersion { get; set; } = 2;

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

        [JsonProperty("assets")]
        public CardSourceAsset[] Assets { get; set; } = Array.Empty<CardSourceAsset>();
    }

    public sealed class CardSourceAsset
    {
        [JsonProperty("pngPath")]
        public string PngPath { get; set; }

        [JsonProperty("pngSha256")]
        public string PngSha256 { get; set; }

        [JsonProperty("metaPath")]
        public string MetaPath { get; set; }

        [JsonProperty("metaSha256")]
        public string MetaSha256 { get; set; }

        [JsonProperty("guid")]
        public string Guid { get; set; }
    }

    public static class CardSourceArchiveTool
    {
        public const string DefaultIndexPath = "Assets/CardContent/Editor/card-source-index.json";
        public const string DefaultPublishRoot = "CardContentPublish/source-archives";
        public const string ReleaseBaseUrlEnvironmentVariable = "FYP_CARD_SOURCE_RELEASE_BASE_URL";
        public const string LegacyMigrationSourceRelativePath = "Assets/Resources/UA-Cards/images";
        public const string RestoreVerificationRootEnvironmentVariable = "FYP_CARD_SOURCE_RESTORE_VERIFY_ROOT";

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

        [MenuItem("Tools/Card Content/Pack Legacy Source Archives For Migration")]
        public static void PackLegacySourceArchivesForMigration()
        {
            string releaseBaseUrl = Environment.GetEnvironmentVariable(ReleaseBaseUrlEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(releaseBaseUrl))
            {
                throw new InvalidOperationException(
                    $"Set {ReleaseBaseUrlEnvironmentVariable} to the immutable or provisional release asset base URL before packing.");
            }

            string projectRoot = Directory.GetCurrentDirectory();
            string publishRoot = Path.Combine(projectRoot, DefaultPublishRoot);
            string indexPath = Path.Combine(publishRoot, "card-source-index.json");
            CardSourceIndex index = PackLegacySourceArchivesForMigration(
                projectRoot,
                publishRoot,
                indexPath,
                releaseBaseUrl);
            Debug.Log($"Packed {index.Archives.Length} legacy source archives into ignored migration staging.");
        }

        public static CardSourceIndex PackLegacySourceArchivesForMigration(
            string projectRoot,
            string outputRoot,
            string indexPath,
            string releaseBaseUrl)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("Project root is required.", nameof(projectRoot));
            }

            string fullProjectRoot = Path.GetFullPath(projectRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullAssetsRoot = Path.Combine(fullProjectRoot, "Assets");
            string legacySourceRoot = Path.Combine(
                fullProjectRoot,
                LegacyMigrationSourceRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!legacySourceRoot.StartsWith(
                    fullAssetsRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    legacySourceRoot,
                    Path.Combine(fullAssetsRoot, "Resources", "UA-Cards", "images"),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Legacy migration source must be the fixed Assets/Resources/UA-Cards/images directory.");
            }

            EnsureNoReparsePointInChain(legacySourceRoot);
            return Pack(legacySourceRoot, outputRoot, indexPath, releaseBaseUrl);
        }

        [MenuItem("Tools/Card Content/Restore Legacy Source Archives For Migration")]
        public static void RestoreLegacySourceArchivesForMigration()
        {
            string restoreRoot = Environment.GetEnvironmentVariable(RestoreVerificationRootEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(restoreRoot))
            {
                throw new InvalidOperationException(
                    $"Set {RestoreVerificationRootEnvironmentVariable} to a new empty temporary directory before restoring.");
            }

            string projectRoot = Directory.GetCurrentDirectory();
            string publishRoot = Path.Combine(projectRoot, DefaultPublishRoot);
            RestoreLegacySourceArchivesForMigration(
                projectRoot,
                publishRoot,
                Path.Combine(publishRoot, "card-source-index.json"),
                restoreRoot);
            Debug.Log($"Restored legacy source archives to verification root: {restoreRoot}");
        }

        public static void RestoreLegacySourceArchivesForMigration(
            string projectRoot,
            string archiveRoot,
            string indexPath,
            string restoreRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot) ||
                string.IsNullOrWhiteSpace(archiveRoot) ||
                string.IsNullOrWhiteSpace(indexPath) ||
                string.IsNullOrWhiteSpace(restoreRoot))
            {
                throw new ArgumentException("Project, archive, index, and restore roots are required.");
            }

            string legacySourceRoot = GetLegacyMigrationSourceRoot(projectRoot);
            if (!Directory.Exists(legacySourceRoot))
            {
                throw new DirectoryNotFoundException($"Fixed legacy migration source root does not exist: {legacySourceRoot}");
            }

            string fullArchiveRoot = Path.GetFullPath(archiveRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullRestoreRoot = Path.GetFullPath(restoreRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (File.Exists(fullRestoreRoot) || Directory.Exists(fullRestoreRoot))
            {
                throw new InvalidOperationException($"Restore verification root must not already exist: {fullRestoreRoot}");
            }

            Restore(indexPath, fullRestoreRoot, archive =>
            {
                string archivePath = Path.GetFullPath(Path.Combine(fullArchiveRoot, archive.FileName));
                if (!archivePath.StartsWith(
                        fullArchiveRoot + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Source archive path escapes migration staging: {archive.FileName}");
                }

                return archivePath;
            });
        }

        private static string GetLegacyMigrationSourceRoot(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("Project root is required.", nameof(projectRoot));
            }

            string fullProjectRoot = Path.GetFullPath(projectRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullAssetsRoot = Path.Combine(fullProjectRoot, "Assets");
            string legacySourceRoot = Path.Combine(
                fullProjectRoot,
                LegacyMigrationSourceRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!legacySourceRoot.StartsWith(
                    fullAssetsRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    legacySourceRoot,
                    Path.Combine(fullAssetsRoot, "Resources", "UA-Cards", "images"),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Legacy migration source must be the fixed Assets/Resources/UA-Cards/images directory.");
            }

            return legacySourceRoot;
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

            string[] files = Directory
                .GetFiles(sourceRoot, "*.png", SearchOption.AllDirectories)
                .OrderBy(path => GetRelativeEntryName(sourceRoot, path), StringComparer.Ordinal)
                .ToArray();
            CardSourceAsset[] assets = files
                .Select(path => CreateAssetRecord(sourceRoot, path))
                .ToArray();
            Directory.CreateDirectory(outputRoot);

            var archives = new List<CardSourceArchive>();
            foreach (IGrouping<string, CardSourceAsset> prefixGroup in assets
                         .GroupBy(asset => CardContentNaming.GetPrefix(asset.PngPath), StringComparer.Ordinal)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                string fileName = "source-" + prefixGroup.Key.ToLowerInvariant() + ".zip";
                string archivePath = Path.Combine(outputRoot, fileName);
                CardSourceAsset[] archiveAssets = prefixGroup
                    .OrderBy(asset => asset.PngPath, StringComparer.Ordinal)
                    .ToArray();
                WriteDeterministicZip(sourceRoot, archivePath, archiveAssets);
                archives.Add(new CardSourceArchive
                {
                    Prefix = prefixGroup.Key,
                    FileName = fileName,
                    Url = releaseBaseUrl.TrimEnd('/') + "/" + fileName,
                    Sha256 = ComputeSha256(archivePath),
                    Assets = archiveAssets
                });
            }

            var index = new CardSourceIndex
            {
                SchemaVersion = 2,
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
            Restore(indexPath, sourceRoot, archivePathResolver, Directory.Move);
        }

        public static void Restore(
            string indexPath,
            string sourceRoot,
            Func<CardSourceArchive, string> archivePathResolver,
            Action<string, string> moveDirectory)
        {
            if (archivePathResolver == null)
            {
                throw new ArgumentNullException(nameof(archivePathResolver));
            }

            if (moveDirectory == null)
            {
                throw new ArgumentNullException(nameof(moveDirectory));
            }

            CardSourceIndex index = LoadIndex(indexPath);
            if (index.Archives.Length == 0)
            {
                return;
            }

            string fullSourceRoot = Path.GetFullPath(sourceRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (File.Exists(fullSourceRoot))
            {
                throw new InvalidOperationException($"Card source root is a file: {fullSourceRoot}");
            }

            EnsureNoReparsePointInChain(fullSourceRoot);
            string parentRoot = Path.GetDirectoryName(fullSourceRoot);
            if (string.IsNullOrEmpty(parentRoot))
            {
                throw new InvalidOperationException($"Card source root has no parent: {fullSourceRoot}");
            }

            EnsureNoReparsePointInChain(parentRoot);
            Directory.CreateDirectory(parentRoot);
            EnsureNoReparsePointInChain(parentRoot);

            string workRoot = Path.Combine(
                parentRoot,
                "." + Path.GetFileName(fullSourceRoot) + ".restore-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workRoot);
            EnsureNoReparsePointInChain(workRoot);
            var preparedArchives = new List<PreparedArchive>(index.Archives.Length);
            bool preserveWorkRoot = false;

            try
            {
                string copiesRoot = Path.Combine(workRoot, "archives");
                Directory.CreateDirectory(copiesRoot);
                for (int i = 0; i < index.Archives.Length; i++)
                {
                    CardSourceArchive archive = index.Archives[i];
                    string resolvedPath = archivePathResolver(archive);
                    string privatePath = CopyArchiveToPrivatePath(resolvedPath, copiesRoot, i);
                    preparedArchives.Add(PreparedArchive.Open(archive, privatePath));
                }

                List<PlannedZipEntry> extractionPlan = BuildExtractionPlan(preparedArchives);
                if (index.SchemaVersion == 2)
                {
                    VerifyArchiveAssetPairs(preparedArchives);
                }
                string stagingRoot = Path.Combine(workRoot, "content");
                Directory.CreateDirectory(stagingRoot);
                ExtractToStaging(extractionPlan, stagingRoot);
                EnsureTreeContainsNoReparsePoints(stagingRoot);
                EnsureNoReparsePointInChain(fullSourceRoot);

                try
                {
                    PublishStaging(stagingRoot, fullSourceRoot, workRoot, moveDirectory);
                }
                catch (RollbackFailedException)
                {
                    preserveWorkRoot = true;
                    throw;
                }
            }
            finally
            {
                for (int i = preparedArchives.Count - 1; i >= 0; i--)
                {
                    preparedArchives[i].Dispose();
                }

                if (!preserveWorkRoot && Directory.Exists(workRoot))
                {
                    Directory.Delete(workRoot, true);
                }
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
            if (index == null || (index.SchemaVersion != 1 && index.SchemaVersion != 2) || index.Archives == null)
            {
                throw new InvalidDataException("Card source index must use schemaVersion 1 or 2 and contain archives.");
            }

            var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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

                if (!prefixes.Add(archive.Prefix))
                {
                    throw new InvalidDataException($"Duplicate card source archive prefix: {archive.Prefix}");
                }

                if (!fileNames.Add(archive.FileName))
                {
                    throw new InvalidDataException($"Duplicate card source archive fileName: {archive.FileName}");
                }

                if (index.SchemaVersion == 2)
                {
                    ValidateArchiveAssets(archive, archive.Prefix);
                }
            }
        }

        private static void WriteDeterministicZip(
            string sourceRoot,
            string archivePath,
            IEnumerable<CardSourceAsset> assets)
        {
            using (var stream = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                IEnumerable<string> entries = assets
                    .SelectMany(asset => new[] { asset.PngPath, asset.MetaPath })
                    .OrderBy(path => path, StringComparer.Ordinal);
                foreach (string entryName in entries)
                {
                    string file = Path.Combine(
                        sourceRoot,
                        entryName.Replace('/', Path.DirectorySeparatorChar));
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

        private static CardSourceAsset CreateAssetRecord(string sourceRoot, string pngPath)
        {
            string relativePngPath = GetRelativeEntryName(sourceRoot, pngPath);
            string metaPath = pngPath + ".meta";
            if (!File.Exists(metaPath))
            {
                throw new InvalidDataException($"Card image is missing its Unity .meta file: {relativePngPath}");
            }

            string relativeMetaPath = relativePngPath + ".meta";
            return new CardSourceAsset
            {
                PngPath = relativePngPath,
                PngSha256 = ComputeSha256(pngPath),
                MetaPath = relativeMetaPath,
                MetaSha256 = ComputeSha256(metaPath),
                Guid = ReadMetaGuidFromFile(metaPath, relativeMetaPath)
            };
        }

        private static void ValidateArchiveAssets(CardSourceArchive archive, string prefix)
        {
            if (archive.Assets == null || archive.Assets.Length == 0)
            {
                throw new InvalidDataException($"Card source archive {archive.FileName} must contain paired PNG and .meta records.");
            }

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CardSourceAsset asset in archive.Assets)
            {
                if (asset == null ||
                    string.IsNullOrWhiteSpace(asset.PngPath) ||
                    string.IsNullOrWhiteSpace(asset.MetaPath) ||
                    string.IsNullOrWhiteSpace(asset.PngSha256) ||
                    string.IsNullOrWhiteSpace(asset.MetaSha256) ||
                    string.IsNullOrWhiteSpace(asset.Guid) ||
                    !asset.PngPath.EndsWith(".png", StringComparison.Ordinal) ||
                    !string.Equals(asset.MetaPath, asset.PngPath + ".meta", StringComparison.Ordinal) ||
                    !Regex.IsMatch(asset.PngSha256, "^[0-9a-f]{64}$") ||
                    !Regex.IsMatch(asset.MetaSha256, "^[0-9a-f]{64}$") ||
                    !Regex.IsMatch(asset.Guid, "^[0-9a-f]{32}$"))
                {
                    throw new InvalidDataException($"Card source archive {archive.FileName} contains an invalid PNG/.meta record.");
                }

                bool ignored;
                string normalizedPngPath = NormalizeZipEntryPath(asset.PngPath, out ignored);
                string normalizedMetaPath = NormalizeZipEntryPath(asset.MetaPath, out ignored);
                if (!string.Equals(normalizedPngPath, asset.PngPath, StringComparison.Ordinal) ||
                    !string.Equals(normalizedMetaPath, asset.MetaPath, StringComparison.Ordinal) ||
                    !paths.Add(asset.PngPath) ||
                    !paths.Add(asset.MetaPath) ||
                    !string.Equals(CardContentNaming.GetPrefix(asset.PngPath), prefix, StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"Card source archive {archive.FileName} contains an unsafe, duplicate, or wrong-prefix PNG/.meta record.");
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
            using (FileStream stream = File.OpenRead(path))
            {
                return ComputeSha256(stream);
            }
        }

        private static string ComputeSha256(Stream stream)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(stream).Select(value => value.ToString("x2")));
            }
        }

        private static string CopyArchiveToPrivatePath(string sourcePath, string copiesRoot, int index)
        {
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException("Source archive was not found.", sourcePath);
            }

            string privatePath = Path.Combine(copiesRoot, index.ToString("D6") + ".zip");
            using (var source = new FileStream(
                       sourcePath,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.Read))
            using (var destination = new FileStream(
                       privatePath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None))
            {
                source.CopyTo(destination);
                destination.Flush(true);
            }

            return privatePath;
        }

        private static List<PlannedZipEntry> BuildExtractionPlan(
            IEnumerable<PreparedArchive> preparedArchives)
        {
            var pathNodes = new Dictionary<string, RestorePathNode>(StringComparer.OrdinalIgnoreCase);
            var plan = new List<PlannedZipEntry>();

            foreach (PreparedArchive preparedArchive in preparedArchives)
            {
                foreach (ZipArchiveEntry entry in preparedArchive.Zip.Entries)
                {
                    bool isDirectory;
                    string canonicalPath = NormalizeZipEntryPath(entry.FullName, out isDirectory);
                    RegisterRestorePath(pathNodes, canonicalPath, isDirectory, entry.FullName);
                    plan.Add(new PlannedZipEntry(entry, canonicalPath, isDirectory));
                }
            }

            return plan;
        }

        private static void VerifyArchiveAssetPairs(IEnumerable<PreparedArchive> preparedArchives)
        {
            foreach (PreparedArchive preparedArchive in preparedArchives)
            {
                var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (ZipArchiveEntry entry in preparedArchive.Zip.Entries)
                {
                    bool isDirectory;
                    string canonicalPath = NormalizeZipEntryPath(entry.FullName, out isDirectory);
                    if (isDirectory || entries.ContainsKey(canonicalPath))
                    {
                        throw new InvalidDataException(
                            $"Card source archive {preparedArchive.Archive.FileName} contains an unexpected ZIP entry: {entry.FullName}");
                    }

                    entries.Add(canonicalPath, entry);
                }

                int expectedEntryCount = preparedArchive.Archive.Assets.Length * 2;
                if (entries.Count != expectedEntryCount)
                {
                    throw new InvalidDataException(
                        $"Card source archive {preparedArchive.Archive.FileName} ZIP entries do not exactly match its PNG/.meta index.");
                }

                foreach (CardSourceAsset asset in preparedArchive.Archive.Assets)
                {
                    if (!entries.TryGetValue(asset.PngPath, out ZipArchiveEntry pngEntry) ||
                        !entries.TryGetValue(asset.MetaPath, out ZipArchiveEntry metaEntry))
                    {
                        throw new InvalidDataException(
                            $"Card source archive {preparedArchive.Archive.FileName} is missing an indexed PNG/.meta pair.");
                    }

                    VerifyEntrySha256(pngEntry, asset.PngSha256, "PNG");
                    VerifyEntrySha256(metaEntry, asset.MetaSha256, "metadata");
                    string actualGuid = ReadMetaGuid(metaEntry, asset.MetaPath);
                    if (!string.Equals(actualGuid, asset.Guid, StringComparison.Ordinal))
                    {
                        throw new InvalidDataException(
                            $"metadata GUID mismatch for {asset.MetaPath}: expected {asset.Guid}, got {actualGuid}.");
                    }
                }
            }
        }

        private static void VerifyEntrySha256(ZipArchiveEntry entry, string expectedSha256, string kind)
        {
            using (Stream stream = entry.Open())
            {
                string actualSha256 = ComputeSha256(stream);
                if (!string.Equals(actualSha256, expectedSha256, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"{kind} SHA-256 mismatch for {entry.FullName}: expected {expectedSha256}, got {actualSha256}.");
                }
            }
        }

        private static string ReadMetaGuidFromFile(string metaPath, string displayPath)
        {
            return ReadMetaGuid(File.ReadAllText(metaPath), displayPath);
        }

        private static string ReadMetaGuid(ZipArchiveEntry metaEntry, string displayPath)
        {
            using (Stream stream = metaEntry.Open())
            using (var reader = new StreamReader(stream))
            {
                return ReadMetaGuid(reader.ReadToEnd(), displayPath);
            }
        }

        private static string ReadMetaGuid(string metaText, string displayPath)
        {
            Match match = Regex.Match(metaText, "(?m)^guid:\\s*([0-9a-f]{32})\\s*$");
            if (!match.Success)
            {
                throw new InvalidDataException($"Unity metadata GUID is invalid: {displayPath}");
            }

            return match.Groups[1].Value;
        }

        private static string NormalizeZipEntryPath(string entryName, out bool isDirectory)
        {
            string normalized = entryName.Replace('\\', '/');
            isDirectory = normalized.EndsWith("/", StringComparison.Ordinal);
            if (string.IsNullOrEmpty(normalized) ||
                normalized.StartsWith("/", StringComparison.Ordinal) ||
                normalized.StartsWith("//", StringComparison.Ordinal) ||
                Path.IsPathRooted(entryName) ||
                Regex.IsMatch(normalized, "^[A-Za-z]:"))
            {
                throw new InvalidDataException($"Unsafe ZIP entry path: {entryName}");
            }

            var segments = new List<string>();
            foreach (string segment in normalized.Split('/'))
            {
                if (string.IsNullOrEmpty(segment) || string.Equals(segment, ".", StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(segment, "..", StringComparison.Ordinal) ||
                    segment.IndexOf(':') >= 0 ||
                    segment.EndsWith(" ", StringComparison.Ordinal) ||
                    segment.EndsWith(".", StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"Unsafe ZIP entry path: {entryName}");
                }

                segments.Add(segment);
            }

            if (segments.Count == 0)
            {
                throw new InvalidDataException($"Unsafe ZIP entry path: {entryName}");
            }

            return string.Join("/", segments);
        }

        private static void RegisterRestorePath(
            IDictionary<string, RestorePathNode> pathNodes,
            string canonicalPath,
            bool isDirectory,
            string entryName)
        {
            string[] segments = canonicalPath.Split('/');
            for (int i = 1; i < segments.Length; i++)
            {
                string ancestor = string.Join("/", segments.Take(i));
                if (pathNodes.TryGetValue(ancestor, out RestorePathNode ancestorNode))
                {
                    if (!ancestorNode.IsDirectory)
                    {
                        throw new InvalidDataException(
                            $"ZIP file/directory conflict at {ancestor}: {entryName}");
                    }
                }
                else
                {
                    pathNodes.Add(ancestor, new RestorePathNode(true, false));
                }
            }

            if (pathNodes.TryGetValue(canonicalPath, out RestorePathNode existing))
            {
                if (existing.IsDirectory != isDirectory)
                {
                    throw new InvalidDataException(
                        $"ZIP file/directory conflict at {canonicalPath}: {entryName}");
                }

                if (!isDirectory || existing.IsExplicit)
                {
                    throw new InvalidDataException(
                        $"ZIP duplicate target {canonicalPath}: {entryName}");
                }

                existing.IsExplicit = true;
                return;
            }

            pathNodes.Add(canonicalPath, new RestorePathNode(isDirectory, true));
        }

        private static void ExtractToStaging(
            IEnumerable<PlannedZipEntry> extractionPlan,
            string stagingRoot)
        {
            EnsureNoReparsePointInChain(stagingRoot);
            foreach (PlannedZipEntry plannedEntry in extractionPlan)
            {
                string destinationPath = Path.Combine(
                    stagingRoot,
                    plannedEntry.CanonicalPath.Replace('/', Path.DirectorySeparatorChar));

                if (plannedEntry.IsDirectory)
                {
                    EnsureNoReparsePointInChain(destinationPath);
                    Directory.CreateDirectory(destinationPath);
                    EnsureNoReparsePointInChain(destinationPath);
                    continue;
                }

                string destinationDirectory = Path.GetDirectoryName(destinationPath);
                EnsureNoReparsePointInChain(destinationDirectory);
                Directory.CreateDirectory(destinationDirectory);
                EnsureNoReparsePointInChain(destinationDirectory);
                using (Stream input = plannedEntry.Entry.Open())
                using (var output = new FileStream(
                           destinationPath,
                           FileMode.CreateNew,
                           FileAccess.Write,
                           FileShare.None))
                {
                    input.CopyTo(output);
                    output.Flush(true);
                }
            }
        }

        private static void EnsureNoReparsePointInChain(string path)
        {
            string current = Path.GetFullPath(path);
            while (!string.IsNullOrEmpty(current))
            {
                if (Directory.Exists(current) || File.Exists(current))
                {
                    FileAttributes attributes = File.GetAttributes(current);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new InvalidOperationException(
                            $"Unsafe reparse point in card restore path: {current}");
                    }
                }

                string parent = Path.GetDirectoryName(current);
                if (string.IsNullOrEmpty(parent) ||
                    string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                current = parent;
            }
        }

        private static void EnsureTreeContainsNoReparsePoints(string root)
        {
            var pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(root));
            while (pending.Count > 0)
            {
                DirectoryInfo directory = pending.Pop();
                if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidOperationException(
                        $"Unsafe reparse point in card restore staging tree: {directory.FullName}");
                }

                foreach (FileSystemInfo child in directory.EnumerateFileSystemInfos())
                {
                    if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new InvalidOperationException(
                            $"Unsafe reparse point in card restore staging tree: {child.FullName}");
                    }

                    if (child is DirectoryInfo childDirectory)
                    {
                        pending.Push(childDirectory);
                    }
                }
            }
        }

        private static void PublishStaging(
            string stagingRoot,
            string sourceRoot,
            string workRoot,
            Action<string, string> moveDirectory)
        {
            string backupRoot = Path.Combine(workRoot, "previous");
            bool hasPreviousRoot = Directory.Exists(sourceRoot);
            if (hasPreviousRoot)
            {
                moveDirectory(sourceRoot, backupRoot);
            }

            try
            {
                moveDirectory(stagingRoot, sourceRoot);
            }
            catch (Exception publishException)
            {
                if (hasPreviousRoot)
                {
                    try
                    {
                        if (Directory.Exists(sourceRoot))
                        {
                            moveDirectory(sourceRoot, Path.Combine(workRoot, "failed-publish"));
                        }

                        moveDirectory(backupRoot, sourceRoot);
                    }
                    catch (Exception rollbackException)
                    {
                        throw new RollbackFailedException(
                            $"Card source publish failed and rollback also failed. Previous content remains at {backupRoot}.",
                            publishException,
                            rollbackException);
                    }
                }

                throw;
            }

            if (hasPreviousRoot && Directory.Exists(backupRoot))
            {
                Directory.Delete(backupRoot, true);
            }
        }

        private sealed class PreparedArchive : IDisposable
        {
            private PreparedArchive(CardSourceArchive archive, FileStream stream, ZipArchive zip)
            {
                Archive = archive;
                Stream = stream;
                Zip = zip;
            }

            public CardSourceArchive Archive { get; }
            private FileStream Stream { get; }
            public ZipArchive Zip { get; }

            public static PreparedArchive Open(CardSourceArchive archive, string privatePath)
            {
                var stream = new FileStream(
                    privatePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.None);
                try
                {
                    string actualSha256 = ComputeSha256(stream);
                    if (!string.Equals(actualSha256, archive.Sha256, StringComparison.Ordinal))
                    {
                        throw new InvalidDataException(
                            $"SHA-256 mismatch for {archive.FileName}: expected {archive.Sha256}, got {actualSha256}.");
                    }

                    stream.Position = 0;
                    return new PreparedArchive(
                        archive,
                        stream,
                        new ZipArchive(stream, ZipArchiveMode.Read, true));
                }
                catch
                {
                    stream.Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                Zip.Dispose();
                Stream.Dispose();
            }
        }

        private sealed class PlannedZipEntry
        {
            public PlannedZipEntry(ZipArchiveEntry entry, string canonicalPath, bool isDirectory)
            {
                Entry = entry;
                CanonicalPath = canonicalPath;
                IsDirectory = isDirectory;
            }

            public ZipArchiveEntry Entry { get; }
            public string CanonicalPath { get; }
            public bool IsDirectory { get; }
        }

        private sealed class RestorePathNode
        {
            public RestorePathNode(bool isDirectory, bool isExplicit)
            {
                IsDirectory = isDirectory;
                IsExplicit = isExplicit;
            }

            public bool IsDirectory { get; }
            public bool IsExplicit { get; set; }
        }

        private sealed class RollbackFailedException : IOException
        {
            public RollbackFailedException(
                string message,
                Exception publishException,
                Exception rollbackException)
                : base(message, new AggregateException(publishException, rollbackException))
            {
            }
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
