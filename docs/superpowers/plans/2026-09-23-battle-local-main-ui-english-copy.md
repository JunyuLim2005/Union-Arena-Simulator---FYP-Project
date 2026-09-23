# Battle Local Main UI English Copy Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make `UA Battle Zone` retain the exact UI design from the local `main` branch while changing all player-visible copy to English sentence case, with Japanese allowed only in the Big image Effect body at runtime.

**Architecture:** Treat `main:Assets/Scenes/UA/UA Battle Zone.unity` as an immutable local visual baseline and compare its serialized YAML with the working scene after canonicalizing only `m_text` and `m_Text` values. Restore the ten unauthorized RectTransform changes directly in the scene YAML, make the legacy Battle wiring command text-and-reference-only, and rely on the existing English UI audit for the scene and every Selection panel.

**Tech Stack:** Unity 6000.3.9f1, C#, Unity UI, TextMesh Pro, NUnit, Git local refs, existing PowerShell Unity runners.

## Global Constraints

- Work on `ui-link-branch`; preserve commit `ec5b350b` and all unrelated user changes.
- Use only the local `main` ref as the Battle visual source. Do not fetch and do not read `origin/main` or another remote ref.
- `Assets/Scenes/UA/UA Battle Zone.unity` may differ from local `main` only in `m_text` and `m_Text` values, plus nonvisual serialized references that are strictly required by current runtime behavior.
- Preserve the local `main` GameObject hierarchy, active state, RectTransforms, colors, Sprites, font assets, font sizes, materials, alignment, Canvas, Camera, EventSystem, and sorting.
- All player-visible copy uses English sentence case. Preserve acronym capitalization for `IP`, `LAN`, `AP`, `BP`, `UA`, and `TCG`.
- All Selection panel titles, descriptions, options, buttons, empty states, and errors remain English sentence case.
- Only `Canvas/Root_Horizontal_Layout/Left_Detail_Panel/Scroll View/Viewport/Content/CardEffectText` may display official Japanese Effect body text at runtime. Its heading remains `Effect`.
- Preserve the authored AP draw and Skip block buttons and all current network, selection, zone-viewing, and effect-resolution behavior.
- Do not regenerate the Battle Scene, do not create new File IDs, and do not use `EnsureBattlePassBlockButton` to position, resize, recolor, re-font, reparent, or reorder UI objects.

---

## File Structure

### Modified files

- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs` — local-main parity regression, English placeholder assertions, and non-mutating Battle wiring coverage.
- `Assets/Script/Editor/UANetworkSceneBuilder.cs` — retain the legacy Battle wiring entry point but limit it to text and serialized runtime references.
- `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs` — add the exact `Choose an effect` scene-copy expectation and retain the single Japanese Effect-body exception.
- `Assets/Scenes/UA/UA Battle Zone.unity` — restore ten local-main RectTransform values and replace inaccurate placeholders with English or empty runtime-owned values.

No new runtime class, package, scene, font, Sprite, or UI asset is introduced.

---

### Task 1: Lock Battle visual parity to the local main scene

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Produces test helper: `ReadLocalMainBattleScene()` returning the local `main` scene YAML through `git show`.
- Produces test helper: `WithoutUiText(string yaml)` returning deterministic YAML with only `m_text` and `m_Text` scalar values canonicalized.
- Produces regression test: `BattleSceneMatchesLocalMainExceptUiText()`.

- [ ] **Step 1: Add the failing local-main parity test**

Add `using System.Collections.Generic;`, `using System.Diagnostics;`, `using System.IO;`, and `using System.Text;` to `UANetworkSceneBuilderTests.cs`, then add this test and helpers inside `UANetworkSceneBuilderTests`:

```csharp
[Test]
public void BattleSceneMatchesLocalMainExceptUiText()
{
    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
    string scenePath = CardContentBuildSceneOrder.BattleScenePath;
    string workingScene = File.ReadAllText(
        Path.Combine(projectRoot, scenePath));
    string localMainScene = ReadLocalMainBattleScene(projectRoot, scenePath);

    Assert.That(WithoutUiText(workingScene),
        Is.EqualTo(WithoutUiText(localMainScene)),
        "Battle UI must match the local main ref except m_text/m_Text values.");
}

private static string ReadLocalMainBattleScene(string projectRoot,
    string scenePath)
{
    var start = new ProcessStartInfo
    {
        FileName = "git",
        Arguments = $"show \"main:{scenePath.Replace('\\', '/')}\"",
        WorkingDirectory = projectRoot,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };
    using (Process process = Process.Start(start))
    {
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.That(process.ExitCode, Is.Zero,
            "Unable to read local main Battle Scene: " + error);
        return output;
    }
}

