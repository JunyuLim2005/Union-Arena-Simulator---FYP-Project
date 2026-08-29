# Task 1 report: component-bound public zone previews

## Implementation

- Added serialized `playerDeck` and `opponentDeck` roots.
- Reconciled decks as one opaque, non-interactive card back per non-empty deck.
- Reconciled Outside and Removed zones as only their snapshot's final card.
- Added parent-relative preview placement, first-sibling ordering, stretched `RectTransform` support, and disabled preview raycasts.
- Kept ordinary Hand/Life/field reconciliation intact and restored a recycled preview's `CanvasGroup` interaction when it returns to a normal zone.
- Included both deck roots when retiring legacy visuals.

## Changed files

- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

## TDD evidence

### RED

Command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack;FYP.UA.Networking.Tests.UABattlePresenterTests.TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks' -testResults 'TestResults-ZoneTopPreview-Red.xml' -logFile 'Logs/zone-top-preview-red.log'
```

Result: 2/2 failed as expected. Both tests failed at fixture binding with `Missing field playerDeck`, proving the new behavior was absent.

### GREEN

Command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack;FYP.UA.Networking.Tests.UABattlePresenterTests.TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks' -testResults 'TestResults-ZoneTopPreview-Green.xml' -logFile 'Logs/zone-top-preview-green.log'
```

Result: 2/2 passed, 0 failed.

## Full presenter regression

Command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests' -testResults 'TestResults-ZoneTopPreview-Presenter.xml' -logFile 'Logs/zone-top-preview-presenter.log'
```

Result: 41/43 passed; 2 failed because Addressables cannot resolve the unrelated key `images/UA44BT_EVA-1-084C`:

- `AuthoritativeSelectionCandidateHoverUpdatesMainDetailPanel`
- `CachedPresenterAddressDoesNotBlockBinderReenableRecovery`

## Self-review

- Only the two requested implementation/test files are staged for the Task 1 commit.
- Deck previews use one side-keyed generic back and `ApplyIdentity(..., null)`.
- Outside/Removed use `LastOrDefault()` and never use fixed screen coordinates.
- Preview visuals are direct children of the supplied component root, precede Label/Count via `SetAsFirstSibling()`, and do not block raycasts.
- Non-preview reconciliation restores any existing preview `CanvasGroup` to raycast/interactable.
- The out-of-scope `Assets/AddressableAssetsData/link.xml` and `.meta` deletions were restored exactly to baseline; the user's NotoSans font modification was not modified.

## Concerns

The focused Task 1 tests pass. The full presenter suite has two environment/content failures due the missing Addressables key above; no non-Task-1 source/configuration changes were made to address them.

## Review fix: preview-to-normal RectTransform restoration

### Implementation

- Cached each RectTransform visual's most recent normal geometry (anchors, pivot, and offsets) before it enters preview mode.
- Restored that geometry only when a previously previewed visual returns to ordinary reconciliation, after the normal parent is selected.
- Cleared the preview/geometry caches when changing matches.
- Extended the deck test to verify the Front/Back face state and non-interactive CanvasGroup state.

### RED

Command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack;FYP.UA.Networking.Tests.UABattlePresenterTests.TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks;FYP.UA.Networking.Tests.UABattlePresenterTests.PreviewGeometryIsRestoredWhenCardReturnsToNormalZones' -testResults 'TestResults-ZoneTopPreview-Geometry-Red.xml' -logFile 'Logs/zone-top-preview-geometry-red.log'
```

Result: 2/3 passed, 1/3 failed as expected. `PreviewGeometryIsRestoredWhenCardReturnsToNormalZones` expected the prefab anchor minimum `(0.20, 0.30)` after moving Outside → FrontLine but got `(0.00, 0.00)`.

### GREEN

Command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack;FYP.UA.Networking.Tests.UABattlePresenterTests.TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks;FYP.UA.Networking.Tests.UABattlePresenterTests.PreviewGeometryIsRestoredWhenCardReturnsToNormalZones' -testResults 'TestResults-ZoneTopPreview-Geometry-Green.xml' -logFile 'Logs/zone-top-preview-geometry-green.log'
```

Result: 3/3 passed, 0 failed. The regression test covers Outside → non-layout FrontLine (anchor, offset, and size restoration) and then normal layout-controlled Hand parenting.

### Full presenter regression after review fix

Command:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests' -testResults 'TestResults-ZoneTopPreview-Geometry-Presenter.xml' -logFile 'Logs/zone-top-preview-geometry-presenter.log'
```

Result: 42/44 passed; the only failures remain `AuthoritativeSelectionCandidateHoverUpdatesMainDetailPanel` and `CachedPresenterAddressDoesNotBlockBinderReenableRecovery`, both due the known missing Addressables key `images/UA44BT_EVA-1-084C`.

### Review self-check

- Geometry is captured only when a visual first enters preview, so a persistent preview does not overwrite its normal state.
- Geometry is restored only when that preview visual re-enters normal reconciliation, preserving normal-to-normal layout-controlled placement.
- The deck front/back and CanvasGroup requirements have direct assertions.
- Unity's range-external `link.xml` deletions were restored to baseline after testing; no scene, builder, ProjectSettings, font, or card files were modified.
