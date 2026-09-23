### Task 6: Add Main menu and exact scene navigation

**Files:**
- Create: `Assets/Script/UI/UAMainMenuUI.cs`
- Create: `Assets/Script/UI/UASceneBackButton.cs`
- Create: `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- Create: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Create: `Assets/Scenes/UA/UA Main Menu.unity`
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Produces constants: `UAMainMenuUI.SceneName = "UA Main Menu"`, `NetworkSceneName`, and `DeckBuilderSceneName`.
- Produces `UASceneBackButton.GoBack()` that loads Main menu.
- Changes `CardDownloadView.NextSceneName` to `UA Main Menu`.

- [ ] **Step 1: Write failing navigation/build-order tests**

```csharp
[Test]
public void BuildOrderIncludesMainMenuBeforeNetworkLobby()
{
    Assert.That(CardContentBuildSceneOrder.Paths, Is.EqualTo(new[]
    {
        "Assets/Scenes/UA/Card Content Download Bootstrap.unity",
        "Assets/Scenes/UA/UA Main Menu.unity",
        "Assets/Scenes/UA/UA Network Bootstrap.unity",
        "Assets/Scenes/UA/UA Battle Zone.unity",
        "Assets/Scenes/UA/UA Deck Builder Scene.unity"
    }));
}

[UnityTest]
public IEnumerator SettingsStaysOnMenuAndShowsComingSoon()
{
    settingsButton.onClick.Invoke();
    Assert.That(statusText.text, Is.EqualTo("Settings are coming soon"));
    Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("UA Main Menu"));
    yield break;
}
```

Inject scene-load and quit delegates into `UAMainMenuUI` for tests, matching the existing `CardDownloadView.ConfigureForTests` pattern.

- [ ] **Step 2: Run EditMode/PlayMode tests and confirm RED**

Run both commands from Task 5.

Expected: failures for the missing Main menu scene/controller and old four-scene order.

- [ ] **Step 3: Implement the minimal navigation controllers**

`UAMainMenuUI` wires four serialized Buttons and one TMP status. `Play` and `Deck builder` call the injected scene loader, `Settings` updates status only, and `Exit` invokes injected quit; production quit stops Editor Play Mode under `#if UNITY_EDITOR` and calls `Application.Quit()` otherwise. `UASceneBackButton` contains one serialized Button and one injected/default loader.

- [ ] **Step 4: Build the B-style Main menu and patch Deck builder Back**

Create the approved two-column visual hierarchy with sentence-case copy: `Union Arena`, `LAN TCG simulator`, `Play`, `Deck builder`, `Settings`, `Exit`. Add a single `Back` button and `UASceneBackButton` to Deck builder without changing its four content regions.

- [ ] **Step 5: Update startup and Build Settings**

Insert `MainMenuScenePath` at index 1, update every hard-coded scene index to named constants or the new index, set Card Content Bootstrap's next scene to Main menu, and generate exact Editor Build Settings from `CardContentBuildSceneOrder.Paths`.

- [ ] **Step 6: Run tests and the idempotent builder**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: zero failures; five exact scenes in order; one Main menu Canvas/EventSystem/controller; one Deck builder Back control after two builds.

- [ ] **Step 7: Commit Main menu navigation**

```powershell
git add -- 'Assets/Script/UI' 'Assets/Script/Editor/UAMainMenuSceneBuilder.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Main Menu.unity.meta' 'Assets/CardContent/Editor/CardContentBuildSceneOrder.cs' 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'ProjectSettings/EditorBuildSettings.asset' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
git commit -m "feat: add main menu scene navigation"
```

---

