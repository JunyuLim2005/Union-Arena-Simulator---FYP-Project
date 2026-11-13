using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class ActiveManifestStoreTests
    {
        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "card-content-manifest-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void Save_then_load_returns_a_strictly_valid_manifest_snapshot()
        {
            var store = new ActiveManifestStore(Path.Combine(root, "active-manifest.json"));
            CardContentManifest expected = Manifest("v1", "WindowsPlayer", Bundle("a"));

            store.Save(expected, RuntimePlatform.WindowsPlayer);
            CardContentManifest actual = store.Load(RuntimePlatform.WindowsPlayer);

            Assert.That(actual.ContentVersion, Is.EqualTo("v1"));
            Assert.That(actual.Bundles, Has.Count.EqualTo(1));
            Assert.That(actual.Bundles[0].Hash128, Is.EqualTo(expected.Bundles[0].Hash128));
        }

        [Test]
        public void Load_returns_null_when_snapshot_platform_does_not_match_runtime()
        {
            string path = Path.Combine(root, "active-manifest.json");
            var store = new ActiveManifestStore(path);
            store.Save(Manifest("v1", "WindowsPlayer", Bundle("a")), RuntimePlatform.WindowsPlayer);

            CardContentManifest actual = store.Load(RuntimePlatform.Android);

            Assert.That(actual, Is.Null);
        }

        private static CardContentManifest Manifest(string version, string platform, params CardBundleRecord[] bundles)
        {
            long total = 0;
            foreach (CardBundleRecord bundle in bundles) total += bundle.SizeBytes;
            return new CardContentManifest { SchemaVersion = 1, ContentVersion = version, Platform = platform, CatalogUrl = "https://cdn.example.com/releases/" + version + "/catalog.json", CatalogHash = new string('0', 32), TotalBytes = total, Bundles = new List<CardBundleRecord>(bundles) };
        }

        private static CardBundleRecord Bundle(string name)
        {
            return new CardBundleRecord { Name = name, Url = "https://cdn.example.com/releases/v1/" + name, SizeBytes = 1, Hash128 = new string('1', 32), Sha256 = new string('a', 64) };
        }
    }
}