private static string WithoutUiText(string yaml)
{
    string[] lines = yaml.Replace("\r\n", "\n").Replace('\r', '\n')
        .Split('\n');
    var result = new StringBuilder(yaml.Length);
    for (int index = 0; index < lines.Length; index++)
    {
        string line = lines[index];
        string trimmed = line.TrimStart();
        string property = trimmed.StartsWith("m_text:",
                StringComparison.Ordinal)
            ? "m_text:"
            : trimmed.StartsWith("m_Text:", StringComparison.Ordinal)
                ? "m_Text:"
                : null;
        if (property == null)
        {
            result.AppendLine(line);
            continue;
        }

        int propertyOffset = line.IndexOf(property, StringComparison.Ordinal);
        string scalar = trimmed.Substring(property.Length).TrimStart();
        result.Append(line.Substring(0, propertyOffset))
            .AppendLine("<ui-text>");
        if (!scalar.StartsWith("'", StringComparison.Ordinal) ||
            scalar.Length > 1 && scalar.EndsWith("'", StringComparison.Ordinal))
            continue;

        while (index + 1 < lines.Length)
        {
            index++;
            if (lines[index].EndsWith("'", StringComparison.Ordinal))
                break;
        }
    }
    return result.ToString();
}
```

The literal Git object name is `main:<path>`; do not parameterize it with a remote name.

- [ ] **Step 2: Run the focused Editor tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: `BattleSceneMatchesLocalMainExceptUiText` fails. The current scene differs from local `main` in ten `m_AnchoredPosition` fields.

- [ ] **Step 3: Restore the ten exact local-main RectTransform values**

In `Assets/Scenes/UA/UA Battle Zone.unity`, change only these values from the current side to the local-main side:

```text
{x: 0, y: 0}       -> {x: 0, y: -37}
{x: 0, y: 10}      -> {x: 0, y: 36}
{x: 0, y: -0}      -> {x: -698, y: 66}
{x: 0, y: 10}      -> {x: 0, y: 37}
{x: 0, y: 10}      -> {x: 0, y: 33}
{x: 0, y: -0}      -> {x: -698, y: 57}
{x: 0, y: -10}     -> {x: 0, y: -9}
{x: 0, y: 0}       -> {x: 0, y: -45}
{x: 0, y: 0}       -> {x: 50, y: -37}
{x: 0, y: -0}      -> {x: 771, y: 57}
```

Use the surrounding `m_AnchorMin`, `m_AnchorMax`, and existing file order from `git diff main -- 'Assets/Scenes/UA/UA Battle Zone.unity'` to identify each field. Do not alter those surrounding properties.

- [ ] **Step 4: Run the focused Editor tests and confirm GREEN**

Run the Step 2 command again.

Expected: `BattleSceneMatchesLocalMainExceptUiText` passes and the assembly reports zero failures.

- [ ] **Step 5: Audit and commit the parity guard**

Run:

```powershell
git diff --check
git diff --unified=0 main -- 'Assets/Scenes/UA/UA Battle Zone.unity'
```

Expected: the Battle Scene diff contains text fields only.

Commit:

```powershell
git add -- 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m "test: lock battle UI to local main"
```

---

### Task 2: Make Battle copy English without allowing the builder to restyle it

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Keeps public editor entry point: `UANetworkSceneBuilder.EnsureBattlePassBlockButton()`.
- Changes that entry point's contract: it may update English labels and serialized runtime references, but it may not change visual or layout properties.
- Produces regression test: `BattleWiringPassPreservesAuthoredLocalMainUi()`.
- Produces regression test: `BattleSceneHasAccurateEnglishDefaultsWithoutPlaceholders()`.

- [ ] **Step 1: Add failing English-copy and non-mutating-builder tests**

Add these tests to `UANetworkSceneBuilderTests.cs`:

```csharp
[Test]
public void BattleSceneHasAccurateEnglishDefaultsWithoutPlaceholders()
{
    Scene scene = EditorSceneManager.OpenScene(
        CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
    string[] copy = scene.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<TMP_Text>(true))
        .Select(text => text.text)
        .Concat(scene.GetRootGameObjects().SelectMany(root =>
            root.GetComponentsInChildren<Text>(true)).Select(text => text.text))
        .ToArray();

    Assert.That(copy, Does.Contain("AP draw"));
    Assert.That(copy, Does.Contain("Skip block"));
    Assert.That(copy, Does.Contain("Opponent AP 0/0"));
    Assert.That(copy, Does.Contain("Current phase"));
    Assert.That(copy, Does.Contain("Next phase"));
    Assert.That(copy, Does.Contain("Choose an effect"));
    Assert.That(copy, Does.Not.Contain("New Text"));
    Assert.That(copy, Does.Not.Contain("New text"));
    Assert.That(copy, Does.Not.Contain("Choose 1 effect"));
}

