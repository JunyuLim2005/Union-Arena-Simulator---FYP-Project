### Task 8: End-to-end verification and final branch audit

**Files:**
- Modify only if verification exposes a defect in files already listed above.
- Review: `docs/superpowers/specs/2026-09-16-ui-link-and-deck-selection-design.md`
- Review: `docs/research/2026-09-16-union-arena-card-usage-restrictions.md`

**Interfaces:**
- Consumes every task output; produces no new feature interface.

- [ ] **Step 1: Run all relevant automated tests fresh**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: every command exits 0; Unity XML reports zero failures; builder reports exact scene order and no duplicate components.

- [ ] **Step 2: Run source and serialized-copy audits**

```powershell
rg -n 'm_Text:|m_text:' Assets/Scenes/UA -g '*.unity' | rg '\\u[0-9A-Fa-f]{4}|[^\x00-\x7F]'
rg -n '"[^"\r\n]*[\p{Han}\p{Hiragana}\p{Katakana}][^"\r\n]*"' Assets/CardContent/Runtime Assets/Script -g '*.cs'
```

Expected: scene search returns only the exact Big image Effect-body exception if serialized with content; source search returns only official card data/parser constants, comments, logs that are not shown in UI, and the audited Big image effect path. Any UI producer hit must be fixed before completion.

- [ ] **Step 3: Perform the two-instance manual acceptance pass**

1. Start from Card Content Bootstrap and confirm it enters Main menu.
2. Check `Play`, `Deck builder`, `Settings`, `Exit`, and both Back buttons.
3. Save two different legal decks; confirm an officially restricted over-cap deck cannot be saved.
4. Start Host and Client with different legal decks; confirm the dropdown locks after connection starts.
5. Confirm both decks are accepted and each player's authoritative deck matches their selection.
6. Exercise Mulligan, Raid, Trigger, target, discard, deck-order, Yes/No, reconnect, and field-card Selection panels; verify English sentence case.
7. Confirm only Big image Effect body remains Japanese.
8. Repeat layout inspection at 1920 × 1080 and 1280 × 720.

Expected: all eight checks pass without stale network objects, clipped controls, non-English UI prompts, or restriction bypasses.

- [ ] **Step 4: Audit the diff and unrelated dirty files**

```powershell
git diff --check main...HEAD
git status --short
git diff --stat main...HEAD
```

Expected: no whitespace errors; branch changes are limited to the spec/research/plan and files explicitly listed in this plan. Pre-existing `.plastic`, card-catalog JSON, font, Recovery, `.superpowers`, `tmp`, and unrelated `docs/audits` changes remain uncommitted and untouched.

- [ ] **Step 5: Commit only verification-driven fixes**

If Step 1–4 required an in-scope correction, stage only the named files and commit:

```powershell
git commit -m "fix: complete UI and deck validation acceptance"
```

If no files changed, do not create an empty commit.
