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
