using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using FYP.CardContent.Editor;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardSourceIndexTests
    {
        private string tempRoot;
        private string sourceRoot;
        private readonly List<string> junctionPaths = new List<string>();

        [SetUp]
        public void SetUp()
        {
            tempRoot = Path.Combine(Path.GetTempPath(), "FYP-CardSourceIndexTests", Guid.NewGuid().ToString("N"));
            sourceRoot = Path.Combine(tempRoot, "source");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "nested"));
            File.WriteAllBytes(Path.Combine(sourceRoot, "UA44BT_EVA-1-002C.png"), new byte[] { 2, 4, 6, 8 });
            File.WriteAllBytes(Path.Combine(sourceRoot, "nested", "UA44BT_EVA-1-001C.png"), new byte[] { 1, 3, 5, 7 });
            File.WriteAllBytes(Path.Combine(sourceRoot, "UAPR_EVA-1-001.png"), new byte[] { 9, 8, 7, 6 });
            WriteMeta("UA44BT_EVA-1-002C.png", "11111111111111111111111111111111");
            WriteMeta("nested/UA44BT_EVA-1-001C.png", "22222222222222222222222222222222");
            WriteMeta("UAPR_EVA-1-001.png", "33333333333333333333333333333333");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string junctionPath in junctionPaths.OrderByDescending(path => path.Length))
            {
                if (Directory.Exists(junctionPath))
                {
                    Directory.Delete(junctionPath);
                }
            }

            junctionPaths.Clear();
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, true);
            }
        }

        [Test]
        public void Pack_WritesDeterministicSortedArchivesAndMatchingSha256()
        {
            string firstOutput = Path.Combine(tempRoot, "first");
            string secondOutput = Path.Combine(tempRoot, "second");
            string firstIndexPath = Path.Combine(tempRoot, "first-index.json");
            string secondIndexPath = Path.Combine(tempRoot, "second-index.json");
            const string releaseBaseUrl = "https://example.invalid/releases/download/cards-test";

            CardSourceIndex first = CardSourceArchiveTool.Pack(
                sourceRoot, firstOutput, firstIndexPath, releaseBaseUrl);
            CardSourceIndex second = CardSourceArchiveTool.Pack(
                sourceRoot, secondOutput, secondIndexPath, releaseBaseUrl);

            Assert.That(first.SchemaVersion, Is.EqualTo(2));
            Assert.That(first.Archives.Select(archive => archive.Prefix), Is.EqualTo(new[] { "UA44BT", "UAPR" }));
            Assert.That(second.Archives.Select(archive => archive.Prefix),
                Is.EqualTo(first.Archives.Select(archive => archive.Prefix)));

            foreach (CardSourceArchive archive in first.Archives)
            {
                string firstZip = Path.Combine(firstOutput, archive.FileName);
                string secondZip = Path.Combine(secondOutput, archive.FileName);
                Assert.That(File.ReadAllBytes(secondZip), Is.EqualTo(File.ReadAllBytes(firstZip)));
                Assert.That(archive.Sha256, Is.EqualTo(ComputeSha256(firstZip)));
                Assert.That(archive.Sha256, Does.Match("^[0-9a-f]{64}$"));
                Assert.That(archive.Url, Is.EqualTo(releaseBaseUrl + "/" + archive.FileName));
                Assert.That(archive.Assets, Is.Not.Empty);
                Assert.That(
                    archive.Assets.Select(asset => asset.PngPath),
                    Is.EqualTo(archive.Assets.Select(asset => asset.PngPath).OrderBy(path => path, StringComparer.Ordinal)));
                foreach (CardSourceAsset asset in archive.Assets)
                {
                    Assert.That(asset.MetaPath, Is.EqualTo(asset.PngPath + ".meta"));
                    Assert.That(asset.PngSha256, Is.EqualTo(ComputeSha256(Path.Combine(sourceRoot, asset.PngPath.Replace('/', Path.DirectorySeparatorChar)))));
                    Assert.That(asset.MetaSha256, Is.EqualTo(ComputeSha256(Path.Combine(sourceRoot, asset.MetaPath.Replace('/', Path.DirectorySeparatorChar)))));
                    Assert.That(asset.Guid, Does.Match("^[0-9a-f]{32}$"));
                }
            }

            string ua44btZip = Path.Combine(firstOutput, "source-ua44bt.zip");
            using (ZipArchive zip = ZipFile.OpenRead(ua44btZip))
            {
                string[] entries = zip.Entries.Select(entry => entry.FullName).ToArray();
                Assert.That(entries, Is.EqualTo(entries.OrderBy(entry => entry, StringComparer.Ordinal).ToArray()));
                Assert.That(entries.All(entry => !entry.Contains("\\")), Is.True);
                Assert.That(entries, Does.Contain("nested/UA44BT_EVA-1-001C.png"));
                Assert.That(entries, Does.Contain("nested/UA44BT_EVA-1-001C.png.meta"));
            }

            Assert.That(File.ReadAllText(secondIndexPath), Is.EqualTo(File.ReadAllText(firstIndexPath)));
        }

        [Test]
        public void Restore_VerifiesArchivesThenRestoresAllFiles()
        {
            string outputRoot = Path.Combine(tempRoot, "archives");
            string indexPath = Path.Combine(tempRoot, "index.json");
            string restoreRoot = Path.Combine(tempRoot, "restored");
            CardSourceArchiveTool.Pack(sourceRoot, outputRoot, indexPath, "https://example.invalid/cards");

            CardSourceArchiveTool.Restore(
                indexPath,
                restoreRoot,
                archive => Path.Combine(outputRoot, archive.FileName));

            string[] expected = Directory.GetFiles(sourceRoot, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(sourceRoot, path).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            string[] actual = Directory.GetFiles(restoreRoot, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(restoreRoot, path).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            Assert.That(actual, Is.EqualTo(expected));
            foreach (string relativePath in expected)
            {
                Assert.That(
                    File.ReadAllBytes(Path.Combine(restoreRoot, relativePath)),
                    Is.EqualTo(File.ReadAllBytes(Path.Combine(sourceRoot, relativePath))));
            }
        }

        [Test]
        public void Pack_RejectsPngWithoutMetaBeforeWritingAnIndex()
        {
            File.Delete(Path.Combine(sourceRoot, "UAPR_EVA-1-001.png.meta"));
            string outputRoot = Path.Combine(tempRoot, "archives");
            string indexPath = Path.Combine(tempRoot, "index.json");

            Assert.That(
                () => CardSourceArchiveTool.Pack(sourceRoot, outputRoot, indexPath, "https://example.invalid/cards"),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains(".meta"));
            Assert.That(File.Exists(indexPath), Is.False);
        }

        [Test]
        public void PackLegacySourceArchivesForMigration_OnlyPackagesTheFixedLegacyRoot()
        {
            string projectRoot = Path.Combine(tempRoot, "project");
            string legacyRoot = Path.Combine(projectRoot, "Assets", "Resources", "UA-Cards", "images");
            string outputRoot = Path.Combine(tempRoot, "archives");
            string indexPath = Path.Combine(outputRoot, "source-index.json");
            Directory.CreateDirectory(legacyRoot);
            File.WriteAllBytes(Path.Combine(legacyRoot, "UA44BT_EVA-1-001C.png"), new byte[] { 7, 8, 9 });
            File.WriteAllText(Path.Combine(legacyRoot, "UA44BT_EVA-1-001C.png.meta"), "fileFormatVersion: 2\nguid: 44444444444444444444444444444444\n");
            string outsideImage = Path.Combine(tempRoot, "outside", "UAPR_EVA-1-001.png");
            Directory.CreateDirectory(Path.GetDirectoryName(outsideImage));
            File.WriteAllBytes(outsideImage, new byte[] { 1, 2, 3 });

            CardSourceIndex index = CardSourceArchiveTool.PackLegacySourceArchivesForMigration(
                projectRoot,
                outputRoot,
                indexPath,
                "https://example.invalid/releases/download/cards-test");

            Assert.That(index.SchemaVersion, Is.EqualTo(2));
            Assert.That(index.Archives.Select(archive => archive.Prefix), Is.EqualTo(new[] { "UA44BT" }));
            Assert.That(index.Archives.Single().Assets.Select(asset => asset.PngPath), Is.EqualTo(new[] { "UA44BT_EVA-1-001C.png" }));
            Assert.That(File.Exists(Path.Combine(outputRoot, "source-ua44bt.zip")), Is.True);
        }

        [Test]
        public void RestoreLegacySourceArchivesForMigration_RestoresIntoAnEmptyVerificationRoot()
        {
            string projectRoot = Path.Combine(tempRoot, "project");
            string legacyRoot = Path.Combine(projectRoot, "Assets", "Resources", "UA-Cards", "images");
            string outputRoot = Path.Combine(tempRoot, "archives");
            string indexPath = Path.Combine(outputRoot, "source-index.json");
            string restoreRoot = Path.Combine(tempRoot, "restore");
            Directory.CreateDirectory(legacyRoot);
            File.WriteAllBytes(Path.Combine(legacyRoot, "UA44BT_EVA-1-001C.png"), new byte[] { 7, 8, 9 });
            File.WriteAllText(Path.Combine(legacyRoot, "UA44BT_EVA-1-001C.png.meta"), "fileFormatVersion: 2\nguid: 44444444444444444444444444444444\n");
            CardSourceArchiveTool.PackLegacySourceArchivesForMigration(
                projectRoot,
                outputRoot,
                indexPath,
                "https://example.invalid/releases/download/cards-test");

            CardSourceArchiveTool.RestoreLegacySourceArchivesForMigration(
                projectRoot,
                outputRoot,
                indexPath,
                restoreRoot);

            Assert.That(File.ReadAllBytes(Path.Combine(restoreRoot, "UA44BT_EVA-1-001C.png")), Is.EqualTo(new byte[] { 7, 8, 9 }));
            Assert.That(File.ReadAllText(Path.Combine(restoreRoot, "UA44BT_EVA-1-001C.png.meta")), Does.Contain("guid: 44444444444444444444444444444444"));
        }

        [Test]
        public void Restore_RejectsAChangedMetaEvenWhenArchiveSha256MatchesTheIndex()
        {
            string outputRoot = Path.Combine(tempRoot, "archives");
            string indexPath = Path.Combine(tempRoot, "index.json");
            string restoreRoot = Path.Combine(tempRoot, "restored");
            CardSourceIndex index = CardSourceArchiveTool.Pack(sourceRoot, outputRoot, indexPath, "https://example.invalid/cards");
            CardSourceArchive archive = index.Archives.Single(item => item.Prefix == "UAPR");
            string archivePath = Path.Combine(outputRoot, archive.FileName);

            using (var zip = ZipFile.Open(archivePath, ZipArchiveMode.Update))
            {
                ZipArchiveEntry meta = zip.GetEntry("UAPR_EVA-1-001.png.meta");
                using (Stream writer = meta.Open())
                using (var text = new StreamWriter(writer))
                {
                    text.Write("fileFormatVersion: 2\\nguid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\\n");
                }
            }
            archive.Sha256 = ComputeSha256(archivePath);
            CardSourceArchiveTool.SaveIndex(indexPath, index);

            Assert.That(
                () => CardSourceArchiveTool.Restore(indexPath, restoreRoot, item => Path.Combine(outputRoot, item.FileName)),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("metadata SHA-256"));
            Assert.That(Directory.Exists(restoreRoot), Is.False);
        }

        [Test]
        public void Restore_RejectsSha256MismatchBeforeWritingFiles()
        {
            string zipPath = CreateZip("safe.png", new byte[] { 1 });
            string indexPath = WriteIndex(zipPath, new string('0', 64));
            string restoreRoot = Path.Combine(tempRoot, "restored");

            Assert.That(
                () => CardSourceArchiveTool.Restore(indexPath, restoreRoot, _ => zipPath),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("SHA-256"));
            Assert.That(Directory.Exists(restoreRoot), Is.False);
        }

        [TestCase("../escaped.png")]
        [TestCase("/absolute.png")]
        [TestCase("C:/absolute.png")]
        [TestCase("\\\\server\\share\\absolute.png")]
        [TestCase("\\/server\\share/absolute.png")]
        public void Restore_RejectsUnsafeZipEntryBeforeWritingFiles(string entryName)
        {
            string zipPath = CreateZip(entryName, new byte[] { 1 });
            string indexPath = WriteIndex(zipPath, ComputeSha256(zipPath));
            string restoreRoot = Path.Combine(tempRoot, "restored");

            Assert.That(
                () => CardSourceArchiveTool.Restore(indexPath, restoreRoot, _ => zipPath),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains(entryName));
            Assert.That(Directory.Exists(restoreRoot), Is.False);
            Assert.That(File.Exists(Path.Combine(tempRoot, "escaped.png")), Is.False);
        }

        [TestCase("a/b.png", "a/./b.png")]
        [TestCase("a/b.png", "a\\b.png")]
        [TestCase("Card.png", "card.png")]
        public void Restore_RejectsNormalizedDuplicateTargetsBeforeWritingFiles(
            string firstEntry,
            string secondEntry)
        {
            string zipPath = CreateZip(
                Entry(firstEntry, 1),
                Entry(secondEntry, 2));
            string indexPath = WriteIndex(zipPath, ComputeSha256(zipPath));
            string restoreRoot = Path.Combine(tempRoot, "restored");

            Assert.That(
                () => CardSourceArchiveTool.Restore(indexPath, restoreRoot, _ => zipPath),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("duplicate"));
            Assert.That(Directory.Exists(restoreRoot), Is.False);
        }

        [Test]
        public void Restore_RejectsDuplicateTargetAcrossArchivesBeforeWritingFiles()
        {
            string firstZip = CreateZip(Entry("same.png", 1));
            string secondZip = CreateZip(Entry("SAME.png", 2));
            string indexPath = WriteIndex(
                Archive("FIRST", "first.zip", ComputeSha256(firstZip)),
                Archive("SECOND", "second.zip", ComputeSha256(secondZip)));
            string restoreRoot = Path.Combine(tempRoot, "restored");

            Assert.That(
                () => CardSourceArchiveTool.Restore(
                    indexPath,
                    restoreRoot,
                    archive => archive.Prefix == "FIRST" ? firstZip : secondZip),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("duplicate"));
            Assert.That(Directory.Exists(restoreRoot), Is.False);
        }

        [Test]
        public void Restore_RejectsCrossArchiveFileDirectoryConflictWithoutChangingOldRoot()
        {
            string firstZip = CreateZip(Entry("conflict", 1));
            string secondZip = CreateZip(Entry("conflict/child.png", 2));
            string indexPath = WriteIndex(
                Archive("FIRST", "first.zip", ComputeSha256(firstZip)),
                Archive("SECOND", "second.zip", ComputeSha256(secondZip)));
            string restoreRoot = Path.Combine(tempRoot, "restored");
            Directory.CreateDirectory(restoreRoot);
            File.WriteAllBytes(Path.Combine(restoreRoot, "old.png"), new byte[] { 9, 9, 9 });
            Dictionary<string, byte[]> before = SnapshotFiles(restoreRoot);

            Assert.That(
                () => CardSourceArchiveTool.Restore(
                    indexPath,
                    restoreRoot,
                    archive => archive.Prefix == "FIRST" ? firstZip : secondZip),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("conflict"));
            AssertFilesEqual(before, SnapshotFiles(restoreRoot));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Restore_RejectsReparsePointInSourceRootOrParent(bool sourceRootIsJunction)
        {
            string zipPath = CreateZip(Entry("safe.png", 1));
            string indexPath = WriteIndex(zipPath, ComputeSha256(zipPath));
            string actualRoot = Path.Combine(tempRoot, "junction-target");
            Directory.CreateDirectory(actualRoot);
            string restoreRoot;

            if (sourceRootIsJunction)
            {
                restoreRoot = Path.Combine(tempRoot, "restore-link");
                CreateJunction(restoreRoot, actualRoot);
            }
            else
            {
                string junctionParent = Path.Combine(tempRoot, "parent-link");
                CreateJunction(junctionParent, actualRoot);
                restoreRoot = Path.Combine(junctionParent, "images");
            }

            Assert.That(
                () => CardSourceArchiveTool.Restore(indexPath, restoreRoot, _ => zipPath),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("reparse"));
            Assert.That(Directory.GetFiles(actualRoot, "*", SearchOption.AllDirectories), Is.Empty);
        }

        [Test]
        public void Restore_UsesPrivateArchiveCopiesAfterHashVerification()
        {
            string firstZip = CreateZip(Entry("first.png", 1));
            string secondZip = CreateZip(Entry("second.png", 2));
            byte[] firstBytes = File.ReadAllBytes(firstZip);
            byte[] secondBytes = File.ReadAllBytes(secondZip);
            string indexPath = WriteIndex(
                Archive("FIRST", "first.zip", ComputeSha256(firstZip)),
                Archive("SECOND", "second.zip", ComputeSha256(secondZip)));
            string sharedResolverPath = Path.Combine(tempRoot, "shared-resolver.zip");
            int resolveCount = 0;
            string restoreRoot = Path.Combine(tempRoot, "restored");

            CardSourceArchiveTool.Restore(indexPath, restoreRoot, _ =>
            {
                File.WriteAllBytes(sharedResolverPath, resolveCount++ == 0 ? firstBytes : secondBytes);
                return sharedResolverPath;
            });

            Assert.That(File.ReadAllBytes(Path.Combine(restoreRoot, "first.png")), Is.EqualTo(new byte[] { 1 }));
            Assert.That(File.ReadAllBytes(Path.Combine(restoreRoot, "second.png")), Is.EqualTo(new byte[] { 2 }));
        }

        [Test]
        public void Restore_SecondArchiveHashFailureLeavesOldRootUnchanged()
        {
            string firstZip = CreateZip(Entry("first.png", 1));
            string secondZip = CreateZip(Entry("second.png", 2));
            string indexPath = WriteIndex(
                Archive("FIRST", "first.zip", ComputeSha256(firstZip)),
                Archive("SECOND", "second.zip", new string('0', 64)));
            string restoreRoot = Path.Combine(tempRoot, "restored");
            Directory.CreateDirectory(restoreRoot);
            File.WriteAllBytes(Path.Combine(restoreRoot, "old.png"), new byte[] { 9 });
            Dictionary<string, byte[]> before = SnapshotFiles(restoreRoot);

            Assert.That(
                () => CardSourceArchiveTool.Restore(
                    indexPath,
                    restoreRoot,
                    archive => archive.Prefix == "FIRST" ? firstZip : secondZip),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("SHA-256"));
            AssertFilesEqual(before, SnapshotFiles(restoreRoot));
        }

        [Test]
        public void Restore_PublishMoveFailureRollsBackOldRootAndCleansStaging()
        {
            string zipPath = CreateZip(Entry("new.png", 1));
            string indexPath = WriteIndex(zipPath, ComputeSha256(zipPath));
            string restoreRoot = Path.Combine(tempRoot, "restored");
            Directory.CreateDirectory(restoreRoot);
            File.WriteAllBytes(Path.Combine(restoreRoot, "old.png"), new byte[] { 9 });
            Dictionary<string, byte[]> before = SnapshotFiles(restoreRoot);
            int moveCount = 0;

            Assert.That(
                () => CardSourceArchiveTool.Restore(
                    indexPath,
                    restoreRoot,
                    _ => zipPath,
                    (source, destination) =>
                    {
                        moveCount++;
                        if (moveCount == 2)
                        {
                            throw new IOException("simulated publish failure");
                        }

                        Directory.Move(source, destination);
                    }),
                Throws.TypeOf<IOException>().With.Message.Contains("simulated publish failure"));

            Assert.That(moveCount, Is.EqualTo(3), "old -> backup, staging -> root, backup -> root");
            AssertFilesEqual(before, SnapshotFiles(restoreRoot));
            Assert.That(
                Directory.GetDirectories(tempRoot, ".restored.restore-*", SearchOption.TopDirectoryOnly),
                Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SaveIndex_RejectsDuplicatePrefixOrFileName(bool duplicatePrefix)
        {
            string indexPath = Path.Combine(tempRoot, "duplicate-index.json");
            CardSourceArchive first = Archive("FIRST", "first.zip", new string('1', 64));
            CardSourceArchive second = Archive(
                duplicatePrefix ? "first" : "SECOND",
                duplicatePrefix ? "second.zip" : "FIRST.ZIP",
                new string('2', 64));

            Assert.That(
                () => CardSourceArchiveTool.SaveIndex(indexPath, new CardSourceIndex
                {
                    SchemaVersion = 2,
                    Archives = new[] { first, second }
                }),
                Throws.TypeOf<InvalidDataException>());
            Assert.That(File.Exists(indexPath), Is.False);
        }

        [Test]
        public void CommittedIndex_IsSchemaVersionTwoAndContainsCompleteMigrationRecords()
        {
            CardSourceIndex index = CardSourceArchiveTool.LoadIndex(CardSourceArchiveTool.DefaultIndexPath);

            Assert.That(index.SchemaVersion, Is.EqualTo(2));
            Assert.That(index.Archives, Is.Not.Null.And.Not.Empty);

            foreach (CardSourceArchive archive in index.Archives)
            {
                Assert.That(archive.Prefix, Is.Not.Null.And.Not.Empty);
                Assert.That(archive.FileName, Is.Not.Null.And.Not.Empty);
                Assert.That(archive.Url, Is.Not.Null.And.Not.Empty);
                Assert.That(archive.Sha256, Does.Match("^[0-9a-f]{64}$"));
                Assert.That(archive.Assets, Is.Not.Null.And.Not.Empty);

                foreach (CardSourceAsset asset in archive.Assets)
                {
                    Assert.That(asset.PngPath, Is.Not.Null.And.Not.Empty);
                    Assert.That(asset.PngSha256, Does.Match("^[0-9a-f]{64}$"));
                    Assert.That(asset.MetaPath, Is.EqualTo(asset.PngPath + ".meta"));
                    Assert.That(asset.MetaSha256, Does.Match("^[0-9a-f]{64}$"));
                    Assert.That(asset.Guid, Does.Match("^[0-9a-f]{32}$"));
                }
            }
        }

        private string CreateZip(string entryName, byte[] content)
        {
            return CreateZip(new KeyValuePair<string, byte[]>(entryName, content));
        }

        private string CreateZip(params KeyValuePair<string, byte[]>[] entries)
        {
            string zipPath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N") + ".zip");
            using (var stream = new FileStream(zipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (KeyValuePair<string, byte[]> item in entries)
                {
                    ZipArchiveEntry entry = zip.CreateEntry(item.Key, CompressionLevel.NoCompression);
                    using (Stream entryStream = entry.Open())
                    {
                        entryStream.Write(item.Value, 0, item.Value.Length);
                    }
                }
            }

            return zipPath;
        }

        private string WriteIndex(string zipPath, string sha256)
        {
            return WriteIndex(Archive("TEST", Path.GetFileName(zipPath), sha256));
        }

        private string WriteIndex(params CardSourceArchive[] archives)
        {
            string indexPath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N") + ".json");
            CardSourceArchiveTool.SaveIndex(indexPath, new CardSourceIndex
            {
                SchemaVersion = 1,
                Archives = archives
            });
            return indexPath;
        }

        private static CardSourceArchive Archive(string prefix, string fileName, string sha256)
        {
            return new CardSourceArchive
            {
                Prefix = prefix,
                FileName = fileName,
                Url = "https://example.invalid/" + fileName,
                Sha256 = sha256
            };
        }

        private void WriteMeta(string relativePngPath, string guid)
        {
            string path = Path.Combine(sourceRoot, relativePngPath.Replace('/', Path.DirectorySeparatorChar)) + ".meta";
            File.WriteAllText(path, "fileFormatVersion: 2\n" + "guid: " + guid + "\n");
        }

        private static KeyValuePair<string, byte[]> Entry(string name, byte value)
        {
            return new KeyValuePair<string, byte[]>(name, new[] { value });
        }

        private void CreateJunction(string junctionPath, string targetPath)
        {
            var startInfo = new ProcessStartInfo(
                "cmd.exe",
                $"/d /c mklink /J \"{junctionPath}\" \"{targetPath}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (Process process = Process.Start(startInfo))
            {
                string standardOutput = process.StandardOutput.ReadToEnd();
                string standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.That(process.ExitCode, Is.Zero, standardOutput + standardError);
            }

            junctionPaths.Add(junctionPath);
            Assert.That(
                File.GetAttributes(junctionPath).HasFlag(FileAttributes.ReparsePoint),
                Is.True);
        }

        private static Dictionary<string, byte[]> SnapshotFiles(string root)
        {
            return Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    path => Path.GetRelativePath(root, path).Replace('\\', '/'),
                    File.ReadAllBytes,
                    StringComparer.OrdinalIgnoreCase);
        }

        private static void AssertFilesEqual(
            Dictionary<string, byte[]> expected,
            Dictionary<string, byte[]> actual)
        {
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys));
            foreach (string path in expected.Keys)
            {
                Assert.That(actual[path], Is.EqualTo(expected[path]), path);
            }
        }

        private static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return string.Concat(sha.ComputeHash(stream).Select(value => value.ToString("x2")));
            }
        }
    }
}
