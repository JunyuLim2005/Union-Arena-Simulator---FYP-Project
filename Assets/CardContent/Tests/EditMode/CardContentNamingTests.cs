using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentNamingTests
    {
        [TestCase("UA44BT_EVA-1-001C.png", "UA44BT")]
        [TestCase("UAPR_EVA-1-001.png", "UAPR")]
        public void GetPrefix_ReturnsTextBeforeFirstUnderscore(string file, string expected)
        {
            Assert.That(CardContentNaming.GetPrefix(file), Is.EqualTo(expected));
        }

        [Test]
        public void GetPrefix_NormalizesPrefixToUppercase()
        {
            Assert.That(CardContentNaming.GetPrefix("ua44bt_EVA-1-001C.png"), Is.EqualTo("UA44BT"));
        }

        [TestCase("missing-separator.png")]
        [TestCase("_missing-prefix.png")]
        public void GetPrefix_RejectsInvalidCardImageNames(string file)
        {
            Assert.That(() => CardContentNaming.GetPrefix(file), Throws.TypeOf<ArgumentException>());
        }

        [Test]
        public void GetAddress_PreservesExistingJsonContract()
        {
            Assert.That(
                CardContentNaming.GetAddress("Assets/RemoteContent/UA-Cards/images/UA44BT_EVA-1-001C.png"),
                Is.EqualTo("images/UA44BT_EVA-1-001C"));
        }

        [Test]
        public void GetGroupName_NormalizesPrefixToLowercase()
        {
            Assert.That(CardContentNaming.GetGroupName("UA44BT"), Is.EqualTo("cards-ua44bt"));
        }

        [TestCase("Assets/Resources/UA-Cards/images/UA44BT_EVA-1-001C.png", true)]
        [TestCase("Assets/Resources/UA-Cards/sleeve/default.png", true)]
        [TestCase("Assets/RemoteContent/UA-Cards/images/UA44BT_EVA-1-001C.png", true)]
        [TestCase("Assets/Resources/UA-CardsBackup/images/UA44BT_EVA-1-001C.png", false)]
        [TestCase("Assets/RemoteContent/UA-Cards/images-backup/UA44BT_EVA-1-001C.png", false)]
        public void IsCardImageAssetPath_MatchesOnlyOldAndNewImageRoots(string assetPath, bool expected)
        {
            Assert.That(CardContentNaming.IsCardImageAssetPath(assetPath), Is.EqualTo(expected));
        }
    }

    public sealed class CardContentGroupConfiguratorTests
    {
        private const string TempRoot = "Assets/__CardContentGroupConfiguratorTests";
        private const string SourceRoot = TempRoot + "/images";
        private const string JsonPath = TempRoot + "/cards.json";

        private AddressableAssetSettings settings;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(SourceRoot);
            WritePng(SourceRoot + "/UA44BT_EVA-1-001C.png");
            WritePng(SourceRoot + "/UA44BT_EVA-1-002C.png");
            WritePng(SourceRoot + "/UAPR_EVA-1-001.png");
            File.WriteAllText(
                JsonPath,
                "{\"cards\":[{\"ImageUrl\":\"images/UA44BT_EVA-1-001C\"},{\"ImageUrl\":\"images/UAPR_EVA-1-001\"}]}");
            AssetDatabase.Refresh();
            settings = AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(TempRoot);
            AssetDatabase.Refresh();
        }

        [Test]
        public void Configure_IsIdempotentAndCreatesStableEntries()
        {
            CardContentGroupConfigurator.Configure(settings, SourceRoot, JsonPath);
            var firstGroups = CardGroups().ToArray();
            int firstEntryCount = firstGroups.Sum(group => group.entries.Count);
            int firstLabelCount = settings.GetLabels().Count;
            string[] firstAddresses = firstGroups
                .SelectMany(group => group.entries)
                .Select(entry => entry.address)
                .OrderBy(address => address, StringComparer.Ordinal)
                .ToArray();
            Dictionary<string, byte[]> firstSerializedAssets = SnapshotSerializedAssets();

            CardContentGroupConfigurator.Configure(settings, SourceRoot, JsonPath);
            var secondGroups = CardGroups().ToArray();
            string[] secondAddresses = secondGroups
                .SelectMany(group => group.entries)
                .Select(entry => entry.address)
                .OrderBy(address => address, StringComparer.Ordinal)
                .ToArray();
            Dictionary<string, byte[]> secondSerializedAssets = SnapshotSerializedAssets();

            Assert.That(firstGroups, Has.Length.EqualTo(2));
            Assert.That(secondGroups, Has.Length.EqualTo(firstGroups.Length));
            Assert.That(secondGroups.Sum(group => group.entries.Count), Is.EqualTo(firstEntryCount));
            Assert.That(settings.GetLabels(), Has.Count.EqualTo(firstLabelCount));
            Assert.That(secondAddresses, Is.EqualTo(firstAddresses));
            Assert.That(secondAddresses, Is.EqualTo(new[]
            {
                "images/UA44BT_EVA-1-001C",
                "images/UA44BT_EVA-1-002C",
                "images/UAPR_EVA-1-001"
            }));
            Assert.That(secondSerializedAssets.Keys, Is.EquivalentTo(firstSerializedAssets.Keys));
            foreach (string path in firstSerializedAssets.Keys)
            {
                Assert.That(secondSerializedAssets[path], Is.EqualTo(firstSerializedAssets[path]), path);
            }
        }

        [Test]
        public void Configure_UsesPackTogetherAndRemotePaths()
        {
            CardContentGroupConfigurator.Configure(settings, SourceRoot, JsonPath);

            foreach (AddressableAssetGroup group in CardGroups())
            {
                BundledAssetGroupSchema schema = group.GetSchema<BundledAssetGroupSchema>();
                Assert.That(schema, Is.Not.Null);
                Assert.That(schema.BundleMode, Is.EqualTo(BundledAssetGroupSchema.BundlePackingMode.PackTogether));
                Assert.That(schema.BuildPath.GetName(settings), Is.EqualTo(AddressableAssetSettings.kRemoteBuildPath));
                Assert.That(schema.LoadPath.GetName(settings), Is.EqualTo(AddressableAssetSettings.kRemoteLoadPath));
                Assert.That(group.entries.All(entry => entry.labels.SetEquals(new[] { CardContentNaming.Label })), Is.True);
            }
        }

        [Test]
        public void Configure_RejectsJsonAddressWithoutSourceAsset()
        {
            File.WriteAllText(JsonPath, "{\"ImageUrl\":\"images/NOT_PRESENT\"}");

            Assert.That(
                () => CardContentGroupConfigurator.Configure(settings, SourceRoot, JsonPath),
                Throws.InvalidOperationException.With.Message.Contains("images/NOT_PRESENT"));
        }

        [Test]
        public void Configure_AllowsSourceRootToBeAbsentBeforeMigration()
        {
            Assert.That(
                () => CardContentGroupConfigurator.Configure(settings, TempRoot + "/not-yet-migrated", JsonPath),
                Throws.Nothing);
        }

        private System.Collections.Generic.IEnumerable<AddressableAssetGroup> CardGroups()
        {
            return settings.groups
                .Where(group => group != null && group.Name.StartsWith("cards-", StringComparison.Ordinal))
                .OrderBy(group => group.Name, StringComparer.Ordinal);
        }

        private static void WritePng(string assetPath)
        {
            byte[] png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            File.WriteAllBytes(assetPath, png);
        }

        private static Dictionary<string, byte[]> SnapshotSerializedAssets()
        {
            return Directory.GetFiles(TempRoot, "*.asset", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToDictionary(
                    path => path.Replace('\\', '/'),
                    File.ReadAllBytes,
                    StringComparer.Ordinal);
        }
    }
}
