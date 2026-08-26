# Zone Component Top Card and Windows Resolution Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Bind both players' Deck, Graveyard, and Remove top-card previews to their real zone components and launch Windows Player in exclusive fullscreen at 1920 x 1080.

**Architecture:** `UABattlePresenter` continues to own reusable card visuals but reconciles only one preview per public zone. `UANetworkSceneBuilder` wires the six real tile `RectTransform`s into the presenter, so previews inherit component movement instead of using screen coordinates. A Windows-only non-UI initializer and Player Settings enforce launch resolution without affecting Editor or Android.

**Tech Stack:** Unity 6000.3.9f1, C#/.NET, uGUI `RectTransform`, Unity Test Framework/NUnit, Windows Player.

## Global Constraints

- Work only in `C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl` on `codex/remote-card-art`, starting from `bac84473` or a descendant.
- Preserve the unrelated modified `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset`; never stage or restore it.
- Preserve `D:\FYP\Cards`, including `cards-v2026.08.24.1`; never clear or force a re-download of the 3.29 GB cache.
- Use actual component `RectTransform` references. Do not add screen-space or resolution-specific preview coordinates.
- Keep existing tile positions, dark styling, Label, Count, Button, and modal behavior.
- Deck shows one generic back and remains non-interactive. Graveyard and Remove show one face-up, non-raycast top card and remain clickable.
- Windows Player requests `1920 x 1080` with `FullScreenMode.ExclusiveFullScreen`; Editor and Android do nothing.
- Unity tests use `D:\Unity\6000.3.9f1\Editor\Unity.exe` and the exact worktree. Omit `-quit` because Unity 6000.3.9f1 can exit before Test Runner; terminate only the exact started process after XML completion.
- Do not merge, push, rewrite history, or clean unrelated files.

---

### Task 1: Reconcile one component-bound preview per zone

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `PlayerStateSnapshot.Deck`, `.Outside`, `.Removed`, `GetOrCreateVisual(string)`, `ApplyIdentity(GameObject,string)`, and real zone `Transform`s.
- Produces: serialized `playerDeck`, `opponentDeck`; `ReconcileTopPreview(ZoneSnapshot, Transform, ISet<string>, string)`; parent-relative preview placement.

- [ ] **Step 1: Add fixture roots and failing top-preview tests**

Add `PlayerDeck` and `OpponentDeck` to `PresenterFixture`, create them in `CreatePresenterFixture`, and bind them as `playerDeck` and `opponentDeck`. Create all six Deck/Outside/Removed fixture roots with this helper so the tests exercise UI parenting rather than plain Transforms:

```csharp
private static RectTransform RectChild(GameObject parent, string name)
{
    var child = new GameObject(name, typeof(RectTransform));
    child.transform.SetParent(parent.transform, false);
    return child.GetComponent<RectTransform>();
}
```

Add this behavioral test:

```csharp
[Test]
public void PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack()
{
    PresenterFixture fixture = CreatePresenterFixture();
    ZoneSnapshot deck = new ZoneSnapshot(34, Array.Empty<CardSnapshot>());
    CardSnapshot graveBottom = Card("grave-bottom", "DEF/GB", null, 0,
        CardZone.Outside, 0);
    CardSnapshot graveTop = Card("grave-top", "DEF/GT", null, 0,
        CardZone.Outside, 1);
    CardSnapshot removeBottom = Card("remove-bottom", "DEF/RB", null, 0,
        CardZone.Removed, 0);
    CardSnapshot removeTop = Card("remove-top", "DEF/RT", null, 0,
        CardZone.Removed, 1);

    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, deck: deck, outside: Zone(graveBottom, graveTop),
            removed: Zone(removeBottom, removeTop)),
        Player(1, deck: deck)));

    Assert.That(ActivePreviewCount(fixture.PlayerDeck), Is.EqualTo(1));
    Assert.That(FindPresented(fixture.PlayerOutside, "grave-top"), Is.Not.Null);
    Assert.That(FindPresented(fixture.PlayerOutside, "grave-bottom"), Is.Null);
    Assert.That(FindPresented(fixture.PlayerRemoved, "remove-top"), Is.Not.Null);
    Assert.That(FindPresented(fixture.PlayerRemoved, "remove-bottom"), Is.Null);
    Assert.That(ActivePreviewCount(fixture.OpponentDeck), Is.EqualTo(1));
}
```

Add a second test using RectTransform roots with Label and Count children:

