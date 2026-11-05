### Task 7: Document and Verify the Complete Migration Path

**Files:**
- Modify: `docs/card-content-publishing.md`
- Modify: `docs/card-content-verification.md`
- Modify: `Build.md`
- Verify only: all files changed in Tasks 1-6

**Interfaces:**
- Consumes: option 4/5 orchestration, manifest v2, incremental build, reduced publisher, and runtime resume behavior.
- Produces: operator instructions and reproducible automated evidence; no real release.

- [ ] **Step 1: Update operator documentation**

Document these exact facts:

```text
STEIN_GATE is schema-v1 lineage root.
The first schema-v2 release is a full local migration build but uploads only
new/changed identities; existing players download about 192 MB for split UAPR.
Later releases use BuildContentUpdate.
Old releases must never be deleted.
UAPR groups are cards-uapr-<work>.
.part files survive interruption and resume with HTTP Range.
Options 4 and 5 automatically acquire and receipt the latest baseline.
```

Include diagnosis commands for listing `.part` files and reading manifest
bundle owner tags. Do not instruct operators to clear `D:\FYP\Cards`.

- [ ] **Step 2: Run all Python and publisher tests**

```powershell
python -m unittest discover -s Tests/UAData -p 'test_*.py' -v
& '.\Tools\tests\publish-card-content.tests.ps1'
```

Expected: all tests pass with fake external commands only.

- [ ] **Step 3: Run complete Card Content Unity suites**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: EditMode passes. PlayMode has no new failure; compare any existing two
scene-transition failures with the recorded baseline instead of modifying
unrelated scene behavior.

- [ ] **Step 4: Run a fake option-4 migration and option-4 update**

Use the Python test harness with temporary source files, a v1 fake predecessor,
then a v2 fake predecessor. Assert:

```text
v1 -> full-build command -> reduced v2 payload -> validation
v2 -> content-update command -> inherited URLs -> reduced payload -> validation
cancel at confirmation -> no release mutation and resumable receipt retained
exact PUBLISH -> one publish call and receipt/baseline cleanup
```

Expected: no official-site request, Unity process, or real GitHub operation.

- [ ] **Step 5: Audit the final worktree and commit documentation**

```powershell
git diff --check
git status --short
git diff --name-only 31e0bdce..HEAD
git add -- 'docs/card-content-publishing.md' 'docs/card-content-verification.md' 'Build.md'
git commit -m "docs: explain incremental card content releases"
```

Expected: only task-owned files are committed; all pre-existing Addressables,
scene, JSON, image, cache, and test-result changes remain preserved and
unstaged unless a task explicitly owns them.

- [ ] **Step 6: Stop before real publication**

Report test totals, unchanged known failures, commits, and the exact next manual
command:

```powershell
python Assets/Resources/UA-Cards/download_images.py
```

Do not select option 4/5, run a live crawl, build real release payloads, or
publish a GitHub Release without a new explicit user request and tag.
