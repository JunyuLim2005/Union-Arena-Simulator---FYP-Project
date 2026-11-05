### Task 7: Tutorial Scene Builder and Build Verifier

**Files:**
- Create: `Assets/Script/Editor/UATutorialSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Create: `Assets/Script/Editor/Tests/UATutorialSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Generate: `Assets/Scenes/UA/UA Tutorial Bootstrap.unity`
- Regenerate: `Assets/Scenes/UA/UA Main Menu.unity`
- Regenerate: `Assets/Scenes/UA/UA Battle Zone.unity`
- Modify: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Produces: menu command `FYP/UA/Build Tutorial Scene`.
- Produces: `BuildTwiceAndValidate()` with byte-identical second build.
- Produces: verifier methods for Tutorial Bootstrap and Battle overlay.

- [ ] **Step 1: Record existing dirty scene diffs before generation**

Run:

```powershell
git status --short
git diff -- 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Battle Zone.unity' 'ProjectSettings/EditorBuildSettings.asset'
```

Save the output in the task notes. Do not discard any existing user change; if generated output overlaps a manual change, stop and reconcile it explicitly.

- [ ] **Step 2: Write failing builder/verifier tests**

Tests must require:

- exactly one `UATutorialBootstrapRuntimeOwner`, `UATutorialBootstrapUI`, `UACardDatabase`, Canvas and EventSystem in Bootstrap;
- exactly one Tutorial overlay, four blocker Images, one coach card, one Pause modal and one Summary modal in Battle;
- all serialized references non-null;
- exact English default strings;
- Bootstrap overlay initially preparing; Battle Tutorial overlay initially inactive;
- complete exact build order with Tutorial scene;
- two builds produce byte-identical YAML.

- [ ] **Step 3: Run Editor tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
```

Expected: builder/verifier tests fail because the Tutorial scene and hierarchy do not exist.

- [ ] **Step 4: Implement idempotent Bootstrap scene generation**

Create a new empty scene, Bootstrap-style dark background and centered panel, exact strings from Task 5, Back button, database object and owner. Bind `Eva Red.json`, restriction snapshot and database using `SerializedObject`. Save to `CardContentBuildSceneOrder.TutorialBootstrapScenePath`.

- [ ] **Step 5: Implement idempotent Battle overlay wiring**

Open the existing Battle scene; find its single Canvas and presenter. Find-or-create one `Tutorial Overlay` root, four blockers, focus border, coach card, progress/title/body/hint, Continue, Pause, Recovery and Summary controls. Attach exactly one `UATutorialSpotlight` and `UATutorialOverlayUI`, bind all references, put the root last, and leave it inactive.

- [ ] **Step 6: Extend verifier and generate scenes twice**

Run the builder through Unity:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate
```

Expected: exit 0 and log contains `UA Tutorial repeated build and validation passed.`

- [ ] **Step 7: Run Editor tests and inspect generated diffs**

Run the Task 7 EditMode command, then:

```powershell
git diff --check
git diff --stat
git diff -- 'Assets/Scenes/UA/UA Tutorial Bootstrap.unity' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Battle Zone.unity' 'ProjectSettings/EditorBuildSettings.asset'
```

Expected: tests pass; no duplicate hierarchy, missing reference, Chinese player text or unrelated scene drift.

- [ ] **Step 8: Commit Task 7**

```powershell
git add -- 'Assets/Script/Editor/UATutorialSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UATutorialSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Scenes/UA/UA Tutorial Bootstrap.unity' 'Assets/Scenes/UA/UA Tutorial Bootstrap.unity.meta' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Battle Zone.unity' 'ProjectSettings/EditorBuildSettings.asset'
git commit -m "feat: build and verify tutorial scenes"
```

---

