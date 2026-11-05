# Battle Tasks 1 and 2 implementation report

## Result

The Battle scene now matches the local `main` scene for every serialized property except `m_text` and `m_Text` values. The retained English UI copy has no `New Text` / `New text` placeholders, and `Choose an effect` replaces `Choose 1 effect`. The public `EnsureBattlePassBlockButton()` editor command updates existing button and phase labels plus runtime references without creating, moving, sizing, recoloring, re-fonting, or reordering Battle UI. The visual helper methods remain in the file but have no Battle caller.

Implementation commit: `e0610d3f` (`fix: preserve main battle UI with English copy`).

## Files changed

- `Assets/Scenes/UA/UA Battle Zone.unity`: restored the ten authored `m_AnchoredPosition` values from local `main`; changed only UI text scalar values relative to local `main`. Unity serialized the four empty runtime-owned TMP labels as `m_text: ` after the focused test run.
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`: removed Battle visual/layout mutations and calls to `EnsureAuthoritativeZonePanels` and `EnsureReferenceBattleUi`; retained label copy, presenter references, and `EnsureAuthoritativeSelectionAdapter`.
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`: added local-main YAML parity, English defaults, and double-run preservation tests; replaced alternate visual assertions with functional button, presenter, modal, and zone wiring assertions.
- `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`: added the `Choose an effect` scene-owned copy case.

## RED evidence before implementation

Tests and the English audit case were added before scene or builder implementation. The prescribed `& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'` was attempted under the default sandbox, but Unity never reached NUnit: its log repeatedly reported `Connection to channel LicenseClient-Inori refused` and `'com.unity.editor.headless' was not found`; no XML was produced. The process was stopped after continued retries.

Independent state assertions run before implementation failed with exit code 1 for the intended reasons:

```powershell
$changes = @(git diff --unified=0 main -- 'Assets/Scenes/UA/UA Battle Zone.unity' | Select-String '^[+-]  m_AnchoredPosition:'); if ($changes.Count -ne 0) { $changes; throw "RED: Battle scene differs from local main at $($changes.Count / 2) authored positions" }
```

Result: `RED: Battle scene differs from local main at 10 authored positions`.

```powershell
$copy = Get-Content -Raw 'Assets/Scenes/UA/UA Battle Zone.unity'; if ($copy -match 'm_text: Choose 1 effect' -and $copy -match 'm_text: New text') { throw 'RED: Battle copy still contains Choose 1 effect and New text' }
```

Result: `RED: Battle copy still contains Choose 1 effect and New text`.

The existing builder source also had `SetParent`, `SetAsLastSibling`, `CanvasScaler`, font, alignment, font-size, `EnsureAuthoritativeZonePanels`, and `EnsureReferenceBattleUi` mutations in the public Battle wiring path. NUnit RED for that behavior could not be collected because of the sandbox licensing failure.

## GREEN verification

- `& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'` outside the sandbox: 69 total, 68 passed, 1 failed. All nine `UANetworkSceneBuilderTests` passed, including parity, copy, and double-run preservation. The sole failure was `UACardCatalogAdapterIntegrationTests.ProductionEva094And100EventsInvokeTheirTypedHandlers` with `NullReferenceException`. The tracked pre-change `HEAD:TestResults-EditMode.xml` already names this exact failed test (758 passed, 1 failed in that prior broader run).
- Focused Battle class run outside the sandbox using Unity `-batchmode -nographics -runTests -testPlatform EditMode -assemblyNames Assembly-CSharp-Editor -testFilter FYP.UA.EditorTests.UANetworkSceneBuilderTests`: exit 0, 9 passed, 0 failed, 0 skipped. Result XML: `%TEMP%\BattleBuilder-EditMode.xml`.
- `& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'` outside the sandbox: exit 0, 441 passed, 0 failed, 0 skipped. All 36 `UAEnglishUiAuditTests` cases passed.
- `git diff --check`: exit 0.
- `git diff --unified=0 main -- 'Assets/Scenes/UA/UA Battle Zone.unity'`: only `m_text` / `m_Text` scalar changes and the removed continuation lines from two old multiline `Confirm` values; no layout, component, hierarchy, font, color, sprite, or material differences.
- A diff-line assertion counted 28 changed lines and found only UI text scalar or former multiline scalar continuation lines; a scene copy assertion found all required English defaults and no known placeholders.

The test runs rewrote other initially clean scenes and the tracked test-results XML; those generated changes were restored. Existing changes to `.superpowers/sdd/progress.md` and the three brief files were not touched.

## Self-review and concerns

The builder change is confined to the Battle entry point. The retained selection adapter components already exist in the authored scene; the double-run test verified saving does not change the scene's non-text YAML. The scene comparison uses literal local `main:<path>` and does not refer to a remote. Old hard-coded alternate positions were removed from the functional tests, leaving one parity owner for visual equivalence.

The full Editor assembly is not zero-failure because of the verified pre-existing EVA integration failure. This task did not modify EVA rule code. Initial sandboxed Unity attempts could not run tests due licensing IPC, so the successful NUnit runs used unsandboxed execution.
