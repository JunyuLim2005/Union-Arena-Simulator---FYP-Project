# Task 3 report — Fixed Opponent and Complete MatchCore Tutorial Script

Status: DONE. Commit: `413fecbe` — `feat: add fixed tutorial opponent script`.

Base: `4dbf8d44`. Worked in-place on `codex/public-network`; no branch/worktree changes.

## Implementation and committed files

1. `Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs`
2. `Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs.meta`
3. `Assets/Tests/EditMode/UATutorialScenarioTests.cs`
4. `Assets/Tests/EditMode/UATutorialScenarioTests.cs.meta`

The opponent is a stateless, pure command planner. It reads the current authoritative state and tutorial step and returns a single command without calling engines, processing commands, clearing sessions, or mutating state. It handles opponent-owned pending decisions/sessions first, passes the player's attack, and waits for local-owned decisions, sessions, or blocking choices. Terminal Complete/Failed steps yield no command. Unexpected opponent sessions/decisions/phases fail explicitly rather than pretending the script is waiting for the player.

First turn: decline Extra Draw, advance to Main, play real EVA074 to Front, cancel its optional on-play choice, play EVA069 to Energy, and select End. Second turn: decline Extra Draw, move EVA069 to Front, advance to Attack, attack with EVA069 and reserve local EVA084, wait for local Pass Block, then attack with EVA074 and reserve a legal remaining Life card before waiting for Begin Block Selection/Declare Block.

The end-to-end test creates ordered decks and thereafter submits every match mutation through `MatchCommandProcessor`, with unique `tutorial-N` action IDs and the current revision. Every accepted result is observed by the director. All player gameplay commands also pass the director gate. The test uses both real introduction Continues, verifies opaque player Life candidates, checks waiting boundaries and attacker identities, verifies the damaged opponent's EVA069 reached Outside, and asserts final Complete, the local blocker in Outside, exactly two local EVA074 cards in Hand, six remaining local Life cards, and no unresolved trigger/session. The opponent helper has a 30-command bound to fail promptly on loops.

## Approved ordering corrections and exact session-owner/token flow

The incorrect sample ordering in the brief was deliberately corrected as instructed:

- Player attack: seat 0 DeclareAttack -> seat 0 SelectLifeCards -> seat 1 PassBlock. The seat-0 selection reads `PlayerSnapshot.PendingEffectSession.Candidates[0].Token`; its DefinitionId is hidden/null. It never maps the opponent's hidden identities. Ordered setup makes this opaque first candidate the fixed EVA069.
- Damaged opponent: after PassBlock, seat 1 owns `system.life-card.choose` and submits `ChooseCardsCommand(currentSession.Id, currentSession.CandidateTokens.Take(1))`. The next seat-1 session is `system.life-card.confirm-sideline`; the planner submits `ChooseOptionCommand(currentSession.Id, currentSession.CandidateTokens.Single())`. This resolves the real non-trigger EVA069 to Outside. Only after stable resolution does seat 0 submit `SelectPhaseCommand(UAPhase.End)`.
- Opponent direct attack: seat 1 DeclareAttack(EVA069) -> seat 1 SelectLifeCards using the authoritative local EVA084 instance's index in `CandidateInstanceIds` to select the corresponding `CandidateTokens[index]` -> wait -> seat 0 PassBlock. No defender block decision occurs before Life preselection.
- Local Draw Trigger: seat 0 owns `system.life-card.choose`; scenario automation submits `ChooseCardsCommand(snapshotSession.Id, new[] { snapshotSession.Candidates.Single().Token })`. The new seat-0 session is `system.life-trigger.confirm-activation`; automation submits `ChooseOptionCommand(snapshotSession.Id, snapshotSession.Candidates.Single().Token)`. This invokes the real Draw Trigger, draws the fixed second EVA074, and lets the director advance from ObserveDrawTrigger to OpponentBlockAttack. The opponent returns null throughout local-owned sessions.
- Opponent block lesson: seat 1 DeclareAttack(EVA074) -> seat 1 SelectLifeCards using the first authoritative legal remaining candidate/token -> wait -> seat 0 BeginBlockSelection -> seat 0 DeclareBlock(local EVA069). The block discards the reservation; local Life stays at six.
- Playing EVA074 really opens opponent-owned `eva.074.on-play.top`. The planner submits `CancelOptionalChoiceCommand(session.Id)` through the processor before playing EVA069; it never clears the session directly.

All session IDs/tokens are taken fresh from the current state or local snapshot; none is cached across commands. Task 4 must keep its internal local automation path separate from the player-input gate: local Draw Trigger choices are tutorial system actions, and are not player UI commands. The parent confirmed this boundary explicitly during implementation.

## TDD RED evidence

Read and followed `C:/Users/Inori/.codex/skills/test-driven-development/SKILL.md`. Wrote the complete acceptance test before creating `UATutorialOpponent.cs`. Also applied the ponytail and verification-before-completion skills.

