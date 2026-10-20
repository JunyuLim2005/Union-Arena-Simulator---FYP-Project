# Task 3 — Authoritative audio routing and scene wiring

Base: `b36a0874d6c1b4edab5c1fc759faae06236eda29` on `animation-branch`.

## Implementation

Used the requested superpowers:test-driven-development and ponytail/full skills, the TDD writing-good-tests reference, and verification-before-completion. No AGENTS.md was found. No dependencies or extra abstractions were added.

Task files (only these belong in the implementation commit):

- `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- `Assets/Scenes/UA/UA Battle Zone.unity`
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

Presenter reuses/adds its controller in Awake, counts accepted Field/Event CardPlayed events by revision after existing event deduplication, and consumes only the count matching an accepted snapshot. Older pending counts are discarded. Recovery/new-match resets clear pending counts and reset presentation counters. Draw and Character/Raid Entry use the existing prepared presentation's actual cue-start callback. Existing completion, cancellation, cue-completion, revision, and recovery semantics remain intact.

EnsureBattleAudio opens the existing scene, reuses/adds one controller on the Presenter owner, loads the exact three assets, writes volumes 0.25/0.8, and saves. Missing assets and save failure throw as specified.

## Commands and TDD evidence

Unity commands ran with approved elevated execution for editor/licensing access. Initial git status, branch and HEAD were inspected. All edits used apply_patch. User-owned changes were excluded.

1. Added the three prescribed Presenter tests, one normal-path duplicate-event/snapshot test, and audio assertions to existing Draw, Character Entry, and Raid Entry animation tests before production implementation. All clips use Track cleanup. The fixture creates the real controller; private battleAudio assignment was added alongside the production field after RED, so initial tests could assert missing playback rather than error on absent private-field setup.
2. RED: `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'`. Exit 1; 690 total, 685 passed, 5 failed. Log: `Logs/UnityTests-PlayMode-20261015T155643183Z.log`; snapshot: `.superpowers/sdd/task-3-red-TestResults-PlayMode.xml`. Expected failures:
   - CharacterEntryFinishesBeforeLatestEffectPanel: CardPlayCount expected 1, actual 0.
   - DrawAnimationHidesNewLocalCardAndExtraDrawUntilCompletion: DrawPlayCount expected 1, actual 0.
   - DuplicateFieldEventsAndSnapshotsPlayOnce: CardPlayCount expected 1, actual 0.
   - FieldAndEventPlaySoundAfterMatchingAcceptedSnapshot: CardPlayCount expected 2, actual 0.
   - RaidEntryHidesOnlyTopFaceWhileBodyRemainsVisible: CardPlayCount expected 1, actual 0.
