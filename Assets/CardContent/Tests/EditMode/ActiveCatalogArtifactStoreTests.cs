using System;
using System.IO;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class ActiveCatalogArtifactStoreTests
    {
        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "FYP-CardContent-ArtifactTests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void Save_atomically_replaces_the_existing_verified_artifact()
        {
            const string hash = "9f64a747e1b97f131fabb6b447296c9b";
            var store = new ActiveCatalogArtifactStore(root);
            byte[] original = { 1, 2, 3, 4 };
            byte[] replacement = { 4, 3, 2, 1 };

            store.Save(hash, original);
            store.Save(hash, replacement);

            Assert.That(store.TryRead(hash, out byte[] saved), Is.True);
            Assert.That(saved, Is.EqualTo(replacement));
            Assert.That(File.Exists(Path.Combine(root, hash + ".json.tmp")), Is.False);
            Assert.That(store.GetUri(hash).IsFile, Is.True);
            Assert.That(File.ReadAllBytes(store.GetUri(hash).LocalPath), Is.EqualTo(replacement));
        }
    }
}
