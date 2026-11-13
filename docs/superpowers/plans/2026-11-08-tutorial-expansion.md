# Tutorial Expansion Implementation Plan

**Goal:** On `new-ui`, add a lesson menu with local completion records, a playable Raid lesson and a less-guided challenge that ends in an actual match victory. Keep the existing full eight-lesson basics path available.

**Approved scope:** The user accepted the recommendation “课程选择＋Raid 实操＋综合挑战”. Continue implementation without another approval gate.

**Architecture:** Domain code owns lesson metadata, deterministic scenario preparation and authoritative objective checking. Unity presentation owns a dynamically built themed lesson picker, PlayerPrefs completion records and integration with the existing bootstrap/host/overlay. All player actions continue through MatchCommandProcessor; no multiplayer sessions, scene saves or new dependencies are needed.

**Shared interfaces**

```csharp
public enum UATutorialLesson {
    FullBasics = 0, CardBasics = 1, TurnPhases = 2, ApAndEnergy = 3,
    OpponentTurn = 4, Movement = 5, MainAndAttack = 6,
    Trigger = 7, BlockAndBP = 8, Raid = 9, Challenge = 10
}
// FYP.UA.MatchCore
// UATutorialLessons.All: IReadOnlyList<UATutorialLessonInfo>
// UATutorialLessons.Get(UATutorialLesson): UATutorialLessonInfo
// info properties: Lesson, Title, Description, Group (all strings except Lesson).
// UATutorialScenario.Create(string matchId, EvaRedDeckDefinition deck,
//     UATutorialLesson lesson, int seed = 12012): UATutorialScenario
// scenario properties: State (MatchState), Director (UATutorialDirector).
// Append optional bool allowFreeInteraction=false to UATutorialViewState ctor;
// expose AllowFreeInteraction property; existing constructor calls stay valid.
// Presentation: UATutorialLessonMenu.Create(Transform): UATutorialLessonMenu;
// Show(), SelectLesson(UATutorialLesson), LessonRequested / BackRequested events.
// UATutorialProgressStore.IsComplete(lesson), MarkComplete(lesson).
// Runtime owner: StartLesson(UATutorialLesson), ReturnToLessons().
```

## Constraints

- Preserve all existing uncommitted changes; do not revert to HEAD, edit shared game rules, or commit.
- Keep legacy full-basics behavior/count/text compatible when selected explicitly.
- Each selectable basic lesson starts in a deterministic valid position and completes its own objective; no fake completion via Continue for action objectives.
- Raid uses actual EVA cards and the existing raid command and selection flow. Challenge accepts legal alternative actions and only succeeds after authoritative victory; losing allows retry.
- Free challenge mode must expose the board and must not leave tutorial spotlight blockers active.
- Returning to lessons, replaying and exiting dispose the prior host and restore scene/input lifecycle without duplicate owners or overlays.
- Keep UI English and use the existing modern theme; support 1920×1080 and 1280×720.
- Only the coordinator runs Unity, and no C# files are edited while Unity is running. Agents wait for the coordinator's edit/run phases.

## Tasks

- [x] Record a byte-preserving baseline and write missing-feature tests first; run the initial red checks.
- [x] Domain task: add lesson catalog/scenarios, standalone basic lesson boundaries, real Raid objectives, challenge objective and deterministic opponent behavior, with focused EditMode tests.
- [x] Presentation task: implement themed picker and isolated local completion storage with PlayMode UI tests, including selection, completed indicators, single-listener behavior and Back.
- [x] Coordinator integration: select instead of auto-starting, inject scenario director into host, record real completion, return/restart selected lessons, expose an open board for free challenge, and show completion only after final presentation finishes.
- [x] Run focused domain, host, menu, bootstrap and real full-basics/Raid/challenge UI flows; repair any regressions.
- [x] Independent read-only review of requirements and lifecycle; resolve material findings.
- [x] Render lesson menu and advanced teaching views in actual Unity at both target resolutions; remove temporary capture code, restore test collateral, verify scene hashes and diff whitespace, record actual results below.

**Execution:** Use subagent-driven-development for the independent domain and picker tasks, with root-owned integration and serialized Unity verification. No automatic commit.

## Final verification

- Missing catalog, picker and selected-course runtime entry regressions were observed failing before implementation: `tutorial-expansion-domain-red.xml`, `tutorial-picker-red.xml`, `tutorial-expansion-ui-red.xml`.
- Domain verification: `tmp/new-ui/tutorial-expansion-domain-final.xml` — **54/54 EditMode tests passed**, including all presets, card conservation, standalone lesson boundaries, both Raid positions, real challenge victory/loss, and private opponent-Life-choice ownership.
- Runtime verification: `tmp/new-ui/tutorial-expansion-runtime-final.xml` — **65/65 PlayMode tests passed**, including the existing full eight-lesson real UI flow, menu selection/storage, restart/return/disposal, native drag-and-drop Raid, final challenge victory and presentation gating.
- Independent final review found erroneous progress awards on fatal failure and Raid copy pointing to a nonexistent menu action. Both were reproduced in `tutorial-expansion-review-red.xml`, fixed, and covered by passing regressions. That run also pinpointed a private-opponent-session automation stall; the fix uses public Trigger/AttackEnd ownership without exposing private choices.
- Initial owner-binding QA generated only the new completion keys for lessons1 and2; these known test-generated keys were cleaned by the temporary capture helper. All tutorial owner/UI tests now isolate their own preference prefixes.
- Unity rendering: `tmp/new-ui/tutorial-expansion/lessons-{1920,1280}.png`, `raid-{1920,1280}.png`, `challenge-{1920,1280}.png`. Menu and coaching layouts were visually inspected at both target resolutions; text-overflow checks passed. Coaching board contents are explicitly labelled illustrative samples; actual objectives and card state were tested through the real runtime.
- Temporary editor capture removed from Assets; reproducible source remains under tmp. All UA scene hashes match the task baseline. Test-generated font/settings/project collateral was restored from this task's own byte baseline, preserving prior uncommitted work. No commit created.