3. Added the minimal Presenter routing, preserving existing callback arguments and appending onCueStarted.
4. Added BattleAudioBuilderRunsTwiceWithoutDuplicates before EnsureBattleAudio. RED: `& '.\Tools\RunUnityTests.ps1'`. Exit 1, CS0117 at UANetworkSceneBuilderTests lines 27/28 for missing EnsureBattleAudio. Log: `Logs/UnityTests-EditMode-20261015T160315304Z.log`. Compile failures produce no XML.
5. Implemented EnsureBattleAudio. Ran `& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattleAudio'` twice. First used `*> Logs/task-3-builder-first.log`; second used `| Tee-Object -FilePath Logs/task-3-builder-second.log`. Both helper invocations returned 0. The helper launches the GUI editor asynchronously here and produced empty redirected logs. Checked the exact executeMethod process and waited for actual Unity completion before inspecting the scene. The separately launched child exit code was unavailable; the subsequent automated test independently runs the method twice and verifies its saved output.
6. Scene SHA256 after both completed helper invocations: `75B45692D24E09D5AB3885765FDA09F837029C76CD5C60546E58F0F8D6532C56` (identical). Snapshot: `.superpowers/sdd/task-3-wired-battle-scene.unity`.
7. First full EditMode: `& '.\Tools\RunUnityTests.ps1'`. Exit 1; 903 total, 899 passed, 4 failed. New audio builder test passed. Log: `Logs/UnityTests-EditMode-20261015T160546637Z.log`; snapshot: `.superpowers/sdd/task-3-first-TestResults-EditMode.xml`. Two failures matched baseline; two additional tests compared the full scene against local main and rejected the required audio addition: BattleSceneMatchesLocalMainExceptUiText and BattleWiringPassPreservesAuthoredLocalMainUi.
8. Adjusted only their existing UI comparison normalizer to remove the exact audio script GUID's component block and its owner membership line. The dedicated audio test still checks the component and references. This addresses the intentional scene change without weakening authored UI/layout checks.
9. Final full EditMode: `& '.\Tools\RunUnityTests.ps1'`. Exit 1; 903 total, 901 passed, 2 failed, duration 119.1593223 seconds. Log: `Logs/UnityTests-EditMode-20261015T160944572Z.log`; snapshot: `.superpowers/sdd/task-3-full-TestResults-EditMode.xml`. The new audio test and both UI comparison tests passed. Only the known baseline failures remain (below).
10. Initial final networking command: `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'`. Exit 1; 690 total, 680 passed, 10 failed, duration 283.8689843 seconds. Log: `Logs/UnityTests-PlayMode-20261015T161233706Z.log`; snapshot: `.superpowers/sdd/task-3-first-green-TestResults-PlayMode.xml`. All Task 3 routing assertions passed. Nine scene-load tests threw UnassignedReferenceException at UABattleAudioController.EnsureSources line 77 and OnDisable line 29: the saved scene's fileID:0 AudioSource references are Unity fake-null objects, so Task 2's CLR `??=` and `?.` checks fail to recognize them. One other test reported a destroyed modal reference (potential cascade). Failing tests:
    - UABattlePresenterTests.AuthoritativeSelectionCandidateHoverUpdatesMainDetailPanel
    - UABattlePresenterTests.FailedPublicArtLoadFallsBackToSleeveWithoutFallback
    - UABattlePresenterTests.ResolvableAuthoritativeCandidateBindsPublicFaceArt (destroyed modal)
    - UABattlePresenterTests.SceneHasAuthoritativePresentationWiringAndNoMissingScripts
    - UABattlePresenterTests.UnresolvedAuthoritativeCandidateUsesSleeveWithoutFallback
    - UALanFullMatchAcceptanceTests.AllowedInjectedSocketSeamCompletesFaultedLanMatch
    - UALanFullMatchAcceptanceTests.DamageTwoThenImpactOneChoosesOneOriginalLifeAfterWonBlock
    - UALanFullMatchAcceptanceTests.ImpactThreeKeepsInitialLifeAndAddsTwoAfterWonBlock
    - UALanFullMatchAcceptanceTests.RealNgoHostDropDuringMatchEndsClientWithoutMigration
    - UANetworkCoordinatorTests.ProductionServicesRoomClientCoordinatorAndRuntimeOwnerRecover
