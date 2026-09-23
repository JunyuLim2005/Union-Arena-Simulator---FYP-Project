# Task 6 report: Main menu scene navigation

STATUS: IMPLEMENTED WITH TWO PRE-EXISTING EDITMODE FAILURES OUTSIDE TASK 6

COMMIT: `0b652f7b382e0830aa6602587f59ed032f6b76e1`

## Scope override

The user explicitly changed the Bootstrap source rule during implementation:

- `Assets/Scenes/UA/Card Content Download Bootstrap.unity` is restored from
  `main` and retained as an untouched comparison scene.
- `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity` is the new
  editable copy and build-index-0 runtime scene.
- `CardContentBootstrapSceneBuilder` creates the UI Link asset through
  `AssetDatabase.CopyAsset` when absent, then opens and patches only that
  copy. Its idempotency validation and its EditMode regression test compare
  the original scene bytes before and after two builds.

Evidence: `main` commit `4052de7b9d52f6770de4f6a7bb1c4efe50c29359` has
comparison blob `b215f754de9738b30c7a7758b167d2e763a70bd2`; after the
CopyAsset-backed EditMode and PlayMode runs, `git diff --quiet --
'Assets/Scenes/UA/Card Content Download Bootstrap.unity'` succeeded.

## RED evidence

Before production code, the required EditMode and focused Networking PlayMode
runners both stopped in script compilation with the expected absent-controller
failure:

```
Assets\Script\Editor\Tests\UAMainMenuSceneBuilderTests.cs(119,34):
error CS0246: The type or namespace name 'UAMainMenuUI' could not be found
```

Logs:

- `Logs/UnityTests-EditMode-20260922T084904016Z.log`
- `Logs/UnityTests-PlayMode-20260922T084945398Z.log`

## GREEN evidence

Commands run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

- Focused Networking PlayMode: 387 total, 387 passed, 0 failed. Log:
  `Logs/UnityTests-PlayMode-20260922T090808114Z.log`.
- Full EditMode: 715 total, 713 passed, 2 failed. The Main-menu/UI-Link tests
  and the Network builder's own idempotency test passed. Log:
  `Logs/UnityTests-EditMode-20260922T090637071Z.log`.
- The standalone Network builder command first returned without dispatching
  its method because Unity was compiling/reloading assemblies; explicit logs
  showed Unity exiting before project method dispatch. The same
  `UANetworkSceneBuilder.BuildTwiceAndValidate` method executed successfully
  in the EditMode test suite. The standalone runner could not be confirmed
  independently due to Unity exiting with code 1 before dispatch.

The two EditMode failures are unrelated pre-existing workspace problems:

1. `ProductionEva094And100EventsInvokeTheirTypedHandlers` throws a
   `NullReferenceException` in `UACardCatalogAdapterIntegrationTests.cs:317`.
2. `CurrentProjectPassesEveryCollectedInvariant` reports the dirty Battle
   Zone scene has zero `UABattleRelativeLayout` components.

## Changed files

- `Assets/Script/UI/UAMainMenuUI.cs`
- `Assets/Script/UI/UASceneBackButton.cs`
- `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- `Assets/Scenes/UA/UA Main Menu.unity` and `.meta`
- `Assets/Scenes/UA/UA Deck Builder Scene.unity`
- `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity` and `.meta`
- `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- navigation/build-order/verifier tests and `ProjectSettings/EditorBuildSettings.asset`

The comparison scene and generated `TestResults-*.xml` are intentionally
unstaged.

## Self-review and concerns

- Main menu uses only existing Unity UI/TMP patterns, sentence-case English
  text, injected navigation/quit delegates, and no dependencies.
- Both Network lobby and Deck builder Back targets resolve to `UA Main Menu`.
- The full EditMode suite cannot be reported fully green until the two
  unrelated dirty-workspace failures above are addressed.

## Controller standalone builder verification

After compilation stabilized, the controller reran the exact required method
with Unity 6000.3.9f1, a waited hidden process, and an explicit workspace log:

```powershell
Unity.exe -batchmode -nographics -projectPath <workspace> `
  -executeMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate `
  -quit -logFile Logs/Task6-BuildTwiceAndValidate.log
```

- Unity process exit code: `0`.
- `Logs/Task6-BuildTwiceAndValidate.log` records two calls to
  `UANetworkSceneBuilder.Build`, followed by `Exiting batchmode successfully`
  and return code 0.
- The comparison `Card Content Download Bootstrap.unity` remains byte-identical
  to `main`; it is not a builder target or a committed Task 6 change.
