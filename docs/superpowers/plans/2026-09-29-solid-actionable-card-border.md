# Solid Actionable Card Border Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace card-art-derived actionable outlines with solid rectangular blue and gold frames matching the Sideline reference.

**Architecture:** `UAActionableCardOutline` will own one non-interactive child `Image` behind the card face. Existing presenter state and eligibility logic will continue to call `SetState`; only that method's rendering implementation changes.

**Tech Stack:** Unity 6000.3.9f1, C#, Unity UI `Image`, NUnit, Unity Test Framework.

## Global Constraints

- Playable hand cards use `Color32(0, 200, 255, 255)`.
- Activatable board cards use `Color32(255, 196, 64, 255)`.
- The frame extends 5 UI units outside each edge.
- The frame is a plain rectangle and does not use card-art transparency.
- The frame does not receive raycasts.
- Do not change snapshots, eligibility, presenter state transitions, or command submission.

---

## File Structure

- `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`: creates, colors, enables, and disables the visual frame.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: verifies the frame through the real presenter and protects existing clearing behavior.

### Task 1: Render an independent solid frame

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:509-557,6009-6037`
- Modify: `Assets/Script/Network/Presentation/UAActionableCardOutline.cs:10-46`

**Interfaces:**
- Consumes: `UAActionableCardOutline.SetState(ActionableOutlineState state)` and the existing `Front` or `Image` face lookup.
- Produces: one child `Image` named `ActionableOutline`, enabled and colored for actionable states and disabled for `None`.

- [ ] **Step 1: Change the PlayMode test to require a reusable solid child frame**

In `MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally`, replace the face `Outline` reuse assertions with child-frame reuse assertions:

```csharp
Transform handVisual = FindPresented(fixture.PlayerHand, "hand-action");
Image originalBorder = handVisual.Find("ActionableOutline")
    ?.GetComponent<Image>();
Assert.That(originalBorder, Is.Not.Null);
fixture.Presenter.ApplySnapshot(Snapshot(2,
    Player(0, hand: Zone(hand, idleHand), front: Zone(front),
        energy: Zone(energy)),
    Player(1, front: Zone(opponent)),
    playableHand: new[] { "hand-action" },
    activatableMain: new[] { "front-action", "energy-action",
        "opponent-action" }));
Transform reconciledVisual = FindPresented(fixture.PlayerHand,
    "hand-action");
Assert.That(reconciledVisual, Is.SameAs(handVisual));
Assert.That(reconciledVisual.Find("ActionableOutline")
    ?.GetComponent<Image>(), Is.SameAs(originalBorder));
```

Replace the actionable helpers with:

```csharp
private static bool EnabledOutline(Transform visual)
{
    Image border = visual?.Find("ActionableOutline")
        ?.GetComponent<Image>();
    return border != null && border.enabled;
}

private static void AssertActionableOutline(Transform root,
    string key, Color expectedColor)
{
    Transform visual = FindPresented(root, key);
    Assert.That(visual, Is.Not.Null);
    Transform borderTransform = visual.Find("ActionableOutline");
    Assert.That(borderTransform, Is.Not.Null);
    Image border = borderTransform.GetComponent<Image>();
    Assert.That(border, Is.Not.Null);
    Assert.That(border.enabled, Is.True);
    Assert.That(border.color, Is.EqualTo(expectedColor));
    Assert.That(border.raycastTarget, Is.False);
    Assert.That(borderTransform.GetSiblingIndex(), Is.Zero);
    RectTransform rect = (RectTransform)borderTransform;
    Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
    Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
    Assert.That(rect.offsetMin, Is.EqualTo(new Vector2(-5f, -5f)));
    Assert.That(rect.offsetMax, Is.EqualTo(new Vector2(5f, 5f)));
}
```

- [ ] **Step 2: Run the changed test assembly and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: `MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally` fails because the current implementation does not create `ActionableOutline`.

- [ ] **Step 3: Replace the face outline with the minimum solid-frame implementation**

Replace the body of `UAActionableCardOutline` with:

```csharp
public sealed class UAActionableCardOutline : MonoBehaviour
{
    private const string BorderName = "ActionableOutline";
    private static readonly Color PlayableBlue =
        new Color32(0, 200, 255, 255);
    private static readonly Color ActivatableGold =
        new Color32(255, 196, 64, 255);
    private static readonly Vector2 BorderInset = new Vector2(5f, 5f);
    private Image ownedBorder;

    public void SetState(ActionableOutlineState state)
    {
        Transform face = transform.Find("Front") ?? transform.Find("Image");
        if (face == null || face.GetComponent<Graphic>() == null)
        {
            if (ownedBorder != null)
                ownedBorder.enabled = false;
            return;
        }

        if (state == ActionableOutlineState.None)
        {
            if (ownedBorder != null)
                ownedBorder.enabled = false;
            return;
        }

        EnsureBorder();
        ownedBorder.color = state == ActionableOutlineState.Playable
            ? PlayableBlue
            : ActivatableGold;
        ownedBorder.enabled = true;
    }

    private void EnsureBorder()
    {
        if (ownedBorder != null)
            return;

        Transform existing = transform.Find(BorderName);
        if (existing != null)
            ownedBorder = existing.GetComponent<Image>();
        if (ownedBorder == null)
        {
            var border = new GameObject(BorderName, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            border.transform.SetParent(transform, false);
            ownedBorder = border.GetComponent<Image>();
        }

        RectTransform rect = (RectTransform)ownedBorder.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = -BorderInset;
        rect.offsetMax = BorderInset;
        rect.SetAsFirstSibling();
        ownedBorder.raycastTarget = false;
    }
}
```

- [ ] **Step 4: Run the networking PlayMode assembly and verify GREEN**

Run the command from Step 2 again.

Expected: `Unity PlayMode tests passed: 423` or a larger passing count, with zero failures.

- [ ] **Step 5: Verify the implementation boundary**

Run:

```powershell
rg -n "ActionableOutline|BorderInset|PlayableBlue|ActivatableGold|effectDistance" 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --check
git diff -- 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
```

Expected: production code creates only the solid child `Image`; existing presenter state logic is absent from the diff; no whitespace errors exist.

- [ ] **Step 6: Commit only production and test changes**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "style: render solid actionable card borders"
```

### Task 2: Final verification and generated-file cleanup

**Files:**
- Verify: `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`
- Verify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: the implementation committed by Task 1.
- Produces: clean verification evidence without committing Unity-generated artifacts.

- [ ] **Step 1: Run the complete relevant test assembly from the committed tree**

Run the command from Task 1, Step 2.

Expected: all `FYP.UA.Networking.Tests` PlayMode tests pass with zero failures.

- [ ] **Step 2: Restore only tracked Unity-generated linker files if the test removed them**

Run:

```powershell
git restore --source=HEAD -- 'Assets/AddressableAssetsData/link.xml' 'Assets/AddressableAssetsData/link.xml.meta'
```

- [ ] **Step 3: Inspect the final tree without staging generated test results**

Run:

```powershell
git diff --check HEAD
git status --short
git show --stat --oneline HEAD
```

Expected: the implementation commit contains only the two Task 1 files. `TestResults-PlayMode.xml` may remain untracked as test evidence and must not be committed.
