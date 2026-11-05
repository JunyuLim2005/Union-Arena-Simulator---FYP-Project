using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build;
using UnityEngine;

namespace FYP.CardContent.Editor
{
    public static class CardContentGroupConfigurator
    {
        public const string CardJsonPath = "Assets/Resources/UA-Cards/ua_cards_unity.json";
        public const string EnglishCardTextPath = "Assets/Resources/UA-Cards/ua_card_text_en.json";
        private const string JsonCatalogDefine = "ENABLE_JSON_CATALOG";

        [MenuItem("Tools/Card Content/Configure Groups")]
        public static void ConfigureGroups()
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            ConfigureCatalogLineage(settings);
            ConfigureJsonCatalog(
                settings,
                GetScriptingDefineSymbols,
                PlayerSettings.SetScriptingDefineSymbols);
            Configure(settings, CardContentNaming.SourceRoot, CardJsonPath, CardContentNaming.DataSourcePath,
                EnglishCardTextPath, CardContentNaming.EnglishDataSourcePath);
        }

        internal static void ConfigureCatalogLineage(
            AddressableAssetSettings settings)
        {
            if (settings.profileSettings.GetProfileDataByName(
                    CardContentNaming.CatalogLineageLoadPathVariable) == null)
            {
                settings.profileSettings.CreateValue(
                    CardContentNaming.CatalogLineageLoadPathVariable,
                    CardContentNaming.CatalogLineageLoadPath);
            }

            settings.profileSettings.SetValue(
                settings.activeProfileId,
                CardContentNaming.CatalogLineageLoadPathVariable,
                CardContentNaming.CatalogLineageLoadPath);
            settings.RemoteCatalogLoadPath = new ProfileValueReference();
            settings.RemoteCatalogLoadPath.SetVariableByName(
                settings,
                CardContentNaming.CatalogLineageLoadPathVariable);
        }

        private static void ConfigureJsonCatalog(
            AddressableAssetSettings settings,
            Func<NamedBuildTarget, string[]> getSymbols,
            Action<NamedBuildTarget, string[]> setSymbols)
        {
            settings.EnableJsonCatalog = true;
            settings.SetDirty(
                AddressableAssetSettings.ModificationEvent.BatchModification,
                null,
                false,
                true);
            AssetDatabase.SaveAssets();
            foreach (NamedBuildTarget target in new[]
                     {
                         NamedBuildTarget.Standalone,
                         NamedBuildTarget.Android
                     })
            {
                string[] symbols = getSymbols(target) ?? Array.Empty<string>();
                if (symbols.Contains(JsonCatalogDefine, StringComparer.Ordinal))
                {
                    continue;
                }

                setSymbols(target, symbols.Concat(new[] { JsonCatalogDefine }).ToArray());
            }
        }

