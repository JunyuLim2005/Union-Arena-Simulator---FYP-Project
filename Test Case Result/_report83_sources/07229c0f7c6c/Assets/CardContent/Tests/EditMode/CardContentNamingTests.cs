using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build;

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

        [TestCase("UA44BT_EVA-1-001C.png", "UA44BT")]
        [TestCase("UAPR_EVA-1-010C.png", "UAPR-EVA")]
        [TestCase("UAPR_EVA-P-001.png", "UAPR-EVA")]
        [TestCase("UAPR_IMS_AP04.png", "UAPR-IMS")]
        [TestCase("UAPR_2026-AP01.png", "UAPR-2026")]
        [TestCase("UAPR_MMM.png", "UAPR-MMM")]
        public void GetGroupKey_PartitionsOnlyUaprByWork(string fileName, string expected)
        {
            Assert.That(CardContentNaming.GetGroupKey(fileName), Is.EqualTo(expected));
        }

        [TestCase("UAPR_.png")]
        [TestCase("UAPR_-1-001.png")]
        [TestCase("UAPR_作品-1-001.png")]
        public void GetGroupKey_RejectsInvalidUaprWorkCode(string fileName)
        {
            Assert.That(
                () => CardContentNaming.GetGroupKey(fileName),
                Throws.TypeOf<ArgumentException>());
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

        [Test]
        public void DataNaming_UsesOneFixedRemoteContract()
        {
            Assert.That(
                CardContentNaming.DataSourcePath,
                Is.EqualTo("Assets/RemoteContent/UA-Cards/data/ua_cards_unity.json"));
            Assert.That(CardContentNaming.DataAddress, Is.EqualTo("data/ua_cards_unity"));
            Assert.That(CardContentNaming.DataGroup, Is.EqualTo("cards-data"));
            Assert.That(CardContentNaming.DataLabel, Is.EqualTo("ua-card-data"));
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
        private const string DataPath = TempRoot + "/ua_cards_unity.json";

        private AddressableAssetSettings settings;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(SourceRoot);
            WritePng(SourceRoot + "/UA44BT_EVA-1-001C.png");
            WritePng(SourceRoot + "/UA44BT_EVA-1-002C.png");
            WritePng(SourceRoot + "/UAPR_EVA-1-001.png");
            WritePng(SourceRoot + "/UAPR_EVA-P-001.png");
            WritePng(SourceRoot + "/UAPR_IMS_AP04.png");
            string json =
                "{\"cards\":[" +
                "{\"ImageUrl\":\"images/UA44BT_EVA-1-001C\"}," +
                "{\"ImageUrl\":\"images/UAPR_EVA-1-001\"}," +
                "{\"ImageUrl\":\"images/UAPR_EVA-P-001\"}," +
                "{\"ImageUrl\":\"images/UAPR_IMS_AP04\"}]}";
            File.WriteAllText(JsonPath, json);
            File.WriteAllText(DataPath, json);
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
            Configure();
            var firstGroups = CardGroups().ToArray();
            int firstEntryCount = firstGroups.Sum(group => group.entries.Count);
            int firstLabelCount = settings.GetLabels().Count;
            string[] firstAddresses = firstGroups
                .SelectMany(group => group.entries)
                .Select(entry => entry.address)
                .OrderBy(address => address, StringComparer.Ordinal)
                .ToArray();
            Dictionary<string, byte[]> firstSerializedAssets = SnapshotSerializedAssets();

            Configure();
            var secondGroups = CardGroups().ToArray();
            string[] secondAddresses = secondGroups
                .SelectMany(group => group.entries)
                .Select(entry => entry.address)
                .OrderBy(address => address, StringComparer.Ordinal)
                .ToArray();
            Dictionary<string, byte[]> secondSerializedAssets = SnapshotSerializedAssets();

            Assert.That(firstGroups, Has.Length.EqualTo(3));
            Assert.That(secondGroups, Has.Length.EqualTo(firstGroups.Length));
            Assert.That(secondGroups.Sum(group => group.entries.Count), Is.EqualTo(firstEntryCount));
            Assert.That(settings.GetLabels(), Has.Count.EqualTo(firstLabelCount));
            Assert.That(secondAddresses, Is.EqualTo(firstAddresses));
            Assert.That(secondAddresses, Is.EqualTo(new[]
            {
                "images/UA44BT_EVA-1-001C",
                "images/UA44BT_EVA-1-002C",
                "images/UAPR_EVA-1-001",
                "images/UAPR_EVA-P-001",
                "images/UAPR_IMS_AP04"
            }));
            Assert.That(secondSerializedAssets.Keys, Is.EquivalentTo(firstSerializedAssets.Keys));
            foreach (string path in firstSerializedAssets.Keys)
            {
                Assert.That(secondSerializedAssets[path], Is.EqualTo(firstSerializedAssets[path]), path);
            }
        }

        [Test]
        public void Configure_SplitsUaprByWorkAndRetiresOnlyManagedLegacyGroup()
        {
            AddressableAssetGroup legacy = settings.CreateGroup(
                "cards-uapr",
                false,
                false,
                false,
                null,
                typeof(BundledAssetGroupSchema));
            AddressableAssetGroup unrelated = settings.CreateGroup(
                "user-cards-uapr",
                false,
                false,
                false,
                null,
                typeof(BundledAssetGroupSchema));

            Configure();

            Assert.That(settings.FindGroup(legacy.Name), Is.Null);
            Assert.That(settings.FindGroup(unrelated.Name), Is.SameAs(unrelated));
            Assert.That(
                settings.FindAssetEntry(
                    AssetDatabase.AssetPathToGUID(SourceRoot + "/UAPR_EVA-1-001.png"))
                    .parentGroup.Name,
                Is.EqualTo("cards-uapr-eva"));
            Assert.That(
                settings.FindAssetEntry(
                    AssetDatabase.AssetPathToGUID(SourceRoot + "/UAPR_EVA-P-001.png"))
                    .parentGroup.Name,
                Is.EqualTo("cards-uapr-eva"));
            Assert.That(
                settings.FindAssetEntry(
                    AssetDatabase.AssetPathToGUID(SourceRoot + "/UAPR_IMS_AP04.png"))
                    .parentGroup.Name,
                Is.EqualTo("cards-uapr-ims"));
        }

        [Test]
        public void Configure_UsesPackTogetherAndRemotePaths()
        {
            Configure();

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
        public void ConfigureJsonCatalog_AddsRequiredPlayerSymbolsIdempotently()
        {
            var symbols = new Dictionary<string, string[]>
            {
                [NamedBuildTarget.Standalone.TargetName] = new[] { "EXISTING_SYMBOL" },
                [NamedBuildTarget.Android.TargetName] = new[] { "ENABLE_JSON_CATALOG" }
            };
            Func<NamedBuildTarget, string[]> getSymbols = target => symbols[target.TargetName];
            Action<NamedBuildTarget, string[]> setSymbols =
                (target, values) => symbols[target.TargetName] = values;
            MethodInfo configureJsonCatalog = typeof(CardContentGroupConfigurator).GetMethod(
                "ConfigureJsonCatalog",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(configureJsonCatalog, Is.Not.Null);
            configureJsonCatalog.Invoke(null, new object[] { settings, getSymbols, setSymbols });
            configureJsonCatalog.Invoke(null, new object[] { settings, getSymbols, setSymbols });

            Assert.That(settings.EnableJsonCatalog, Is.True);
            Assert.That(symbols[NamedBuildTarget.Standalone.TargetName],
                Is.EqualTo(new[] { "EXISTING_SYMBOL", "ENABLE_JSON_CATALOG" }));
            Assert.That(symbols[NamedBuildTarget.Android.TargetName],
                Is.EqualTo(new[] { "ENABLE_JSON_CATALOG" }));
        }

        [Test]
        public void ConfigureJsonCatalog_PersistsSettingBeforeWritingPlayerSymbols()
        {
            string settingsPath = AssetDatabase.GetAssetPath(settings);
            var symbols = new Dictionary<string, string[]>
            {
                [NamedBuildTarget.Standalone.TargetName] = Array.Empty<string>(),
                [NamedBuildTarget.Android.TargetName] = Array.Empty<string>()
            };
            bool settingWasPersistedBeforeEverySymbolWrite = true;
            Func<NamedBuildTarget, string[]> getSymbols = target => symbols[target.TargetName];
            Action<NamedBuildTarget, string[]> setSymbols = (target, values) =>
            {
                settingWasPersistedBeforeEverySymbolWrite &=
                    File.ReadAllText(settingsPath).Contains("m_EnableJsonCatalog: 1");
                symbols[target.TargetName] = values;
            };
            MethodInfo configureJsonCatalog = typeof(CardContentGroupConfigurator).GetMethod(
                "ConfigureJsonCatalog",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(configureJsonCatalog, Is.Not.Null);
            configureJsonCatalog.Invoke(null, new object[] { settings, getSymbols, setSymbols });
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(
                settingsPath,
                ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            AddressableAssetSettings reloaded =
                AssetDatabase.LoadAssetAtPath<AddressableAssetSettings>(settingsPath);

            Assert.That(settingWasPersistedBeforeEverySymbolWrite, Is.True);
            Assert.That(File.ReadAllText(settingsPath), Does.Contain("m_EnableJsonCatalog: 1"));
            Assert.That(reloaded.EnableJsonCatalog, Is.True);
        }

        [Test]
        public void Configure_RejectsJsonAddressWithoutSourceAsset()
        {
            File.WriteAllText(JsonPath, "{\"ImageUrl\":\"images/NOT_PRESENT\"}");
            Dictionary<string, byte[]> before = SnapshotSerializedAssets();
            int groupCount = settings.groups.Count;
            int labelCount = settings.GetLabels().Count;

            Assert.That(
                () => Configure(),
                Throws.InvalidOperationException.With.Message.Contains("images/NOT_PRESENT"));
            AssetDatabase.SaveAssets();

            Assert.That(settings.groups, Has.Count.EqualTo(groupCount));
            Assert.That(settings.GetLabels(), Has.Count.EqualTo(labelCount));
            AssertSerializedAssetsEqual(before, SnapshotSerializedAssets());
        }

        [Test]
        public void Configure_AllowsSourceRootToBeAbsentBeforeMigration()
        {
            Assert.That(
                () => CardContentGroupConfigurator.Configure(
                    settings,
                    TempRoot + "/not-yet-migrated",
                    JsonPath,
                    DataPath),
                Throws.Nothing);
        }

        [Test]
        public void Configure_RecursivelyConfiguresNestedSourceImages()
        {
            const string nestedPath = SourceRoot + "/nested/UAPB_EVA-AP01.png";
            Directory.CreateDirectory(SourceRoot + "/nested");
            WritePng(nestedPath);
            File.WriteAllText(JsonPath, "{\"ImageUrl\":\"images/UAPB_EVA-AP01\"}");
            AssetDatabase.Refresh();

            Configure();

            string guid = AssetDatabase.AssetPathToGUID(nestedPath);
            AddressableAssetEntry entry = settings.FindAssetEntry(guid);
            Assert.That(entry, Is.Not.Null);
            Assert.That(entry.address, Is.EqualTo("images/UAPB_EVA-AP01"));
            Assert.That(entry.parentGroup.Name, Is.EqualTo("cards-uapb"));
        }

        [Test]
        public void Configure_RejectsDuplicateNestedAddressBeforeMutation()
        {
            const string duplicatePath = SourceRoot + "/nested/UA44BT_EVA-1-001C.png";
            Directory.CreateDirectory(SourceRoot + "/nested");
            WritePng(duplicatePath);
            AssetDatabase.Refresh();
            Dictionary<string, byte[]> before = SnapshotSerializedAssets();

            Assert.That(
                () => Configure(),
                Throws.InvalidOperationException.With.Message.Contains("images/UA44BT_EVA-1-001C"));
            AssetDatabase.SaveAssets();

            AssertSerializedAssetsEqual(before, SnapshotSerializedAssets());
        }

        [Test]
        public void Configure_RejectsExistingAddressConflictBeforeMutation()
        {
            const string externalPath = TempRoot + "/external.png";
            WritePng(externalPath);
            AssetDatabase.Refresh();
            AddressableAssetGroup externalGroup = settings.CreateGroup(
                "external",
                false,
                false,
                false,
                null);
            AddressableAssetEntry externalEntry = settings.CreateOrMoveEntry(
                AssetDatabase.AssetPathToGUID(externalPath),
                externalGroup,
                false,
                false);
            externalEntry.address = "images/UA44BT_EVA-1-001C";
            AssetDatabase.SaveAssets();
            Dictionary<string, byte[]> before = SnapshotSerializedAssets();

            Assert.That(
                () => Configure(),
                Throws.InvalidOperationException.With.Message.Contains("images/UA44BT_EVA-1-001C"));
            AssetDatabase.SaveAssets();

            AssertSerializedAssetsEqual(before, SnapshotSerializedAssets());
        }

        [TestCase(AddressableAssetSettings.kRemoteBuildPath)]
        [TestCase(AddressableAssetSettings.kRemoteLoadPath)]
        public void Configure_RejectsMissingRemoteProfileVariableBeforeMutation(string variableName)
        {
            string variableId = settings.profileSettings.GetProfileDataByName(variableName).Id;
            settings.profileSettings.RemoveValue(variableId);
            AssetDatabase.SaveAssets();
            Dictionary<string, byte[]> before = SnapshotSerializedAssets();

            Assert.That(
                () => Configure(),
                Throws.InvalidOperationException.With.Message.Contains(variableName));
            AssetDatabase.SaveAssets();

            AssertSerializedAssetsEqual(before, SnapshotSerializedAssets());
        }

        [Test]
        public void Configure_CreatesFixedRemoteDataEntryIdempotently()
        {
            Configure();
            AddressableAssetGroup group = settings.FindGroup(CardContentNaming.DataGroup);
            Assert.That(group, Is.Not.Null);
            BundledAssetGroupSchema schema = group.GetSchema<BundledAssetGroupSchema>();
            Assert.That(schema, Is.Not.Null);
            Assert.That(schema.BundleMode,
                Is.EqualTo(BundledAssetGroupSchema.BundlePackingMode.PackTogether));
            Assert.That(schema.BuildPath.GetName(settings),
                Is.EqualTo(AddressableAssetSettings.kRemoteBuildPath));
            Assert.That(schema.LoadPath.GetName(settings),
                Is.EqualTo(AddressableAssetSettings.kRemoteLoadPath));

            AddressableAssetEntry entry = settings.FindAssetEntry(
                AssetDatabase.AssetPathToGUID(DataPath));
            Assert.That(entry, Is.Not.Null);
            Assert.That(entry.parentGroup, Is.SameAs(group));
            Assert.That(entry.address, Is.EqualTo(CardContentNaming.DataAddress));
            Assert.That(entry.labels, Is.EquivalentTo(new[] { CardContentNaming.DataLabel }));
            Dictionary<string, byte[]> first = SnapshotSerializedAssets();

            Configure();
            AssetDatabase.SaveAssets();

            AssertSerializedAssetsEqual(first, SnapshotSerializedAssets());
        }

        [Test]
        public void Configure_PackagesOptionalEnglishWithMainDataAndRejectsMismatchedMirror()
        {
            string source = JsonPath + ".english.json";
            string mirror = DataPath + ".english.json";
            const string english = "{\"SchemaVersion\":1,\"Source\":\"https://exburst.dev/ua/series/EVA\",\"Translations\":[]}";
            File.WriteAllText(source, english);
            File.WriteAllText(mirror, english);
            AssetDatabase.Refresh();
            Configure();
            CardContentGroupConfigurator.Configure(settings, SourceRoot, JsonPath, DataPath, source, mirror);
            AddressableAssetEntry entry = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(mirror));
            Assert.That(entry.address, Is.EqualTo("data/ua_card_text_en"));
            Assert.That(entry.parentGroup.Name, Is.EqualTo("cards-data"));
            Assert.That(entry.labels, Does.Contain("ua-card-text-en"));
            File.WriteAllText(mirror, "{}");
            Assert.Throws<InvalidOperationException>(() =>
                CardContentGroupConfigurator.Configure(settings, SourceRoot, JsonPath, DataPath, source, mirror));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Configure_RejectsMissingOrDifferentMirrorBeforeMutation(bool writeDifferent)
        {
            if (writeDifferent)
                File.WriteAllText(DataPath, "[{\"CardId\":\"different\"}]");
            else
                File.Delete(DataPath);
            AssetDatabase.Refresh();
            Dictionary<string, byte[]> before = SnapshotSerializedAssets();

            Assert.That(
                () => Configure(false),
                Throws.InvalidOperationException.With.Message.Contains(
                    "Remote card data mirror"));
            AssetDatabase.SaveAssets();

            AssertSerializedAssetsEqual(before, SnapshotSerializedAssets());
        }

        private System.Collections.Generic.IEnumerable<AddressableAssetGroup> CardGroups()
        {
            return settings.groups
                .Where(group =>
                    group != null &&
                    group.Name.StartsWith("cards-", StringComparison.Ordinal) &&
                    group.Name != CardContentNaming.DataGroup)
                .OrderBy(group => group.Name, StringComparer.Ordinal);
        }

        private void Configure(bool synchronizeMirror = true)
        {
            if (synchronizeMirror)
            {
                File.Copy(JsonPath, DataPath, true);
                AssetDatabase.ImportAsset(
                    DataPath,
                    ImportAssetOptions.ForceSynchronousImport |
                    ImportAssetOptions.ForceUpdate);
            }

            CardContentGroupConfigurator.Configure(
                settings,
                SourceRoot,
                JsonPath,
                DataPath);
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

        private static void AssertSerializedAssetsEqual(
            Dictionary<string, byte[]> expected,
            Dictionary<string, byte[]> actual)
        {
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys));
            foreach (string path in expected.Keys)
            {
                Assert.That(actual[path], Is.EqualTo(expected[path]), path);
            }
        }
    }
}