[Test]
public void BattleWiringPassPreservesAuthoredLocalMainUi()
{
    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
    string scenePath = CardContentBuildSceneOrder.BattleScenePath;
    string before = File.ReadAllText(Path.Combine(projectRoot, scenePath));

    FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
    FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();

    string after = File.ReadAllText(Path.Combine(projectRoot, scenePath));
    Assert.That(WithoutUiText(after), Is.EqualTo(WithoutUiText(before)),
        "Battle wiring may change copy but must preserve authored UI.");
    Assert.That(WithoutUiText(after),
        Is.EqualTo(WithoutUiText(ReadLocalMainBattleScene(
            projectRoot, scenePath))));
}
```

Replace the old `BattleButtonBuilderRunsTwiceWithoutDuplicates` and `BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions` layout expectations with functional assertions only: exactly one AP draw button, one Skip block button, two `UAAuthoritativeZonePanelUI` components keyed `Player`/`Opponent`, non-null presenter/modal/zone references, and exact English labels. Visual equivalence is owned by `BattleSceneMatchesLocalMainExceptUiText`, not duplicated as hard-coded alternate coordinates.

In `UAEnglishUiAuditTests.FixedSceneOwnedCopyExistsInSentenceCase`, add:

```csharp
[TestCase("Assets/Scenes/UA/UA Battle Zone.unity", "Choose an effect")]
```

- [ ] **Step 2: Run the focused Editor tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: the copy test fails on `Choose 1 effect` and `New text`; the preservation test fails because the legacy Battle wiring pass changes authored RectTransforms.

- [ ] **Step 3: Reduce the legacy Battle wiring command to text and references**

In `UANetworkSceneBuilder.EnsureBattlePassBlockButton()`:

1. Find the existing `Pass Block Button` and `AP Draw Button`; throw a clear `InvalidOperationException` if either authored object or its `Button` is missing.
2. Do not create, reparent, resize, reposition, recolor, re-font, or reorder either button.
3. Set only the existing button labels to `Skip block` and `AP draw`.
4. Set only `Switch Phase Button` copy to `Next phase` and the existing opponent AP copy to `Opponent AP 0/0`.
5. Keep the presenter's `passBlockButton`, `apDrawCardButton`, and `localEnergyText` serialized references and keep `EnsureAuthoritativeSelectionAdapter` because they are nonvisual runtime wiring.
6. Remove the calls to `EnsureAuthoritativeZonePanels` and `EnsureReferenceBattleUi`; the authored scene already contains and binds those objects.
7. Remove the method's CanvasScaler, RectTransform, font, material, alignment, font-size, parent, and sibling-index assignments.

The resulting core must be equivalent to:

```csharp
Button passBlock = roots.SelectMany(root =>
        root.GetComponentsInChildren<Button>(true))
    .Single(button => button.name == "Pass Block Button");
Button apDraw = roots.SelectMany(root =>
        root.GetComponentsInChildren<Button>(true))
    .Single(button => button.name == "AP Draw Button");
Text passLabel = passBlock.GetComponentInChildren<Text>(true);
Text drawLabel = apDraw.GetComponentInChildren<Text>(true);
if (passLabel == null || drawLabel == null)
    throw new InvalidOperationException("Authored Battle button labels are missing.");
passLabel.text = "Skip block";
drawLabel.text = "AP draw";

Transform nextPhase = roots.SelectMany(root =>
        root.GetComponentsInChildren<Transform>(true))
    .Single(transform => transform.name == "Switch Phase Button");
TMP_Text nextPhaseLabel = nextPhase.GetComponentInChildren<TMP_Text>(true);
if (nextPhaseLabel == null)
    throw new InvalidOperationException("Authored next-phase label is missing.");
nextPhaseLabel.text = "Next phase";

var presenterState = new SerializedObject(presenter);
presenterState.FindProperty("passBlockButton").objectReferenceValue = passBlock;
presenterState.FindProperty("apDrawCardButton").objectReferenceValue = apDraw;
presenterState.FindProperty("localEnergyText").objectReferenceValue = info.energyText;
TMP_Text opponentAp = presenterState.FindProperty("opponentActionPointsText")
    .objectReferenceValue as TMP_Text;
if (opponentAp == null)
    throw new InvalidOperationException("Opponent AP text is missing.");
