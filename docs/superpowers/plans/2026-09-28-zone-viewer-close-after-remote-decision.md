# 对手决策结束后区域查看窗口仍可关闭——实现计划

> **供执行者使用：** 必须逐项执行本计划；执行时使用 `superpowers:subagent-driven-development`（推荐）或 `superpowers:executing-plans`。所有步骤使用复选框跟踪。

**目标：** 确保玩家在对手决策期间打开自己或对手的 Sideline、Remove Area、卡下牌等区域查看窗口后，对手决策结束并刷新快照时仍可立即关闭窗口。

**架构：** 继续以 `UACardSelectionModalUI` 作为所有区域查看窗口的共享生命周期边界。现有分支已经包含共享 Close 策略；本计划先补足本方真实决策转换和双方 viewer key 回归覆盖，只有精确回归测试失败时才修改这一共享边界，不在各 panel 增加例外。

**技术栈：** Unity 6、C#、Unity UI、NUnit、Unity Test Framework PlayMode

**设计规格：** `docs/superpowers/specs/2026-09-28-zone-viewer-close-after-remote-decision-design.md`

## 全局约束

- 区域查看窗口的 `Close` 是本地操作，不受对手决策、效果结算或权威命令输入开关影响。
- 快照刷新保持已打开 viewer 的身份与可见状态，并以新快照替换内容。
- 玩家关闭 viewer 后必须清除 viewer key，后续快照不得重新打开窗口。
- 不允许取消的服务器权威选择仍不可关闭。
- 不增加网络字段、场景对象、持久化状态、依赖或 panel 专用分支。
- 所有新增文档使用中文；玩家可见的既有英文 UI 文案不在本任务修改范围内。
- 保留并排除现有未提交的字体资源和 Addressables `link.xml`。

## 文件职责与预计改动

- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：增加精确时序覆盖，并扩展双方共享 viewer key 的关闭测试。
- `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`：共享 viewer 的关闭策略；仅当新增精确测试失败且失败点位于此处时才修改。
- 不修改 `UAAuthoritativeZonePanelUI`、`UABattlePresenter`、场景或 prefab；它们只作为真实测试路径使用。

---

### 任务 1：补齐双方区域与本方决策转换回归测试

**文件：**

- 修改：`Assets/Tests/PlayMode/UABattlePresenterTests.cs:4184-4218`
- 修改：`Assets/Tests/PlayMode/UABattlePresenterTests.cs:4379-4483`

**接口：**

- 使用：`UABattlePresenter.ApplySnapshot(PlayerSnapshot)`、`UAAuthoritativeZonePanelUI.Apply(UAPublicZonePanelView)`、`UACardSelectionModalUI.CurrentViewerKey`。
- 产出：覆盖双方 viewer key 以及“对手决策中打开本方 Sideline → 决策结束 → 内容刷新 → Close”的 PlayMode 回归信号。

- [ ] **步骤 1：扩展双方共享 viewer key 用例**

在 `SharedSelectionViewerCloseStaysUsableWhenInputIsBlocked` 上保留现有用例，并补充对手两种区域：

```csharp
[TestCase("Player:graveyard")]
[TestCase("Player:removed")]
[TestCase("Opponent:graveyard")]
[TestCase("Opponent:removed")]
[TestCase("field:under-cards")]
public void SharedSelectionViewerCloseStaysUsableWhenInputIsBlocked(
    string viewerKey)
```

不得复制测试主体；所有 key 继续走同一个共享 modal 测试。

- [ ] **步骤 2：增加本方 Sideline 的真实决策转换测试**

在 `OpponentSidelineCloseSurvivesApDrawDecisionRefresh` 前增加以下测试。它先让本方 Sideline 以只读 viewer 打开，再用决策结束后的本方 Main Phase 快照把同一 viewer 刷新成可发动选择 viewer，最后验证 Close 和 no-reopen：

```csharp
[UnityTest]
public IEnumerator LocalSidelineCloseSurvivesOpponentDecisionRefresh()
{
    PresenterFixture fixture = CreatePresenterFixture();
    GameObject canvas = Track(new GameObject("local-decision-canvas",
        typeof(RectTransform)));
    Component modal = CreateDefinitionViewer(canvas.transform);
    modal.GetType().GetMethod("Awake", BindingFlags.Instance |
        BindingFlags.NonPublic).Invoke(modal, null);
    Component panel = CreateZonePanel("Player", modal,
        out Button graveyard, out _);
    SetField(fixture.Presenter, "localZonePanel",
        (IUAAuthoritativeZonePanelView)panel);
    CardSnapshot before = Card("local-before", "DEF/LOCAL-BEFORE", null, 0,
        CardZone.Outside, 0);

    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, outside: Zone(before)), Player(1), UAPhase.Draw,
        new PlayerId(1), decision: new PendingDecisionSnapshot(
            DecisionKind.ExtraDraw, new PlayerId(1))));
    graveyard.onClick.Invoke();

    Assert.That(modal.gameObject.activeSelf, Is.True);
    Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
        .GetValue(modal), Is.EqualTo("Player:graveyard"));
    Assert.That(ViewerDefinitionIds(modal),
        Is.EqualTo(new[] { "DEF/LOCAL-BEFORE" }));

    CardSnapshot after = Card("local-after", "DEF/LOCAL-AFTER", null, 0,
        CardZone.Outside, 0);
    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0, outside: Zone(after)), Player(1), UAPhase.Main,
        new PlayerId(0), activatableMain: new[] { after.InstanceId }));
    yield return null;

    Assert.That(modal.gameObject.activeSelf, Is.True);
    Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
        .GetValue(modal), Is.EqualTo("Player:graveyard"));
    Assert.That(ViewerDefinitionIds(modal),
        Is.EqualTo(new[] { "DEF/LOCAL-AFTER" }));
    Button close = GetField<Button>(modal, "cancelButton");
    Assert.That(close.interactable, Is.True);
    close.onClick.Invoke();
    Assert.That(modal.gameObject.activeSelf, Is.False);
    Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
        .GetValue(modal), Is.Null);

    fixture.Presenter.ApplySnapshot(Snapshot(3,
        Player(0, outside: Zone(after)), Player(1), UAPhase.Main,
        new PlayerId(0), activatableMain: new[] { after.InstanceId }));
    yield return null;
    Assert.That(modal.gameObject.activeSelf, Is.False,
        "关闭后的 viewer 不得被后续快照重新打开。");
}
```

