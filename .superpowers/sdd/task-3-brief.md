### Task 3: 用点击展开的横向阶段栏替换单步按钮交互

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:1204-1260,9818-10082,10296-10314`
- Modify: `Assets/Script/Battle/UA/UARuleManager.cs:241-265`
- Modify: `Assets/Script/Battle/UA/UAPhaseSectionUI.cs:1-122`

**Interfaces:**
- Consumes: Task 2 的 `UAInputCommandAdapter.CurrentSnapshot` 与 `RequestSelectPhase(UAPhase)`；现有 `UAYesNoConfirmationDialog`。
- Produces: `UARuleManager.CanSelectPhase(global::UAPhase)`；`UAPhaseSectionUI` 的运行时横向菜单、普通目标直接提交与 End 确认行为。

- [ ] **Step 1: 把旧确认测试改成阶段菜单失败测试**

在 `UABattlePresenterTests` 中移除或改写只验证“每次 Next phase 都确认”的旧断言，保留生命周期安全测试。增加一个测试帮助函数，用现有私有 `SetField` 与 `Snapshot`：

```csharp
private Component CreatePhaseSection(
    UAInputCommandAdapter adapter,
    out Button selectButton)
{
    Type phaseType = Type.GetType(
        "UAPhaseSectionUI, Assembly-CSharp", true);
    GameObject root = Track(new GameObject(
        "phase-section", typeof(RectTransform)));
    selectButton = Track(new GameObject("Select Phase Button",
        typeof(RectTransform), typeof(CanvasRenderer),
        typeof(Image), typeof(Button))).GetComponent<Button>();
    selectButton.transform.SetParent(root.transform, false);
    Track(new GameObject("Label", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(TextMeshProUGUI)))
        .transform.SetParent(selectButton.transform, false);
    Component section = root.AddComponent(phaseType);
    SetField(section, "nextPhaseButton", selectButton);
    phaseType.GetMethod("Start",
        BindingFlags.Instance | BindingFlags.NonPublic)
        .Invoke(section, null);
    return section;
}
```

增加核心交互测试：

```csharp
[Test]
public void PhaseButtonOpensMenuAndMainSendsWithoutConfirmation()
{
    UAInputCommandAdapter adapter = Track(new GameObject("phase-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);
    adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Move));
    Component manager = Track(new GameObject("battle-manager"))
        .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
    SetField(manager, "inputCommandAdapter", adapter);
    Component section = CreatePhaseSection(adapter, out Button selectButton);

    selectButton.onClick.Invoke();
    GameObject menu = GetField<GameObject>(section, "phaseMenu");
    Assert.That(menu.activeSelf, Is.True);
    Assert.That(selectButton.GetComponentInChildren<TMP_Text>().text,
        Is.EqualTo("Select Phase"));

    Button main = menu.GetComponentsInChildren<Button>(true)
        .Single(button => button.name == "MAIN Phase Button");
    main.onClick.Invoke();

    Assert.That(commands, Has.Count.EqualTo(1));
    Assert.That(((SelectPhaseCommand)commands[0]).TargetPhase,
        Is.EqualTo(UAPhase.Main));
    Assert.That(menu.activeSelf, Is.False);
    Assert.That(GetField<UAYesNoConfirmationDialog>(section,
        "phaseConfirmationDialog"), Is.Null);
}

[Test]
public void EndRequiresConfirmationAndSendsOnlyAfterYes()
{
    UAInputCommandAdapter adapter = Track(new GameObject("end-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);
    adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Main));
    Component manager = Track(new GameObject("end-manager"))
        .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
    SetField(manager, "inputCommandAdapter", adapter);
    Component section = CreatePhaseSection(adapter, out Button selectButton);

    selectButton.onClick.Invoke();
    GameObject menu = GetField<GameObject>(section, "phaseMenu");
    menu.GetComponentsInChildren<Button>(true)
        .Single(button => button.name == "END Phase Button")
        .onClick.Invoke();

    Assert.That(commands, Is.Empty);
    UAYesNoConfirmationDialog dialog =
        GetField<UAYesNoConfirmationDialog>(section,
            "phaseConfirmationDialog");
    Assert.That(dialog.gameObject.activeSelf, Is.True);
    GetField<Button>(dialog, "yesButton").onClick.Invoke();
    Assert.That(((SelectPhaseCommand)commands.Single()).TargetPhase,
        Is.EqualTo(UAPhase.End));
}

