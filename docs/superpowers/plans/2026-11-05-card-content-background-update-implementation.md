# Card Content Background Update Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep the card-content update operation running while the player is unfocused, then restore the player's prior background-running behavior before gameplay.

**Architecture:** `CardContentBootstrapper.RunAsync` owns a temporary `Application.runInBackground` override for exactly one serialized update generation. The existing `finally` block restores the captured value, so success, failure, cancellation, and retry replacement share one cleanup path.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit, Unity Test Framework PlayMode tests

## Global Constraints

- Enable background execution only while manifest checking, bundle downloading, validation, or catalog activation is active.
- Restore the exact previous `Application.runInBackground` value when the operation ends.
- Do not change the project-wide Player setting.
- Do not alter normal menu, match, or animation behavior after the update operation returns.
- Preserve all unrelated dirty working-tree files.

---

### Task 1: Scope Background Execution to the Card-Content Operation

**Files:**
- Modify: `Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs:64-91`

**Interfaces:**
- Consumes: `CardContentBootstrapper.ConfigureForTests(CardContentCoordinator, Func<IOperationCancellation>, ICardContentBackend)` and `CardContentBootstrapper.CurrentOperation`
- Produces: `CardContentBootstrapper.RunAsync(int, IOperationCancellation)` temporarily sets `Application.runInBackground` and always restores its captured value

- [ ] **Step 1: Write the failing PlayMode regression test**

Replace the expression-bodied setup and teardown in `CardContentRuntimeOwnerTests` with state-preserving methods:

```csharp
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
```

Add this test beside the existing bootstrapper lifetime test:

```csharp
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
```

Extend the existing `TrackingBackend` fake so the test can hold manifest checking open:

```csharp
private readonly TaskCompletionSource<
    CardContentBackendResult<CardContentManifest>> manifestCompletion =
    new TaskCompletionSource<CardContentBackendResult<CardContentManifest>>();

public int FetchManifestCallCount { get; private set; }

public Task<CardContentBackendResult<CardContentManifest>>
    FetchManifestAsync(Uri value, CancellationToken token)
{
    FetchManifestCallCount++;
    return manifestCompletion.Task;
}

public void CompleteManifest(
    CardContentBackendResult<CardContentManifest> result)
{
    manifestCompletion.SetResult(result);
}
```

Add `using System.Threading;` and `using System.Threading.Tasks;` at the top of
the test file for the new fake members. Existing fully qualified method
signatures do not need to change.

- [ ] **Step 2: Run the focused test and verify the regression is red**

Run:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath (Resolve-Path '.').Path `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent.Tests.PlayMode.CardContentRuntimeOwnerTests.Bootstrapper_enables_background_execution_only_while_update_runs' `
  -testResults 'TestResults-CardContent-Background-Red.xml' `
  -logFile 'Logs/CardContent-Background-Red.log'
```

Expected: FAIL because `Application.runInBackground` remains `false` while the manifest task is pending.

- [ ] **Step 3: Implement the minimal scoped override**

At the start of `CardContentBootstrapper.RunAsync`, capture and enable background execution, then restore it first in the existing `finally` block:

```csharp
private async Task RunAsync(int generation, IOperationCancellation source)
{
    bool previousRunInBackground = Application.runInBackground;
    Application.runInBackground = true;
    try
    {
        CardContentResult result = await GetCoordinator().EnsureReadyAsync(
            new CardContentRequest { MobileDataConfirmed = mobileDataConfirmed },
            new UnityProgress(progressChanged, () => generation == activeGeneration && !destroyed && !source.IsCancellationRequested),
            source.Token);
        if (generation == activeGeneration && !destroyed && !source.IsCancellationRequested)
        {
            if (result.State == CardContentState.AwaitingMobileConsent) awaitingMobileConsentGeneration = generation;
            completed.Invoke(result);
        }
    }
    catch (Exception exception)
    {
        if (generation == activeGeneration && !destroyed && !source.IsCancellationRequested)
        {
            completed.Invoke(new CardContentResult(CardContentState.RetryableFailure, errorMessage: exception.Message));
        }
    }
    finally
    {
        Application.runInBackground = previousRunInBackground;
        source.Dispose();
        if (source == operationCancellation) operationCancellation = null;
    }
}
```

- [ ] **Step 4: Run the focused test and verify it is green**

Run the command from Step 2 with result and log names changed from `Red` to `Green`.

Expected: PASS; the test observes `true` while the operation is pending and `false` after completion.

- [ ] **Step 5: Run the CardContent PlayMode regression suite**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' `
  -Platform PlayMode `
  -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: the new test passes. If the two existing `CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce` scene-name baseline failures remain, record them separately; no new failure may be introduced.

- [ ] **Step 6: Verify scope and commit**

Run:

```powershell
git diff --check -- `
  Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs `
  Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs
git diff -- `
  Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs `
  Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs
```

Expected: only the temporary background override and its regression test appear.

Commit only these two files:

```powershell
git add -- `
  Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs `
  Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs
git commit -m "fix: keep card content updates running in background"
```
