using System;
using System.IO;
using System.IO.Compression;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentPlayerCatalogGuardTests
    {
        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(),
                "card-catalog-guard-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void FindUndefinedCatalogEntries_finds_windows_builtin_catalog()
        {
            string player = Path.Combine(root, "FYP.exe");
            File.WriteAllText(player, string.Empty);
            string catalogDirectory = Path.Combine(
                root, "FYP_Data", "StreamingAssets", "aa");
            Directory.CreateDirectory(catalogDirectory);
            File.WriteAllText(
                Path.Combine(catalogDirectory, "catalog.json"),
                "{\"m_InternalIds\":[\"<undefined>/cards-data.bundle\"]}");

            string[] invalid = CardContentPlayerCatalogGuard
                .FindUndefinedCatalogEntries(
                    BuildTarget.StandaloneWindows64, player);

            Assert.That(invalid, Is.EqualTo(new[]
            {
                "FYP_Data/StreamingAssets/aa/catalog.json"
            }));
        }

        [Test]
        public void FindUndefinedCatalogEntries_finds_android_builtin_catalog()
        {
            string apk = Path.Combine(root, "FYP.apk");
            using (ZipArchive archive = ZipFile.Open(
                       apk, ZipArchiveMode.Create))
            {
                ZipArchiveEntry entry = archive.CreateEntry(
                    "assets/aa/catalog.json");
                using (var writer = new StreamWriter(entry.Open()))
                {
                    writer.Write(
                        "{\"m_InternalIds\":[\"<undefined>/cards-data.bundle\"]}");
                }
            }

            string[] invalid = CardContentPlayerCatalogGuard
                .FindUndefinedCatalogEntries(BuildTarget.Android, apk);

            Assert.That(invalid, Is.EqualTo(new[]
            {
                "apk:assets/aa/catalog.json"
            }));
        }

        [Test]
        public void FindUndefinedCatalogEntries_accepts_valid_remote_urls()
        {
            string player = Path.Combine(root, "FYP.exe");
            File.WriteAllText(player, string.Empty);
            string catalogDirectory = Path.Combine(
                root, "FYP_Data", "StreamingAssets", "aa");
            Directory.CreateDirectory(catalogDirectory);
            File.WriteAllText(
                Path.Combine(catalogDirectory, "catalog.json"),
                "{\"m_InternalIds\":[\"https://example.test/cards-data.bundle\"]}");

            Assert.That(CardContentPlayerCatalogGuard
                .FindUndefinedCatalogEntries(
                    BuildTarget.StandaloneWindows64, player), Is.Empty);
        }
    }
}