All runs used this native Windows PowerShell entry point (outside the sandbox for Unity licensing):

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Logs\task3-run-matchcore.ps1'
```

The task-local wrapper sets `$PSDefaultParameterValues['Get-Content:Encoding'] = 'UTF8'`, captures the original result XML bytes, calls the unchanged shared runner below, reads the result XML, and restores the captured bytes in finally:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

RED log: `Logs/UnityTests-EditMode-20261029T053121455Z.log`.

Exact expected diagnostic:

```text
Assets\Tests\EditMode\UATutorialScenarioTests.cs(14,17): error CS0246:
The type or namespace name 'UATutorialOpponent' could not be found
(are you missing a using directive or an assembly reference?)
Scripts have compiler errors.
Exiting without the bug reporter. Application will terminate with return code 1
```

This is the compiler RED explicitly requested by the task brief. No production opponent code existed until this missing-type diagnostic was observed.

The RED command host did not return promptly after Unity had exited. Interrupting it exited 1 and skipped its finally, leaving the result XML deleted. During recovery, old similarly named `.superpowers/sdd/*original*.xml` backups proved to be from an earlier task; they were not suitable final recovery sources. A temporary HEAD-byte recovery was Git-clean but potentially differed in line endings. The parent supplied the exact pre-Task-3 durable backup `Logs/Task2-Original-TestResults.xml`; restoring it produced SHA-256 `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D` and `git diff --quiet -- TestResults-EditMode.xml` returned 0. Created `Logs/Task3-Original-TestResults.xml` from those restored exact bytes before subsequent runs. Final preservation is verified by both exact hash and Git-clean comparison.

## GREEN evidence and intermediate assertion correction

First implementation run: `Logs/UnityTests-EditMode-20261029T053342541Z.log`.

- All code compiled.
- Total 600, passed 599, failed 1.
- The new scenario stopped at line 57 because NUnit's `Is.Empty` cannot accept a null hidden DefinitionId. Failure was `System.ArgumentException: The actual value must be a string or a non-null IEnumerable or DirectoryInfo`.
- Corrected the test to `Is.Null.Or.Empty`, matching the existing snapshot privacy representation. No production fix was needed for this assertion issue.
- Result evidence is preserved at `Logs/Task3-First-TestResults.xml` (copied from Unity's default result output after the shared result XML had been restored).

Final full suite: `Logs/UnityTests-EditMode-20261029T053503674Z.log`.

Native wrapper exit code: **0**. Exact output:

```text
Unity EditMode tests passed: 600
RESULT: total=600, passed=600, failed=0
FixedOpponentCompletesTheProcessorDrivenTutorial: Passed
XML restored byte-identically: True
```

Final full results are preserved in `Logs/Task3-Latest-TestResults.xml` (600/600). The task-local wrapper was updated to save this result before restoring the shared XML and to print failure InnerText. `Logs/Task3-Green-TestResults.xml` was an early diagnostic copy taken after restoration and contains the old shared baseline, not the final run; use `Task3-Latest-TestResults.xml` as evidence.

The shared `Tools/RunUnityTests.ps1` was never modified. After final verification, `TestResults-EditMode.xml` still hashes to `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D`, and `git diff --quiet -- TestResults-EditMode.xml` returns 0.

## Self-review and commit scope

- Reviewed the complete production/test source against the task and all six approved corrections.
- Verified planner purity by source review (no assignments into state and no engine/processor calls); scenario additionally checks revision is unchanged during each planning call.
- Verified opponent commands always belong to seat 1; local trigger automation uses current seat-0 snapshot/session tokens and normal processor envelopes.
- Verified player-side Life selection uses only opaque snapshot candidates, while opponent Life mapping remains authoritative/host-only.
- Verified ordered first/second attacks, real optional-session cancellation, real opponent Life confirmation, real local Draw Trigger activation, strict local SelectPhase(End), and stable final completion.
- The acceptance scenario and full existing MatchCore suite pass together, 600/600.
- `git diff --cached --check` passed before commit. Staged names were exactly the four files listed above. Commit contains no workflow bookkeeping, result XML, shared runner, scene, font, or unrelated asset changes.

## Concerns / limitations

- Task 4 must provide the explicitly confirmed internal seat-0 automation for the fixed Draw Trigger and other host-owned tutorial decisions. `UATutorialOpponent` intentionally does not impersonate the local player.
- The planner assumes the approved fixed tutorial state/decks; unsupported opponent sessions/decisions/phases throw to surface script drift. It is not a general-purpose bot.
- Existing Unity logs include licensing-token availability messages and unrelated editor warnings; the final suite and runner exit successfully.
- All pre-existing `.superpowers/sdd/*.md` changes were preserved. This report is the only workflow file written by this implementer and is intentionally uncommitted.
