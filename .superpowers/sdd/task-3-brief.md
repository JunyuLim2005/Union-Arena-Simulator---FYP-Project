### Task 3: 创建房间时显示阻塞 Modal

**Files:**
- Modify: `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Scenes/UA/UA Online Lobby.unity`

**Interfaces:**
- Consumes: `UAOnlineSessionState.Creating` 与现有 `RenderState`／`RefreshControls`。
- Produces: serialized `GameObject creatingRoomOverlay`、`TMP_Text creatingProgressText`；Builder 和 Verifier 使用相同字段名。

- [ ] **Step 1: 改写创建中行为测试，形成 RED**

把 `BackRemainsAvailableDuringCreateAndLeavesBeforeMenu` 改名为
`CreatingRoomOverlayBlocksAllControlsUntilCreationCompletes`。在测试内先用反射验证字段存在，
避免字段尚未实现时出现 NullReference：

```csharp
FieldInfo overlayField = typeof(UAOnlineLobbyUI).GetField(
    "creatingRoomOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
Assert.That(overlayField, Is.Not.Null);
var overlay = new GameObject("Creating room overlay");
overlay.SetActive(false);
cleanup.Add(overlay);
overlayField.SetValue(ui, overlay);
```

开始暂停的 create 后断言：

```csharp
ui.CreateButton.onClick.Invoke();
Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Creating));
Assert.That(overlay.activeSelf, Is.True);
Assert.That(ui.CreateButton.interactable, Is.False);
Assert.That(ui.RefreshButton.interactable, Is.False);
Assert.That(ui.DeckDropdown.interactable, Is.False);
Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.False);
Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.False);
Button back = Field<Button>(ui, "backButton");
Assert.That(back.interactable, Is.False);
back.onClick.Invoke();
Assert.That(menu, Is.False);
```

解除 `CreateGate` 后等到 `InRoom`，断言遮罩关闭；随后点击 `Back`，确认先 Leave 再进入菜单。

新增 `FailedRoomCreationHidesOverlayAndRestoresBrowsingControls`：让
`CreateGate.SetException(new InvalidOperationException("service detail"))`，等待回到
`Browsing`，断言 overlay inactive、`CreateButton` 与 `Back` 恢复可用，状态为
`Unable to create the Relay connection`。

- [ ] **Step 2: 在 Builder 测试加入 Modal 结构预期并确认 RED**

在 `OnlineLobbyContainsNoIpOrPortControls` 取得 serialized UI 后加入：

```csharp
GameObject overlay = (GameObject)ui.FindProperty(
    "creatingRoomOverlay")?.objectReferenceValue;
TMP_Text progress = (TMP_Text)ui.FindProperty(
    "creatingProgressText")?.objectReferenceValue;
Assert.That(overlay, Is.Not.Null);
Assert.That(overlay.activeSelf, Is.False);
Assert.That(progress, Is.Not.Null);
Assert.That(overlay.GetComponent<Image>().raycastTarget, Is.True);
Assert.That(overlay.transform.GetSiblingIndex(),
    Is.EqualTo(overlay.transform.parent.childCount - 1));
Assert.That(overlay.GetComponentsInChildren<Button>(true), Is.Empty);
Assert.That(overlay.transform.Find("Modal/Title")
    ?.GetComponent<TMP_Text>()?.text, Is.EqualTo("Creating room"));
Assert.That(overlay.transform.Find("Modal/Message")
    ?.GetComponent<TMP_Text>()?.text,
    Is.EqualTo("Setting up the online session and Relay connection.\n" +
        "Please wait. Do not close the game."));
```

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: exit 非 0；PlayMode 因字段／锁定行为缺失失败，EditMode 因 Builder 未生成 Modal 失败。

- [ ] **Step 3: 在 Online Lobby Builder 建立 Bootstrap 风格 Modal**

在 `UANetworkSceneBuilder.BuildOnlineLobby` 创建 `backButton` 后、绑定 UI 前加入顶层 Overlay：

