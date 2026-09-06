# Task 3 report: read-only under-card viewer with viewer privacy

## Implementation

- `UABattlePresenter` builds the under-card viewer list from raid layers and
  face-down attachments, excludes the current top-card instance, and includes
  a layer only when its definition is directly present in the snapshot or its
  opaque back token already has an authoritative `identityCache` mapping.
- Clicking `Inspect Under Cards` locates the existing
  `UACardSelectionModalUI` within the presenter's Canvas and opens its
  read-only `OpenDefinitionViewer` with the stable key
  `under-card:<instanceId>` and title `卡下列表`.
- The presenter assembly cannot directly reference the modal's
  `Assembly-CSharp` type, so the existing public viewer API is resolved and
  invoked by runtime type. No DTO, state, rules, scene, prefab, or modal files
  changed.
- Added the requested PlayMode tests covering public raid/base disclosure,
  local attachment disclosure, opaque opponent-attachment suppression,
  duplicate-top exclusion, and no viewer action for an opaque attachment alone.

## Test commands and results

`Tools/RunUnityTests.ps1` has no `-TestFilter` parameter, so focused checks
used Unity's native `-testFilter` option with elevated shared-cache access.

RED:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task3-PlayMode-RED.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task3-PlayMode-RED.log'
```

Result: failed 1/1 as expected with the empty `OpenUnderCards` seam: expected
`DEF/BASE`, `DEF/PRIVATE`; viewer contained zero IDs.

Focused GREEN:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task3-PlayMode-GREEN-Viewer.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task3-PlayMode-GREEN-Viewer.log'
```

Result: passed 1/1, failed 0.

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task3-PlayMode-GREEN-Hidden.xml' -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.OpponentHiddenAttachmentAloneDoesNotOfferViewer' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task3-PlayMode-GREEN-Hidden.log'
```

Result: passed 1/1, failed 0.

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform EditMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task3-EditMode-Privacy.xml' -assemblyNames 'FYP.UA.MatchCore.Tests' -testFilter 'FYP.UA.MatchCore.Tests.PlayerSnapshotPrivacyTests.RaidLayersStayPublicWhileAttachmentsAreOwnerPrivate' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task3-EditMode-Privacy.log'
```

Result: passed 1/1, failed 0.

Full affected PlayMode assembly:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -testResults 'C:\Users\Inori\Unity\FYP\TestResults-Task3-PlayMode-FULL.xml' -assemblyNames 'FYP.UA.Networking.Tests' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-Task3-PlayMode-FULL.log'
```

Result: passed 311/311, failed 0, skipped 0. `git diff --check` passed.

## Files changed

- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

## Self-review

- The viewer has no mutation callback and uses the existing modal's
  non-interactive definition-viewer mode.
- Direct snapshot identities take precedence; cached identities are used only
  for an already-authoritatively-revealed back token.
- Opaque tokens without a cache entry do not contribute an ID or expose a
  viewer action.
- The top card's own layer is excluded by instance ID, preventing duplicate
  display.
- The modal lookup is limited to the presenter's Canvas; absent modal/type is a
  safe no-op.

## Concerns

- The initial default-sandbox Unity processes stalled before producing output.
  Elevated shared-cache execution resolved this; the stale test processes were
  stopped after confirmation from the parent task owner.
- Generated test result XML/logs, this report, and pre-existing unrelated
  workspace changes remain unstaged.