```csharp
[Test]
public void TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks()
{
    PresenterFixture fixture = CreatePresenterFixture();
    Transform label = Child(fixture.PlayerOutside.gameObject, "Label");
    Transform count = Child(fixture.PlayerOutside.gameObject, "Count");
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, outside: Zone(Card("top", "DEF/TOP", null, 0,
            CardZone.Outside, 0))), Player(1)));

    Transform preview = FindPresented(fixture.PlayerOutside, "top");
    Assert.That(preview.parent, Is.SameAs(fixture.PlayerOutside));
    Assert.That(preview.GetSiblingIndex(), Is.LessThan(label.GetSiblingIndex()));
    Assert.That(preview.GetSiblingIndex(), Is.LessThan(count.GetSiblingIndex()));
    Assert.That(preview.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
    Vector3 before = preview.position;
    fixture.PlayerOutside.position += new Vector3(73f, 41f, 0f);
    Assert.That(preview.position - before,
        Is.EqualTo(new Vector3(73f, 41f, 0f)));
}
```

`ActivePreviewCount` counts active direct children excluding Label and Count.

- [ ] **Step 2: Run focused tests and verify RED**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack;FYP.UA.Networking.Tests.UABattlePresenterTests.TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks' `
  -testResults 'TestResults-ZoneTopPreview-Red.xml' `
  -logFile 'Logs/zone-top-preview-red.log'
```

Expected: RED because Deck roots do not exist and all Outside/Removed cards are currently reconciled.

- [ ] **Step 3: Implement top-only reconciliation**

Add:

```csharp
[SerializeField] private Transform playerDeck;
[SerializeField] private Transform opponentDeck;
```

Keep Hand/Life/field calls unchanged. Replace the Outside/Removed calls in `ReconcilePlayer` with:

```csharp
string side = player.Id.Value.ToString();
ReconcileTopPreview(player.Deck,
    local ? playerDeck : opponentDeck, desired, "deck-back:" + side);
ReconcileTopPreview(player.Outside,
    local ? playerOutside : opponentOutside, desired, null);
ReconcileTopPreview(player.Removed,
    local ? playerRemoved : opponentRemoved, desired, null);
```

Extract the current loop body into `ReconcileCard(CardSnapshot, Transform, ISet<string>, bool, bool)`, where the final flag selects preview placement. Implement:

```csharp
private void ReconcileTopPreview(ZoneSnapshot zone, Transform root,
    ISet<string> desired, string deckBackKey)
{
    if (zone == null || root == null || zone.Count <= 0)
        return;
    if (deckBackKey != null)
    {
        if (!desired.Add(deckBackKey)) return;
        GameObject back = GetOrCreateVisual(deckBackKey);
        back.name = deckBackKey;
        PlaceZonePreview(back, root);
        ApplyIdentity(back, null);
        return;
    }
    CardSnapshot top = zone.Cards.LastOrDefault();
    if (top != null && !string.IsNullOrWhiteSpace(top.DefinitionId))
        ReconcileCard(top, root, desired, false, true);
}

private static void PlaceZonePreview(GameObject visual, Transform root)
{
    visual.transform.SetParent(root, false);
    if (visual.transform is RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
    else visual.transform.localPosition = Vector3.zero;
    visual.transform.localScale = Vector3.one;
    visual.transform.localRotation = Quaternion.identity;
    visual.transform.SetAsFirstSibling();
    CanvasGroup group = visual.GetComponent<CanvasGroup>() ??
        visual.AddComponent<CanvasGroup>();
    group.blocksRaycasts = false;
    group.interactable = false;
}
```

Normal non-preview reconciliation must restore `CanvasGroup.blocksRaycasts = true`. Include both Deck roots in `RetireLegacyVisuals`. Do not add coordinates.

- [ ] **Step 4: Verify GREEN and full presenter regression**

Run Step 2 with `TestResults-ZoneTopPreview-Green.xml`, then run all `UABattlePresenterTests` to `TestResults-ZoneTopPreview-Presenter.xml`. Update old Outside/Removed assertions to expect only the final card, without weakening hand/field/recovery assertions.

- [ ] **Step 5: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' `
  'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'fix: bind public zone top previews to components'
