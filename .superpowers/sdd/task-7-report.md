# Task 7 report: English UA runtime UI

STATUS: REVIEW GAPS FIXED IN `150829c9`; TWO PRE-EXISTING EDITMODE FAILURES REMAIN

COMMIT: `b61e8af6e382c801792443c9a289adced64e3c12` — `feat: convert UA runtime UI to English`

## RED evidence

- `Logs/UnityTests-EditMode-20260922T093146360Z.log` and `Logs/UnityTests-PlayMode-20260922T093227680Z.log` record the initial test compilation RED: the new audit test assembly lacked references to `FYP.CardContent.Editor` and TextMesh Pro.
- After fixing those test-assembly references, `Logs/UnityTests-EditMode-20260922T093343406Z.log` and `Logs/UnityTests-PlayMode-20260922T093503643Z.log` record test-run exit code 2 (failed) before production translation. Their result XML files were overwritten by later runs, so individual failed-case counts cannot be recovered from those logs. They are the behavior RED runs; the earlier compilation runs are not described as behavior RED.
- `Logs/UnityTests-EditMode-20260922T164345960Z.log` was a sandbox licensing failure and is not test evidence.

## Fresh verification

Commands run with the existing Unity 6000.3.9f1 license available:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

- Full EditMode: 739 total, 737 passed, 2 failed, 0 skipped. XML start `2026-09-22 23:53:24Z`; log `Logs/UnityTests-EditMode-20260922T235307306Z.log`. The English UI audit and exact effect-body binding tests passed. The two failures are the inherited catalog `NullReferenceException` at `UACardCatalogAdapterIntegrationTests.cs:317` and the protected Battle scene verifier expecting one `UABattleRelativeLayout` but finding zero.
- Networking PlayMode: 392 total, 392 passed, 0 failed. XML start `2026-09-22 23:54:49Z`; log `Logs/UnityTests-PlayMode-20260922T235431468Z.log`. This includes exact-copy checks for Mulligan, target, discard, top-deck split/order, Raid destination, Yes/No, field action, reconnect, and Japanese effect content under an English `Effect` heading.
- A waited standalone Unity invocation of `FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate` exited 0. `Logs/Task7-BuildTwiceAndValidate.log` records both builder calls and `Exiting batchmode successfully now!`.
- `git diff --quiet -- 'Assets/Scenes/UA/Card Content Download Bootstrap.unity'` exited 0; the original comparison scene remains untouched.

## Copy and scene audit

The five runtime scenes are the UI Link bootstrap, Main menu, Network bootstrap, Battle Zone, and Deck builder. Their serialized active/inactive `Text`, `TMP_Text`, `InputField`/`TMP_InputField` placeholders, and `TMP_Dropdown` options are scanned for Han, Hiragana, and Katakana. Fixed scene-owned sentence-case labels are asserted against their actual scenes. The Selection copy tests assert exact titles, descriptions/options, and button labels rather than only absence of CJK.

The brief's example hierarchy `Canvas/Big image section/Effect scroll/Viewport/Content/Effect body` does not exist in the current runtime scenes. The audit uses the two actual exact bound detail-body paths, with one-instance and serialized-field assertions:

- Battle: `Canvas/Root_Horizontal_Layout/Left_Detail_Panel/Scroll View/Viewport/Content/CardEffectText`, bound to `UABattleDetailPanel.effectText`.
- Deck builder: `Canvas/CardDetailPanel/Scroll View/Viewport/Content/CardEffectText`, bound to `UADeckBuilderUI.cardEffectText`.

No Selection panel or status path is exempt. The Battle detail source was converted from GBK to UTF-8 so its metadata and heading could be changed to English; both detail presenters still render official Japanese `fullEffect` under `[Effect]`. Official card IDs, names, parser tokens, and art were not translated.

## Protected Battle layout procedure

- Backup SHA256: `3EA3FD09C675F6D547B31141485542684BEE6621EAECB55AD1CC86982EC40D2D`.
- Patch SHA256: `6D73E28BF3DFDA669D4CA373A6993FEEBE2892F54BB74228F1E8B026A309BB74`.
- The original 10 layout modifications were reversed from the working Battle scene before staging. The staged Battle diff contained 12 insertions and 16 deletions, all translation/caption changes and zero `m_AnchoredPosition` modifications.
- After commit, the saved patch reapplied cleanly. The post-commit Battle diff is exactly 10 insertions and 10 deletions; its 20 removed/added `m_AnchoredPosition` lines compare equal to the saved patch (zero differences). `git diff --cached --quiet` exited 0. The layout changes remain unstaged and the backups remain intact.

## Files in commit

