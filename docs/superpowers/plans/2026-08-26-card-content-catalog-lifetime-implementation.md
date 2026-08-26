# Card Content Catalog Lifetime Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep the activated remote Addressables card-art catalog available after the download scene is destroyed, without changing UI components or the existing four-scene build.

**Architecture:** A dynamically-created non-UI `CardContentRuntimeOwner` owns the runtime backend and coordinator on a dedicated `DontDestroyOnLoad` GameObject. `CardContentBootstrapper` borrows that coordinator but continues to own only explicitly injected test backends, so changing scenes no longer removes the active catalog locator while application shutdown still disposes it.

**Tech Stack:** Unity 6000.3.9f1, C#/.NET, Addressables, Unity Test Framework (NUnit EditMode and PlayMode), Windows Player.

## Global Constraints

- Work only in `C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl` on `codex/remote-card-art`.
- Keep exactly the existing four scenes in their existing order: Card Content Bootstrap, UA Network Bootstrap, UA Battle Zone, UA Deck Builder Scene.
- Do not create, delete, move, rebuild, resave, or modify any `.unity` scene or `.unity.meta` file.
- Do not modify any UI Component, card `Image`, hover behavior, Presenter, `CardDownloadView`, or Battle UI code.
- Do not clear or force a re-download of `D:\FYP\Cards`; the installed `cards-v2026.08.24.1` cache is verification evidence.
- Do not weaken `AddressablesCardContentBackend.Dispose()`: application shutdown and catalog replacement must still release handles and remove locators.
- Preserve the existing `ConfigureForTests(..., ownedBackend)` behavior: a backend explicitly owned by a test Bootstrapper is disposed exactly once.
- Do not stage unrelated dirty Addressables, font, Build Settings, test XML, handoff, README, online-photo, or scene changes.

---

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

### Task 2: Transfer runtime ownership out of CardContentBootstrapper

**Files:**
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs`
- Modify: `Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs`
- Verify: `Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`

**Interfaces:**
- Consumes: `CardContentRuntimeOwner.GetOrCreate().Coordinator` from Task 1.
- Produces: runtime Bootstrapper borrows the persistent coordinator; test-injected `ownedBackend` remains Bootstrapper-owned.

- [ ] **Step 1: Add a failing Bootstrapper ownership behavior test**

Add to `CardContentRuntimeOwnerTests`:

```csharp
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
```

Keep the existing EditMode overlap test assertion `backend.DisposeCallCount == 1`; it separately protects explicit test ownership.

- [ ] **Step 2: Run the focused EditMode test and verify RED**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent.Tests.PlayMode.CardContentRuntimeOwnerTests' `
  -testResults 'TestResults-BootstrapOwnership-Red.xml' `
  -logFile 'Logs/bootstrap-ownership-red.log'
```

Expected: the new behavior test fails because Bootstrapper returns a separately-created coordinator instead of the persistent Owner coordinator.

- [ ] **Step 3: Make Bootstrapper borrow the runtime coordinator**

In `CardContentBootstrapper.cs`:

```csharp
private ICardContentBackend ownedBackend;

private CardContentCoordinator CreateRuntimeCoordinator()
{
    return CardContentRuntimeOwner.GetOrCreate().Coordinator;
}
```

In `ConfigureForTests`, retain explicit ownership:

```csharp
ownedBackend = ownedBackendForTests;
```

Use an unambiguous parameter name such as `ownedBackendForTests`. In `OnDestroy`, replace `backend?.Dispose()` with:

```csharp
ownedBackend?.Dispose();
ownedBackend = null;
```

Remove the old runtime path/storage/backend construction from Bootstrapper. Do not change events, retry behavior, `CardDownloadView`, or any UI code.

- [ ] **Step 4: Run focused EditMode and PlayMode tests**

Run the Step 2 command with `TestResults-BootstrapOwnership-Green.xml` and `Logs/bootstrap-ownership-green.log`, then run Task 1 Step 3 with `TestResults-CatalogOwner-AfterBootstrap.xml` and `Logs/catalog-owner-after-bootstrap.log`.

Expected: both suites pass; explicit test backend disposal remains exactly once.

- [ ] **Step 5: Commit Task 2 only**

```powershell
git add -- `
  Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs `
  Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs
git commit -m "fix: keep activated card catalog after bootstrap scene"
```

### Task 3: Prove the real catalog, four-scene contract, and Player behavior

**Files:**
- Modify: `Assets/CardContent/Tests/PlayMode/PublicCardContentCatalogIntegrationTests.cs`
- Verify only: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Verify only: `ProjectSettings/EditorBuildSettings.asset`
- Verify only: `Assets/Scenes/UA/*.unity`
- Update after fresh evidence: `online_photo.md`

**Interfaces:**
- Consumes: the persistent owner and installed public Windows catalog.
- Produces: an opt-in regression proving the exact EVA key is a `Sprite`, plus final Player evidence.

- [ ] **Step 1: Strengthen the public catalog fixture for the exact failing key**

Add the constant and assertion to `PublicCardContentCatalogIntegrationTests`:

```csharp
private const string RegressionAddress =
    "images/UA44BT_EVA-1-084C";

IList<IResourceLocation> locations;
Assert.That(
    locator.Locate(RegressionAddress, typeof(Sprite), out locations),
    Is.True,
    RegressionAddress + " is not a Sprite location in the public catalog.");
Assert.That(locations, Is.Not.Null.And.Not.Empty);
```