[Test]
public void PendingExtraDrawDisablesEveryLaterPhase()
{
    UAInputCommandAdapter adapter = Track(new GameObject("draw-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    adapter.Configure(_ => { }, 0);
    adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Draw,
        decision: new PendingDecisionSnapshot(
            DecisionKind.ExtraDraw, new PlayerId(0))));
    Component manager = Track(new GameObject("draw-manager"))
        .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
    SetField(manager, "inputCommandAdapter", adapter);
    Component section = CreatePhaseSection(adapter, out Button selectButton);

    selectButton.onClick.Invoke();
    Button[] later = GetField<GameObject>(section, "phaseMenu")
        .GetComponentsInChildren<Button>(true)
        .Where(button => button.name.EndsWith("Phase Button",
            StringComparison.Ordinal)).ToArray();

    Assert.That(later.All(button => !button.interactable), Is.True);
}
```

更新现有生命周期测试：打开阶段菜单后禁用／销毁组件时，断言菜单隐藏且旧按钮不能提交；End 确认框继续验证 `ResetForLifecycle`、恢复和旧 Yes 回调失效。把场景验证中的期望文字从 `Next phase` 改为运行时 `Select Phase`。

- [ ] **Step 2: 运行 Networking PlayMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 非 0；新增测试因没有 `phaseMenu`、按钮仍直接打开确认框且普通目标无法提交而失败。

- [ ] **Step 3: 添加本地阶段向前校验**

在 `UARuleManager` 添加最小校验入口；全局旧枚举的声明顺序已经是 Draw、Move、Main、Battle、End：

```csharp
public bool CanSelectPhase(UAPhase target) =>
    target > currentPhase && target <= UAPhase.End;
```

本地模式仍通过循环调用现有 `NextPhase()` 进入每个中间阶段；UI 在每一步调用既有 Draw／End 副作用，不在规则管理器复制它们。

- [ ] **Step 4: 在 UAPhaseSectionUI 运行时建立并控制横向菜单**

给文件添加权威枚举别名和集合命名空间：

```csharp
using System;
using System.Collections.Generic;
using MatchPhase = FYP.UA.MatchCore.UAPhase;
using MatchOutcome = FYP.UA.MatchCore.MatchOutcome;
using PlayerSnapshot = FYP.UA.MatchCore.PlayerSnapshot;
```

添加状态字段：

```csharp
private static readonly MatchPhase[] DisplayPhases =
{
    MatchPhase.Draw, MatchPhase.Move, MatchPhase.Main,
    MatchPhase.Attack, MatchPhase.End
};

private readonly Dictionary<MatchPhase, Button> phaseButtons = new();
private readonly Dictionary<MatchPhase, Color> phaseButtonColors = new();
private GameObject phaseMenu;
private MatchPhase? pendingTarget;
```

把 `Start` 的监听目标从旧确认动作改为菜单切换，并在同处更新按钮文案：

```csharp
TMP_Text label = nextPhaseButton.GetComponentInChildren<TMP_Text>(true);
if (label != null)
    label.text = "Select Phase";
nextPhaseButton.onClick.AddListener(TogglePhaseMenu);
```

`CreatePhaseMenu` 必须建立在 Canvas（无 Canvas 时使用当前 transform）下，配置 `HorizontalLayoutGroup`，再逐个克隆现有按钮以继承项目样式。克隆后清空监听器，避免复制 `TogglePhaseMenu`：

```csharp
private void CreatePhaseMenu()
{
    if (phaseMenu != null || nextPhaseButton == null)
        return;

    Canvas canvas = GetComponentInParent<Canvas>() ??
        FindFirstObjectByType<Canvas>();
    Transform host = canvas != null ? canvas.transform : transform;
    phaseMenu = new GameObject("Phase Selection Menu",
        typeof(RectTransform), typeof(HorizontalLayoutGroup));
    RectTransform menuRect = (RectTransform)phaseMenu.transform;
    menuRect.SetParent(host, false);
    var layout = phaseMenu.GetComponent<HorizontalLayoutGroup>();
    layout.spacing = 4f;
    layout.childControlWidth = false;
    layout.childControlHeight = false;

    foreach (MatchPhase phase in DisplayPhases)
    {
        Button button = Instantiate(nextPhaseButton, menuRect);
        button.name = DisplayName(phase) + " Phase Button";
        button.onClick = new Button.ButtonClickedEvent();
        MatchPhase captured = phase;
        button.onClick.AddListener(() => SelectPhase(captured));
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.text = DisplayName(phase);
        phaseButtons.Add(phase, button);
        phaseButtonColors.Add(phase, button.image.color);
    }
    phaseMenu.SetActive(false);
}

