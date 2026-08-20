using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace FYP.CardContent.Editor
{
    public static class CardContentGroupConfigurator
    {
        public const string CardJsonPath = "Assets/Resources/UA-Cards/ua_cards_unity.json";

        [MenuItem("Tools/Card Content/Configure Groups")]
        public static void ConfigureGroups()
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            Configure(settings, CardContentNaming.SourceRoot, CardJsonPath);
        }

        public static void Configure(AddressableAssetSettings settings, string sourceRoot, string jsonPath)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!Directory.Exists(sourceRoot))
            {
                Debug.LogWarning($"Card image source root does not exist yet: {sourceRoot}");
                return;
            }

            string[] assetPaths = Directory
                .GetFiles(sourceRoot, "*.png", SearchOption.TopDirectoryOnly)
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            settings.AddLabel(CardContentNaming.Label, false);
            var configuredAddresses = new HashSet<string>(StringComparer.Ordinal);

            foreach (IGrouping<string, string> prefixGroup in assetPaths
                         .GroupBy(CardContentNaming.GetPrefix, StringComparer.Ordinal)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                AddressableAssetGroup group = GetOrCreateGroup(settings, prefixGroup.Key);
                ConfigureRemoteSchema(settings, group);

                foreach (string assetPath in prefixGroup)
                {
                    string guid = AssetDatabase.AssetPathToGUID(assetPath);
                    if (string.IsNullOrEmpty(guid))
                    {
                        throw new InvalidOperationException($"Card image has no AssetDatabase GUID: {assetPath}");
                    }

                    AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
                    string address = CardContentNaming.GetAddress(assetPath);
                    if (!string.Equals(entry.address, address, StringComparison.Ordinal))
                    {
                        entry.address = address;
                    }

                    entry.SetLabel(CardContentNaming.Label, true, true, false);
                    configuredAddresses.Add(address);
                }
            }

            ValidateJsonAddresses(jsonPath, configuredAddresses);
            AssetDatabase.SaveAssets();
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
    }
}
