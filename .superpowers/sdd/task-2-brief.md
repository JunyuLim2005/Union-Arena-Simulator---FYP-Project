### Task 2: 将场上点击改为黄色操作菜单

**Files:**
- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta`
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Produces: `UAFieldCardActionMenu.Create(Transform parent)`；`Show(RectTransform target, bool canInspect, bool canActivate, bool canAttack, Action inspect, Action activate, Action attack)`；`Hide()`。
- Produces: `UAInputCommandAdapter.RequestActivateMain(string instanceId)`；`UAInputCommandAdapter.CanRequestAttack(CardSnapshot card)`。
- Consumes: `PlayerSnapshot.ActivatableMainInstanceIds` 和现有 `RequestAttack`。

- [ ] **Step 1: 写点击不直接发命令与按钮可用性的失败测试**

增加 `FieldClickShowsApplicableActionsWithoutSendingCommand`：主要阶段快照包含一张位于 `ActivatableMainInstanceIds` 的本地 RAID 前线卡。执行 pointer click 后验证命令列表为空、“查看卡下”和“发动效果”按钮可见、“攻击”不可见；调用“发动效果”按钮后只出现一个 `ActivateMainCommand`。

增加 `AttackButtonSendsOneDeclareAttackCommand`：攻击阶段、本地 active 前线 Character，点击后命令为空；“攻击”按钮可见，调用后只出现一个 `DeclareAttackCommand`。

```csharp
ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
    ExecuteEvents.pointerClickHandler);
Assert.That(commands, Is.Empty);
Assert.That(ActionButton(fixture.Presenter, "Inspect Under Cards").activeSelf,
    Is.True);
Assert.That(ActionButton(fixture.Presenter, "Activate Main").activeSelf,
    Is.True);
ActionButton(fixture.Presenter, "Activate Main")
    .GetComponent<Button>().onClick.Invoke();
Assert.That(commands.Single(), Is.TypeOf<ActivateMainCommand>());
```

- [ ] **Step 2: 运行两个测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand'
```

Expected: FAIL；当前点击立即发送 `ActivateMainCommand`，且菜单不存在。

- [ ] **Step 3: 修改命令适配器的点击边界**

保留阻挡选择直接执行；其他点击只广播 `CardClicked`：

```csharp
public void ReportCardClick(string presentationKey)
{
    string instanceId = InstanceIdFromKey(presentationKey);
    if (instanceId != null && currentSnapshot != null &&
        localCards.TryGetValue(instanceId, out CardSnapshot card) &&
        currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
    {
        if (CanSelectBlocker(card))
            RequestBlock(instanceId);
        return;
    }
    CardClicked?.Invoke(presentationKey);
}

public void RequestActivateMain(string instanceId) =>
    Emit(new ActivateMainCommand(instanceId));
```

`CanRequestAttack` 必须检查：输入启用、没有 pending attack intent、进行中的对局、本地为 active player、Attack 阶段、没有 pending decision/effect/attack-end、没有未完成攻击（或处于 `AttackEnd`）、卡由本地控制、位于 FrontLine、Active 且定义类型为 Character。

- [ ] **Step 4: 创建专用运行时菜单组件**

`UAFieldCardActionMenu` 使用一个带 `HorizontalLayoutGroup` 的 `RectTransform` 和三个黄色 `Button`。按钮固定命名及中文文字：

```csharp
("Inspect Under Cards", "查看卡下")
("Activate Main", "发动效果")
("Attack", "攻击")
```

`Show` 替换 listener、设置 active 状态、把菜单定位在 target 上方；`Hide` 关闭根对象。`Update` 在鼠标点击落在菜单和所选卡之外时关闭。按钮颜色使用现有金色轮廓对应的 `new Color(1f, 0.74f, 0.12f, 1f)`。

- [ ] **Step 5: Presenter 接管卡牌选择**

`WireInputAdapter` 订阅和取消订阅 `CardClicked`。`HandleCardClicked` 从最近快照的 FrontLine/EnergyLine 中按安全 presentation key 查找顶层卡，拒绝隐藏层和非场上卡，然后计算：

```csharp
bool canActivate = snapshot.ActivatableMainInstanceIds.Contains(
    card.InstanceId);
bool canAttack = inputAdapter != null &&
    inputAdapter.CanRequestAttack(card);
IReadOnlyList<string> visibleUnderCards =
    VisibleUnderCardDefinitionIds(card);
bool canInspect = visibleUnderCards.Count > 0;
```

三个回调分别调用 `OpenUnderCards(card)`、`RequestActivateMain(card.InstanceId)` 和 `RequestAttack(card.InstanceId)`；如果三个动作均不可用则保持菜单关闭。

- [ ] **Step 6: 运行目标测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.AttackButtonSendsOneDeclareAttackCommand'
```

Expected: 两个测试均 PASS。

- [ ] **Step 7: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: choose field card actions from menu"
```

---

