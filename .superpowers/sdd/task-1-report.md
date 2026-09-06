# Task 1 report: RAID and face-down attachment geometry

## Implementation

- Added `RaidBodyStaysUprightAndBehindRestedTopForBothViews` to
  `Assets/Tests/PlayMode/UABattlePresenterTests.cs`.
- Added a shared `UnderCardOffset` of `20f` and threaded depth from
  `RaidLayers` into `Attachments` in `UABattlePresenter.ReconcileCard`.
- `ReconcileLayers` now resets group geometry, counter-rotates the group by
  the host rotation, places every layer at a negative Y depth, resets reused
  layer rotation/scale, and keeps layer interaction disabled for normal RAID
  and attachment visuals.
- Added `ApplyLayerIdentity` so a layer uses its public definition or a
  previously revealed back-token identity, and binds hover detail to that
  final visible definition.
- Preview reuse restores saved `RectTransform` geometry before the layer is
  parented and positioned, so the final under-card placement is not overwritten.
  Every under-card layer, including a reused preview, finishes with interaction
  disabled.

## Test commands and results

The repository `Tools/RunUnityTests.ps1` does not declare the brief's
`-TestFilter` parameter, so the focused evidence used Unity's native
`-testFilter` argument. The Unity runner also required elevated access to its
shared AppData cache.

RED (temporary pre-fix presenter implementation):

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-PlayMode-RED.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.RaidBodyStaysUprightAndBehindRestedTopForBothViews' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-PlayMode-RED.log'
```

Result: failed 1/1 as expected. The first geometry assertion reported
`Expected: 0.0f +/- 0.100000001f; But was: 90.0f`.

Focused GREEN:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-PlayMode-GREEN-Focused-2.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.RaidBodyStaysUprightAndBehindRestedTopForBothViews' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-PlayMode-GREEN-Focused-2.log'
```

Result: passed 1/1, failed 0, Unity exit code 0.

Existing layer-reuse regression check:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-PlayMode-REUSE.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PreviewVisualIsRestoredBeforeReuseAsRaidLayer' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-PlayMode-REUSE.log'
```

Result: passed 1/1, failed 0.

Full affected assembly:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-PlayMode-FULL-2.xml' -assemblyNames 'FYP.UA.Networking.Tests' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-PlayMode-FULL-2.log'
```

Result: passed 307/307, failed 0, skipped 0.

`dotnet build FYP.UA.Networking.Tests.csproj --no-restore --nologo` was also
attempted, but the environment denied access to
`C:\Users\Inori\AppData\Local\Microsoft SDKs`; Unity compilation and the
PlayMode runs succeeded.

## Files changed

- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

## Self-review

- RAID layers and attachments share one monotonic depth sequence, so
  attachments cannot overlap RAID layers.
- Groups are first siblings and therefore render behind the host card face.
- The group inverse rotation cancels a rested host's 90-degree rotation in
  both local and opponent zones.
- Reconciliation still uses the existing safe visual keys, preserving visual
  instance reuse; preview-reused layers retain the required negative-Y stack
  placement and non-interactive state.
- Layer identity remains privacy-safe: only an authoritative definition or a
  previously cached reveal can bind face art/details.
- No scene or prefab files were edited.

## Concerns

- The task brief's wrapper command includes an unsupported `-TestFilter`
  parameter; native Unity filtering was used instead.
- Unity test output files and unrelated editor-generated changes remain
  unstaged in the workspace.

## Review follow-up

The review-specific test update replaced the old preview offset/interactivity
expectations with the required final layer contract: `localPosition.y == -20f`
for the first RAID layer and both `CanvasGroup.blocksRaycasts` and
`CanvasGroup.interactable` are false.

RED against the reviewed implementation before the production fix:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-Review-RED.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PreviewVisualIsRestoredBeforeReuseAsRaidLayer' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-Review-RED.log'
```

Result: failed 1/1 as expected: `Expected: -20.0f +/- 0.100000001f; But was:
155.0f`.

Focused GREEN after the production fix:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-Review-GREEN-Reuse.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PreviewVisualIsRestoredBeforeReuseAsRaidLayer' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-Review-GREEN-Reuse.log'
```

Result: passed 1/1, failed 0.

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-Review-GREEN-Raid.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.RaidBodyStaysUprightAndBehindRestedTopForBothViews' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-Review-GREEN-Raid.log'
```

Result: passed 1/1, failed 0.

Final affected assembly:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task1-Review-FULL.xml' -assemblyNames 'FYP.UA.Networking.Tests' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task1-Review-FULL.log'
```

Result: passed 307/307, failed 0, skipped 0.
