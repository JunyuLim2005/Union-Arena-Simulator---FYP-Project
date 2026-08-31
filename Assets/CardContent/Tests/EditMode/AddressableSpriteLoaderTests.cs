using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class AddressableSpriteLoaderTests
    {
        private const string TempRoot =
            "Assets/__AddressableSpriteLoaderTests";

        private Texture2D texture;
        private Sprite sprite;

        [TearDown]
        public void TearDown()
        {
            if (sprite != null)
            {
                UnityEngine.Object.DestroyImmediate(sprite);
            }

            if (texture != null)
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }

            AssetDatabase.DeleteAsset(TempRoot);
        }

        [Test]
        public async Task LoadAsync_lets_Addressables_lazy_initialize_without_locator_precheck()
        {
            sprite = CreateSprite();
            var runtime = new RecordingSpriteLoadFactory
            {
                RuntimeDataExists = true,
                SpriteResult = sprite
            };
            var loader = new AddressableSpriteLoader(
                runtime.LoadSprite,
                () => runtime.RuntimeDataExists);

            SpriteHandle handle = await loader.LoadAsync("cards/alpha");

            Assert.That(runtime.Events, Is.EqualTo(new[] { "load" }));
            Assert.That(handle.Sprite, Is.SameAs(sprite));
            loader.Release(handle);
            Assert.That(runtime.SpriteReleaseCount, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task LoadAsync_when_editor_runtime_data_is_missing_never_starts_load()
        {
            var runtime = new RecordingSpriteLoadFactory
            {
                RuntimeDataExists = false,
            };
            var loader = new AddressableSpriteLoader(
                runtime.LoadSprite,
                () => runtime.RuntimeDataExists);

            InvalidOperationException captured =
                await CaptureExceptionAsync<InvalidOperationException>(
                    loader.LoadAsync("cards/alpha"));

            Assert.That(captured.Message,
                Is.EqualTo("No built Addressables runtime data is available."));
            Assert.That(runtime.Events, Is.Empty);
            Assert.That(runtime.SpriteReleaseCount, Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void EditorRuntimeDataExists_rejects_unknown_guid()
        {
            Assert.That(EditorRuntimeDataExists(
                "GUID:00000000000000000000000000000000"), Is.False);
        }

        [Test]
        public void EditorRuntimeDataExists_rejects_guid_for_wrong_asset_type()
        {
            Directory.CreateDirectory(TempRoot);
            string wrongAssetPath = TempRoot + "/not-settings.txt";
            File.WriteAllText(wrongAssetPath, "not AddressableAssetSettings");
            AssetDatabase.ImportAsset(wrongAssetPath);
            string guid = AssetDatabase.AssetPathToGUID(wrongAssetPath);

            Assert.That(EditorRuntimeDataExists("GUID:" + guid), Is.False);
        }

        [Test]
        public void EditorRuntimeDataExists_accepts_real_settings_guid()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(
                    TempRoot, "Settings", false, true);
            string settingsPath = AssetDatabase.GetAssetPath(settings);
            string guid = AssetDatabase.AssetPathToGUID(settingsPath);

            Assert.That(EditorRuntimeDataExists("GUID:" + guid), Is.True);
        }

        [Test]
        public void EditorRuntimeDataExists_requires_local_file_to_exist()
        {
            string missingPath = Path.GetFullPath(
                Path.Combine(TempRoot, "missing-settings.json"));

            Assert.That(EditorRuntimeDataExists(missingPath), Is.False);
            Assert.That(EditorRuntimeDataExists(
                new Uri(missingPath).AbsoluteUri), Is.False);
        }

        [Test]
        public void EditorRuntimeDataExists_allows_remote_uri()
        {
            Assert.That(EditorRuntimeDataExists(
                "https://content.example.test/settings.json"), Is.True);
        }

        [Test]
        public async Task LoadAsync_when_sprite_load_fails_releases_operation()
        {
            var failure = new InvalidOperationException("sprite load failed");
            var runtime = new RecordingSpriteLoadFactory
            {
                RuntimeDataExists = true,
                SpriteException = failure
            };
            var loader = new AddressableSpriteLoader(
                runtime.LoadSprite,
                () => runtime.RuntimeDataExists);

            InvalidOperationException captured =
                await CaptureExceptionAsync<InvalidOperationException>(
                    loader.LoadAsync("cards/alpha"));

            Assert.That(captured, Is.SameAs(failure));
            Assert.That(runtime.SpriteReleaseCount, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        private static bool EditorRuntimeDataExists(string runtimeDataPath)
        {
            return AddressableSpriteLoader.EditorRuntimeDataExists(
                runtimeDataPath);
        }

        private Sprite CreateSprite()
        {
            texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return Sprite.Create(
                texture,
                new Rect(0, 0, 1, 1),
                Vector2.zero);
        }

        private static async Task<TException> CaptureExceptionAsync<TException>(
            Task task)
            where TException : Exception
        {
            TException captured = null;
            try
            {
                await task;
            }
            catch (TException exception)
            {
                captured = exception;
            }

            Assert.That(captured, Is.Not.Null);
            return captured;
        }

        private sealed class RecordingSpriteLoadFactory
        {
            public List<string> Events { get; } = new List<string>();

            public bool RuntimeDataExists { get; set; }

            public Sprite SpriteResult { get; set; }

            public Exception SpriteException { get; set; }

            public int SpriteReleaseCount { get; private set; }

            public SpriteLoadOperation LoadSprite(string address)
            {
                Events.Add("load");
                Task<Sprite> task = SpriteException == null
                    ? Task.FromResult(SpriteResult)
                    : Task.FromException<Sprite>(SpriteException);
                return new SpriteLoadOperation(
                    task,
                    () => SpriteException == null,
                    () => SpriteException,
                    () => SpriteReleaseCount++);
            }
        }
    }
}
