using System;
using System.IO;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class ActiveContentStoreTests
    {
        private string temporaryDirectory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            temporaryDirectory = Path.Combine(Path.GetTempPath(), "FYP-ActiveContentStoreTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryDirectory);
            path = Path.Combine(temporaryDirectory, "active-version.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, true);
            }
        }

        [Test]
        public void Save_WritesLoadableRecord()
        {
            var store = new ActiveContentStore(path);
            ActiveContentVersion expected = Version("v1");

            store.Save(expected);

            Assert.That(File.Exists(path), Is.True);
            ActiveContentVersion actual = store.Load();
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.ContentVersion, Is.EqualTo(expected.ContentVersion));
            Assert.That(actual.CatalogUrl, Is.EqualTo(expected.CatalogUrl));
            Assert.That(actual.CatalogHash, Is.EqualTo(expected.CatalogHash));
            Assert.That(actual.InstalledAtUtc, Is.EqualTo(expected.InstalledAtUtc));
        }

        [Test]
        public void Save_ReplacesPriorRecord()
        {
            var store = new ActiveContentStore(path);
            store.Save(Version("v1"));

            store.Save(Version("v2"));

            Assert.That(store.Load().ContentVersion, Is.EqualTo("v2"));
        }

        [Test]
        public void Load_IgnoresOwnedResidualTemporaryFile()
        {
            var store = new ActiveContentStore(path);
            store.Save(Version("v1"));
            File.WriteAllText(path + ".tmp", "not the active version");

            Assert.That(store.Load().ContentVersion, Is.EqualTo("v1"));
        }

        [Test]
        public void Load_ReturnsNullForCorruptOrInvalidRecord()
        {
            File.WriteAllText(path, "{not json");
            var store = new ActiveContentStore(path);

            Assert.That(store.Load(), Is.Null);

            File.WriteAllText(path, "{\"ContentVersion\":\"v1\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"InstalledAtUtc\":\"2026-01-01T00:00:00\"}");
            Assert.That(store.Load(), Is.Null);
        }

        [TestCase("{'ContentVersion':'v1'}")]
        [TestCase("{ContentVersion:\"v1\"}")]
        [TestCase("{\"ContentVersion\":\"v1\",}")]
        [TestCase("{\"ContentVersion\":01}")]
        [TestCase("{\"ContentVersion\":NaN}")]
        [TestCase("{\"ContentVersion\":Infinity}")]
        [TestCase("{\"ContentVersion\":\"bad\\x\"}")]
        [TestCase("{\"ContentVersion\":\"line\nbreak\"}")]
        public void Load_ReturnsNullForNonRfc8259LexicalJson(string json)
        {
            File.WriteAllText(path, json);

            Assert.That(new ActiveContentStore(path).Load(), Is.Null);
        }

        [Test]
        public void Load_ReturnsNullForCommentOrAdditionalRootJson()
        {
            File.WriteAllText(path, "{\"ContentVersion\":\"v1\"} /* comment */");
            Assert.That(new ActiveContentStore(path).Load(), Is.Null);

            File.WriteAllText(path, "{\"ContentVersion\":\"v1\"} null");
            Assert.That(new ActiveContentStore(path).Load(), Is.Null);
        }

        [Test]
        public void Load_ReturnsNullForOverdepthJson()
        {
            File.WriteAllText(path, "{\"ContentVersion\":" + NestedArrays(65) + "}");

            Assert.That(new ActiveContentStore(path).Load(), Is.Null);
        }

        [Test]
        public void Save_WhenTemporaryWriteFails_PreservesOldRecord()
        {
            var store = new ActiveContentStore(path);
            store.Save(Version("v1"));
            Directory.CreateDirectory(path + ".tmp");

            Assert.That(() => store.Save(Version("v2")), Throws.TypeOf<UnauthorizedAccessException>());
            Assert.That(store.Load().ContentVersion, Is.EqualTo("v1"));
        }

        [Test]
        public void Save_RejectsMissingFieldsAndNonUtcTimestampWithoutOverwritingOldRecord()
        {
            var store = new ActiveContentStore(path);
            store.Save(Version("v1"));
            ActiveContentVersion invalid = Version("v2");
            invalid.InstalledAtUtc = DateTime.SpecifyKind(invalid.InstalledAtUtc, DateTimeKind.Local);

            Assert.That(() => store.Save(invalid), Throws.TypeOf<ArgumentException>());
            Assert.That(store.Load().ContentVersion, Is.EqualTo("v1"));
        }

        [Test]
        public void Clear_RemovesActiveAndOwnedTemporaryFiles()
        {
            var store = new ActiveContentStore(path);
            store.Save(Version("v1"));
            File.WriteAllText(path + ".tmp", "partial");

            store.Clear();

            Assert.That(File.Exists(path), Is.False);
            Assert.That(File.Exists(path + ".tmp"), Is.False);
            Assert.That(store.Load(), Is.Null);
        }

        private static ActiveContentVersion Version(string version)
        {
            return new ActiveContentVersion
            {
                ContentVersion = version,
                CatalogUrl = "https://cdn.example.com/releases/" + version + "/catalog.json",
                CatalogHash = "0123456789abcdef0123456789abcdef",
                InstalledAtUtc = new DateTime(2026, 8, 21, 1, 2, 3, DateTimeKind.Utc)
            };
        }

        private static string NestedArrays(int depth)
        {
            return new string('[', depth) + "0" + new string(']', depth);
        }
    }
}
