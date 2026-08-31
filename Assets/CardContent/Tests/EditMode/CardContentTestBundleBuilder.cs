using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace FYP.CardContent.Tests.Editor
{
    public static class CardContentTestBundleBuilder
    {
        public const string BundleName = "card-content-task4-test";
        public static readonly string FixtureRoot = Path.GetFullPath(Path.Combine("Library", "CardContentTask4Fixture"));
        public static readonly string ReadyPath = Path.Combine(FixtureRoot, "ready.json");
        private static readonly string BuildRoot = Path.GetFullPath(Path.Combine("Library", "CardContentTask4Fixture.staging"));

        public static void Build()
        {
            if (Directory.Exists(BuildRoot))
            {
                Directory.Delete(BuildRoot, true);
            }

            Directory.CreateDirectory(BuildRoot);
            var build = new AssetBundleBuild
            {
                assetBundleName = BundleName,
                assetNames = new[] { "Assets/CardContent/Editor/card-source-index.json" }
            };
            AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                BuildRoot,
                new[] { build },
                BuildAssetBundleOptions.UncompressedAssetBundle,
                EditorUserBuildSettings.activeBuildTarget);
            if (manifest == null)
            {
                throw new InvalidOperationException("The Task 4 test AssetBundle did not build.");
            }

            string bundlePath = Path.Combine(BuildRoot, BundleName);
            if (!File.Exists(bundlePath))
            {
                throw new FileNotFoundException("The Task 4 test AssetBundle output is missing.", bundlePath);
            }

            var metadata = new CardContentTestBundleMetadata
            {
                SchemaVersion = 1,
                BundleName = BundleName,
                Hash128 = manifest.GetAssetBundleHash(BundleName).ToString(),
                Sha256 = ComputeSha256(bundlePath),
                SizeBytes = new FileInfo(bundlePath).Length
            };
            string stagedReadyPath = Path.Combine(BuildRoot, "ready.json");
            string temporaryReadyPath = stagedReadyPath + ".tmp";
            byte[] readyJson = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(metadata));
            using (var stream = new FileStream(temporaryReadyPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(readyJson, 0, readyJson.Length);
                stream.Flush(true);
            }

            File.Move(temporaryReadyPath, stagedReadyPath);
            if (Directory.Exists(FixtureRoot))
            {
                Directory.Delete(FixtureRoot, true);
            }

            Directory.Move(BuildRoot, FixtureRoot);
            Debug.Log("Card Content Task 4 fixture ready: " + ReadyPath);
        }

        private static string ComputeSha256(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan))
            using (SHA256 sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }
    }

    [Serializable]
    public sealed class CardContentTestBundleMetadata
    {
        public int SchemaVersion;
        public string BundleName;
        public string Hash128;
        public string Sha256;
        public long SizeBytes;
    }
}
