# Actionable Outline Style Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make playable hand cards and activatable field cards use the same Unity UI `Outline` treatment and thickness as the activatable Sideline button while keeping hand cards blue and field cards gold.

**Architecture:** `UAActionableCardOutline` will stop creating a separate expanded child `Image` and will instead configure one `Outline` on the visible card-face `Graphic`. It will reuse an existing face `Outline`, allowing the established Main/Attack phase presentation ordering to remain the single owner of the currently visible state without duplicate effects.

**Tech Stack:** Unity 6000.3.9f1, C#, Unity UI `Graphic`/`Outline`, NUnit, Unity Test Framework.

## Global Constraints

- Playable hand cards remain `Color32(40, 150, 255, 255)` blue.
- Activatable field cards remain `Color32(255, 196, 64, 255)` gold.
- Both use `Outline.effectDistance = new Vector2(5f, -5f)`, matching the Sideline effect.
- Reuse an existing face `Outline`; never add duplicate outline components.
- Do not change action eligibility, command submission, snapshots, networking, scenes, or prefabs.
- Do not stage or commit `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset` or `Assets/Scenes/UA/UA Network Bootstrap.unity`.

---

## File Responsibilities

- `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`: owns the runtime actionable visual state on a card face.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: verifies exact colors, Unity `Outline` configuration, state clearing, component reuse, and attack-outline compatibility through the real presenter.

### Task 1: Replace the custom border image with the shared Outline design

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:509-535,5608-5633`
- Modify: `Assets/Script/Network/Presentation/UAActionableCardOutline.cs:1-65`

**Interfaces:**
- Consumes: `UAActionableCardOutline.SetState(ActionableOutlineState state)` and the existing visible face lookup (`Front` or `Image`).
- Produces: exactly one enabled `UnityEngine.UI.Outline` on the visible face for `Playable` and `ActivatableMain`, with the requested color and `(5, -5)` effect distance.

- [ ] **Step 1: Change the PlayMode assertions to describe the shared Outline design**

Replace `EnabledOutline` and `AssertActionableOutline` in `UABattlePresenterTests` with helpers that inspect the visible face rather than the removed `ActionableOutline` child:

```csharp
private static Transform ActionableFace(Transform visual) =>
    visual?.Find("Front") ?? visual?.Find("Image");

private static bool EnabledOutline(Transform visual)
{
    Outline outline = ActionableFace(visual)?.GetComponent<Outline>();
    return outline != null && outline.enabled;
}

private static void AssertActionableOutline(Transform root,
    string key, Color expectedColor)
{
    Transform visual = FindPresented(root, key);
    Assert.That(visual, Is.Not.Null);
    Assert.That(visual.Find("ActionableOutline"), Is.Null,
        "Actionable visuals use the same face Outline design as Sideline.");
    Transform face = ActionableFace(visual);
    Assert.That(face, Is.Not.Null);
    Outline[] outlines = face.GetComponents<Outline>();
    Assert.That(outlines, Has.Length.EqualTo(1));
    Assert.That(outlines[0].enabled, Is.True);
    Assert.That(outlines[0].effectColor, Is.EqualTo(expectedColor));
    Assert.That(outlines[0].effectDistance,
        Is.EqualTo(new Vector2(5f, -5f)));
}
```

Extend `MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally` by applying the same snapshot a second time before its assertions. This makes the `Has.Length.EqualTo(1)` assertion verify component reuse rather than only initial creation. Keep the exact expected colors already in the test:

```csharp
AssertActionableOutline(fixture.PlayerHand, "hand-action",
    new Color32(40, 150, 255, 255));
AssertActionableOutline(fixture.PlayerFront, "front-action",
    new Color32(255, 196, 64, 255));
AssertActionableOutline(fixture.PlayerEnergy, "energy-action",
    new Color32(255, 196, 64, 255));
```

- [ ] **Step 2: Run PlayMode and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: `MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally` fails because the current implementation creates an `ActionableOutline` child `Image` and does not configure a face `Outline`. The test run must compile; a compilation error is not an acceptable RED result.

- [ ] **Step 3: Implement the minimum shared Outline behavior**

Replace the `BorderName`, `BorderInset`, and `Image ownedBorder` implementation in `UAActionableCardOutline` with:

```csharp
private static readonly Vector2 EffectDistance = new Vector2(5f, -5f);
private Outline ownedOutline;

public void SetState(ActionableOutlineState state)
{
    Transform face = transform.Find("Front") ?? transform.Find("Image");
    Graphic graphic = face == null ? null : face.GetComponent<Graphic>();
    if (graphic == null)
    {
        if (ownedOutline != null)
            ownedOutline.enabled = false;
        return;
    }

    if (state == ActionableOutlineState.None)
    {
        if (ownedOutline != null)
            ownedOutline.enabled = false;
        return;
    }

    ownedOutline = graphic.GetComponent<Outline>() ??
        graphic.gameObject.AddComponent<Outline>();
    ownedOutline.effectColor = state == ActionableOutlineState.Playable
        ? PlayableBlue
        : ActivatableGold;
    ownedOutline.effectDistance = EffectDistance;
    ownedOutline.enabled = true;
}
```

Delete `EnsureBorder()` entirely. Do not add a new style class or modify the Sideline panel; its existing values are already the source design.

- [ ] **Step 4: Run PlayMode and verify GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: all networking PlayMode tests pass, including actionable-state clearing and `ActionableOutlinesDoNotReplaceAttackSelectionOutline`.

- [ ] **Step 5: Run static and working-tree checks**

Run:

```powershell
rg -n "ActionableOutline|BorderInset|PlayableBlue|ActivatableGold|effectDistance" 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --check
git status --short
```

Expected: no production creation of an `ActionableOutline` child remains; exact blue/gold constants and `(5, -5)` assertion remain; no whitespace errors; the user font and pre-existing generated Network Bootstrap scene remain unstaged.

- [ ] **Step 6: Commit the implementation**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "style: unify actionable card outlines"
```

Expected: the commit contains exactly the two listed files.

### Task 2: Final verification

**Files:**
- Verify only: `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`
- Verify only: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: the committed `UAActionableCardOutline` implementation from Task 1.
- Produces: verification evidence for the branch handoff.

- [ ] **Step 1: Rerun the complete relevant assembly from the committed tree**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failures.

- [ ] **Step 2: Restore generated test output and inspect the final boundary**

Restore only the tracked test-result files if Unity modified them, then run:

```powershell
git diff --check HEAD
git show --stat --oneline HEAD
git status --short
```

Expected: the implementation commit contains only the two Task 1 files; no test result is left modified; the user font and pre-existing generated Network Bootstrap scene are not staged or committed.