Place it after the downloaded file catalog has loaded successfully. This distinguishes an invalid published catalog from a locator removed during scene transition.

- [ ] **Step 2: Download fresh anonymous catalog fixtures and run the public integration test**

```powershell
$fixtureRoot = Join-Path $env:TEMP 'FYP-CardCatalog-Lifetime-Fixture'
New-Item -ItemType Directory -Force -Path $fixtureRoot | Out-Null
Invoke-WebRequest `
  'https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/catalog-windows.json' `
  -OutFile (Join-Path $fixtureRoot 'catalog-windows.json')
Invoke-WebRequest `
  'https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-windows.json' `
  -OutFile (Join-Path $fixtureRoot 'content-manifest-windows.json')
$env:FYP_CARD_CONTENT_PUBLIC_WINDOWS_CATALOG =
  Join-Path $fixtureRoot 'catalog-windows.json'
$env:FYP_CARD_CONTENT_PUBLIC_WINDOWS_MANIFEST =
  Join-Path $fixtureRoot 'content-manifest-windows.json'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent.Tests.PlayMode.PublicCardContentCatalogIntegrationTests' `
  -testResults 'TestResults-PublicCatalog-Lifetime.xml' `
  -logFile 'Logs/public-catalog-lifetime.log'
```

Expected: both public catalog tests pass and the log names `images/UA44BT_EVA-1-084C` as a Sprite location.

- [ ] **Step 3: Run Card Content regression suites**

Run all `FYP.CardContent.EditModeTests` and `FYP.CardContent.PlayModeTests` into fresh result/log files.

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform EditMode `
  -testFilter 'FYP.CardContent' `
  -testResults 'TestResults-CatalogLifetime-EditMode.xml' `
  -logFile 'Logs/catalog-lifetime-editmode.log'

& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent' `
  -testResults 'TestResults-CatalogLifetime-PlayMode.xml' `
  -logFile 'Logs/catalog-lifetime-playmode.log'
```

Expected: zero failures. Opt-in tests may be ignored only when their documented environment variables are absent; Step 2 supplies them and therefore must pass there.

- [ ] **Step 4: Verify the four-scene contract against the pre-task baseline**

```powershell
$baseline = Get-Content -Raw `
  '.superpowers/sdd/catalog-lifetime-scene-baseline.json' |
  ConvertFrom-Json
$current = foreach ($entry in $baseline.Files) {
  $exists = Test-Path -LiteralPath $entry.Path -PathType Leaf
  [pscustomobject]@{
    Path = $entry.Path
    Exists = $exists
    Sha256 = if ($exists) {
      (Get-FileHash -LiteralPath $entry.Path -Algorithm SHA256).Hash
    } else { $null }
  }
}
$currentJson = $current | ConvertTo-Json -Depth 4
$expectedJson = $baseline.Files | ConvertTo-Json -Depth 4
if ($currentJson -cne $expectedJson) {
  throw 'A scene or EditorBuildSettings file changed after the implementation baseline.'
}

git diff --check -- `
  Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs `
  Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs `
  Assets/CardContent/Tests
```

Expected: every tracked baseline path has the exact same existence state and SHA-256 as before Task 1. This preserves pre-existing user scene dirt without mistaking it for this task. `CardContentBuildSceneOrder.Paths` remains exactly four entries in the existing order.

- [ ] **Step 5: Build a Windows Player without rebuilding scenes**

Use the existing verifier only; do not invoke any Scene Builder method:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -executeMethod FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows `
  -logFile 'Logs/catalog-lifetime-windows-build.log'
```

Expected: exit code 0; Player contains none of the remote source PNG or remote bundles.

- [ ] **Step 6: Verify the existing installed cache in the real Player**

Back up only the current log, launch the newly built Player beside a copy or reuse the verified build directory while preserving `D:\FYP\Cards`, enter the Battle Scene, and inspect:

```powershell
rg -n "InvalidKeyException|No Location found for Key=images/|Failed to load card art" `
  "$env:USERPROFILE\AppData\LocalLow\DefaultCompany\FYP\Player.log"
```

Expected: no matches for the target EVA addresses; visible hand and field cards show their front art. Confirm `D:\FYP\Cards\active-version.json` remains `cards-v2026.08.24.1` and cache size does not reset to zero.

- [ ] **Step 7: Update handoff evidence and commit Task 3**

Append the root cause, commits, exact test totals, Player log result, four-scene invariant, and explicit “no UI/scene files changed” statement to `online_photo.md`. Do not stage unrelated earlier content in that file unless the complete file is intentionally part of this handoff commit.

```powershell
git add -- `
  Assets/CardContent/Tests/PlayMode/PublicCardContentCatalogIntegrationTests.cs `
  Assets/CardContent/Tests/PlayMode/PublicCardContentCatalogIntegrationTests.cs.meta
git commit -m "test: cover card catalog lifetime regression"
```

If the test file already has a tracked `.meta`, do not stage a nonexistent new meta. Keep `online_photo.md` uncommitted when it contains earlier protected user changes.

- [ ] **Step 8: Final scope audit**

```powershell
git diff --name-only 1cffdadc..HEAD
git status --short
git log --oneline 1cffdadc..HEAD
```

Expected committed scope: runtime owner, Bootstrapper ownership change, focused tests, and their Unity metas only. No `.unity`, UI component, Build Settings, crawler, publisher, Addressables group, font, XML, or generated build artifact is committed.
