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

