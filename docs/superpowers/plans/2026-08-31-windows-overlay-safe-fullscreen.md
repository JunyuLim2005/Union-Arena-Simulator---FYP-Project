# Windows Overlay-Safe Fullscreen Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace Windows exclusive fullscreen with 1920 x 1080 borderless fullscreen so Windows overlays do not invalidate the Direct3D 12 swapchain.

**Architecture:** Keep the existing Windows-only runtime initializer as the single launch policy and keep Player Settings aligned with it. Change only the fullscreen mode; preserve the resolution, Direct3D 12 backend, platform guards, gameplay, network state, scenes, card data, and remote card-art behavior.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit EditMode tests, Windows Player/Direct3D 12.

## Global Constraints

- Work on `codex/remote-card-art` in `.worktrees/ua-eva-network-impl`.
- Preserve 1920 x 1080 and `resizableWindow: 0`.
- Keep Direct3D 12 unchanged; do not add device-loss recovery or graphics-API fallback logic.
- Do not change Union Arena rules, networking, scenes, prefabs, card data, unrelated UI, or remote-card-art behavior.
- Preserve `D:\FYP\Cards` and `D:\FYP\FYP.zip` during deployment.
- Do not commit Unity-generated `link.xml`, test-result XML, logs, builds, or deployed binaries.

---

### Task 1: Make Windows fullscreen overlay-safe

**Files:**
- Modify: `Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs`
- Modify: `Assets/Script/WindowsPlayerResolution.cs`
- Modify: `ProjectSettings/ProjectSettings.asset`

**Interfaces:**
- Consumes: `WindowsPlayerResolution.Width`, `Height`, and `Mode`; Unity `PlayerSettings.fullScreenMode`.
- Produces: a Windows-only 1920 x 1080 `FullScreenMode.FullScreenWindow` launch policy.

- [ ] **Step 1: Change the tests first**

Rename the policy test to `WindowsResolutionPolicyIsBorderless1920By1080` and change both mode assertions to:

```csharp
Is.EqualTo(FullScreenMode.FullScreenWindow)
```

Keep the width, height, and non-resizable assertions unchanged.

- [ ] **Step 2: Run the focused test and verify RED**

Run Unity 6000.3.9f1 EditMode with:

```text
-testFilter FYP.UA.Editor.Tests.WindowsPlayerResolutionTests
```

Expected: 2 tests run and both fail because runtime policy and Player Settings still report `ExclusiveFullScreen`.

- [ ] **Step 3: Implement the minimal policy change**

Change the runtime policy to:

```csharp
internal static readonly FullScreenMode Mode =
    FullScreenMode.FullScreenWindow;
```

Change only this Player Settings value:

```yaml
fullscreenMode: 1
```

- [ ] **Step 4: Run focused and regression tests**

Re-run `FYP.UA.Editor.Tests.WindowsPlayerResolutionTests`. Expected: 2/2 pass.

Then run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: MatchCore 286/286; Networking passes every attack-flow test, with only the two documented EVA-1-084C Addressables baseline failures if the missing key remains external.

- [ ] **Step 5: Review and commit**

Run `git diff --check`, inspect the three-file diff, and commit only those files:

```powershell
git add -- 'Assets/Script/Editor/Tests/WindowsPlayerResolutionTests.cs' `
  'Assets/Script/WindowsPlayerResolution.cs' `
  'ProjectSettings/ProjectSettings.asset'
git commit -m 'fix: use overlay-safe Windows fullscreen'
```

---

### Task 2: Build, deploy, and reproduce the screenshot scenario

**Files:**
- Build output only: `Build/CardContentVerification/Windows/`
- Deploy program files only: `D:\FYP\`
- Preserve exactly: `D:\FYP\Cards\`, `D:\FYP\FYP.zip`

**Interfaces:**
- Consumes: committed borderless policy and `FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows`.
- Produces: a recoverably deployed Windows Player and manual overlay-validation evidence.

- [ ] **Step 1: Record deployment invariants**

Confirm no `FYP.exe` process is running. Record `D:\FYP\Cards` file count, total bytes, and `active-version.json` hash. Resolve `D:\FYP`, the staging build, and the timestamped backup to absolute paths before any move.

- [ ] **Step 2: Build and verify the staged Player**

Run Unity with:

```text
-executeMethod FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows
```

Expected: build result `Succeeded`, with `CardContentVerification.exe` and `CardContentVerification_Data` under `Build/CardContentVerification/Windows`.

- [ ] **Step 3: Recoverably deploy without touching Cards**

Create `D:\FYP-player-backup-<timestamp>`. Move only the immediate-child program entries `FYP.exe`, `FYP_Data`, `MonoBleedingEdge`, `UnityCrashHandler64.exe`, `UnityPlayer.dll`, `D3D12`, and `baselib.dll` when present. Copy the corresponding staged entries into `D:\FYP`, renaming `CardContentVerification.exe` and `CardContentVerification_Data` to `FYP.exe` and `FYP_Data`. Do not move, delete, copy over, or hash-rewrite `Cards` or `FYP.zip`.

- [ ] **Step 4: Verify preserved content and launch**

Recompute Cards file count, bytes, and active-version hash; require exact equality with Step 1. Launch `D:\FYP\FYP.exe` and confirm the Player log reports Direct3D 12 while the window is borderless fullscreen.

- [ ] **Step 5: Run the original human-visible reproduction**

During a running match, open and cancel `Win+Shift+S` three times, then use `Alt+Tab` once. Expected: the Player remains alive. Inspect the new Player log and require no `swapchain present failed`, `Device failed`, or `Unrecoverable D3D12 device error` entries.

- [ ] **Step 6: Clean generated repository side effects**

Restore only confirmed Unity-generated `Assets/AddressableAssetsData/link.xml`, `link.xml.meta`, and `TestResults-*.xml` changes. Run `git status --short` and `git diff --check`; expected repository status is clean.
