# Task 4 implementation report

Status: implemented and verified; commit recorded below.

## Scope and authoritative ownership

The host receives an already-started ordered MatchState. As confirmed by the controller, Task 5 Bootstrap is responsible for processor-submitting both Keep decisions and the first local ExtraDraw(false) before constructing this host. The host does not duplicate setup.

All host gameplay changes go through one MatchCommandProcessor with envelopes using the current state revision immediately before processing and a host-unique prefix plus monotonic sequence action ID. The host never writes MatchState fields or calls gameplay engines directly. Accepted commands publish their event batch before the local-seat snapshot, then observe the accepted snapshot and publish the updated lesson view. Accepted commands are never retried.

Seat-0 automation is separate from the player's director gate. It only declines local second-turn Extra Draw at MoveToFront, and resolves the current local Draw Trigger's real `system.life-card.choose` and `system.life-trigger.confirm-activation` sessions using fresh seat-0 snapshot session IDs/tokens. UATutorialOpponent remains exclusively seat 1. A Tick picks at most one local automation or opponent command and submits at most one envelope. Real Life preselection occurs before Block; no attack sessions are cleared or bypassed.

Player processor rejection retains the lesson, increments its rejection count, raises CommandRejected, and republishes a recovery snapshot/view. A denied director gate raises feedback without processing a command or changing the revision. System rejection enters Failed via the authorized minimal Director.Fail seam, publishes recovery, and stops automation. Retry only clears rejection state and republishes the current state; it does not rewind.

The production constructor disables UAInMemoryMatchHost, configures seat 0 and the command sink, and wraps existing Battle/Effect/Input presenters without changing their network binding classes. Pause and disposal gate player/system processing and disable both adapters' interaction. Tick refreshes interaction even while paused or waiting for player input, so asynchronous presentation restoration cannot permanently disable a ready player's input or leave the adapters enabled after pause. As separately approved by the controller, the read-only CurrentView property exposes BoardOverview immediately after construction; the Task 5 owner can subscribe and render it without an artificial pause transition.

## TDD and exact commands

Read and followed `C:/Users/Inori/.codex/skills/test-driven-development/SKILL.md`. Also applied ponytail and verification-before-completion. Host tests were written before host production code.

Required shared entry point (unchanged):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

The first sandbox invocation stalled at Unity licensing before compilation (`Logs/UnityTests-PlayMode-20261029T054139046Z.log`). Subsequent runs used native Windows PowerShell outside the sandbox and a task-local wrapper with scoped Get-Content UTF8 defaults and byte-preserving result handling:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Logs\task4-run-tests.ps1' -Platform PlayMode
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Logs\task4-run-tests.ps1' -Platform EditMode
```

The wrapper calls the unchanged shared runner with `FYP.UA.Networking.Tests` or `FYP.UA.MatchCore.Tests` respectively, saves results under ignored Logs, and restores shared XML bytes. The shared runner was never edited.

Host RED: `Logs/UnityTests-PlayMode-20261029T054349941Z.log`, compiler exit 1:

```text
UATutorialMatchHostTests.cs(234,31): error CS0246: The type or namespace name 'UATutorialMatchHost' could not be found
UATutorialMatchHostTests.cs(264,46): error CS0246: The type or namespace name 'IUATutorialBattleView' could not be found
Scripts have compiler errors.
Exiting without the bug reporter. Application will terminate with return code 1
```

After the host test RED, added focused Director failure coverage, then ran MatchCore before implementing Fail. RED: `Logs/UnityTests-EditMode-20261029T054514801Z.log`, compiler exit 1:

```text
UATutorialDirectorTests.cs(18,22): error CS1061: 'UATutorialDirector' does not contain a definition for 'Fail'
```

The new host's two Fail call sites also produced the same missing-seam diagnostic. Only then implemented `Fail()` via the existing SetStep(Failed), which clears rejection count/feedback and makes the computed immutable view blocked/Failed.

### Intermediate test harness correction and behavior RED

First full PlayMode implementation run: `Logs/UnityTests-PlayMode-20261029T054555733Z.log`, results preserved as `Logs/Task4-First-PlayMode.xml`: 966 total, 964 passed, 2 failed. The scene-adapter test attempted its two Continues while paused; those correctly did nothing, so the test incorrectly expected enabled input after resume while still at BoardOverview. The scenario test's first stable predicate matched immediately after Life preselection because no trigger/effect session existed yet, before the real opponent PassBlock. Corrected the test to resume before Continue, and require the damaged opponent's Life count to be six as well as no pending trigger/session. No production fix was made for either harness error.

Self-review traced a real interaction-readiness issue to Tick returning early for a player-input step before refreshing adapter availability. It also allowed an asynchronous presenter to restore adapter availability during pause without the next Tick reasserting the pause lock. Added focused regressions plus the approved initial-view API test before implementing either change.

Focused command:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Logs\task4-run-tests.ps1' -Platform PlayMode -TestFilter FYP.UA.Networking.Tests.UATutorialMatchHostTests
```

