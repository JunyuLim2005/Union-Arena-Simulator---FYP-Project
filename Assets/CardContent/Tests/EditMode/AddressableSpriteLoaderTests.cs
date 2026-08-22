using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class AddressableSpriteLoaderTests
    {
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
        }

        [Test]
        public async Task LoadAsync_initializes_before_locating_and_releases_both_handles()
        {
            sprite = CreateSprite();
            var runtime = new FakeAddressablesSpriteRuntime
            {
                ContainsAddress = true,
                SpriteResult = sprite
            };
            var loader = new AddressableSpriteLoader(runtime);

            Task<SpriteHandle> load = loader.LoadAsync("cards/alpha");

            Assert.That(runtime.Events, Is.EqualTo(new[] { "initialize" }));
            Assert.That(load.IsCompleted, Is.False);

            runtime.CompleteInitialization();
            SpriteHandle handle = await load;

            Assert.That(runtime.Events, Is.EqualTo(new[]
            {
                "initialize", "release-initialize", "locate", "load"
            }));
            Assert.That(handle.Sprite, Is.SameAs(sprite));
            Assert.That(runtime.SpriteReleaseCount, Is.Zero);

            loader.Release(handle);

            Assert.That(runtime.SpriteReleaseCount, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task Concurrent_first_loads_share_and_release_one_initialization_handle()
        {
            sprite = CreateSprite();
            var runtime = new FakeAddressablesSpriteRuntime
            {
                ContainsAddress = true,
                SpriteResult = sprite
            };
            var loader = new AddressableSpriteLoader(runtime);

            Task<SpriteHandle> firstLoad = loader.LoadAsync("cards/alpha");
            Task<SpriteHandle> secondLoad = loader.LoadAsync("cards/beta");

            Assert.That(runtime.Events,
                Is.EqualTo(new[] { "initialize" }));

            runtime.CompleteInitialization();
            SpriteHandle first = await firstLoad;
            SpriteHandle second = await secondLoad;

            Assert.That(runtime.InitializationReleaseCount, Is.EqualTo(1));
            loader.Release(first);
            loader.Release(second);
            Assert.That(runtime.SpriteReleaseCount, Is.EqualTo(2));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task LoadAsync_when_initialization_fails_releases_init_and_never_locates_or_loads()
        {
            var runtime = new FakeAddressablesSpriteRuntime
            {
                ContainsAddress = true
            };
            var loader = new AddressableSpriteLoader(runtime);
            Task<SpriteHandle> load = loader.LoadAsync("cards/alpha");
            var failure = new InvalidOperationException("catalog init failed");

            runtime.FailInitialization(failure);

            InvalidOperationException captured =
                await CaptureExceptionAsync<InvalidOperationException>(load);
            Assert.That(captured, Is.SameAs(failure));
            Assert.That(runtime.Events, Is.EqualTo(new[]
            {
                "initialize", "release-initialize"
            }));
            Assert.That(runtime.InitializationReleaseCount, Is.EqualTo(1));
            Assert.That(runtime.SpriteReleaseCount, Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task LoadAsync_when_key_is_missing_releases_init_without_starting_a_load()
        {
            var runtime = new FakeAddressablesSpriteRuntime
            {
                ContainsAddress = false
            };
            runtime.CompleteInitialization();
            var loader = new AddressableSpriteLoader(runtime);

            InvalidOperationException captured =
                await CaptureExceptionAsync<InvalidOperationException>(
                    loader.LoadAsync("cards/missing"));

            Assert.That(captured.Message,
                Is.EqualTo("No active card content catalog contains 'cards/missing'."));
            Assert.That(runtime.Events, Is.EqualTo(new[]
            {
                "initialize", "release-initialize", "locate"
            }));
            Assert.That(runtime.InitializationReleaseCount, Is.EqualTo(1));
            Assert.That(runtime.SpriteReleaseCount, Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }

        private Sprite CreateSprite()
        {
            texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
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

        private sealed class FakeAddressablesSpriteRuntime :
            IAddressablesSpriteRuntime
        {
            private readonly TaskCompletionSource<IResourceLocator> initialization =
                new TaskCompletionSource<IResourceLocator>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            private Exception initializationException;
            private bool initializationSucceeded;

            public List<string> Events { get; } = new List<string>();

            public bool ContainsAddress { get; set; }

            public Sprite SpriteResult { get; set; }

            public int InitializationReleaseCount { get; private set; }

            public int SpriteReleaseCount { get; private set; }

            public AddressablesOperation<IResourceLocator> Initialize()
            {
                Events.Add("initialize");
                return new AddressablesOperation<IResourceLocator>(
                    initialization.Task,
                    () => initializationSucceeded,
                    () => initializationException,
                    () =>
                    {
                        InitializationReleaseCount++;
                        Events.Add("release-initialize");
                    });
            }

            public bool ContainsSprite(string address)
            {
                Events.Add("locate");
                return ContainsAddress;
            }

            public AddressablesOperation<Sprite> LoadSprite(string address)
            {
                Events.Add("load");
                return new AddressablesOperation<Sprite>(
                    Task.FromResult(SpriteResult),
                    () => true,
                    () => null,
                    () => SpriteReleaseCount++);
            }

            public void CompleteInitialization()
            {
                initializationSucceeded = true;
                initialization.TrySetResult(null);
            }

            public void FailInitialization(Exception exception)
            {
                initializationException = exception;
                initialization.TrySetException(exception);
            }
        }
    }
}
