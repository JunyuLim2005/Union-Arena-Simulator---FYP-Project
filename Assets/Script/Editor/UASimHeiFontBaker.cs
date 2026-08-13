using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace FYP.UA.Editor
{
    public static class UASimHeiFontBaker
    {
        private const string FontAssetPath =
            "Assets/TextMesh Pro/Fonts/SimHei SDF.asset";
        private const string SourceFontPath =
            "Assets/TextMesh Pro/Fonts/SimHei.ttf";
        private const string FallbackFontPath =
            "Assets/TextMesh Pro/Fonts/Japanese Punctuation SDF.asset";
        private const string FallbackSourcePath =
            @"C:/Windows/Fonts/msgothic.ttc";
        private const string FallbackCharacters = "・";
        private const string TmpSettingsPath =
            "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        [MenuItem("FYP/UA/Rebuild SimHei UI Font")]
        public static void Bake()
        {
            string characters = CollectUiCharacters();
            Debug.Log(
                $"SimHei bake: collected {characters.Length} distinct characters.");

            Font sourceFont =
                AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (sourceFont == null)
                throw new InvalidOperationException(
                    "SimHei source font was not found.");

            string originalGuid = AssetDatabase.AssetPathToGUID(FontAssetPath);
            if (string.IsNullOrEmpty(originalGuid))
                throw new InvalidOperationException(
                    "SimHei SDF font asset GUID was not found.");

            // Build a fresh dynamic asset with atlases large enough for the
            // whole character set, then switch it to static once baked.
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            fontAsset.name = "SimHei SDF";

            SerializedObject serialized = new SerializedObject(fontAsset);
            serialized.FindProperty("m_ClearDynamicDataOnBuild").boolValue =
                false;
            serialized.FindProperty("m_SourceFontFile").objectReferenceValue =
                sourceFont;
            serialized.FindProperty("m_SourceFontFileGUID").stringValue =
                AssetDatabase.AssetPathToGUID(SourceFontPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            bool allAdded = fontAsset.TryAddCharacters(characters,
                out string missingCharacters);

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            serialized = new SerializedObject(fontAsset);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.DeleteAsset(FontAssetPath);
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            if (fontAsset.material != null)
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            EditorUtility.SetDirty(fontAsset);
            if (fontAsset.atlasTextures != null)
            {
                foreach (Texture2D texture in fontAsset.atlasTextures)
                {
                    if (texture == null)
                        continue;
                    if (!AssetDatabase.IsSubAsset(texture))
                        AssetDatabase.AddObjectToAsset(texture, fontAsset);
                    EditorUtility.SetDirty(texture);
                }
            }

            AssetDatabase.SaveAssets();

            // Restore the original GUID so scene and prefab references
            // continue to resolve to this asset.
            string metaPath = FontAssetPath + ".meta";
            if (File.Exists(metaPath))
            {
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                meta = Regex.Replace(meta, @"(?m)^guid: .*$",
                    "guid: " + originalGuid);
                File.WriteAllText(metaPath, meta,
                    new UTF8Encoding(false));
            }
            AssetDatabase.Refresh();

            CreateFallbackAsset();

            TMP_FontAsset reloaded =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (reloaded == null || reloaded.atlasPopulationMode !=
                AtlasPopulationMode.Static)
                throw new InvalidOperationException(
                    "SimHei SDF did not reload as a static font asset.");
            Debug.Log(
                $"SimHei bake complete: mode={reloaded.atlasPopulationMode}, " +
                $"glyphs={reloaded.glyphTable.Count}, " +
                $"characters={reloaded.characterTable.Count}, " +
                $"atlases={reloaded.atlasTextures?.Length ?? 0}, " +
                $"allAdded={allAdded}, missing=[{missingCharacters}]");
        }

        private static void CreateFallbackAsset()
        {
            if (!File.Exists(FallbackSourcePath))
                throw new InvalidOperationException(
                    "MS Gothic fallback font was not found.");

            TMP_FontAsset fallback = TMP_FontAsset.CreateFontAsset(
                FallbackSourcePath, 0, 90, 9, GlyphRenderMode.SDFAA,
                512, 512);
            fallback.name = "Japanese Punctuation SDF";
            bool allAdded = fallback.TryAddCharacters(FallbackCharacters,
                out string missingCharacters);
            if (!allAdded)
                throw new InvalidOperationException(
                    "Failed to bake fallback characters: [" +
                    missingCharacters + "]");
            fallback.atlasPopulationMode = AtlasPopulationMode.Static;
            SerializedObject serialized = new SerializedObject(fallback);
            serialized.FindProperty("m_ClearDynamicDataOnBuild").boolValue =
                false;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                FallbackFontPath) != null)
                AssetDatabase.DeleteAsset(FallbackFontPath);
            AssetDatabase.CreateAsset(fallback, FallbackFontPath);
            if (fallback.material != null)
                AssetDatabase.AddObjectToAsset(fallback.material, fallback);
            if (fallback.atlasTextures != null)
            {
                foreach (Texture2D texture in fallback.atlasTextures)
                {
                    if (texture == null)
                        continue;
                    if (!AssetDatabase.IsSubAsset(texture))
                        AssetDatabase.AddObjectToAsset(texture, fallback);
                    EditorUtility.SetDirty(texture);
                }
            }
            EditorUtility.SetDirty(fallback);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                FallbackFontPath);
            TMP_FontAsset simHei = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                FontAssetPath);
            if (fallback == null || simHei == null)
                throw new InvalidOperationException(
                    "Failed to reload baked font assets.");

            serialized = new SerializedObject(simHei);
            SerializedProperty fallbackTable =
                serialized.FindProperty("m_FallbackFontAssetTable");
            fallbackTable.arraySize = 1;
            fallbackTable.GetArrayElementAtIndex(0).objectReferenceValue =
                fallback;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(simHei);

            TMP_Settings settings =
                AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings == null)
                throw new InvalidOperationException(
                    "TMP Settings asset was not found.");
            serialized = new SerializedObject(settings);
            SerializedProperty fallbacks =
                serialized.FindProperty("m_fallbackFontAssets");
            fallbacks.arraySize = 2;
            fallbacks.GetArrayElementAtIndex(0).objectReferenceValue = simHei;
            fallbacks.GetArrayElementAtIndex(1).objectReferenceValue = fallback;
            serialized.FindProperty("m_defaultFontAsset").objectReferenceValue =
                simHei;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static string CollectUiCharacters()
        {
            HashSet<char> set = new HashSet<char>();
            for (char c = (char)0x20; c <= 0x7E; c++)
                set.Add(c);

            string[] roots =
            {
                "Assets/Script",
                "Assets/Resources/UA-Cards",
                "Assets/Decks/UA",
                "Assets/Scenes/UA"
            };

            foreach (string root in roots)
            {
                if (!Directory.Exists(root))
                    continue;
                foreach (string file in Directory.GetFiles(root, "*",
                    SearchOption.AllDirectories))
                {
                    string extension =
                        Path.GetExtension(file).ToLowerInvariant();
                    if (extension != ".cs" && extension != ".json" &&
                        extension != ".unity")
                        continue;
                    string text = File.ReadAllText(file, Encoding.UTF8);
                    foreach (char c in text)
                        if (c >= 0x80)
                            set.Add(c);
                }
            }

            const string safetySymbols = "…★☆♥♦♣♠●○◆◇■□▲△▼▽▶◀→←↑↓·–—×÷";
            foreach (char c in safetySymbols)
                set.Add(c);

            return new string(new List<char>(set).ToArray());
        }
    }
}