For focused runs only, the ignored wrapper directly launches the same native Unity executable with `-assemblyNames FYP.UA.Networking.Tests -testFilter FYP.UA.Networking.Tests.UATutorialMatchHostTests`; it still sets scoped UTF8 and copies/restores XML in finally. This does not change the required full-suite entry point.

Focused RED log: `Logs/Task4-Focused-PlayMode-20261029T055224616Z.log`; XML: `Logs/Task4-ViewAndReadiness-Red.xml`. 13 total, 10 passed, 3 failed, exit 1:

- `ConstructionExposesTheOpeningLessonWithoutACommand`: public CurrentView property expected not null, actual null.
- `TickReassertsPauseWhenPresentationRestoresInteraction`: expected InteractionEnabled false, actual true.
- `TickRestoresPlayerInteractionAfterPresentationBecomesReady`: expected InteractionEnabled true, actual false.

The original ten host tests, including corrected production binding and the full session-driven scenario, passed together in that focused run. Only after observing these three failures added CurrentView and the shared RefreshInteraction call before Tick's pause/waiting gates.

### MatchCore GREEN

Full assembly command: native wrapper above with `-Platform EditMode` (which calls the unchanged shared runner for `FYP.UA.MatchCore.Tests`). Log: `Logs/UnityTests-EditMode-20261029T055337023Z.log`; XML: `Logs/Task4-MatchCore-Green.xml`. Exit 0:

```text
Unity EditMode tests passed: 601
RESULT: total=601, passed=601, failed=0
FailEntersBlockedFatalViewAndClearsRejectionRecovery: Passed
XML restored byte-identically: True
```

This includes the new fatal-transition test and all previous 600 MatchCore cases, including the complete tutorial scenario.

## XML preservation

Original and required final SHA256:

- PlayMode: `9B3A97B8284D1F1C9FE81414DD09B7C2FF3D6D749B2A891EE0F601603738636F`
- EditMode: `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D`

The first backup used sandbox TEMP, which did not persist across tool invocations. Stopping the licensing-stalled runner left PlayMode XML deleted. The controller authorized restoring the previously clean tracked XML via `git restore --source=HEAD -- TestResults-PlayMode.xml`; the resulting SHA256 exactly matched the original. Durable ignored copies were then made at `Logs/Task4-Original-TestResults-PlayMode.xml` and `Logs/Task4-Original-TestResults-EditMode.xml`. The compiler-RED invocations left their PowerShell process waiting after Unity had exited; they were interrupted and exact bytes restored from these durable copies. No result XML is staged.

## Final verification, self-review, files and commit

