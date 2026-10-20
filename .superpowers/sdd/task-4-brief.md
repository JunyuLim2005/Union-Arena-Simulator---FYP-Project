### Task 4: Final Verification and Asset Audit

**Files:**
- Verify only; modify implementation/test files only when a failing check identifies a concrete defect.

**Interfaces:**
- Consumes: all deliverables from Tasks 1–3.
- Produces: evidence that audio assets, scene wiring, presentation behavior, and existing match behavior pass together.

- [ ] **Step 1: Run whitespace and repository-scope checks**

```powershell
git diff --check
git status --short
```

Expected: no whitespace errors; only battle-audio work plus the user's pre-existing unrelated changes appear.

- [ ] **Step 2: Run the full relevant automated suites**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: both commands report zero failed tests.

- [ ] **Step 3: Run the build verifier**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkBuildVerifier.Verify'
```

Expected: the verifier exits successfully and reports no missing scene or runtime references.

- [ ] **Step 4: Perform a short in-editor smoke check**

Open `Assets/Scenes/UA/UA Battle Zone.unity`, enter Play Mode, and confirm: one quiet looping BGM is audible; a normal draw makes one Draw sound; Character entry and Field/Event play each make one Play Card sound; changing or recovering a snapshot does not emit a burst of historical sounds; leaving Play Mode stops all audio.

- [ ] **Step 5: Commit only concrete verification fixes, if any**

If verification required a fix, stage only the affected battle-audio files and commit with a message naming that fix. If every check passed without changes, do not create an empty commit.