```

---

### Task 2: Wire the six real visible zone components

**Files:**
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Consumes: Task 1 presenter fields.
- Produces: exact references from presenter fields to all six visible tile RectTransforms.

- [ ] **Step 1: Add failing exact-reference assertions**

In `BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions`, assert:

```csharp
Assert.That(presenterState.FindProperty("playerDeck").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(player, "deckCountText")));
Assert.That(presenterState.FindProperty("playerOutside").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(player, "graveyardButton")));
Assert.That(presenterState.FindProperty("playerRemoved").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(player, "removeAreaButton")));
Assert.That(presenterState.FindProperty("opponentDeck").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(opponent, "deckCountText")));
Assert.That(presenterState.FindProperty("opponentOutside").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(opponent, "graveyardButton")));
Assert.That(presenterState.FindProperty("opponentRemoved").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(opponent, "removeAreaButton")));
```

Extend build-verifier required presenter fields with `playerDeck` and `opponentDeck`.

- [ ] **Step 2: Run focused builder test and verify RED**

Record SHA-256 for all four enabled Scenes and `EditorBuildSettings.asset`. Run the focused builder test to `TestResults-ZoneComponentWiring-Red.xml`. Expected: stale opponent Outside/Removed roots and unwired Deck roots. Restore test-generated state to the recorded baseline before implementation.

- [ ] **Step 3: Bind existing tile variables, not positions**

At the end of `EnsureAuthoritativeZonePanels`, add:

```csharp
SetSerializedReference(presenter, "playerDeck", localDeckRect);
SetSerializedReference(presenter, "playerOutside", localGraveyardRect);
SetSerializedReference(presenter, "playerRemoved", localRemovedRect);
SetSerializedReference(presenter, "opponentDeck", opponentDeckRect);
SetSerializedReference(presenter, "opponentOutside", opponentGraveyardRect);
SetSerializedReference(presenter, "opponentRemoved", opponentRemovedRect);
```

Run `EnsureBattlePassBlockButton` once against the worktree to serialize only these references. Do not invoke Card Content Scene builders. Reject positional, font, or unrelated Scene YAML changes.

- [ ] **Step 4: Verify idempotency and exact wiring**

Run the builder a second time and confirm no additional diff. Run the focused scene-builder test and all `UANetworkBuildVerifierTests` to `TestResults-ZoneComponentWiring-Green.xml`. Expected: pass; other Scene and Build Settings hashes remain unchanged.

- [ ] **Step 5: Commit Task 2**

```powershell
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' `
  'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' `
  'Assets/Script/Editor/UANetworkBuildVerifier.cs' `
  'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m 'fix: wire card previews to visible zone tiles'
