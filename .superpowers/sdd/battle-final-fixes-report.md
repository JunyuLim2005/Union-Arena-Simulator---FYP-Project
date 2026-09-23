# Battle final-review fixes

## Scope and inherited state

Resumed `ui-link-branch` from the interrupted working tree. The six modified source/test files were retained and reviewed; `.superpowers/sdd/progress.md` and other scratch files were left outside the commit. No Battle scene or prefab File ID was changed.

The inherited implementation already changed `outside` copy to sideline, added EVA-093 `add`/`bottom` copy, routed deck-save failures to a runtime dialog, and added focused tests. The current pass added a capitalized internal-label regression and normal deck-count/dialog recovery assertions, then tightened the corresponding presenter/dialog behavior.

## RED evidence

- Earlier test-run logs show behavior RED after the focused review tests were introduced: `Logs/UnityTests-EditMode-20260923T143606253Z.log` ends with Unity exit code 2, and `Logs/UnityTests-PlayMode-20260923T142906146Z.log` ends with exit code 2. The result XML from those runs has been overwritten, so exact failed-case counts cannot be recovered. The changed tests are `EffectSessionCardCopyProjectsSentenceCaseSelectionModel`, `EffectSessionOptionCopyHidesInternalAndNonEnglishText`, `CardEffectSelectionCopyUsesEnglishMatrixForKnownSteps`, `EveryOptionSessionUsesOptionModalWithoutLegacyCandidates`, and `RejectedDeckSaveShowsExactErrorAndKeepsDeckCount`.
- This pass added `Internal` and `Front` to the option fallback test before changing `IsEnglishSentenceCase`. A fresh focused RED attempt with Unity 6000.3.9f1 did not reach test discovery: `.superpowers/sdd/battle-final-red-unity.log` records repeated `LicenseClient-Inori` IPC timeouts, reconnect failures, and `com.unity.editor.headless` unavailable. Source inspection of the pre-change method showed that each value returned true because its first and only word begins with a capital letter.

## Changes

- `UAEffectSessionPresenter.cs` and legacy `UAActionExecutor.cs`: `outside` and raid replacement copy say sideline. EVA-093 `add` and `bottom` use English sentence-case instructions; bottom order is top-to-bottom within the bottom segment, matching `Eva093Rule.ResolveCompletedEffect`'s remove-and-append loop. The bottom confirm button names the order.
- `UAEffectSessionPresenter.cs`: `front`/`energy` map to `Front line`/`Energy line` while selection retains the original candidate token. Valid multiword English sentence-case descriptions are preserved; non-English, internal punctuation, title-case, and single-word capitalized control labels use `Option N`.
- `UADeckBuilderUI.cs` and `UAYesNoConfirmationDialog.cs`: rejected SaveDeck shows the exact manager validation error in a runtime modal. The one-button message centers Close; normal two-button use restores its layout. Success hides any prior error. No scene asset IDs are added.
- `EffectSessionTests.cs` and `UABattlePresenterTests.cs`: focused copy, token submission, exact visible error, dialog dismissal/reuse, and deck-count refresh assertions.

## Verification

- Inherited pre-resume runs: `TestResults-EditMode.xml` recorded 449/449 passing at 2026-09-23 14:38 UTC; prior implementer reported Networking PlayMode 402/402 and MatchCore EditMode 447/447 before interruption. Those results predate this pass's additional assertions and code.
- Fresh focused EditMode command: `Unity.exe -batchmode -nographics -quit -projectPath C:\Users\Inori\Unity\FYP -runTests -testPlatform EditMode -testFilter FYP.UA.MatchCore.Tests.EffectSessionTests -testResults C:\Users\Inori\Unity\FYP\TestResults-EditMode.xml -logFile C:\Users\Inori\Unity\FYP\.superpowers\sdd\battle-final-green-editmode.log`. Result: **blocked before test discovery** by repeated `LicenseClient-Inori` IPC timeouts and `com.unity.editor.headless` unavailable. The process was stopped after the repeated failure; no result XML was produced. Do not count this as GREEN.
- `git diff --check` on the six changed source/test files returned zero whitespace errors. `git diff --name-only -- '*.unity'` returned no scene changes.

## Cleanup and self-review

Generated TestResults XML were restored from HEAD. The exact untracked `Assets/InitTestScenec3ce7e86-ac64-4372-9984-7e6317229fab.unity`/`.meta` pair was removed after verifying each resolved path remained inside the workspace. `.superpowers` scratch unrelated to this report was preserved. Review checked the EVA-093 card ordering loop, the original candidate-token command path, modal lifetime, and deck count refresh. Remaining concern: fresh Unity tests are blocked by licensing; the changed test cases and latest source have not yet received a fresh full GREEN run.