private static string DisplayName(MatchPhase phase) => phase switch
{
    MatchPhase.Draw => "DRAW",
    MatchPhase.Move => "MOVE",
    MatchPhase.Main => "MAIN",
    MatchPhase.Attack => "BATTLE",
    MatchPhase.End => "END",
    _ => phase.ToString().ToUpperInvariant()
};
```

显示、定位、可用性和高亮使用以下实现。`CanSelect` 从 `UAInputCommandAdapter.CurrentSnapshot` 检查本地玩家、比赛状态、输入开关与所有 pending 状态；本地旧模式则映射到 `UARuleManager`：

```csharp
private void TogglePhaseMenu()
{
    if (!isActiveAndEnabled)
        return;
    CreatePhaseMenu();
    if (phaseMenu == null)
        return;
    if (phaseMenu.activeSelf)
    {
        HidePhaseMenu();
        return;
    }

    RefreshMenu();
    RectTransform source = (RectTransform)nextPhaseButton.transform;
    RectTransform menu = (RectTransform)phaseMenu.transform;
    menu.pivot = new Vector2(1f, 0.5f);
    menu.position = source.TransformPoint(new Vector3(
        source.rect.xMin - 8f, source.rect.center.y, 0f));
    phaseMenu.SetActive(true);
    phaseMenu.transform.SetAsLastSibling();
}

private void RefreshMenu()
{
    MatchPhase? current = CurrentMatchPhase();
    foreach (KeyValuePair<MatchPhase, Button> item in phaseButtons)
    {
        item.Value.interactable = CanSelect(item.Key);
        if (item.Value.image != null)
            item.Value.image.color = current == item.Key
                ? new Color(0.1f, 0.75f, 1f, 1f)
                : phaseButtonColors[item.Key];
    }
}

private MatchPhase? CurrentMatchPhase()
{
    UABattleManager manager = FindFirstObjectByType<UABattleManager>();
    if (manager != null && manager.IsAuthoritativePresentation)
        return manager.InputCommandAdapter.CurrentSnapshot?.Phase;
    return UARuleManager.Instance == null
        ? null
        : ToMatchPhase(UARuleManager.Instance.CurrentPhase);
}

private bool CanSelect(MatchPhase target)
{
    UABattleManager manager = FindFirstObjectByType<UABattleManager>();
    if (manager != null && manager.IsAuthoritativePresentation)
    {
        UAInputCommandAdapter adapter = manager.InputCommandAdapter;
        PlayerSnapshot snapshot = adapter.CurrentSnapshot;
        return adapter.InputEnabled && snapshot != null &&
            snapshot.Outcome == MatchOutcome.InProgress &&
            snapshot.ActivePlayer == adapter.LocalPlayer &&
            snapshot.PendingDecision == null &&
            snapshot.PendingEffectSession == null &&
            snapshot.PendingAttackEnd == null &&
            (snapshot.PendingAttack == null ||
             snapshot.AttackStep == FYP.UA.MatchCore.AttackStep.AttackEnd) &&
            ForwardOrder(snapshot.Phase) >= 0 &&
            ForwardOrder(target) > ForwardOrder(snapshot.Phase);
    }

    UARuleManager rules = UARuleManager.Instance;
    return rules != null && rules.CanSelectPhase(ToLegacyPhase(target));
}

private static int ForwardOrder(MatchPhase phase) => phase switch
{
    MatchPhase.Move => 0,
    MatchPhase.Main => 1,
    MatchPhase.Attack => 2,
    MatchPhase.End => 3,
    _ => -1
};

