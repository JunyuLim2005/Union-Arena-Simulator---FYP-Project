using System;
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

        [SetUp]
        public void SetUp()
        {
            tempRoot = Path.Combine(Path.GetTempPath(), "FYP-CardSourceIndexTests", Guid.NewGuid().ToString("N"));
            sourceRoot = Path.Combine(tempRoot, "source");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "nested"));
            File.WriteAllBytes(Path.Combine(sourceRoot, "UA44BT_EVA-1-002C.png"), new byte[] { 2, 4, 6, 8 });
            File.WriteAllBytes(Path.Combine(sourceRoot, "nested", "UA44BT_EVA-1-001C.png"), new byte[] { 1, 3, 5, 7 });
            File.WriteAllBytes(Path.Combine(sourceRoot, "UAPR_EVA-1-001.png"), new byte[] { 9, 8, 7, 6 });
        }

        [TearDown]
        public void TearDown()
        {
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

            Assert.That(first.SchemaVersion, Is.EqualTo(1));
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
            }

            string ua44btZip = Path.Combine(firstOutput, "source-ua44bt.zip");
            using (ZipArchive zip = ZipFile.OpenRead(ua44btZip))
            {
                string[] entries = zip.Entries.Select(entry => entry.FullName).ToArray();
                Assert.That(entries, Is.EqualTo(entries.OrderBy(entry => entry, StringComparer.Ordinal).ToArray()));
                Assert.That(entries.All(entry => !entry.Contains("\\")), Is.True);
                Assert.That(entries, Does.Contain("nested/UA44BT_EVA-1-001C.png"));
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

            string[] expected = Directory.GetFiles(sourceRoot, "*.png", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(sourceRoot, path).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            string[] actual = Directory.GetFiles(restoreRoot, "*.png", SearchOption.AllDirectories)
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

        [Test]
        public void CommittedIndex_IsSchemaVersionOneAndEmptyBeforeRealMigration()
        {
            CardSourceIndex index = CardSourceArchiveTool.LoadIndex(CardSourceArchiveTool.DefaultIndexPath);

            Assert.That(index.SchemaVersion, Is.EqualTo(1));
            Assert.That(index.Archives, Is.Empty);
        }

        private string CreateZip(string entryName, byte[] content)
        {
            string zipPath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N") + ".zip");
            using (var stream = new FileStream(zipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                ZipArchiveEntry entry = zip.CreateEntry(entryName, CompressionLevel.NoCompression);
                using (Stream entryStream = entry.Open())
                {
                    entryStream.Write(content, 0, content.Length);
                }
            }

            return zipPath;
        }

        private string WriteIndex(string zipPath, string sha256)
        {
            string indexPath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N") + ".json");
            CardSourceArchiveTool.SaveIndex(indexPath, new CardSourceIndex
            {
                SchemaVersion = 1,
                Archives = new[]
                {
                    new CardSourceArchive
                    {
                        Prefix = "TEST",
                        FileName = Path.GetFileName(zipPath),
                        Url = "https://example.invalid/" + Path.GetFileName(zipPath),
                        Sha256 = sha256
                    }
                }
            });
            return indexPath;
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