The commit contains exactly 23 Task 7 paths: five runtime scenes; Card Content view/builder; network owner, battle presenter/contracts/effect presenter/field menu, scene builder and its test; Battle action executor, detail panel, card modal, and phase UI; Deck builder UI; EditMode audit plus `.meta` and asmdef; and PlayMode presenter tests. It excludes the comparison scene, the protected layout patch, catalog JSON, font, `.plastic`, `.superpowers`, `FYP.slnx`, TestResults, Recovery, audits, and `tmp`.

## Catalog-data concern from the original Task 7 commit

The original commit still displayed Japanese Series and Traits dropdown names from official catalog metadata. The Important-review fix below resolves this concern through a display mapping that preserves the catalog filter tokens.

## Important-review fixes (2026-09-23)

Commit `150829c9` — `fix: close English UI audit gaps` closes the four Important findings. The original `b61e8af6` commit and protected scene layout remain intact.

### RED and GREEN

- Initial focused Networking PlayMode RED: `Logs/UnityTests-PlayMode-20260923T001426012Z.log`, 394 total, 391 passed, 3 failed. The failures were the missing Mulligan `Keep opening hand` option, raw Japanese dropdown labels, and status enum/step tokens.
- Focused MatchCore EditMode RED: `Logs/UnityTests-EditMode-20260923T001516541Z.log`, 426 total, 425 passed, 1 failed. The new scene-wide sentence-case assertion caught a multi-sentence false positive. The checker now examines each sentence separately and permits the explicit proper noun `Union Arena`.
- An additional Networking PlayMode RED at `Logs/UnityTests-PlayMode-20260923T002027820Z.log` (394 total, 393 passed, 1 failed) proved the raw trait filter had been matching substrings: selecting `念獣` also selected `念獣化`. It now compares slash-separated raw tokens exactly.
- Focused MatchCore EditMode GREEN: 426/426 in `Logs/UnityTests-EditMode-20260923T001800240Z.log` (result XML subsequently overwritten by the full run).
- Final Networking PlayMode GREEN: 394/394, 0 failed in `Logs/UnityTests-PlayMode-20260923T002447012Z.log`.
- Full EditMode: 742 total, 740 passed, 2 failed, 0 skipped in `Logs/UnityTests-EditMode-20260923T002241584Z.log`. Both failures are the same unrelated catalog `NullReferenceException` and protected Battle scene `UABattleRelativeLayout` verifier reported above. The scene-wide CJK and sentence-case audits passed.

### Display-alias design

The Series and Traits dropdowns now maintain separate raw-token lists indexed to their visible options. The display keeps useful ASCII words from official values (for example, `HUNTER HUNTER`) and otherwise derives deterministic labels from the associated CardId code and ordinal raw-token order (for example, `CGH series`, `CGH trait 01`), adding numeric suffixes on collisions. Selecting a label uses the exact original raw Series or slash-separated Trait token for filtering. Catalog JSON remains unchanged by this fix. The PlayMode test covers Japanese `念獣`, visually English aliases, and exact raw filtering.

### Protected files

Immediately before commit, `git diff --numstat HEAD -- 'Assets/Scenes/UA/UA Battle Zone.unity'` was `10\t10`; the staged paths were only the four fix source/test files and excluded the Battle scene. The original `Assets/Scenes/UA/Card Content Download Bootstrap.unity` comparison scene had an empty working diff. The report remains untracked and was not staged.

## Review-fix continuation (2026-09-23)

### Scoped changes

- `UAOptionSelectionModalUI` maps only `eva_085r_option_bp_1000` and `eva_085r_option_move_line` at the display boundary. It continues storing the original `currentOptions` list and passes through the original selected rule; raw rule IDs, display text, and actions remain unchanged.
- `UAEffectSessionPresenter` displays `Raid` for the existing `raid` token.
- `UARuleManager.GetPhaseDisplayText` now returns sentence-case names for every phase and the same `Draw phase` fallback.
- `UADeckBuilderUI` consistently uses `No saved decks` for the empty dropdown and all sentinel checks; real deck names are still compared as before.
- `UABattleZonePanelUI` displays `Removal area`.
- `SceneCopyIsSentenceCase` now checks each sentence's initial letter, ordinary all-caps words, and title-cased later words. It permits `Union Arena` and the explicit `IP`, `LAN`, `AP`, `BP`, `UA`, and `TCG` acronyms. Added coverage for the ordinary all-caps and lowercase-initial regressions and acceptance cases for the proper noun/acronyms.

### Test evidence

