### Task 1: Add the application-lifetime Card Content owner

**Files:**
- Create: `Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs`
- Create by Unity import: `Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs.meta`
- Modify: `Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs`
- Create: `Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs`
- Create by Unity import: `Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs.meta`

**Interfaces:**
- Consumes: `CardContentPaths.Resolve(RuntimePlatform, string, string)`, `CardContentStorageInitializer.Initialize(CardContentPaths)`, `AddressablesCardContentBackend`, and `CardContentCoordinator`.
- Produces: `internal static CardContentRuntimeOwner GetOrCreate(Func<CardContentRuntimeDependencies> factory = null)`, `internal CardContentCoordinator Coordinator`, and `internal sealed CardContentRuntimeDependencies`.

- [ ] **Step 1: Make the existing fake backend observable**

Add a counter to `FakeCardContentBackend` and increment it in `Dispose()`:

```csharp
public int DisposeCallCount { get; private set; }

public void Dispose()
{
    DisposeCallCount++;
}
```

- [ ] **Step 2: Write the failing owner lifetime tests**

Create `CardContentRuntimeOwnerTests.cs` with these tests and local store/environment stubs:

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class CardContentRuntimeOwnerTests
    {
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
            public int DisposeCallCount { get; private set; }
            public System.Threading.Tasks.Task<CardContentBackendResult>
                LoadActiveCatalogAsync(ActiveContentVersion value,
                    System.Threading.CancellationToken token) =>
                    throw new NotSupportedException();
            public System.Threading.Tasks.Task<CardContentBackendResult<CardContentManifest>>
                FetchManifestAsync(Uri value,
                    System.Threading.CancellationToken token) =>
                    throw new NotSupportedException();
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
```

- [ ] **Step 3: Run the new PlayMode test and verify RED**

Run from the worktree after the interactive Unity Editor has released the project lock:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent.Tests.PlayMode.CardContentRuntimeOwnerTests' `
  -testResults 'TestResults-CatalogOwner-Red.xml' `
  -logFile 'Logs/catalog-owner-red.log'
```

Expected: FAIL to compile because `CardContentRuntimeOwner` and `CardContentRuntimeDependencies` do not exist.

- [ ] **Step 4: Implement the minimal non-UI owner**

Create `CardContentRuntimeOwner.cs`:

```csharp
using System;
using UnityEngine;

namespace FYP.CardContent
{
    internal sealed class CardContentRuntimeDependencies
    {
        internal CardContentRuntimeDependencies(
            ICardContentBackend backend,
            CardContentCoordinator coordinator)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Coordinator = coordinator ??
                throw new ArgumentNullException(nameof(coordinator));
        }

        internal ICardContentBackend Backend { get; }
        internal CardContentCoordinator Coordinator { get; }
    }

    internal sealed class CardContentRuntimeOwner : MonoBehaviour
    {
        private static CardContentRuntimeOwner instance;
        private ICardContentBackend backend;

        internal CardContentCoordinator Coordinator { get; private set; }

        internal static CardContentRuntimeOwner GetOrCreate(
            Func<CardContentRuntimeDependencies> factory = null)
        {
            if (instance != null)
                return instance;

            CardContentRuntimeDependencies dependencies =
                (factory ?? CreateRuntimeDependencies)();
            var host = new GameObject("Card Content Runtime Owner");
            try
            {
                CardContentRuntimeOwner owner =
                    host.AddComponent<CardContentRuntimeOwner>();
                owner.backend = dependencies.Backend;
                owner.Coordinator = dependencies.Coordinator;
                instance = owner;
                DontDestroyOnLoad(host);
                return owner;
            }
            catch
            {
                dependencies.Backend.Dispose();
                Destroy(host);
                throw;
            }
        }

        private static CardContentRuntimeDependencies
            CreateRuntimeDependencies()
        {
            CardContentPaths paths = CardContentPaths.Resolve(
                Application.platform,
                Application.dataPath,
                Application.persistentDataPath);
            new CardContentStorageInitializer().Initialize(paths);

            var backend = new AddressablesCardContentBackend(
                paths.StagingPath,
                UnityRuntimeEnvironment.NormalizePlatform(
                    Application.platform),
                new AddressablesCatalogLoader(),
                null,
                new ActiveCatalogArtifactStore(paths.CatalogsPath),
                new UnityCatalogBytesDownloader());
            try
            {
                var coordinator = new CardContentCoordinator(
                    backend,
                    new ActiveContentStore(paths.ActiveVersionPath),
                    new ActiveManifestStore(paths.ActiveManifestPath),
                    new UnityRuntimeEnvironment(paths.RootPath));
                return new CardContentRuntimeDependencies(
                    backend, coordinator);
            }
            catch
            {
                backend.Dispose();
                throw;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            backend?.Dispose();
            backend = null;
            Coordinator = null;
        }
    }
}
```

- [ ] **Step 5: Run the focused PlayMode test and verify GREEN**

Run the Step 3 command with output files `TestResults-CatalogOwner-Green.xml` and `Logs/catalog-owner-green.log`.

Expected: all `CardContentRuntimeOwnerTests` pass; no scene asset is created or modified.

- [ ] **Step 6: Commit Task 1 only**

```powershell
git add -- `
  Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs `
  Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs.meta `
  Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs `
  Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs `
  Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs.meta
git commit -m "feat: retain card content catalog across scenes"
```

