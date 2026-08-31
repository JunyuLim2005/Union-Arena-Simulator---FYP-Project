using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FYP.CardContent.Editor;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentManifestBuilderTests
    {
        private string tempRoot;

        [SetUp]
        public void SetUp()
        {
            tempRoot = Path.Combine(Path.GetTempPath(), "card-content-manifest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }

        [Test]
        public void Build_copies_catalog_and_bundles_writes_deterministic_manifest_with_exact_hashes()
        {
            string source = Path.Combine(tempRoot, "source");
            string output = Path.Combine(tempRoot, "output");
            Directory.CreateDirectory(source);
            string catalog = Write(source, "catalog-windows.json", new byte[] { 1, 2, 3, 4 });
            string zeta = Write(source, "zeta.bundle", new byte[] { 9, 8, 7 });
            string alpha = Write(source, "alpha.bundle", new byte[] { 5, 6 });

            CardContentManifest manifest = CardContentManifestBuilder.BuildAndCopy(
                new CardContentManifestBuildRequest("cards-v2026.08.20.1", "WindowsPlayer", catalog, new[]
                {
                    new CardContentManifestBundleInput(zeta, "0123456789abcdef0123456789abcdef"),
                    new CardContentManifestBundleInput(alpha, "fedcba9876543210fedcba9876543210")
                }, output));

            Assert.That(manifest.CatalogHash, Is.EqualTo("9f64a747e1b97f131fabb6b447296c9b"));
            Assert.That(manifest.CatalogUrl, Is.EqualTo("https://github.com/JunyuLim2005/FYP-CardContent/releases/download/cards-v2026.08.20.1/catalog-windows.json"));
            Assert.That(manifest.TotalBytes, Is.EqualTo(5));
            Assert.That(manifest.Bundles.Select(bundle => bundle.Name), Is.EqualTo(new[] { "alpha.bundle", "zeta.bundle" }));
            Assert.That(manifest.Bundles[0].SizeBytes, Is.EqualTo(2));
            Assert.That(manifest.Bundles[0].Sha256, Is.EqualTo("c42522128b49193de8cd45d8f7589cd7e085e65f138640d57d4482e5f7189623"));
            Assert.That(manifest.Bundles[0].Url, Is.EqualTo("https://github.com/JunyuLim2005/FYP-CardContent/releases/download/cards-v2026.08.20.1/alpha.bundle"));
            Assert.That(File.Exists(Path.Combine(output, "catalog-windows.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(output, "content-manifest-windows.json")), Is.True);
            Assert.That(File.ReadAllBytes(Path.Combine(output, "alpha.bundle")), Is.EqualTo(new byte[] { 5, 6 }));
            Assert.That(CardContentManifest.ParseAndValidate(File.ReadAllText(Path.Combine(output, "content-manifest-windows.json")), RuntimePlatform.WindowsPlayer).CatalogHash, Is.EqualTo(manifest.CatalogHash));
        }

        [Test]
        public void Build_rejects_missing_catalog_duplicate_bundle_name_and_bundle_outside_build_root()
        {
            string source = Path.Combine(tempRoot, "source");
            string outside = Path.Combine(tempRoot, "outside");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(outside);
            string catalog = Write(source, "catalog-windows.json", new byte[] { 1 });
            string first = Write(Path.Combine(source, "one"), "cards.bundle", new byte[] { 1 });
            string duplicate = Write(Path.Combine(source, "two"), "cards.bundle", new byte[] { 2 });
            string external = Write(outside, "external.bundle", new byte[] { 3 });

            Assert.That(() => CardContentManifestBuilder.BuildAndCopy(new CardContentManifestBuildRequest("tag", "WindowsPlayer", Path.Combine(source, "missing.json"), Inputs(first), Path.Combine(tempRoot, "missing"))), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("catalog"));
            Assert.That(() => CardContentManifestBuilder.BuildAndCopy(new CardContentManifestBuildRequest("tag", "WindowsPlayer", catalog, Inputs(first, duplicate), Path.Combine(tempRoot, "duplicate"))), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("duplicate"));
            Assert.That(() => CardContentManifestBuilder.BuildAndCopy(new CardContentManifestBuildRequest("tag", "WindowsPlayer", catalog, Inputs(first, external), Path.Combine(tempRoot, "outside"))), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("outside"));
        }

        [TestCase("../escaped")]
        [TestCase("tag/with-slash")]
        [TestCase("tag with spaces")]
        public void ValidateTag_rejects_values_that_cannot_be_immutable_release_path_segments(string tag)
        {
            Assert.That(() => CardContentManifestBuilder.ValidateTag(tag), Throws.TypeOf<InvalidOperationException>().With.Message.Contains("tag"));
        }

        [TestCase("bad<name.bundle")]
        [TestCase("bad>name.bundle")]
        [TestCase("bad:name.bundle")]
        [TestCase("bad\"name.bundle")]
        [TestCase("bad|name.bundle")]
        [TestCase("bad?name.bundle")]
        [TestCase("bad*name.bundle")]
        [TestCase("bad\u0001name.bundle")]
        [TestCase("trailing-dot.")]
        [TestCase("trailing-space ")]
        [TestCase("AUX.bundle")]
        public void Build_rejects_platform_independent_unsafe_published_file_names(string publishedName)
        {
            string source = Path.Combine(tempRoot, "source");
            string catalog = Write(source, "catalog.json", new byte[] { 1 });
            string bundle = Write(source, "cards.bundle", new byte[] { 2 });

            Assert.That(
                () => CardContentManifestBuilder.BuildAndCopy(new CardContentManifestBuildRequest(
                    "tag", "WindowsPlayer", catalog,
                    new[] { new CardContentManifestBundleInput(bundle, "0123456789abcdef0123456789abcdef", publishedName) },
                    Path.Combine(tempRoot, "output"))),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("unsafe"));
        }

        [Test]
        public void RewriteRemoteBundleInternalIds_rewrites_every_catalog_bundle_to_a_platform_unique_release_name()
        {
            string source = Path.Combine(tempRoot, "source");
            string catalog = Write(source, "catalog.json", System.Text.Encoding.UTF8.GetBytes(
                "{\"m_InternalIds\":[\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/tag/cards.bundle\",\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/tag/shared.bundle\",\"{UnityEngine.AddressableAssets.Addressables.RuntimePath}/local.bundle\"]}"));
            string cards = Write(source, "cards.bundle", new byte[] { 1 });
            string shared = Write(source, "shared.bundle", new byte[] { 2 });

            CardContentManifestBundleInput[] rewritten = CardContentCatalogRewriter.RewriteRemoteBundleInternalIds(
                catalog,
                "WindowsPlayer",
                "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/tag/",
                Inputs(cards, shared)).ToArray();

            Assert.That(rewritten.Select(bundle => bundle.PublishedName), Is.EqualTo(new[] { "windows-cards.bundle", "windows-shared.bundle" }));
            string json = File.ReadAllText(catalog);
            Assert.That(json, Does.Contain("/windows-cards.bundle\""));
            Assert.That(json, Does.Contain("/windows-shared.bundle\""));
            Assert.That(json, Does.Contain("RuntimePath}/local.bundle"));
        }

        [Test]
        public void RewriteRemoteBundleInternalIds_fails_closed_for_missing_ambiguous_or_local_catalog_references()
        {
            string source = Path.Combine(tempRoot, "source");
            string bundle = Write(source, "cards.bundle", new byte[] { 1 });
            string baseUrl = "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/tag/";

            foreach (string internalIds in new[]
            {
                "[]",
                "[\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/tag/cards.bundle\",\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/tag/cards.bundle\"]",
                "[\"{UnityEngine.AddressableAssets.Addressables.RuntimePath}/cards.bundle\"]"
            })
            {
                string catalog = Write(source, Guid.NewGuid().ToString("N") + ".json", System.Text.Encoding.UTF8.GetBytes("{\"m_InternalIds\":" + internalIds + "}"));
                Assert.That(
                    () => CardContentCatalogRewriter.RewriteRemoteBundleInternalIds(catalog, "Android", baseUrl, Inputs(bundle)),
                    Throws.TypeOf<InvalidOperationException>());
            }
        }

        private static string Write(string root, string name, byte[] bytes)
        {
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static CardContentManifestBundleInput[] Inputs(params string[] paths)
        {
            return paths.Select(path => new CardContentManifestBundleInput(path, "0123456789abcdef0123456789abcdef")).ToArray();
        }
    }
}