- Existing RED evidence before the interrupted implementation remains: MatchCore EditMode 428 total / 426 passed / 2 failed for injected `DRAW PHASE` and lowercase `deck builder` (`Logs/UnityTests-EditMode-20260923T004614318Z.log`); Networking PlayMode 398 total / 393 passed / 5 failed for sentence-case deck sentinel, Japanese option body, phase, removal title, and Raid label (`Logs/UnityTests-PlayMode-20260923T004707602Z.log`).
- The earlier phase fixture was corrected to call `UARuleManager.GetPhaseDisplayText`. I attempted a fresh filtered RED run and a filtered option GREEN run using Unity 6000.3.9f1. Both batch invocations stopped during licensing initialization before producing test XML. Logs in `%TEMP%` (`Task7-phase-red.log`, `Task7-option-green.log`) show `LicenseClient-Inori` IPC unavailable, 60-second initialization timeouts, and licensing-client relaunch attempts. No current-turn Unity test reached a test case.
- Consequently, there is no fresh GREEN result for these review fixes and no fresh full Networking PlayMode or EditMode count. The recorded prior full-suite results above are not evidence for the current fixes.

### Self-review and protected files

- `git diff --check` on the scoped source/test files is clean. No catalog/effect JSON, scene, font, FYP.slnx, TestResults XML, recovery file, `.plastic`, or audit file is staged.
- Battle Zone scene remains exactly 10 additions / 10 deletions, unstaged. `git diff --quiet HEAD -- 'Assets/Scenes/UA/Card Content Download Bootstrap.unity'` returned 0; the comparison scene has no working-tree diff.
- `UARuleManager.cs` contains legacy non-UTF-8 bytes. Its source was restored byte-for-byte from `HEAD`, then only the six ASCII phase string literals were changed while preserving all other source bytes.

### Commands and result

```powershell
# Phase RED fixture recapture (Unity stopped before test discovery due licensing)
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode `
  -assemblyNames FYP.UA.Networking.Tests `
  -testFilter FYP.UA.Networking.Tests.UABattlePresenterTests.LegacyPhaseDisplayShowsSentenceCaseForEveryPhaseAndFallback

# Focused GREEN attempt (Unity stopped before test discovery due licensing)
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode `
  -assemblyNames FYP.UA.Networking.Tests `
  -testFilter FYP.UA.Networking.Tests.UABattlePresenterTests.LegacyEffectOptionsShowEnglishWithoutChangingRuleIdentity
```

Both invocations produced no result XML; Unity logged licensing IPC timeouts. Commit `df318f82605678c0edc0e24e21083b2a1b4fefe7` contains exactly the seven scoped source/test files. Fresh Unity verification remains outstanding due the licensing failure.

### Controller verification after commit

The controller reran both complete affected suites against commit `df318f82`
outside the sandbox so the Unity Licensing Client could initialize:

- Networking PlayMode: 398 total / 398 passed / 0 failed / 0 skipped in
  `Logs/UnityTests-PlayMode-20260923T050254419Z.log`.
- Full EditMode: 750 total / 748 passed / 2 failed / 0 skipped in
  `Logs/UnityTests-EditMode-20260923T050403926Z.log`. The only failures are
  the same inherited `ProductionEva094And100EventsInvokeTheirTypedHandlers`
  catalog `NullReferenceException` at
  `UACardCatalogAdapterIntegrationTests.cs:317` and the protected-dirty
  `CurrentProjectPassesEveryCollectedInvariant` failure because the working
  Battle scene has no `UABattleRelativeLayout`. All new Task 7 review-fix and
  English UI audit tests passed.

Post-run checks still show the Battle scene at exactly 10 additions / 10
deletions and the preserved comparison Bootstrap scene byte-identical to
`main`.

## Re-review continuation (2026-09-23): deck sentinel identity and EditMode copy coverage

### RED and implementation

- Added `SavedDeckNamedLikeEmptyPlaceholderCanBeDeleted`, which uses an isolated `UADeckFileStore.FolderOverrideForTests`, saves a legal deck named exactly `No saved decks`, refreshes the actual dropdown, and invokes its delete action. The focused RED run failed at the file-exists assertion because the dropdown action returned early for the matching display text: 1 total / 0 passed / 1 failed, `%TEMP%\Task7-deck-sentinel-red.log`.
- The existing empty-folder test now also invokes delete, alongside its load guard. It still expects the visible `No saved decks` placeholder.
- `UADeckBuilderUI` now tracks `hasSavedDecks` from the actual saved-name list. Save/rename, load, delete, and name-sync use that boolean for empty-state decisions; the placeholder text is used only for display. A real deck with that exact name remains eligible for normal selection and deletion.

### EditMode copy assertions

- `EffectSessionTests` now has one compact parameterized model-projection test for target, discard, top-deck split, and top-deck order title, description, and confirm copy. A second parameterized test asserts two English option labels and their title. Both reuse `UAEnglishUiAuditTests.SceneCopyIsSentenceCase` for sentence-case checks. The tests query the presenter’s copy projection while constructing the public effect-session snapshot model via its internal constructor.
- `SceneCopyIsSentenceCase` was made `internal` so the tests in the same EditMode assembly can reuse the same audit rule.