Final full Networking PlayMode used the native wrapper with `-Platform PlayMode`, calling the unchanged required shared runner for `FYP.UA.Networking.Tests`. Log: `Logs/UnityTests-PlayMode-20261029T055433014Z.log`; complete results: `Logs/Task4-Networking-Green.xml`. Exit 0:

```text
Unity PlayMode tests passed: 969
RESULT: total=969, passed=969, failed=0
XML restored byte-identically: True
```

All 13 host cases passed: construction and seat/sink binding; production scene-authority disable and input/effect availability; initial BoardOverview read-only CurrentView; denied-command feedback/no revision change; events-before-new-snapshot acceptance; presentation-ready/view readiness gates and one opponent command per Tick; three processor rejections/recovery/non-rewinding Retry; system rejection to Failed and no future automation; pause and Continue/player/opponent gating; full real-session tutorial completion including seat-0 Extra Draw and two distinct Draw Trigger commands; disposal; player input restoration after presentation readiness; pause lock reassertion after presentation restoration. The 956 pre-existing Networking tests also passed.

No production or test edits occurred after the final green runs. Final shared XML hashes match the originals listed above, and `git diff --quiet -- TestResults-PlayMode.xml TestResults-EditMode.xml` exits 0. `git diff --cached --check` passes. Cached name-only contains exactly the seven files listed below, with no workflow files, result XML, runner, scene, or unrelated assets.

Self-review checked the exact constructor/event/method contracts, fresh revisions and action IDs, one processor call per action, events-before-snapshot publication, reentrancy guard during submissions, rejected-gate versus processor-rejection semantics, no accepted-command retry, three-rejection recovery, non-rewinding Retry, pause/disposal guards, Complete/Failed automation stop, readiness refresh, local automation ownership, current session tokens, real Life-before-Block order, and absence of direct state mutation. The production adapter retains existing Battle/Effect scene wiring and delegates presentation/recovery to the existing presenter methods; it does not modify normal networking classes.

Files in the Task 4 commit:

1. `Assets/Script/Network/Presentation/Tutorial.meta`
2. `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs`
3. `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs.meta`
4. `Assets/Tests/PlayMode/UATutorialMatchHostTests.cs`
5. `Assets/Tests/PlayMode/UATutorialMatchHostTests.cs.meta`
6. `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs` (only the authorized five-line Fail seam)
7. `Assets/Tests/EditMode/UATutorialDirectorTests.cs` (only focused Fail coverage)

All pre-existing workflow bookkeeping changes are preserved. This report is the only workflow file written by this implementer and remains uncommitted. Ignored test scripts, logs, and evidence XML were not staged.

Commit: `f16ac58b` (`feat: bind tutorial to authoritative battle flow`), seven files / 637 insertions. Post-commit source/test working tree is clean; only preserved workflow Markdown changes remain. Result XML is Git-clean and byte-identical after commit.

## Concerns

- Bootstrap must supply the already-started ordered state and the normal scene's Battle/Effect/Input references; the host intentionally does not duplicate Keep/first-turn Extra Draw setup.
- Task 5 must subscribe and render host.CurrentView once, then call Tick with presentation readiness each frame. Tick also keeps interaction availability aligned with pause/director state after presenter callbacks.
- The planner and local automation intentionally target the approved fixed tutorial script; they are not general bots or arbitrary effect-session resolvers.
- Unity's existing logs include unrelated warnings and verbose animation traces; final test totals and XML determine verification status.

## Review follow-up: denied tutorial attack intent latch

Review identified an Important production-flow issue: UAInputCommandAdapter.EmitAttackIntent sets AttackIntentPending before invoking the host synchronously. A tutorial gate denial only emitted FeedbackRequested, leaving that latch set forever because no newer/recovery snapshot or processor rejection followed. Wrong Yes/BeginBlockSelection during OpponentDirectAttack, or wrong No/PassBlock during OpponentBlockAttack, therefore suppressed the next correct decision.