```csharp
Image creatingOverlay = CreatePanel(canvas.transform,
    "Creating room overlay", new Color(0.02f, 0.04f, 0.08f, 0.78f),
    Vector2.zero, new Vector2(1920f, 1080f));
creatingOverlay.raycastTarget = true;
Image modal = CreatePanel(creatingOverlay.transform, "Modal",
    Hex("#F8FAFC"), Vector2.zero, new Vector2(640f, 330f));
TMP_Text progress = CreateTmpText(modal.transform, "Progress", "...",
    tmpFont, 32f, new Vector2(0f, 82f), new Vector2(180f, 48f));
progress.alignment = TextAlignmentOptions.Center;
progress.color = Hex("#2563EB");
TMP_Text creatingTitle = CreateTmpText(modal.transform, "Title",
    "Creating room", tmpFont, 30f, new Vector2(0f, 25f),
    new Vector2(540f, 54f));
creatingTitle.alignment = TextAlignmentOptions.Center;
creatingTitle.color = Hex("#0F172A");
TMP_Text creatingMessage = CreateTmpText(modal.transform, "Message",
    "Setting up the online session and Relay connection.\n" +
    "Please wait. Do not close the game.", tmpFont, 19f,
    new Vector2(0f, -65f), new Vector2(550f, 95f));
creatingMessage.alignment = TextAlignmentOptions.Center;
creatingMessage.color = Hex("#475569");
references["creatingRoomOverlay"] = creatingOverlay.gameObject;
references["creatingProgressText"] = progress;
creatingOverlay.gameObject.SetActive(false);
creatingOverlay.transform.SetAsLastSibling();
```

不加入关闭图标、取消按钮或百分比。

- [ ] **Step 4: 以 `Creating` 状态驱动遮罩和输入锁定**

在 `UAOnlineLobbyUI` 加入：

```csharp
[SerializeField] private GameObject creatingRoomOverlay;
[SerializeField] private TMP_Text creatingProgressText;
```

在 `RenderState` 设定当前状态后立即同步遮罩：

```csharp
if (creatingRoomOverlay != null)
    creatingRoomOverlay.SetActive(state == UAOnlineSessionState.Creating);
```

在现有 `Update` 开头更新不确定进度点，再执行自动刷新守卫：

```csharp
if (state == UAOnlineSessionState.Creating && creatingProgressText != null)
{
    int dots = 1 + Mathf.FloorToInt(Time.unscaledTime * 2f) % 3;
    creatingProgressText.text = new string('.', dots);
}
```

把 `RefreshControls` 的 Back 规则改为：

```csharp
if (backButton != null)
    backButton.interactable = state != UAOnlineSessionState.Creating &&
        !returningToMenu;
```

并在 `OnBackClicked` 第一层守卫状态：

```csharp
if (state == UAOnlineSessionState.Creating || returningToMenu ||
    returnToMenu == null) return;
```

现有 `browsing`、`pendingOperations` 与 row button 规则维持不变。

- [ ] **Step 5: 扩展场景 Verifier 的引用契约**

把 `UANetworkBuildVerifier.ValidateOnlineLobbyRoots` 的 `uiFields` 加入：

```csharp
"creatingRoomOverlay", "creatingProgressText"
```

在引用验证后加入：

```csharp
GameObject creatingOverlay =
    (GameObject)ReadObjectReference(ui, "creatingRoomOverlay");
if (creatingOverlay.activeSelf ||
    creatingOverlay.transform.parent != ui.transform ||
    creatingOverlay.transform.GetSiblingIndex() !=
        ui.transform.childCount - 1 ||
    creatingOverlay.GetComponent<Image>()?.raycastTarget != true ||
    creatingOverlay.GetComponentsInChildren<Button>(true).Length != 0)
    throw new InvalidOperationException(
        "Creating-room overlay must be inactive, topmost, raycast-blocking and non-cancelable.");
```

- [ ] **Step 6: 运行创建中 UI 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

Expected: 三个命令均 exit 0；创建成功与失败路径均关闭遮罩，重复建场 byte-identical。

- [ ] **Step 7: 提交创建房间阻塞 Modal**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "feat: block online lobby while creating a room"
```

---