- [ ] **步骤 3：运行 Networking PlayMode 测试并记录信号**

执行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期之一：

- 当前共享修复完整时，命令退出码为 `0`，新增测试与整个程序集全部通过；
- 若缺陷仍存在，失败必须落在 modal 仍打开、viewer key、刷新内容、Close 可交互或关闭后不重开中的至少一项；
- 若 Unity 在测试发现前因 `LicensingClient` 退出，只记录为环境阻塞，不把它当作红或绿。

- [ ] **步骤 4：提交测试覆盖**

只有测试文件实际变化时执行：

```powershell
git add -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "test: 覆盖双方区域查看窗口的决策刷新"
```

---

### 任务 2：仅在精确回归为红时修复共享 modal

**文件：**

- 修改（仅在任务 1 的功能断言失败时）：`Assets/Script/Battle/UA/UACardSelectionModalUI.cs:418-447`
- 测试：`Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**接口：**

- 使用：`CurrentViewerKey`、`SetAuthoritativeInteractionEnabled(bool)`、`CloseAuthoritative()`。
- 产出：viewer Close 独立于权威输入状态；普通权威选择继续服从 `AllowCancel`。

- [ ] **步骤 1：确认失败属于共享关闭策略**

检查失败测试的 viewer key 非空，并确认强制选择测试 `AuthoritativeSelectionReplacesViewerAndWaitsForServerClose` 没有把普通权威选择误当成 viewer。若失败不满足这两个条件，停止本任务并返回任务 1 缩小复现，不修改生产代码。

- [ ] **步骤 2：应用最小共享修复**

`SetAuthoritativeInteractionEnabled` 的 Cancel 状态必须保持以下表达式：

```csharp
if (cancelButton != null)
{
    cancelButton.interactable = CurrentViewerKey != null ||
        enabled && authoritativeRequest.AllowCancel;
}
```

`CloseAuthoritative` 必须允许关闭共享 viewer：

```csharp
public void CloseAuthoritative()
{
    if (authoritativeRequest != null || CurrentViewerKey != null)
        Close();
}
```

若当前文件已经与以上代码完全一致，不产生空改动，也不增加第二套状态或 panel 特例；转到任务 3。

- [ ] **步骤 3：重新运行完整 Networking PlayMode 测试**

执行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：退出码 `0`；本方和对手的 Sideline、Remove Area、卡下牌 viewer 均可关闭，强制选择仍不可取消，关闭后不重开。

- [ ] **步骤 4：仅在生产代码有实际变化时提交**

```powershell
git add -- 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: 保持区域查看窗口可关闭"
```

---

### 任务 3：最终验证与清理

**文件：**

- 验证：`Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- 验证：`Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**接口：**

- 使用：任务 1 的回归测试与任务 2 的共享关闭策略。
- 产出：没有调试残留、空白错误或越界修改的最终差异。

- [ ] **步骤 1：再次运行受影响程序集**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：Unity 输出 `Unity PlayMode tests passed: <数量>` 并以 `0` 退出。若仍被 LicensingClient 阻塞，保留源码与测试，并在交付中明确写出“运行环境未进入测试发现阶段”。

- [ ] **步骤 2：检查调试残留与差异质量**

```powershell
rg -n "DEBUG-" 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --check
git status --short
```

预期：没有新 `DEBUG-` 标记，没有空白错误；状态只包含本任务文件以及进入任务前已经存在的字体资源和 Addressables `link.xml`。

- [ ] **步骤 3：核对最终行为边界**

逐项确认测试结果中包含：

- 本方 Sideline 在对手决策结束后可关闭；
- 对手 Sideline 和 Remove Area 在远端决策或效果结束后可关闭；
- Player、Opponent 和卡下牌 viewer 在输入被禁用时仍可关闭；
- Close 清除 viewer key，后续快照不重开；
- 不允许取消的权威选择仍不可关闭。

若生产代码未变化，最终交付应明确说明现有共享修复已经满足行为，新增内容仅为精确回归覆盖，不为制造差异而重复修改代码。
