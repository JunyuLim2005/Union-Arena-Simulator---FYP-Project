using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentManifestTests
    {
        [Test]
        public void ParseAndValidate_AcceptsCompleteWindowsManifest()
        {
            CardContentManifest manifest = CardContentManifest.ParseAndValidate(ValidManifest(), RuntimePlatform.WindowsPlayer);

            Assert.That(manifest.ContentVersion, Is.EqualTo("v1.2.3"));
            Assert.That(manifest.Platform, Is.EqualTo("WindowsPlayer"));
            Assert.That(manifest.TotalBytes, Is.EqualTo(42));
            Assert.That(manifest.Bundles, Has.Count.EqualTo(1));
        }

        [Test]
        public void ParseAndValidate_AcceptsVersionTwoWithInheritedBundleUrl()
        {
            const string json =
                "{\"SchemaVersion\":2," +
                "\"ContentVersion\":\"cards-v2\"," +
                "\"PreviousContentVersion\":\"STEIN_GATE\"," +
                "\"Platform\":\"WindowsPlayer\"," +
                "\"CatalogUrl\":\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/cards-v2/catalog-windows.json\"," +
                "\"CatalogHash\":\"0123456789abcdef0123456789abcdef\"," +
                "\"TotalBytes\":42," +
                "\"Bundles\":[{" +
                "\"Name\":\"windows-cards.bundle\"," +
                "\"Url\":\"https://github.com/JunyuLim2005/FYP-CardContent/releases/download/STEIN_GATE/windows-cards.bundle\"," +
                "\"SizeBytes\":42," +
                "\"Hash128\":\"0123456789abcdef0123456789abcdef\"," +
                "\"Sha256\":\"abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789\"}]}";

            CardContentManifest manifest = CardContentManifest.ParseAndValidate(
                json,
                RuntimePlatform.WindowsPlayer);

            Assert.That(manifest.PreviousContentVersion, Is.EqualTo("STEIN_GATE"));
            Assert.That(manifest.Bundles[0].Url, Does.Contain("/STEIN_GATE/"));
        }

        [Test]
        public void ParseAndValidate_EnforcesSchemaSpecificManifestFields()
        {
            string versionOneWithPrevious = ValidManifest().Replace(
                "\"Platform\"",
                "\"PreviousContentVersion\":\"STEIN_GATE\",\"Platform\"");
            const string versionTwoWithoutPrevious =
                "{\"SchemaVersion\":2,\"ContentVersion\":\"cards-v2\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/cards-v2/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}";
            const string versionTwoSamePrevious =
                "{\"SchemaVersion\":2,\"ContentVersion\":\"cards-v2\",\"PreviousContentVersion\":\"cards-v2\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/cards-v2/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}";

            Assert.That(
                () => CardContentManifest.ParseAndValidate(
                    versionOneWithPrevious,
                    RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains(
                    "PreviousContentVersion"));
            Assert.That(
                () => CardContentManifest.ParseAndValidate(
                    versionTwoWithoutPrevious,
                    RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains(
                    "PreviousContentVersion"));
            Assert.That(
                () => CardContentManifest.ParseAndValidate(
                    versionTwoSamePrevious,
                    RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains(
                    "PreviousContentVersion"));
        }

        [TestCase("https://cdn.example.com/releases/latest/windows-cards.bundle")]
        [TestCase("https://cdn.example.com/releases/STEIN_GATE/windows-cards.bundle?revision=1")]
        [TestCase("https://cdn.example.com/releases/STEIN_GATE/windows-cards.bundle#fragment")]
        [TestCase("https://cdn.example.com/releases/STEIN_GATE/WINDOWS-CARDS.BUNDLE")]
        public void ParseAndValidate_VersionTwoStillRejectsMutableOrMismatchedBundleUrls(
            string bundleUrl)
        {
            string json =
                "{\"SchemaVersion\":2," +
                "\"ContentVersion\":\"cards-v2\"," +
                "\"PreviousContentVersion\":\"STEIN_GATE\"," +
                "\"Platform\":\"WindowsPlayer\"," +
                "\"CatalogUrl\":\"https://cdn.example.com/releases/cards-v2/catalog.json\"," +
                "\"CatalogHash\":\"0123456789abcdef0123456789abcdef\"," +
                "\"TotalBytes\":42," +
                "\"Bundles\":[{" +
                "\"Name\":\"windows-cards.bundle\"," +
                "\"Url\":\"" + bundleUrl + "\"," +
                "\"SizeBytes\":42," +
                "\"Hash128\":\"0123456789abcdef0123456789abcdef\"," +
                "\"Sha256\":\"abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789\"}]}";

            Assert.That(
                () => CardContentManifest.ParseAndValidate(
                    json,
                    RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains(
                    "Bundles[0].Url"));
        }

        [TestCase("{\"SchemaVersion\":3,\"ContentVersion\":\"v1.2.3\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1.2.3/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}", "SchemaVersion")]
        [TestCase("{\"SchemaVersion\":1,\"ContentVersion\":\"v1.2.3\",\"Platform\":\"Android\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1.2.3/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}", "Platform")]
        [TestCase("{\"SchemaVersion\":1,\"ContentVersion\":\"v1.2.3\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"http://cdn.example.com/releases/v1.2.3/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}", "CatalogUrl")]
        [TestCase("{\"SchemaVersion\":1,\"ContentVersion\":\"v1.2.3\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}", "CatalogUrl")]
        public void ParseAndValidate_RejectsInvalidRequiredFields(string json, string field)
        {
            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains(field));
        }

        [Test]
        public void ParseAndValidate_RejectsDuplicateBundleNamesIgnoringCase()
        {
            string json = ManifestWithBundles(
                Bundle("cards.bundle", 21),
                Bundle("CARDS.BUNDLE", 21));

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("Bundles"));
        }

        [Test]
        public void ParseAndValidate_RejectsBundleUrlWhoseFinalFileNameDiffersByCase()
        {
            string json = ManifestWithBundles(Bundle("cards-windows.bundle", 42))
                .Replace("/cards-windows.bundle\"", "/CARDS-WINDOWS.BUNDLE\"");

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("Bundles[0].Url"));
        }

        [Test]
        public void ParseAndValidate_RejectsNegativeBundleSize()
        {
            string json = ManifestWithBundles(Bundle("cards.bundle", -1));

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("SizeBytes"));
        }

        [Test]
        public void ParseAndValidate_RejectsCheckedBundleTotalOverflow()
        {
            string json = "{\"SchemaVersion\":1,\"ContentVersion\":\"v1.2.3\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1.2.3/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":9223372036854775807,\"Bundles\":[" + Bundle("first.bundle", long.MaxValue) + "," + Bundle("second.bundle", 1) + "]}";

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("SizeBytes"));
        }

        [Test]
        public void ParseAndValidate_RejectsNonLowercaseSha256()
        {
            string json = ManifestWithBundles(Bundle("cards.bundle", 42, "ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789"));

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("Sha256"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("null")]
        [TestCase("{\"SchemaVersion\":1}")]
        [TestCase("{\"SchemaVersion\":1,\"SchemaVersion\":1,\"ContentVersion\":\"v1\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[]}")]
        [TestCase("{\"SchemaVersion\":1,\"ContentVersion\":\"v1\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":1,\"Bundles\":[{\"Name\":\"cards.bundle\",\"Name\":\"again.bundle\",\"Url\":\"https://cdn.example.com/cards.bundle\",\"SizeBytes\":1,\"Hash128\":\"0123456789abcdef0123456789abcdef\",\"Sha256\":\"abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789\"}]}")]
        [TestCase("{\"SchemaVersion\":1,\"ContentVersion\":\"v1\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":0,\"Bundles\":[],\"Unexpected\":true}")]
        public void ParseAndValidate_RejectsMalformedNullDuplicateOrUnknownJson(string json)
        {
            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>());
        }

        [TestCase("{'SchemaVersion':1}")]
        [TestCase("{SchemaVersion:1}")]
        [TestCase("{\"SchemaVersion\":1,}")]
        [TestCase("{\"SchemaVersion\":01}")]
        [TestCase("{\"SchemaVersion\":NaN}")]
        [TestCase("{\"SchemaVersion\":Infinity}")]
        [TestCase("{\"SchemaVersion\":\"bad\\x\"}")]
        [TestCase("{\"SchemaVersion\":\"line\nbreak\"}")]
        public void ParseAndValidate_RejectsNonRfc8259LexicalJson(string json)
        {
            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>());
        }

        [Test]
        public void ParseAndValidate_RejectsCommentsAndAdditionalRootJson()
        {
            Assert.That(
                () => CardContentManifest.ParseAndValidate(ValidManifest() + " /* comment */", RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>());
            Assert.That(
                () => CardContentManifest.ParseAndValidate(ValidManifest() + " null", RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>());
        }

        [Test]
        public void Rfc8259JsonGate_AcceptsUnicodeSurrogateEscapesAndLegalNumbers()
        {
            Assert.That(
                () => Rfc8259JsonGate.Validate("{\"unicode\":\"\u96ea\\uD83D\\uDE00\\u0031\",\"number\":-12.34e+56,\"array\":[true,false,null]}"),
                Throws.Nothing);
        }

        [TestCase("{\"unicode\":\"\\uD800\"}")]
        [TestCase("{\"unicode\":\"\\uDC00\"}")]
        [TestCase("{\"unicode\":\"\\uDC00\\uD800\"}")]
        public void Rfc8259JsonGate_RejectsUnpairedOrReversedUnicodeSurrogates(string json)
        {
            Assert.That(() => Rfc8259JsonGate.Validate(json), Throws.InstanceOf<Exception>());
        }

        [Test]
        public void Rfc8259JsonGate_AcceptsExactlySixtyFourNestedContainers()
        {
            Assert.That(() => Rfc8259JsonGate.Validate(NestedArrays(64)), Throws.Nothing);
        }

        [Test]
        public void Rfc8259JsonGate_RejectsSixtyFiveNestedContainers()
        {
            Assert.That(() => Rfc8259JsonGate.Validate(NestedArrays(65)), Throws.InstanceOf<Exception>());
        }

        [Test]
        public void ParseAndValidate_ConvertsOverdepthJsonToManifestException()
        {
            Assert.That(
                () => CardContentManifest.ParseAndValidate("{\"nested\":" + NestedArrays(65) + "}", RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("nesting depth"));
        }

        [Test]
        public void ParseAndValidate_RejectsPercentEncodedPathEvenWhenUnicodeTagMatches()
        {
            const string json = "{\"SchemaVersion\":1,\"ContentVersion\":\"tag-\\uD83D\\uDE00-\\u00E9\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/tag-%F0%9F%98%80-%C3%A9/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":1,\"Bundles\":[{\"Name\":\"cards.bundle\",\"Url\":\"https://cdn.example.com/releases/tag-%F0%9F%98%80-%C3%A9/cards.bundle\",\"SizeBytes\":1,\"Hash128\":\"0123456789abcdef0123456789abcdef\",\"Sha256\":\"abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789\"}]}";

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("CatalogUrl"));
        }

        [TestCase("../cards.bundle")]
        [TestCase("folder/cards.bundle")]
        [TestCase("C:\\cards.bundle")]
        [TestCase("cards..bundle")]
        [TestCase("COM¹.bundle")]
        [TestCase("LPT²")]
        [TestCase("com³.data")]
        public void ParseAndValidate_RejectsUnsafeBundleFileName(string name)
        {
            string json = ManifestWithBundles(Bundle(name, 42));

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("Name"));
        }

        [Test]
        public void ParseAndValidate_RejectsLatestCatalogUrlAndHashOrTotalMismatch()
        {
            string latest = ValidManifest().Replace("releases/v1.2.3", "latest");
            string badHash = ValidManifest().Replace("0123456789abcdef0123456789abcdef", "0123456789abcdef0123456789abcdeg");
            string totalMismatch = ManifestWithBundles(Bundle("cards.bundle", 42)).Replace("\"TotalBytes\":42", "\"TotalBytes\":41");

            Assert.That(() => CardContentManifest.ParseAndValidate(latest, RuntimePlatform.WindowsPlayer), Throws.TypeOf<CardContentManifestException>().With.Message.Contains("CatalogUrl"));
            Assert.That(() => CardContentManifest.ParseAndValidate(badHash, RuntimePlatform.WindowsPlayer), Throws.TypeOf<CardContentManifestException>().With.Message.Contains("CatalogHash"));
            Assert.That(() => CardContentManifest.ParseAndValidate(totalMismatch, RuntimePlatform.WindowsPlayer), Throws.TypeOf<CardContentManifestException>().With.Message.Contains("TotalBytes"));
        }

        [TestCase("https://cdn.example.com/releases/v1.2.3/catalog.json?revision=1")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/catalog.json#fragment")]
        [TestCase("https://user@cdn.example.com/releases/v1.2.3/catalog.json")]
        [TestCase("https://cdn.example.com/releases%2Fv1.2.3/catalog.json")]
        [TestCase("https://cdn.example.com/releases%5cv1.2.3/catalog.json")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%2F/catalog.json")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%252F/catalog.json")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%25252F/catalog.json")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%255C/catalog.json")]
        [TestCase("https://cdn.example.com/releases/fixed-tag/catalog.json")]
        [TestCase("https://cdn.example.com/releases/v1.2.4/catalog.json")]
        public void ParseAndValidate_RejectsCatalogUrlWithoutAnExactImmutableContentVersionTag(string catalogUrl)
        {
            string json = ValidManifest().Replace("https://cdn.example.com/releases/v1.2.3/catalog.json", catalogUrl);

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("CatalogUrl"));
        }

        [TestCase("https://cdn.example.com/releases/v1.2.3/cards.bundle?revision=1")]
        [TestCase("https://cdn.example.com/releases%2fv1.2.3/cards.bundle")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%2F/cards.bundle")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%252F/cards.bundle")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%25252F/cards.bundle")]
        [TestCase("https://cdn.example.com/releases/v1.2.3/%255C/cards.bundle")]
        [TestCase("https://cdn.example.com/releases/v1.2.4/cards.bundle")]
        public void ParseAndValidate_RejectsBundleUrlOutsideTheImmutableContentVersionTag(string bundleUrl)
        {
            string json = ValidManifest().Replace("https://cdn.example.com/releases/v1.2.3/cards.bundle", bundleUrl);

            Assert.That(
                () => CardContentManifest.ParseAndValidate(json, RuntimePlatform.WindowsPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("Bundles[0].Url"));
        }

        [Test]
        public void ParseAndValidate_RejectsUnsupportedRuntimePlatform()
        {
            Assert.That(
                () => CardContentManifest.ParseAndValidate(ValidManifest(), RuntimePlatform.OSXPlayer),
                Throws.TypeOf<CardContentManifestException>().With.Message.Contains("platform"));
        }

        private static string ValidManifest()
        {
            return ManifestWithBundles(Bundle("cards.bundle", 42));
        }

        private static string ManifestWithBundles(params string[] bundles)
        {
            long total = 0;
            foreach (string bundle in bundles)
            {
                int sizeStart = bundle.IndexOf("\"SizeBytes\":", StringComparison.Ordinal) + "\"SizeBytes\":".Length;
                int sizeEnd = bundle.IndexOf(',', sizeStart);
                total += long.Parse(bundle.Substring(sizeStart, sizeEnd - sizeStart));
            }

            return "{\"SchemaVersion\":1,\"ContentVersion\":\"v1.2.3\",\"Platform\":\"WindowsPlayer\",\"CatalogUrl\":\"https://cdn.example.com/releases/v1.2.3/catalog.json\",\"CatalogHash\":\"0123456789abcdef0123456789abcdef\",\"TotalBytes\":" + total + ",\"Bundles\":[" + string.Join(",", bundles) + "]}";
        }

        private static string Bundle(string name, long size, string sha256 = "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")
        {
            string jsonName = name.Replace("\\", "\\\\").Replace("\"", "\\\"");
            return "{\"Name\":\"" + jsonName + "\",\"Url\":\"https://cdn.example.com/releases/v1.2.3/" + jsonName + "\",\"SizeBytes\":" + size + ",\"Hash128\":\"0123456789abcdef0123456789abcdef\",\"Sha256\":\"" + sha256 + "\"}";
        }

        private static string NestedArrays(int depth)
        {
            return new string('[', depth) + "0" + new string(']', depth);
        }
    }
}
