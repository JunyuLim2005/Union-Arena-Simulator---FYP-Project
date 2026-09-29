# Combat Animation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Present attack, block, clash, and Life-damage animation from authoritative battle snapshots.

**Architecture:** A pure planner derives ordered presentation cues by comparing consecutive `PlayerSnapshot` values. A presentation-only Unity controller captures lightweight card proxies before reconciliation and animates them after the authoritative UI has been updated.

**Tech Stack:** Unity 6, C#, UGUI, TextMesh Pro, Unity Test Framework.

## Global Constraints

- Do not change MatchCore rules or network DTOs.
- Do not add a tweening package or Animator Controller.
- Recovery and first-load snapshots must not animate.
- The authoritative snapshot remains visible and correct throughout playback.

---

### Task 1: Derive combat animation cues

**Files:**
- Create: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Create: `Assets/Script/Network/Presentation/UACombatAnimationController.cs.meta`
- Create: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Create: `Assets/Tests/PlayMode/UACombatAnimationTests.cs.meta`

**Interfaces:**
- Consumes: `PlayerSnapshot` and its public player, zone, pending-attack, and orientation data.
- Produces: `UACombatAnimationPlanner.Build(PlayerSnapshot previous, PlayerSnapshot current)` returning ordered `UACombatAnimationCue` values.

- [ ] **Step 1: Write failing planner tests**

Add tests proving that a new pending attack produces `Attack`, a defender card
that becomes rested or moves to Outside produces `Block`, removed defending
Life cards produce `LifeDamage`, and unrelated Life changes do not animate.

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation fails because `UACombatAnimationPlanner` does not exist.

- [ ] **Step 3: Implement the minimal cue planner**

Define internal cue types and a pure static planner in
`UACombatAnimationController.cs`. Use public snapshot data only. Return an empty
list for null/equivalent inputs and for Life changes without a pending attack.

- [ ] **Step 4: Run the focused tests and verify GREEN**

Run the same PlayMode assembly and expect all planner tests to pass.

### Task 2: Animate visual proxies

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: a cue list and `Func<string, GameObject>` visual resolver.
- Produces: `Prepare(...)`, `Enqueue(...)`, `CancelAll()`, and `IsPlaying` on `UACombatAnimationController`.

- [ ] **Step 1: Write a failing proxy lifecycle test**

Create a Canvas, a card `RectTransform` with an `Image`, and a controller. Prove
that preparing and enqueuing an attack creates a non-interactive proxy and that
the proxy is removed after playback.

- [ ] **Step 2: Run the focused tests and verify RED**

Run the networking PlayMode assembly. Expected: the lifecycle test fails
because the controller does not yet create or play proxies.

- [ ] **Step 3: Implement the minimal player**

Create one stretch overlay, copy the active source `Image` into lightweight
proxy objects, and animate with coroutines. Implement attack lunge, block clash
plus flash, and staggered Life flip/move plus a temporary `-N LIFE` label.

- [ ] **Step 4: Run the focused tests and verify GREEN**

Run the networking PlayMode assembly and expect all animation tests to pass.

### Task 3: Integrate with the authoritative presenter

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: `UACombatAnimationPlanner.Build`, controller preparation, and the presenter's existing visual dictionary.
- Produces: animation playback after accepted non-recovery snapshot transitions.

- [ ] **Step 1: Write failing presenter integration tests**

Prove that a first snapshot does not animate, a later accepted attack snapshot
does animate, duplicate/older snapshots do not animate, and recovery cancels
active presentation.

- [ ] **Step 2: Run the focused tests and verify RED**

Run the networking PlayMode assembly. Expected: integration assertions fail
because the presenter does not invoke the controller.

- [ ] **Step 3: Add the minimal presenter hook**

Before reconciliation, build and prepare cues from `latestAcceptedSnapshot`.
After reconciliation, enqueue the prepared animation. Cancel animations from
`BeginRecovery`, `ResetForNewMatch`, disable, and destroy paths.

- [ ] **Step 4: Run the focused and full verification suites**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: both assemblies pass with zero failures.