opponentAp.text = "Opponent AP 0/0";
presenterState.ApplyModifiedPropertiesWithoutUndo();
```

Leave the existing visual helper methods unchanged, but do not call them from any Battle path; do not restructure unrelated Network lobby builder code.

- [ ] **Step 4: Replace Battle placeholders with exact safe values**

Edit only `m_text`/`m_Text` scalars in `Assets/Scenes/UA/UA Battle Zone.unity`:

```text
Effect Text (fileID 504862513): New text -> empty string
Option modal TitleText (fileID 1519569923): Choose 1 effect -> Choose an effect
Card selection DescText (fileID 1539175845): New text -> empty string
Big image CardEffectText (fileID 1634816584): New text -> empty string
Card selection TitleText (fileID 1849125784): New text -> empty string
```

Keep the already-correct `AP draw`, `Skip block`, `Current phase`, `Opponent AP 0/0`, `Next phase`, and `Confirm` values. The empty fields are runtime-owned containers and are populated by their presenters when shown. `CardEffectText` remains the sole location that may receive official Japanese `fullEffect` at runtime.

- [ ] **Step 5: Run focused Editor and English UI tests and confirm GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: all Battle builder/parity/copy tests and all `UAEnglishUiAuditTests` pass. If the previously recorded unrelated EVA-100 integration test is still the sole MatchCore failure, verify the XML names that exact pre-existing failure and do not change EVA rule code in this task.

- [ ] **Step 6: Prove the Battle diff is text-only and commit**

Run:

```powershell
git diff --check
git diff --unified=0 main -- 'Assets/Scenes/UA/UA Battle Zone.unity'
```

Expected: every added or removed Battle Scene property is `m_text` or `m_Text`, including the removed continuation lines from the two former multiline `Confirm` scalars; no RectTransform, hierarchy, component, font, color, Sprite, or material line differs.

Commit:

```powershell
git add -- 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m "fix: preserve main battle UI with English copy"
```

---

### Task 3: Run complete automated and visual acceptance

**Files:**
- Modify only if an in-scope verification failure identifies a defect in a file listed in Tasks 1–2.
- Review: `docs/superpowers/specs/2026-09-23-battle-main-ui-english-copy-design.md`
- Review: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Consumes the parity guard, authored scene, English UI audit, networking tests, and existing Network lobby builder validation.
- Produces no new runtime interface.

- [ ] **Step 1: Run fresh automated verification**

Run in this order:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected:

- The focused Editor assembly reports zero failures.
- Networking PlayMode retains the last known 399 passing tests with zero failures.
- Complete EditMode has no new failures; `UAEnglishUiAuditTests` and every Battle test pass. If the known EVA-100 integration failure remains, record its exact test name and unchanged failure message separately.
- `BuildTwiceAndValidate` completes and validates the Network Bootstrap scene twice; it does not open or rewrite `UA Battle Zone`.

- [ ] **Step 2: Re-run immutable source audits after all tests**

Run:

```powershell
git diff --check main...HEAD
git diff --unified=0 main -- 'Assets/Scenes/UA/UA Battle Zone.unity'
git status --short
rg -n 'New Text|New text|Choose 1 Effect|Choose 1 effect|\\u[0-9A-Fa-f]{4}|[\p{Han}\p{Hiragana}\p{Katakana}]' 'Assets/Scenes/UA/UA Battle Zone.unity'
```

Expected: no whitespace errors; Battle Scene serialized differences remain text-only; no placeholders or unauthorized CJK UI strings are found; status contains no unexpected test- or builder-generated scene changes.

- [ ] **Step 3: Perform 1920 × 1080 visual comparison**

In Unity Game view, select `1920 × 1080`, open `UA Battle Zone`, enter Play Mode through the normal Main menu/Network lobby flow, and compare against the local-main baseline guaranteed by `BattleSceneMatchesLocalMainExceptUiText`.

Verify the same positions, dimensions, colors, Sprites, fonts, font sizes, materials, active states, and scroll areas for the Big image section, phase controls, both zone panels, both Selection panels, AP draw, Skip block, Next phase, and both Confirm buttons. Verify all visible labels are English and only the Big image Effect body may show Japanese.

- [ ] **Step 4: Perform 1280 × 720 interaction acceptance**

Set Unity Game view to `1280 × 720`, repeat the Battle flow, and exercise these exact interactions:

1. Mulligan.
2. Raid destination.
3. Trigger choice.
4. Target selection.
5. Discard selection.
6. Top-deck ordering.
7. Yes/No confirmation.
8. Reconnection status.
9. Field-card action menu and both Graveyard/Remove viewers.

Expected: controls remain reachable and unclipped; every Selection panel prompt, option, button, empty state, and error is English sentence case; official Japanese text appears only in the Big image Effect body.

- [ ] **Step 5: Commit only verification-driven corrections**

If Steps 1–4 expose an in-scope defect, first add a failing regression assertion to the existing relevant test, make the smallest correction in the files from Tasks 1–2, rerun all five checks, and commit only those files:

```powershell
git add -- 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m "fix: complete battle UI parity acceptance"
```

If verification changes no files, do not create an empty commit.
