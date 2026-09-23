### Task 7: Convert every UA scene and Selection panel to English sentence case

**Files:**
- Create: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Tests/EditMode/EffectSessionTests.cs`
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- Modify: `Assets/Script/UANetworkBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Modify: `Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UAPhaseSectionUI.cs`
- Modify: `Assets/Script/Battle/UA/UAActionExecutor.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkRoomSession.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: all five `Assets/Scenes/UA/*.unity` runtime scenes through their builders/patchers.

**Interfaces:**
- No new abstraction. This task changes user-visible copy only and adds an audit test.
- Big image Effect body continues to use `fullEffect`/official Japanese content; only its heading becomes `Effect`.

- [ ] **Step 1: Add a failing English UI audit**

The audit loads every path in `CardContentBuildSceneOrder.Paths`, enumerates active/inactive `Text`, `TMP_Text`, `InputField` placeholders, and `TMP_Dropdown` options, and rejects Han/Hiragana/Katakana in UI-owned strings. The only serialized exception is the designated Big image Effect body component, identified by an exact hierarchy path rather than a broad character whitelist.

```csharp
[Test]
public void AllRuntimeSceneUiCopyIsEnglishExceptBigImageEffectBody()
{
    foreach (string path in CardContentBuildSceneOrder.Paths)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        foreach (TMP_Text text in scene.GetRootGameObjects()
                     .SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)))
        {
            if (UiHierarchy.Path(text.transform) ==
                "Canvas/Big image section/Effect scroll/Viewport/Content/Effect body")
                continue;
            Assert.That(text.text, Does.Not.Match("[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
                $"{path}: {UiHierarchy.Path(text.transform)}");
        }
    }
}
```

In `UABattlePresenterTests.cs` and `EffectSessionTests.cs`, add one test per row of this exact expected-copy matrix; construct the named flow, capture the resulting modal/status model, and assert every listed string rather than only asserting that CJK is absent:

| Flow | Title or status | Description/options | Buttons |
|---|---|---|---|
| Mulligan | `Redraw opening hand?` | `Redraw seven cards` / `Keep opening hand` | `Redraw` / `Keep` |
| Target | `Choose a target` | `Choose {n} card(s)` | `Confirm selection` / `Cancel` |
| Discard | `Discard cards` | `Choose {n} card(s) to move to the sideline` | `Discard` / `Cancel` |
| Top-deck split | `Choose cards from the top of the deck` | `Choose up to {n} card(s) for the removal area` | `Confirm selection` / `Cancel` |
| Top-deck order | `Order cards on top of the deck` | `Select cards in top-to-bottom order` | `Confirm order` / `Cancel` |
| Raid destination | `Choose a position after Raid` | `Stay on the energy line` / `Move to the front line` | `Confirm` / `Cancel` |
| Yes / No | caller-supplied sentence-case question | caller-supplied English description | `Yes` / `No` |
| Field action | n/a | `Inspect under cards` / `Activate main` / `Attack` | n/a |
| Reconnect | `Connection interrupted — reconnecting` | n/a | n/a |

Add a parameterized audit over the fixed scene-owned copy list that rejects ordinary labels containing a second capitalized word unless that token is a proper noun or one of `IP`, `LAN`, `AP`, `BP`, `UA`, or `TCG`. This supplements the CJK audit so `Network Lobby` and `Deck Builder` fail while `Network lobby` and `Deck builder` pass.

- [ ] **Step 2: Run EditMode and networking PlayMode tests and confirm RED**

Run both test commands from Task 5.

Expected: failures listing current Chinese/Japanese scene strings and runtime prompts.

- [ ] **Step 3: Translate Card Content, Network, Battle, and Deck builder static copy**

Use sentence-case copy such as `Checking card content`, `Confirm download`, `Retry`, `Exit`, `Current bundle`, `AP draw`, `Skip block`, `Opponent AP`, `Deck count`, `Deck name`, `Card type`, and the English color/Trigger options from the spec.

- [ ] **Step 4: Translate every dynamic Selection panel producer**

Replace all user-visible `Title`, `Description`, `ConfirmText`, `CancelText`, and option labels in `UAActionExecutor`, `UAEffectSessionPresenter`, and `UABattlePresenter`. Examples:

```csharp
Title = "Choose a target";
Description = $"Choose {targetRule.Amount} card(s)";
ConfirmText = "Confirm selection";
CancelText = "Cancel";
```

```csharp
Title = "Choose cards from the top of the deck";
Description = $"Choose up to {maxOutsideCount} card(s) for the removal area";
ConfirmText = "Confirm selection";
CancelText = "Cancel";
```

Keep Japanese effect text only where the Big image Effect body binds `fullEffect`; do not copy Japanese effect prose into Selection panel descriptions.

- [ ] **Step 5: Run builders, audit, and focused UI tests and confirm GREEN**

Run the three commands from Task 6.

Expected: zero failures; no unauthorized CJK UI copy; all Selection panel assertions pass; Big image Effect body still renders Japanese effect content.

- [ ] **Step 6: Commit the English UI conversion**

```powershell
git add -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/Script/UANetworkBootstrapRuntimeOwner.cs' 'Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs' 'Assets/Script/Battle/UA/UAActionExecutor.cs' 'Assets/Script/Network/Transport/UANetworkCoordinator.cs' 'Assets/Script/Network/Transport/UANetworkRoomSession.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Tests/EditMode/EffectSessionTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Scenes/UA'
git commit -m "feat: convert UA runtime UI to English"
```

---