11. Coordinating agent authorized fixing the concrete Task 2 defect as a separate corrective commit. Task 3's five-file integration committed first as `696f6d05` (`feat: play authoritative UA battle audio`), with the known controller-dependent full-suite failure explicitly reported. Staged diff check passed; commit contains exactly 5 files, 224 insertions and 4 deletions.
12. Added SavedBattleSceneCreatesAudioSourcesAndDisablesSafely to UABattleAudioTests, following existing scene-load test patterns. Focused RED executes Unity directly with `-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -runTests -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests -testFilter FYP.UA.Networking.Tests.UABattleAudioTests -testResults C:\Users\Inori\Unity\FYP\Logs\task-3-audio-red.xml -logFile C:\Users\Inori\Unity\FYP\Logs\task-3-audio-red.log`, through `Start-Process -Wait -PassThru -WindowStyle Hidden`. Exit 2; 4 total, 3 passed, 1 failed (the new test with the exact UnassignedReferenceException), duration 2.0533446 seconds. Then extended the existing source lifecycle test with destroyed sources and disable, before production correction.
13. Focused lifecycle RED used the same Unity command/filter with outputs `Logs/task-3-audio-lifecycle-red.xml` and `.log`. Exit 2; 4 total, 2 passed, 2 failed, duration 2.400784 seconds. SavedBattleSceneCreatesAudioSourcesAndDisablesSafely reproduced unassigned serialized source startup; ControllerUsesSeparateLoopingBgmAndSfxSources reproduced MissingReferenceException after destroying both sources and disabling the controller. Both were observed before controller changes.
14. Applied the authorized minimum correction in UABattleAudioController.cs: use Unity `== null` for source creation and `!= null` before stopping sources. No other controller behavior changed. Corrective files are that controller and UABattleAudioTests.cs (one saved-scene test plus destroyed-source lifecycle assertions in the existing test).
15. First focused GREEN (`Logs/task-3-audio-green.xml`/`.log`) proved scene startup fixed, but returned exit 2 with 3/4 tests passed because my explicit LogAssert.NoUnexpectedReceived also rejected Unity's benign no-AudioListener informational log in the lifecycle fixture. Removed that extra strict log assertion; Unity Test Framework already fails on unexpected exception logs, as the observed RED proves. No production adjustment was required.
16. Corrective focused GREEN: direct Unity PlayMode filter `FYP.UA.Networking.Tests.UABattleAudioTests`, result `Logs/task-3-audio-final-green.xml`, 3/3 passed in 1.5971117 seconds. The isolated lifecycle test destroys both source components before enable, proving `EnsureSources` recreates Unity fake-null references, then destroys them again before disable, proving `OnDisable` skips fake-null references safely.
17. The first post-fix full Networking run removed all ten scene-load/fake-null failures but exposed one order-dependent `AttackEndActivationUsesEnglishYesNoAndRecovers` failure (689/690). Its focused rerun passed. Root-cause tracing showed the removed saved-scene regression test had loaded `UA Battle Zone` with `LoadSceneMode.Single` and left its Canvas active; the later Canvas-less Presenter fixture therefore parented its confirmation dialog under the scene Canvas through `FindFirstObjectByType<Canvas>()`, outside the fixture hierarchy. Replaced that stateful scene test with the isolated fake-null lifecycle assertions above.
18. Final Networking GREEN: `& '.\\Tools\\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'`, exit 0, 690/690 passed, 0 failed/skipped, duration 296.1879145 seconds. Log: `Logs/UnityTests-PlayMode-20261016T005700134Z.log`; result: `TestResults-PlayMode.xml`.

## Scene verification

Exactly 20 added scene lines: one owner component-list entry plus one MonoBehaviour block on UABattleManager (owner fileID 1195515408, audio fileID 1195515422). No text/layout changes.

| Field | Asset/GUID/value |
| --- | --- |
| Controller | d6548669c6abb3f4283e82888ee39fe5 |
| battleMusic | Assets/Audio/UA/Battle/Slow Stride Loop.ogg / 0bf84b32e1e76aa459c624701436eb39 |
| drawCardSound | Assets/Audio/UA/SFX/draw.wav / ccccd8d818cbddc438bce53bbb3c7dfb |
| playCardSound | Assets/Audio/UA/SFX/playcard.wav / 9871ab7f0ec55a34d9be4909436998cd |
| bgmVolume | 0.25 |
| sfxVolume | 0.8 |

Runtime source references remain zero in the scene because Task 2 creates its separate sources at runtime. Asset metadata GUIDs were checked against all three serialized references. The automated test confirms one controller and exact assets/volumes after two builder runs.

## Self-review

