using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class CardContentRuntimeOwnerTests
    {
        private bool originalRunInBackground;

        [SetUp]
        public void SetUp()
        {
            CardContentData.Clear();
            originalRunInBackground = Application.runInBackground;
        }

        [TearDown]
        public void TearDown()
        {
            Application.runInBackground = originalRunInBackground;
            CardContentData.Clear();
        }

        [UnityTest]
        public IEnumerator Owner_exposes_the_resolver_backed_sprite_provider()
        {
            var backend = new TrackingBackend();
            CardContentCoordinator coordinator = CreateCoordinator(backend);
            var provider = new CardSpriteProvider(new NoopSpriteLoader());

            CardContentRuntimeOwner owner = CardContentRuntimeOwner.GetOrCreate(
                () => new CardContentRuntimeDependencies(
                    backend, coordinator, provider));

            Assert.That(owner.SpriteProvider, Is.SameAs(provider));

            UnityEngine.Object.Destroy(owner.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Owner_is_singleton_across_scene_changes_and_disposes_only_at_shutdown()
        {
            Scene original = SceneManager.GetActiveScene();
            Scene transient = SceneManager.CreateScene(
                "card-content-owner-transient-" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(transient);

            var backend = new TrackingBackend();
            CardContentCoordinator coordinator = CreateCoordinator(backend);
            CardContentRuntimeOwner first = CardContentRuntimeOwner.GetOrCreate(
                () => new CardContentRuntimeDependencies(backend, coordinator));
            CardContentRuntimeOwner second = CardContentRuntimeOwner.GetOrCreate(
                () => throw new InvalidOperationException("duplicate factory must not run"));

            Assert.That(second, Is.SameAs(first));
            Assert.That(second.Coordinator, Is.SameAs(coordinator));

            SceneManager.SetActiveScene(original);
            AsyncOperation unload = SceneManager.UnloadSceneAsync(transient);
            while (!unload.isDone)
                yield return null;

            Assert.That(CardContentRuntimeOwner.GetOrCreate(), Is.SameAs(first));
            Assert.That(backend.DisposeCallCount, Is.EqualTo(0));

            UnityEngine.Object.Destroy(first.gameObject);
            yield return null;
            Assert.That(backend.DisposeCallCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Destroying_bootstrapper_keeps_runtime_owner_backend_alive()
        {
            var backend = new TrackingBackend();
            CardContentCoordinator coordinator = CreateCoordinator(backend);
            CardContentRuntimeOwner owner = CardContentRuntimeOwner.GetOrCreate(
                () => new CardContentRuntimeDependencies(backend, coordinator));
            var bootstrapHost = new GameObject("bootstrap-lifetime-test");
            CardContentBootstrapper bootstrapper =
                bootstrapHost.AddComponent<CardContentBootstrapper>();

            var factory = typeof(CardContentBootstrapper).GetMethod(
                "CreateRuntimeCoordinator",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(factory, Is.Not.Null);
            var actual = (CardContentCoordinator)factory.Invoke(
                bootstrapper, null);
            Assert.That(actual, Is.SameAs(coordinator));

            UnityEngine.Object.Destroy(bootstrapHost);
            yield return null;
            Assert.That(backend.DisposeCallCount, Is.EqualTo(0));

            UnityEngine.Object.Destroy(owner.gameObject);
            yield return null;
            Assert.That(backend.DisposeCallCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Bootstrapper_enables_background_execution_only_while_update_runs()
        {
            Application.runInBackground = false;
            var backend = new TrackingBackend();
            var host = new GameObject("background-card-content-test");
            host.SetActive(false);
            CardContentBootstrapper bootstrapper =
                host.AddComponent<CardContentBootstrapper>();
            bootstrapper.ConfigureForTests(CreateCoordinator(backend));

            host.SetActive(true);
            yield return null;

            Assert.That(backend.FetchManifestCallCount, Is.EqualTo(1));
            Assert.That(Application.runInBackground, Is.True);

            backend.CompleteManifest(CardContentBackendResult<CardContentManifest>
                .Failure(CardContentBackendStatus.NetworkFailure, "offline"));
            while (!bootstrapper.CurrentOperation.IsCompleted)
                yield return null;

            Assert.That(Application.runInBackground, Is.False);

            UnityEngine.Object.Destroy(host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Failed_initialization_does_not_publish_a_half_initialized_singleton()
        {
            Assert.That(
                () => CardContentRuntimeOwner.GetOrCreate(() =>
                    throw new InvalidOperationException("owner init failed")),
                Throws.InvalidOperationException.With.Message.EqualTo("owner init failed"));

            var backend = new TrackingBackend();
            CardContentRuntimeOwner recovered = CardContentRuntimeOwner.GetOrCreate(
                () => new CardContentRuntimeDependencies(
                    backend, CreateCoordinator(backend)));
            Assert.That(recovered, Is.Not.Null);

            UnityEngine.Object.Destroy(recovered.gameObject);
            yield return null;
            Assert.That(backend.DisposeCallCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Destroying_owner_clears_active_card_data()
        {
            CardContentData.SetValidated(
                "[{\"CardId\":\"TEST/OWNER-001C\",\"ImageUrl\":\"-\"}]");
            var backend = new TrackingBackend();
            CardContentRuntimeOwner owner = CardContentRuntimeOwner.GetOrCreate(
                () => new CardContentRuntimeDependencies(
                    backend, CreateCoordinator(backend)));

            UnityEngine.Object.Destroy(owner.gameObject);
            yield return null;

            Assert.That(CardContentData.TryGetJson(out _), Is.False);
        }

        private static CardContentCoordinator CreateCoordinator(
            ICardContentBackend backend)
        {
            return new CardContentCoordinator(
                backend,
                new EmptyVersionStore(),
                new EmptyManifestStore(),
                new TestEnvironment());
        }

        private sealed class TrackingBackend : ICardContentBackend
        {
            private readonly TaskCompletionSource<
                CardContentBackendResult<CardContentManifest>> manifestCompletion =
                new TaskCompletionSource<CardContentBackendResult<CardContentManifest>>();

            public int DisposeCallCount { get; private set; }
            public int FetchManifestCallCount { get; private set; }
            public System.Threading.Tasks.Task<CardContentBackendResult>
                LoadActiveCatalogAsync(ActiveContentVersion value,
                    System.Threading.CancellationToken token) =>
                    throw new NotSupportedException();
            public System.Threading.Tasks.Task<CardContentBackendResult<CardContentPayload>>
                LoadCardDataAsync(System.Threading.CancellationToken token) =>
                    throw new NotSupportedException();
            public System.Threading.Tasks.Task<CardContentBackendResult<CardContentManifest>>
                FetchManifestAsync(Uri value,
                    System.Threading.CancellationToken token)
            {
                FetchManifestCallCount++;
                return manifestCompletion.Task;
            }
            public void CompleteManifest(
                CardContentBackendResult<CardContentManifest> result)
            {
                manifestCompletion.SetResult(result);
            }
            public bool IsBundleCached(CardBundleRecord value) => false;
            public System.Threading.Tasks.Task<CardContentBackendResult>
                StageBundleAsync(CardBundleRecord value,
                    IProgress<CardDownloadProgress> progress,
                    System.Threading.CancellationToken token) =>
                    throw new NotSupportedException();
            public System.Threading.Tasks.Task<CardContentBackendResult>
                ActivateCatalogAsync(CardContentManifest value,
                    System.Threading.CancellationToken token) =>
                    throw new NotSupportedException();
            public void Dispose() { DisposeCallCount++; }
        }

        private sealed class NoopSpriteLoader : IAddressableSpriteLoader
        {
            public System.Threading.Tasks.Task<SpriteHandle> LoadAsync(
                string address) => throw new NotSupportedException();

            public void Release(SpriteHandle handle)
            {
            }
        }

        private sealed class EmptyVersionStore : IActiveContentStore
        {
            public ActiveContentVersion Load() => null;
            public void Save(ActiveContentVersion value) { }
            public void Clear() { }
        }

        private sealed class EmptyManifestStore : IActiveManifestStore
        {
            public CardContentManifest Load(RuntimePlatform platform) => null;
            public void Save(
                CardContentManifest value,
                RuntimePlatform platform) { }
            public void Clear() { }
        }

        private sealed class TestEnvironment : IRuntimeEnvironment
        {
            public RuntimePlatform Platform => RuntimePlatform.WindowsPlayer;
            public bool IsCarrierDataNetwork => false;
            public Uri GetManifestUri() => new Uri("https://example.invalid/manifest.json");
            public bool TryGetAvailableBytes(out long bytes)
            {
                bytes = long.MaxValue;
                return true;
            }
        }
    }
}