private static global::UAPhase ToLegacyPhase(MatchPhase phase) =>
    phase switch
    {
        MatchPhase.Draw => global::UAPhase.Draw,
        MatchPhase.Move => global::UAPhase.Move,
        MatchPhase.Main => global::UAPhase.Main,
        MatchPhase.Attack => global::UAPhase.Battle,
        MatchPhase.End => global::UAPhase.End,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

private static MatchPhase ToMatchPhase(global::UAPhase phase) =>
    phase switch
    {
        global::UAPhase.Draw => MatchPhase.Draw,
        global::UAPhase.Move => MatchPhase.Move,
        global::UAPhase.Main => MatchPhase.Main,
        global::UAPhase.Battle => MatchPhase.Attack,
        global::UAPhase.End => MatchPhase.End,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

private void HidePhaseMenu()
{
    if (phaseMenu != null)
        phaseMenu.SetActive(false);
}
```

核心选择与 End 确认使用以下结构：

```csharp
private void SelectPhase(MatchPhase target)
{
    if (!isActiveAndEnabled || !CanSelect(target))
        return;
    HidePhaseMenu();
    if (target == MatchPhase.End)
    {
        pendingTarget = target;
        ShowEndConfirmation();
        return;
    }
    SubmitPhase(target);
}

private void SubmitPhase(MatchPhase target)
{
    UABattleManager battleManager =
        FindFirstObjectByType<UABattleManager>();
    if (battleManager != null &&
        battleManager.IsAuthoritativePresentation)
    {
        battleManager.InputCommandAdapter.RequestSelectPhase(target);
        return;
    }
    SelectLocalPhase(ToLegacyPhase(target), battleManager);
}

private void EndConfirmed()
{
    MatchPhase? target = pendingTarget;
    pendingTarget = null;
    if (target.HasValue && isActiveAndEnabled)
        SubmitPhase(target.Value);
}
```

`ShowEndConfirmation` 复用现有 `UAYesNoConfirmationDialog`，标题使用 `Phase confirmation`，说明使用 `End the current turn?`；No 回调只清除 `pendingTarget`。operation id 使用 match id、revision、local seat 与 target，避免旧确认跨快照复用：

```csharp
string operationId = snapshot == null
    ? $"phase:local:{UARuleManager.Instance?.CurrentPhase}:End"
    : $"phase:{snapshot.MatchId}:{snapshot.Revision}:" +
      $"{adapter.LocalPlayer.Value}:End";
```

本地模式按进入顺序调用原入口与原副作用，End 再推进一次到 Draw：

```csharp
private static void SelectLocalPhase(
    global::UAPhase target,
    UABattleManager battleManager)
{
    UARuleManager rules = UARuleManager.Instance;
    if (rules == null || !rules.CanSelectPhase(target))
        return;
    do
    {
        rules.NextPhase();
        if (rules.CurrentPhase == global::UAPhase.End)
            battleManager?.RefreshAllFieldCardsAtEndPhase();
        if (rules.CurrentPhase == global::UAPhase.Draw)
            battleManager?.DrawSingleCard();
    }
    while (rules.CurrentPhase != target);

    if (target == global::UAPhase.End)
    {
        rules.NextPhase();
        battleManager?.DrawSingleCard();
    }
}
```

用以下代码关闭外部点击并清理生命周期；把既有 `OnDisable`／`OnDestroy` 的确认框逻辑保留在相应方法中：

```csharp
private void Update()
{
    if (phaseMenu == null || !phaseMenu.activeSelf ||
        !Input.GetMouseButtonDown(0))
        return;
    if (!RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)phaseMenu.transform, Input.mousePosition) &&
        !RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)nextPhaseButton.transform, Input.mousePosition))
        HidePhaseMenu();
}

private void OnDisable()
{
    HidePhaseMenu();
    pendingTarget = null;
    if (phaseConfirmationDialog != null)
        phaseConfirmationDialog.CollapsiblePanel?.ResetForLifecycle();
    phaseConfirmationDialog?.Hide();
}

private void DestroyPhaseMenu()
{
    if (phaseMenu == null)
        return;
    GameObject ownedMenu = phaseMenu;
    phaseMenu = null;
    phaseButtons.Clear();
    phaseButtonColors.Clear();
    if (Application.isPlaying)
        Destroy(ownedMenu);
    else
        DestroyImmediate(ownedMenu);
}
```

`OnDestroy` 从 `nextPhaseButton` 移除 `TogglePhaseMenu`，然后调用 `DestroyPhaseMenu()` 与既有 `DestroyPhaseConfirmationDialog()`。收到 `Refresh` 或权威快照变化后不缓存合法性；下次展开总是重新读取 adapter 快照。

- [ ] **Step 5: 运行 Networking PlayMode 测试并确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0；横向菜单展开、Main 直接提交、End 确认、Draw pending 禁用、生命周期清理与场景按钮文案测试全部通过。

- [ ] **Step 6: 运行场景重复构建验证**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: exit 0；场景可连续构建两次，运行时阶段栏不要求新增序列化引用，也不覆盖用户现有 `UA Battle Zone.unity` 布局改动。

- [ ] **Step 7: 检查并提交 UI**

Run:

```powershell
git diff --check -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Battle/UA/UARuleManager.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs'
git add -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Battle/UA/UARuleManager.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs'
git commit -m "feat: choose battle phase from popup menu"
```

Expected: `git diff --check` 无输出；提交只包含上述三个文件，场景文件仍保持用户原有未暂存状态。

---