```

---

### Task 3: Enforce Windows exclusive fullscreen at 1920 x 1080

**Files:**
- Create: `Assets/Script/WindowsPlayerResolution.cs`
- Create by Unity import: `Assets/Script/WindowsPlayerResolution.cs.meta`
- Create: `Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs`
- Create by Unity import: `Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs.meta`
- Modify: `ProjectSettings/ProjectSettings.asset`

**Interfaces:**
- Produces: `WindowsPlayerResolution.Width`, `.Height`, `.Mode`, and a Windows-Player-only before-scene initializer.

- [ ] **Step 1: Add failing resolution tests**

Create Editor tests:

```csharp
[Test]
public void WindowsResolutionPolicyIsExclusive1920By1080()
{
    Type policy = Type.GetType("WindowsPlayerResolution, Assembly-CSharp");
    Assert.That(policy, Is.Not.Null);
    Assert.That((int)policy.GetField("Width",
        BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue(),
        Is.EqualTo(1920));
    Assert.That((int)policy.GetField("Height",
        BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue(),
        Is.EqualTo(1080));
    Assert.That((FullScreenMode)policy.GetField("Mode",
        BindingFlags.Static | BindingFlags.NonPublic).GetValue(null),
        Is.EqualTo(FullScreenMode.ExclusiveFullScreen));
}

[Test]
public void StandalonePlayerSettingsMatchFixedResolutionPolicy()
{
    Assert.That(PlayerSettings.defaultScreenWidth, Is.EqualTo(1920));
    Assert.That(PlayerSettings.defaultScreenHeight, Is.EqualTo(1080));
    Assert.That(PlayerSettings.fullScreenMode,
        Is.EqualTo(FullScreenMode.ExclusiveFullScreen));
    Assert.That(PlayerSettings.resizableWindow, Is.False);
}
```

- [ ] **Step 2: Run focused tests and verify RED**

Run `FYP.UA.Editor.Tests.WindowsPlayerResolutionTests` to `TestResults-WindowsResolution-Red.xml`. Expected: runtime type missing and current defaults are 1024 x 768 / FullScreenWindow.

- [ ] **Step 3: Add runtime policy and Player Settings**

Create:

```csharp
using UnityEngine;

internal static class WindowsPlayerResolution
{
    internal const int Width = 1920;
    internal const int Height = 1080;
    internal static readonly FullScreenMode Mode =
        FullScreenMode.ExclusiveFullScreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        Screen.SetResolution(Width, Height, Mode);
#endif
    }
}
```

Change only these Windows Player Settings fields:

```yaml
defaultScreenWidth: 1920
defaultScreenHeight: 1080
resizableWindow: 0
fullscreenMode: 0
```

Do not change Android resolution/orientation/fullscreen settings.

- [ ] **Step 4: Verify GREEN and compile regression**

Run focused resolution tests to `TestResults-WindowsResolution-Green.xml`, then full EditMode and focused presenter PlayMode. Expected: zero compiler errors and no Editor/Android resolution call.

- [ ] **Step 5: Commit Task 3**

```powershell
git add -- 'Assets/Script/WindowsPlayerResolution.cs' `
  'Assets/Script/WindowsPlayerResolution.cs.meta' `
  'Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs' `
  'Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs.meta' `
  'ProjectSettings/ProjectSettings.asset'
git commit -m 'feat: enforce Windows exclusive 1080p resolution'
```

---

### Task 4: Build and validate the real `D:\FYP` Player

**Files:**
- Verify: all Task 1-3 files
- Update without staging protected earlier content: `online_photo.md`

**Interfaces:**
- Consumes: component-bound previews, exact Scene wiring, Windows resolution policy, preserved `D:\FYP\Cards`.
- Produces: fresh test/build/Player evidence.

- [ ] **Step 1: Run final automated regression**

Run all `FYP.UA.Networking.Tests` PlayMode tests to `TestResults-ZonePreview-Final-PlayMode.xml` and the full EditMode suite to `TestResults-ZonePreview-Final-EditMode.xml`. Expected: zero new failures. If the known responsive-layout test fails, rerun it focused and report it separately; do not weaken it.

- [ ] **Step 2: Build and audit a staging Player**

Invoke the existing `FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows` method without invoking any Scene Builder. Its exact staging output is `Build/CardContentVerification/Windows/CardContentVerification.exe`. Verify `Succeeded`, zero build errors, exclusive 1920 x 1080 settings, no source card PNG/remote bundles, and unchanged Scene/Build Settings hashes.

- [ ] **Step 3: Safely update `D:\FYP` without touching Cards**

Confirm `D:\FYP\FYP.exe` is stopped. Create one timestamped sibling backup such as `D:\FYP-player-backup-20260826-235959`. In PowerShell, define this exact program-entry allowlist:

```powershell
$programEntries = @(
  'D3D12',
  'FYP_BurstDebugInformation_DoNotShip',
  'FYP_Data',
  'MonoBleedingEdge',
  'FYP.exe',
  'UnityCrashHandler64.exe',
  'UnityPlayer.dll',
  'WinPixEventRuntime.dll'
)
```

For every existing source, resolve its absolute path and assert it is an immediate child of `D:\FYP` before using `Move-Item -LiteralPath` into the verified backup. Leave `D:\FYP\Cards` and the unrelated `D:\FYP\FYP.zip` untouched. Copy the verifier build root into `D:\FYP`, renaming only `CardContentVerification.exe` and `CardContentVerification_Data` to `FYP.exe` and `FYP_Data`; copy the other allowlisted runtime entries by their original names. Recheck `active-version.json`, file count, and bytes. Keep the backup until validation passes.

- [ ] **Step 4: Validate the real Player**

Launch `D:\FYP\FYP.exe`, enter a match, and put at least two cards in each player's Graveyard and Remove. Confirm:

- exclusive 1920 x 1080;
- each Deck shows one generic back and correct count;
- each Graveyard/Remove shows only its final snapshot card;
- Label/Count remain visible and clicking opens the complete viewer;
- previews move with their component and never appear in old Outside/Removed areas;
- Player.log has zero `InvalidKeyException`, missing `images/` key, and card-art load failures.

- [ ] **Step 5: Update handoff and audit scope**

Append commits, exact totals, build result, screenshots, Player logs, resolution, and Cards preservation evidence to `online_photo.md`. Run:

```powershell
git diff --check bac84473..HEAD
git diff --name-only bac84473..HEAD
git status --short
git log --oneline bac84473..HEAD
```

Expected committed scope: presenter/tests, builder/verifier/tests, Battle Scene reference wiring, resolution initializer/tests/meta, and four Windows Player Settings fields. No font, Card Content Scene, Addressables group, crawler, publisher, generated XML/log, build artifact, or `D:\FYP` binary is committed.