Reviewed every production diff against the brief. Field/Event counting is below the existing accepted-event revision/index guard. Character/Raid events never increment that count. Pending sounds are consumed after latestAcceptedSnapshot assignment, after revision checks. Recovery/new-match clear/reset calls match the specified paths. No sound is emitted by planning/preparation; actual cue start invokes PlayCue. All prior animation callbacks remain in their original order.

RED proved missing event playback and Draw/Character/Raid mappings. The added normal duplicate test covers repeated events and snapshots; the specified recovery test covers clearing and later-revision silence. Tests exercise real Unity components with in-memory clips, without mocks. The UI comparison exception is restricted to the exact audio script GUID and its component-list entry; no authored UI component/layout data is excluded.

## Workspace preservation and final status

Before EditMode runs, copied the user's dirty TestResults-EditMode.xml to `.superpowers/sdd/task-3-original-TestResults-EditMode.xml`. Original SHA256: `6E48C80323A94F9A50F89D3496FDFBF7E169E525C14904B0DBFCC4E6D4C33BB5`. Restored the user's original results after final EditMode verification. The wired scene snapshot preserves the intended 20-line addition across scene-mutating tests.

Automatic approval review rejected an initial compound restore/commit command because it did not accept evidence that six unrelated paths were originally clean; nothing in that rejected call ran. The coordinating agent confirmed those exact paths were clean from the root turn's initial status and explicitly authorized restoring them after diff inspection. Scoped integration commit was performed separately with no restoration. Inspected the generated Addressable group ordering/test data, regenerated Main Menu/Network Bootstrap scene object IDs, and test-result XML; Deck Builder/font paths have no semantic diff. The six exact authorized cleanup paths are AddressableAssetSettings.asset, UA Deck Builder Scene.unity, UA Main Menu.unity, UA Network Bootstrap.unity, NotoSansJP-VariableFont_wght SDF.asset, and TestResults-PlayMode.xml. The pre-existing dirty bootstrap scene and original EditMode results remain excluded.

Final cleanup and corrective commit: pending at the time this report section was written; the root controller will record the resulting commit and review status in the durable progress ledger.

Known pre-existing EditMode failures (not repaired):

- FYP.UA.EditorTests.UANetworkSceneBuilderTests.LeftDetailPanelContainsVisibleScrollableEffectText: expected greater than 0.0f, actual 0.0f.
- FYP.UA.Tests.EditMode.UAEnglishUiAuditTests.EveryActualSceneOwnedUiStringUsesSentenceCase: battle scene Energy Remaining text `Your Energy: `.

Headless checks verify routing/counters and configuration, not audible playback or subjective balance. Existing compiler and AudioListener warnings remain outside scope.

## Important review fix — suppress historical and pending-recovery Field/Event audio

The subsequent review identified two ordinary-snapshot paths that the original recovery argument did not cover: events received before any accepted snapshot, and events received after BeginRecovery while an ordinary snapshot is still allowed. In both paths, pending Field/Event counts were consumed and played despite the presentation lacking an eligible live transition.

Started this correction at HEAD `d34c7a22` (the separate Unity fake-null controller correction), with concurrent card-resolution commits `2538602c` and `4b2d5385` already present. Left those commits and all pre-existing dirty/untracked files untouched. Used systematic-debugging, TDD, and ponytail/full: reproduce the exact sequences, observe their wrong counts, change one playback eligibility guard, and verify the existing normal path.

Added two real-controller tests in UABattlePresenterTests.cs before production changes:

- InitialSnapshotConsumesHistoricalFieldAndEventSoundsSilently: ApplyEvents with Field and Event at revision 1, then the first ordinary revision-1 snapshot; expects zero plays, also checks that the next snapshot remains silent.
- PendingRecoverySnapshotConsumesFieldAndEventSoundsSilently: establish revision 1, BeginRecovery, accept Field and Event events for revision 2, then apply an ordinary revision-2 snapshot; confirms recovery is still pending and expects zero plays. A subsequent explicit recovery and ordinary snapshot remain silent.