Verified the finding by tracing EmitAttackIntent, ApplySnapshot and host SubmitPlayer, then wrote two regressions before changing production. They instantiate the real production UAInputCommandAdapter and use the existing small IUATutorialBattleView fake, now forwarding snapshots and interaction changes to that adapter just as the production BattleView does. The fixture drives all setup/gameplay/session changes through the same host/processor flow to reach each real block decision. Tests assert exact single tutorial feedback, no generic adapter feedback, no CommandRejected event, unchanged revision, no third-rejection recovery from two prior rejects, a cleared AttackIntentPending latch, then acceptance of the correct adapter commands. The required-block test proceeds through real BeginBlockSelection and DeclareBlock to Complete.

Chosen fix: the denied-gate branch publishes an empty-event, same-revision recovery snapshot through the existing view boundary before raising the unchanged tutorial feedback. This reuses normal adapter intent reconciliation and restores the authoritative decision presentation. It never calls MatchCommandProcessor or NotifyRejected, and recovery publication does not call ObserveAcceptedSnapshot, so rejection count and lesson remain unchanged. No UAInputCommandAdapter API change and no generic rejection notification were added.

### Follow-up RED

Command (native Windows PowerShell, scoped UTF8 in the unchanged task-local wrapper):

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Logs\task4-run-tests.ps1' -Platform PlayMode -TestFilter FYP.UA.Networking.Tests.UATutorialMatchHostTests
```

RED log: `Logs/Task4-Focused-PlayMode-20261029T060513587Z.log`; complete XML: `Logs/Task4-GateIntent-Red.xml`. Exit 1, 15 total / 13 passed / 2 failed. Both new regressions failed at AttackIntentPending assertions: expected false, actual true. All feedback/no-revision/no-processor-rejection/no-rejection-increment assertions before those points passed. Existing 13 host tests passed. Only after this RED added the single production recovery-publication line.

### Follow-up focused GREEN

Same focused command. Log: `Logs/Task4-Focused-PlayMode-20261029T060617561Z.log`; XML: `Logs/Task4-GateIntent-Focused-Green.xml`. Exit 0:

```text
RESULT: total=15, passed=15, failed=0
DeniedBlockSelectionClearsAdapterIntentSoNoBlockRemainsUsable: Passed
DeniedNoBlockClearsAdapterIntentSoRequiredBlockRemainsUsable: Passed
XML restored byte-identically: True
```

### Follow-up full GREEN, files and commit

Full Networking verification used the required unchanged runner through the wrapper with `-Platform PlayMode` and no TestFilter:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Logs\task4-run-tests.ps1' -Platform PlayMode
```

Log: `Logs/UnityTests-PlayMode-20261029T060708854Z.log`; complete XML: `Logs/Task4-GateIntent-Full-Green.xml`. Exit 0:

```text
Unity PlayMode tests passed: 971
RESULT: total=971, passed=971, failed=0
DeniedBlockSelectionClearsAdapterIntentSoNoBlockRemainsUsable: Passed
DeniedNoBlockClearsAdapterIntentSoRequiredBlockRemainsUsable: Passed
XML restored byte-identically: True
```

PlayMode XML was backed up durably and restored in finally; final required SHA256 is unchanged at `9B3A97B8284D1F1C9FE81414DD09B7C2FF3D6D749B2A891EE0F601603738636F`. EditMode XML remains `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D`. Both are Git-clean. No source/test changes occurred after focused GREEN or full GREEN. Cached whitespace check passes.

Follow-up production/test scope is exactly `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs` and `Assets/Tests/PlayMode/UATutorialMatchHostTests.cs`. No adapter, Director, meta, workflow bookkeeping, runner or XML change was staged. Separate fix commit: `731409c7` (`fix: reconcile tutorial-denied attack intents`), two files, 115 insertions / 4 deletions. Post-commit working tree contains only preserved workflow Markdown changes; source/tests and both XML files are Git-clean, and index is empty.