### Commands and results

All Unity calls used `D:\Unity\6000.3.9f1\Editor\Unity.exe`, `-batchmode -nographics`, project `C:\Users\Inori\Unity\FYP`, and result/log files in `%TEMP%` to preserve the workspace `TestResults-*.xml` files.

```powershell
# RED
$editor = 'D:\Unity\6000.3.9f1\Editor\Unity.exe'
$project = 'C:\Users\Inori\Unity\FYP'
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests `
  -testFilter FYP.UA.Networking.Tests.UABattlePresenterTests.SavedDeckNamedLikeEmptyPlaceholderCanBeDeleted `
  -testResults "$env:TEMP\Task7-deck-sentinel-red.xml" `
  -logFile "$env:TEMP\Task7-deck-sentinel-red.log"

# GREEN focused PlayMode
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests `
  -testFilter FYP.UA.Networking.Tests.UABattlePresenterTests.SavedDeckNamedLikeEmptyPlaceholderCanBeDeleted `
  -testResults "$env:TEMP\Task7-deck-sentinel-green.xml" `
  -logFile "$env:TEMP\Task7-deck-sentinel-green.log"
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests `
  -testFilter FYP.UA.Networking.Tests.UABattlePresenterTests.EmptySavedDeckDropdownShowsSentenceCaseSentinel `
  -testResults "$env:TEMP\Task7-empty-placeholder-green.xml" `
  -logFile "$env:TEMP\Task7-empty-placeholder-green.log"

# GREEN focused EditMode
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform EditMode -assemblyNames FYP.UA.MatchCore.Tests `
  -testFilter FYP.UA.MatchCore.Tests.EffectSessionTests.EffectSessionCardCopyProjectsSentenceCaseSelectionModel `
  -testResults "$env:TEMP\Task7-effect-copy-green.xml" `
  -logFile "$env:TEMP\Task7-effect-copy-green.log"
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform EditMode -assemblyNames FYP.UA.MatchCore.Tests `
  -testFilter FYP.UA.MatchCore.Tests.EffectSessionTests.EffectSessionOptionCopyPreservesSentenceCaseModelText `
  -testResults "$env:TEMP\Task7-effect-option-copy-green.xml" `
  -logFile "$env:TEMP\Task7-effect-option-copy-green.log"

# Complete affected suites
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests `
  -testResults "$env:TEMP\Task7-networking-full.xml" `
  -logFile "$env:TEMP\Task7-networking-full.log"
& $editor -batchmode -nographics -projectPath $project -runTests `
  -testPlatform EditMode `
  -testResults "$env:TEMP\Task7-editmode-full.xml" `
  -logFile "$env:TEMP\Task7-editmode-full.log"
```

- Saved-deck regression GREEN: 1/1; `%TEMP%\Task7-deck-sentinel-green.log`.
- Genuine-empty placeholder GREEN: 1/1; `%TEMP%\Task7-empty-placeholder-green.log`.
- EditMode card-copy cases GREEN: 4/4; `%TEMP%\Task7-effect-copy-green.log`.
- EditMode option-copy cases GREEN: 2/2; `%TEMP%\Task7-effect-option-copy-green.log`.
- Networking PlayMode: 399 total / 399 passed / 0 failed / 0 skipped; `%TEMP%\Task7-networking-full.log`.
- Full EditMode: 756 total / 754 passed / 2 failed / 0 skipped; `%TEMP%\Task7-editmode-full.log`. The failures are the inherited `ProductionEva094And100EventsInvokeTheirTypedHandlers` catalog `NullReferenceException` at `UACardCatalogAdapterIntegrationTests.cs:317` and protected dirty-scene `CurrentProjectPassesEveryCollectedInvariant` because the Battle scene has no `UABattleRelativeLayout`. All new tests passed.

### Self-review and protected files

- The only source/test files changed for this continuation are `UADeckBuilderUI.cs`, `UABattlePresenterTests.cs`, `EffectSessionTests.cs`, and `UAEnglishUiAuditTests.cs`. `git diff --check` passed for these files.
- No scenes, catalog/effect JSON, `.plastic`, report files, fonts, `FYP.slnx`, TestResults XML, recovery files, docs/audits, or `tmp` are staged.
- Battle Zone remains exactly 10 additions / 10 deletions and unstaged. `git diff --quiet main -- 'Assets/Scenes/UA/Card Content Download Bootstrap.unity'` returned 0.

Commit: `6d12edd0adf55b17531cd5fe8ad2f39729b9483d` (`fix: distinguish saved decks from empty label`), containing exactly the four scoped source/test files.
