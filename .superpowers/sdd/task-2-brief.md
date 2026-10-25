### Task 2: 在线路协议与输入适配器中携带目标阶段

**Files:**
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs:68-78,1293-1380`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:2510-2570`
- Modify: `Assets/Script/Network/Transport/NetworkDtos.cs:6-28,56-105`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs:143-250,272-344,360-419`
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs:31-45,145-156`

**Interfaces:**
- Consumes: Task 1 的 `SelectPhaseCommand` 与 `UAPhase`。
- Produces: append-only wire value `MatchCommandWireType.SelectPhase = 23`、payload 字段 `TargetPhase`、`UAInputCommandAdapter.CurrentSnapshot`、`RequestSelectPhase(UAPhase)`。

- [ ] **Step 1: 写 wire round-trip 与单命令输入测试**

在 `NetworkDtoRoundTripTests.BeginBlockSelectionUsesAppendOnlyWireValueAndRoundTrips` 后增加：

```csharp
[Test]
public void SelectPhaseUsesAppendOnlyWireValueAndPreservesTarget()
{
    Assert.That((int)MatchCommandWireType.BeginBlockSelection,
        Is.EqualTo(22));
    Assert.That((int)MatchCommandWireType.SelectPhase,
        Is.EqualTo(23));

    var original = new MatchCommandEnvelope(
        "match", "select-main", 7,
        new SelectPhaseCommand(UAPhase.Main));

    Assert.That(NetworkDtoMapper.TryDeserializeCommand(
        NetworkDtoMapper.SerializeCommand(original),
        out MatchCommandEnvelope decoded), Is.True);
    Assert.That(((SelectPhaseCommand)decoded.Command).TargetPhase,
        Is.EqualTo(UAPhase.Main));
}
```

把 `new SelectPhaseCommand(UAPhase.Attack)` 加入 `SupportedCommands()`，并在 `CommandFields` 加入：

```csharp
case SelectPhaseCommand item:
    return new[] { "targetPhase:" + item.TargetPhase };
```

在 `UABattlePresenterTests` 现有输入适配器测试旁增加：

```csharp
[Test]
public void InputAdapterSendsOneSelectPhaseCommandWithTarget()
{
    UAInputCommandAdapter adapter = Track(
        new GameObject("select-phase-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);

    adapter.RequestSelectPhase(UAPhase.Attack);

    Assert.That(commands, Has.Count.EqualTo(1));
    Assert.That(commands[0], Is.TypeOf<SelectPhaseCommand>());
    Assert.That(((SelectPhaseCommand)commands[0]).TargetPhase,
        Is.EqualTo(UAPhase.Attack));
}
```

- [ ] **Step 2: 运行 Networking PlayMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 非 0；失败指出 wire 枚举、payload 映射与 `RequestSelectPhase` 尚不存在。

- [ ] **Step 3: 追加 wire 类型、字段与严格校验**

在 `MatchCommandWireType` 末尾追加：

```csharp
SelectPhase = 23
```

在 `MatchCommandPayloadDto` 末尾追加，不改变既有 JSON order：

```csharp
[JsonProperty("targetPhase", Order = 16,
    NullValueHandling = NullValueHandling.Ignore)]
public int? TargetPhase;
```

在 `NetworkDtoMapper` 的三个 command switch 中分别加入：

```csharp
case SelectPhaseCommand command:
    type = MatchCommandWireType.SelectPhase;
    payload.TargetPhase = (int)command.TargetPhase;
    break;
```

```csharp
case MatchCommandWireType.SelectPhase:
    return new SelectPhaseCommand((UAPhase)payload.TargetPhase.Value);
```

```csharp
case MatchCommandWireType.SelectPhase:
    return ValidEnum<UAPhase>(payload.TargetPhase) &&
        payload.TargetPhase.Value != (int)UAPhase.Start &&
        payload.TargetPhase.Value != (int)UAPhase.Draw;
```

- [ ] **Step 4: 暴露只读快照并添加目标阶段输入方法**

在 `UAInputCommandAdapter` 添加：

```csharp
public PlayerSnapshot CurrentSnapshot => currentSnapshot;

public void RequestSelectPhase(UAPhase targetPhase) =>
    Emit(new SelectPhaseCommand(targetPhase));
```

保留现有 `RequestAdvancePhase()`，不迁移 `UAInMemoryMatchHost` 等旧调用方。

- [ ] **Step 5: 运行 Networking PlayMode 测试并确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0；新命令逐字段 round-trip、append-only wire 值与单命令输入测试通过。

- [ ] **Step 6: 检查并提交线路与输入层**

Run:

```powershell
git diff --check -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git add -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git commit -m "feat: transport selected match phase"
```

Expected: `git diff --check` 无输出；提交只包含上述五个文件。

---

