### Task 5: Main Menu Entry and Tutorial Bootstrap Runtime

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/Script/UI/UAMainMenuUI.cs`
- Modify: `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialBootstrapUI.cs`
- Create: `Assets/Script/UATutorialBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Create: `Assets/Tests/PlayMode/UATutorialBootstrapRuntimeOwnerTests.cs`

**Interfaces:**
- Produces: `UAMainMenuUI.TutorialSceneName == "UA Tutorial Bootstrap"`.
- Produces: runtime owner that validates resources, creates ordered MatchState, loads `UA Battle Zone`, binds Task 4 Host, restarts, and exits.

- [ ] **Step 1: Add failing menu and bootstrap tests**

Extend menu navigation test:

```csharp
tutorialButton.onClick.Invoke();
Assert.That(loaded, Is.EqualTo("UA Tutorial Bootstrap"));
```

Add bootstrap tests with injected delegates to verify:

- valid production-like deck calls `MatchSetupEngine.CreateOrdered` and loads `UA Battle Zone`;
- invalid or missing resources show `Tutorial could not be prepared.` and do not load Battle;
- `RestartTutorial()` rebuilds a fresh revision-zero setup and reloads Battle;
- `ExitToMainMenu()` disposes Host/owner and loads `UA Main Menu`.

Because the owner belongs to predefined `Assembly-CSharp` while PlayMode tests use an asmdef, locate it with `Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true)` and invoke its internal test configuration through reflection, following the existing `UANetworkBootstrapTests` owner-test pattern. Do not add an assembly reference cycle.

- [ ] **Step 2: Run Editor and PlayMode tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: missing Tutorial scene constant, button field and bootstrap runtime types.

- [ ] **Step 3: Add the sixth Main Menu action**

In `UAMainMenuUI`, add:

```csharp
public const string TutorialSceneName = "UA Tutorial Bootstrap";
[SerializeField] private Button tutorialButton;
```

Require it in `WireControls` and bind `tutorialButton.onClick` to `loadScene(TutorialSceneName)`. In the builder use the existing Bootstrap-like button style and positions `230, 150, 70, -10, -90, -170` for Play, Tutorial, Online battle, Deck builder, Settings, Exit. Update exact button count from 5 to 6.

- [ ] **Step 4: Add Tutorial scene path to build order**

Add:

```csharp
public const string TutorialBootstrapScenePath =
    "Assets/Scenes/UA/UA Tutorial Bootstrap.unity";
```

Place it after `SettingsScenePath` and before network scenes in `Paths`.

- [ ] **Step 5: Implement Bootstrap UI and owner**

`UATutorialBootstrapUI` exposes `ShowPreparing()`, `ShowFailure(string)`, and `BindBack(Action)`. Exact default strings:

- title: `Preparing Tutorial`
- preparing: `Loading the fixed EVA lesson…`
- failure: `Tutorial could not be prepared.`
- button: `Back`

`UATutorialBootstrapRuntimeOwner.Start` must load restrictions, load the deck, call `DeckValidator.Validate`, arrange both player decks, create the ordered MatchState, submit both Keep commands and player 0 `DecideExtraDraw(false)`, subscribe to `SceneManager.sceneLoaded`, call `DontDestroyOnLoad`, then load `UA Battle Zone`. On Battle load, find the three existing battle presentation components, disable `UAInMemoryMatchHost`, create Task 4 Host, and bind restart/exit delegates.

- [ ] **Step 6: Run focused tests and verify GREEN**

Run both Task 5 commands.

Expected: menu and bootstrap tests pass; existing build order tests are updated to include the Tutorial scene.

- [ ] **Step 7: Commit Task 5**

```powershell
git add -- 'Assets/CardContent/Editor/CardContentBuildSceneOrder.cs' 'Assets/Script/UI/UAMainMenuUI.cs' 'Assets/Script/Editor/UAMainMenuSceneBuilder.cs' 'Assets/Script/Network/Presentation/Tutorial/UATutorialBootstrapUI.cs' 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Tests/PlayMode/UATutorialBootstrapRuntimeOwnerTests.cs'
git commit -m "feat: add tutorial menu and bootstrap flow"
```

---