Focused RED command used `Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList @('-batchmode','-nographics','-projectPath','C:\Users\Inori\Unity\FYP','-runTests','-testPlatform','PlayMode','-assemblyNames','FYP.UA.Networking.Tests','-testFilter','FYP.UA.Networking.Tests.UABattleAudioTests;FYP.UA.Networking.Tests.UABattlePresenterTests.InitialSnapshotConsumesHistoricalFieldAndEventSoundsSilently;FYP.UA.Networking.Tests.UABattlePresenterTests.PendingRecoverySnapshotConsumesFieldAndEventSoundsSilently','-testResults','C:\Users\Inori\Unity\FYP\Logs\task-3-review-red.xml','-logFile','C:\Users\Inori\Unity\FYP\Logs\task-3-review-red.log') -Wait -PassThru -WindowStyle Hidden`. Printed `Unity review tests exit code: 2`. XML confirms 5 total, 3 passed, 2 failed, duration 1.7155509 seconds. Both new tests failed with `Expected: 0; But was: 2`; all three existing audio tests passed. No production change had been made.

Minimal production correction: immediately before replacing latestAcceptedSnapshot, capture `latestAcceptedSnapshot != null && !recovery && !recoveryInProgress`; pass that eligibility to PlayPendingCardSounds. The helper still reads the matching count and removes all counts at/below the accepted revision before the playback guard. Its final guard now checks eligibility. No revision/event acceptance, recovery mutation, animation/cue callback, controller, builder, or scene behavior changed.

Focused GREEN used the same command, adding these exact three test names to the semicolon-separated testFilter: FYP.UA.Networking.Tests.UABattlePresenterTests.FieldAndEventPlaySoundAfterMatchingAcceptedSnapshot; FYP.UA.Networking.Tests.UABattlePresenterTests.DuplicateFieldEventsAndSnapshotsPlayOnce; FYP.UA.Networking.Tests.UABattlePresenterTests.RecoveryAndDuplicateFieldEventsStaySilentOrPlayOnce. Outputs: `Logs/task-3-review-green.xml` and `Logs/task-3-review-green.log`. Printed `Unity review tests exit code: 0`. XML confirms 8 total, 8 passed, 0 failed, duration 1.8638266 seconds.

Full verification command: `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'`. Exit 0; exact output: `Unity PlayMode tests passed: 692`. XML confirms 692 total, 692 passed, 0 failed, 0 skipped, duration 295.2559861 seconds. Log: `Logs/UnityTests-PlayMode-20261016T011001587Z.log`; preserved XML: `.superpowers/sdd/task-3-review-full-TestResults-PlayMode.xml`.

Self-review: the eligibility boolean is captured before latestAcceptedSnapshot changes and contains all three required conditions. The helper's count lookup and removal loop remain before the guard, so silent revisions cannot replay later. Existing normal-play, deduplication, recovery, cue, event, and revision tests all pass in the full run. The production diff only changes the local eligibility and helper guard/signature. No other production file or scene changed.

`git diff --check` passed for both affected files, as did the scoped staged check. Commit: `157615c5` (`fix: suppress historical and recovery card audio`), exactly 2 files, 46 insertions and 3 deletions. Commands: `git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'`, then `git commit --only -m 'fix: suppress historical and recovery card audio' -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'`. The report/evidence remains local and unstaged as requested.

After preserving results, restored only TestResults-PlayMode.xml (clean at this correction's initial status, already explicitly authorized by the root controller) and removed only the newly generated card_identity.cpython-311.pyc.meta. The pre-existing .pyc and .312 metadata remain. Final status contains only the initial unrelated dirty/untracked files plus this report. The original user EditMode XML still has SHA256 `6E48C80323A94F9A50F89D3496FDFBF7E169E525C14904B0DBFCC4E6D4C33BB5`.

Review-fix status: DONE. No unresolved concern for this correction. The previously recorded two EditMode baseline failures and headless-listening limitation remain; this correction reran focused and full Networking PlayMode checks as requested, without rerunning unrelated EditMode checks.
