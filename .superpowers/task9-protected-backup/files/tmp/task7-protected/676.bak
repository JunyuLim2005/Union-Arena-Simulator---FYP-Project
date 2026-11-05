# Battle Task 3 verification report

Date: 2026-09-23  
Branch: `ui-link-branch`  
HEAD: `e0610d3f` (`fix: preserve main battle UI with English copy`)

All branch comparisons used the local `main` ref. No remote refs were used and no fetch was run.

## Automated verification

The first sandboxed Unity batch launches stalled at repeated Unity Licensing Client connection refusals and did not produce results. The requested commands were retried outside the sandbox after the licensing client became available.

1. `& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'` — **FAIL**, 68 passed, 1 failed on the final fresh focused run. The failure is `FYP.UA.EditorTests.UACardCatalogAdapterIntegrationTests.ProductionEva094And100EventsInvokeTheirTypedHandlers`, `System.NullReferenceException: Object reference not set to an instance of an object`, at `UACardCatalogAdapterIntegrationTests.cs:317`. An earlier run before fresh PlayMode evidence existed also failed `CurrentProjectPassesEveryCollectedInvariant` because that evidence was missing; after PlayMode completed, this verifier test passed.

2. `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'` — **PASS**, 399 passed, zero failures.

3. `& '.\Tools\RunUnityTests.ps1' -Platform EditMode` — **FAIL**, 762 passed, 1 failed, 0 skipped (763 total). The sole failure is the same EVA catalog integration `NullReferenceException` above. Assembly totals: `Assembly-CSharp-Editor.dll` 68/69, `FYP.CardContent.EditModeTests.dll` 252/252, `FYP.UA.MatchCore.Tests.dll` 441/441, and `Unity.Addressables.DocExampleCode.Editor.Tests.dll` 1/1.

4. `& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'` — **PASS**, process exit code 0. The builder saves the Network Bootstrap scene twice as part of its expected build-and-validate flow; it does not target the Battle scene.

The complete EditMode suite was run once more after the focused run replaced Unity's shared result XML. It produced the same 762/763 outcome. Its 37 matching English UI audit and Battle parity cases all passed, including `AllRuntimeSceneUiCopyIsEnglishExceptBigImageEffectBody`, `EveryActualSceneOwnedUiStringUsesSentenceCase`, `BattleSceneMatchesLocalMainExceptUiText`, and all fixed Battle copy assertions.

## Source audits

- `git diff --check main...HEAD` — **FAIL** due trailing whitespace in existing `.superpowers/sdd` review-diff and protected-backup artifacts. The output contains no Battle scene whitespace finding. The scoped `git diff --check main -- 'Assets/Scenes/UA/UA Battle Zone.unity'` produced no output and exited successfully.
- `git diff --unified=0 main -- 'Assets/Scenes/UA/UA Battle Zone.unity'` — **PASS** for the design constraint: every serialized difference is a text field edit, including English copy and blank-safe placeholder values. No hierarchy, component, transform, font, color, sprite, or material difference appears.
- `rg -n 'New Text|New text|Choose 1 Effect|Choose 1 effect|\\u[0-9A-Fa-f]{4}|[\p{Han}\p{Hiragana}\p{Katakana}]' 'Assets/Scenes/UA/UA Battle Zone.unity'` — **PASS**, no matches (exit code 1, the expected no-match result).
- `BattleSceneMatchesLocalMainExceptUiText` passed in the full EditMode result.

## Manual acceptance gates

- **1920 × 1080 visual comparison — BLOCKED.** No Unity Game view was available for observation or control in this verification session. The Unity commands ran in batch mode with `-nographics`; no screenshot or live visual comparison was obtained. No visual PASS is claimed.
- **1280 × 720 interaction acceptance — BLOCKED.** No interactive Unity Game view was available. Mulligan, raid destination, trigger choice, target selection, discard, ordering, Yes/No, reconnection, field-card action menu, and Graveyard/Remove viewers were not manually exercised. No interaction PASS is claimed.

## Worktree effects and disposition

Unity verification generated changes to `Assets/Scenes/UA/UA Network Bootstrap.unity`, `Assets/AddressableAssetsData/AddressableAssetSettings.asset`, and the EditMode/PlayMode result XMLs. These were confirmed absent from the controller's pre-verification tracked status and were restored to HEAD after capturing the results above. The Battle scene was not changed by tests or the builder. Pre-existing scratch artifacts and unrelated worktree changes were left untouched.

After restoration, `git status --short` shows modified `.superpowers/sdd/progress.md` and the existing UI Link, Deck Builder, and Main Menu scenes, plus the untracked `.superpowers/sdd` briefs/reports/review diff including this report. There are no remaining modified Battle, Network Bootstrap, Addressable settings, or test-result XML files.

No in-scope Battle UI defect was proven by a failing regression test, so no correction or commit was made.