        private static string[] GetScriptingDefineSymbols(NamedBuildTarget target)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] symbols);
            return symbols;
        }

        public static void Configure(AddressableAssetSettings settings, string sourceRoot, string jsonPath)
        {
            Configure(settings, sourceRoot, jsonPath, CardContentNaming.DataSourcePath);
        }

        public static void Configure(
            AddressableAssetSettings settings,
            string sourceRoot,
            string jsonPath,
            string dataPath)
        {
            Configure(settings, sourceRoot, jsonPath, dataPath, null, null);
        }

        public static void Configure(AddressableAssetSettings settings, string sourceRoot,
            string jsonPath, string dataPath, string englishJsonPath, string englishDataPath)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            ValidateDataMirror(jsonPath, dataPath);
            bool hasEnglish = File.Exists(englishJsonPath) || File.Exists(englishDataPath);
            string englishGuid = null;
            if (hasEnglish)
            {
                ValidateDataMirror(englishJsonPath, englishDataPath);
                using (var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(File.ReadAllText(englishJsonPath))))
                {
                    JObject english = JObject.Load(reader, new JsonLoadSettings
                    { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (english.Properties().Count() != 3 || english["SchemaVersion"]?.Type != JTokenType.Integer ||
                        english["SchemaVersion"].ToString() != "1" ||
                        (string)english["Source"] != "https://exburst.dev/ua/series/EVA" ||
                        !(english["Translations"] is JArray))
                        throw new InvalidOperationException("Invalid English card text catalog schema.");
                }
                englishGuid = ValidateDataEntry(settings, englishDataPath, CardContentNaming.EnglishDataAddress);
            }
            if (!Directory.Exists(sourceRoot))
            {
                Debug.LogWarning($"Card image source root does not exist yet: {sourceRoot}");
                return;
            }

            PlannedAsset[] plan = BuildAndValidatePlan(settings, sourceRoot, jsonPath);
            string dataGuid = ValidateDataEntry(settings, dataPath);
            settings.AddLabel(CardContentNaming.Label, false);
            foreach (IGrouping<string, PlannedAsset> prefixGroup in plan
                         .GroupBy(asset => asset.Prefix, StringComparer.Ordinal)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                AddressableAssetGroup group = GetOrCreateGroup(settings, prefixGroup.Key);
                ConfigureRemoteSchema(settings, group);

                foreach (PlannedAsset asset in prefixGroup)
                {
                    AddressableAssetEntry entry = settings.CreateOrMoveEntry(asset.Guid, group, false, false);
                    if (!string.Equals(entry.address, asset.Address, StringComparison.Ordinal))
                    {
                        entry.address = asset.Address;
                    }

                    entry.SetLabel(CardContentNaming.Label, true, true, false);
                }
            }

            AddressableAssetGroup legacyUapr = settings.FindGroup("cards-uapr");
            if (legacyUapr != null && legacyUapr.entries.Count == 0)
            {
                settings.RemoveGroup(legacyUapr);
            }

            ConfigureDataEntry(settings, dataGuid);
            if (hasEnglish)
                ConfigureDataEntry(settings, englishGuid, CardContentNaming.EnglishDataAddress, CardContentNaming.EnglishDataLabel);
            AssetDatabase.SaveAssets();
        }

        internal static void ValidateDataMirror(string jsonPath, string dataPath)
        {
            if (!File.Exists(jsonPath))
            {
                throw new InvalidOperationException(
                    "Remote card data mirror validation requires the Unity card JSON: " +
                    jsonPath);
            }

            if (!File.Exists(dataPath))
            {
                throw new InvalidOperationException(
                    "Remote card data mirror is missing: " + dataPath);
            }

            byte[] sourceBytes = File.ReadAllBytes(jsonPath);
            byte[] mirrorBytes = File.ReadAllBytes(dataPath);
            if (!sourceBytes.SequenceEqual(mirrorBytes))
            {
                throw new InvalidOperationException(
                    "Remote card data mirror does not exactly match the Unity card JSON.");
            }

            JToken root = JToken.Parse(File.ReadAllText(jsonPath));
            if (root is JArray array && array.Count == 0)
            {
                throw new InvalidOperationException(
                    "Remote card data mirror cannot contain an empty card array.");
            }
        }

        private static PlannedAsset[] BuildAndValidatePlan(
            AddressableAssetSettings settings,
            string sourceRoot,
            string jsonPath)
        {
            ValidateProfileVariable(settings, AddressableAssetSettings.kRemoteBuildPath);
            ValidateProfileVariable(settings, AddressableAssetSettings.kRemoteLoadPath);

            string[] assetPaths = Directory
                .GetFiles(sourceRoot, "*.png", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            var addressOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var guidOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var plan = new List<PlannedAsset>(assetPaths.Length);

            foreach (string assetPath in assetPaths)
            {
                string guid = AssetDatabase.AssetPathToGUID(assetPath);
                if (string.IsNullOrEmpty(guid))
                {
                    throw new InvalidOperationException($"Card image has no AssetDatabase GUID: {assetPath}");
                }

                string address = CardContentNaming.GetAddress(assetPath);
                if (addressOwners.TryGetValue(address, out string addressOwner))
                {
                    throw new InvalidOperationException(
                        $"Duplicate card address {address}: {addressOwner} and {assetPath}");
                }

                if (guidOwners.TryGetValue(guid, out string guidOwner))
                {
                    throw new InvalidOperationException(
                        $"Duplicate card GUID {guid}: {guidOwner} and {assetPath}");
                }

                addressOwners.Add(address, assetPath);
                guidOwners.Add(guid, assetPath);
                plan.Add(new PlannedAsset(
                    assetPath,
                    guid,
                    address,
                    CardContentNaming.GetGroupKey(assetPath)));
            }

            ValidateJsonAddresses(jsonPath, new HashSet<string>(
                plan.Select(asset => asset.Address),
                StringComparer.Ordinal));
            ValidateExistingAddressConflicts(settings, plan);
            return plan.ToArray();
        }

        private static void ValidateProfileVariable(
            AddressableAssetSettings settings,
            string variableName)
        {
            if (settings.profileSettings.GetProfileDataByName(variableName) == null)
            {
                throw new InvalidOperationException(
                    $"Addressables profile variable is missing: {variableName}");
            }
        }

        private static void ValidateExistingAddressConflicts(
            AddressableAssetSettings settings,
            IEnumerable<PlannedAsset> plan)
        {
            var plannedByAddress = plan.ToDictionary(
                asset => asset.Address,
                StringComparer.OrdinalIgnoreCase);

            foreach (AddressableAssetEntry existingEntry in settings.groups
                         .Where(group => group != null)
                         .SelectMany(group => group.entries))
            {
                if (string.IsNullOrEmpty(existingEntry.address) ||
                    !plannedByAddress.TryGetValue(existingEntry.address, out PlannedAsset plannedAsset) ||
                    string.Equals(existingEntry.guid, plannedAsset.Guid, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                throw new InvalidOperationException(
                    $"Card address {plannedAsset.Address} is already assigned to GUID {existingEntry.guid}.");
            }
        }

        private static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings, string prefix)
        {
            string groupName = CardContentNaming.GetGroupName(prefix);
            return settings.FindGroup(groupName) ?? settings.CreateGroup(
                groupName,
                false,
                false,
                false,
                null,
                typeof(BundledAssetGroupSchema));
        }

        private static string ValidateDataEntry(
            AddressableAssetSettings settings,
            string dataPath, string address = CardContentNaming.DataAddress)
        {
            string guid = AssetDatabase.AssetPathToGUID(dataPath);
            if (string.IsNullOrEmpty(guid))
            {
                throw new InvalidOperationException(
                    "Remote card data mirror has no AssetDatabase GUID: " + dataPath);
            }

            AddressableAssetEntry conflict = settings.groups
                .Where(group => group != null)
                .SelectMany(group => group.entries)
                .FirstOrDefault(entry =>
                    string.Equals(
                        entry.address,
                        address,
                        StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(entry.guid, guid, StringComparison.OrdinalIgnoreCase));
            if (conflict != null)
            {
                throw new InvalidOperationException(
                    "Card data address " + address +
                    " is already assigned to GUID " + conflict.guid + ".");
            }

            return guid;
        }

        private static void ConfigureDataEntry(
            AddressableAssetSettings settings,
            string dataGuid, string address = CardContentNaming.DataAddress,
            string label = CardContentNaming.DataLabel)
        {
            settings.AddLabel(label, false);
            AddressableAssetGroup group = settings.FindGroup(CardContentNaming.DataGroup) ??
                                          settings.CreateGroup(
                                              CardContentNaming.DataGroup,
                                              false,
                                              false,
                                              false,
                                              null,
                                              typeof(BundledAssetGroupSchema));
            ConfigureRemoteSchema(settings, group);
            AddressableAssetEntry entry = settings.CreateOrMoveEntry(
                dataGuid,
                group,
                false,
                false);
            if (!string.Equals(
                    entry.address,
                    address,
                    StringComparison.Ordinal))
            {
                entry.address = address;
            }

            entry.SetLabel(label, true, true, false);
        }

        private static void ConfigureRemoteSchema(AddressableAssetSettings settings, AddressableAssetGroup group)
        {
            BundledAssetGroupSchema schema = group.GetSchema<BundledAssetGroupSchema>() ??
                                               group.AddSchema<BundledAssetGroupSchema>(false);
            schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
            schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteBuildPath);
            schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteLoadPath);
        }

        private static void ValidateJsonAddresses(string jsonPath, ISet<string> configuredAddresses)
        {
            if (!File.Exists(jsonPath))
            {
                throw new FileNotFoundException("Card JSON contract file was not found.", jsonPath);
            }

            JToken root = JToken.Parse(File.ReadAllText(jsonPath));
            string[] missing = root
                .SelectTokens("$..ImageUrl")
                .Select(token => token.Value<string>())
                .Where(address => !string.IsNullOrEmpty(address) && !configuredAddresses.Contains(address))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(address => address, StringComparer.Ordinal)
                .ToArray();

            if (missing.Length > 0)
            {
                throw new InvalidOperationException(
                    "Card JSON references addresses without source images: " + string.Join(", ", missing));
            }
        }

        private sealed class PlannedAsset
        {
            public PlannedAsset(string assetPath, string guid, string address, string prefix)
            {
                AssetPath = assetPath;
                Guid = guid;
                Address = address;
                Prefix = prefix;
            }

            public string AssetPath { get; }
            public string Guid { get; }
            public string Address { get; }
            public string Prefix { get; }
        }
    }
}
