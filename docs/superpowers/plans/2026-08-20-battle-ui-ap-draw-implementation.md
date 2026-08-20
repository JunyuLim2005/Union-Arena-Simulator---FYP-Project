# 战斗界面与 AP 抽卡实现计划

> **供智能代理执行：** 必须使用 superpowers:subagent-driven-development（推荐）或 superpowers:executing-plans，按任务逐项实施。

**目标：** 精确调整 AP 与手牌布局，加入权威 AP 抽卡操作，使血区横置且不随无关快照移动。

**架构：** UANetworkSceneBuilder 负责幂等场景迁移；UABattlePresenter 只呈现权威快照；UAInputCommandAdapter 只发命令。血区通过避免重复 SetParent 保持稳定。

**技术栈：** Unity 6000.3.9f1、C#、UGUI、TextMeshPro、Unity Test Framework、NUnit、Unity Netcode。

## 全局约束

- 工作目录：C:/Users/Inori/Unity/FYP/.worktrees/ua-eva-network-impl。
- 不覆盖 .vscode、字体、渲染设置及 ProjectSettings 等无关既有修改。
- 对手 AP 坐标必须为 (-380, -275)，玩家手牌 Y 必须为 -760。
- Life 与 Revealed Life 必须为 -90 度。
- Presenter 不得直接扣 AP、删牌库或加手牌。
- 未换区的血区视觉对象不得重新挂载、重排或移动。
- 新增或收紧测试必须先因缺少目标行为而失败。

## 文件职责

- Assets/Script/Editor/UANetworkSceneBuilder.cs：布局与按钮迁移。
- Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs：场景迁移测试。
- Assets/Script/Network/Presentation/UABattlePresenter.cs：按钮状态及区域协调。
- Assets/Script/Network/Presentation/UAInputCommandAdapter.cs：接受／放弃额外抽卡命令。
- Assets/Script/Battle/UA/UAPhaseSectionUI.cs：联网下一阶段入口。
- Assets/Tests/PlayMode/UABattlePresenterTests.cs：交互与稳定性测试。
- Assets/Scenes/UA/UA Battle Zone.unity：最终生成场景。

---

### 任务 1：锁定场景坐标与按钮顺序

**文件：** 修改 UANetworkSceneBuilderTests.cs、UANetworkSceneBuilder.cs；生成 UA Battle Zone.unity。

**接口：** 使用 EnsureBattlePassBlockButton()；产出唯一且正确绑定的两个按钮及精确坐标。

- [ ] **步骤 1：写入失败断言**

在 BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates 取得 presenter 后加入：

~~~csharp
SerializedObject state = new SerializedObject(presenter);
TMP_Text opponentAp = state.FindProperty(
    "opponentActionPointsText").objectReferenceValue as TMP_Text;
Assert.That(opponentAp, Is.Not.Null);
Assert.That(opponentAp.transform.parent.name,
    Is.EqualTo("Right_Battle_Field"));
Assert.That(opponentAp.rectTransform.anchoredPosition,
    Is.EqualTo(new Vector2(-380f, -275f)));
Transform hand = allTransforms.Single(item =>
    item.name == "Player_Hand_Area");
Assert.That(((RectTransform)hand).anchoredPosition.y,
    Is.EqualTo(-760f));
Assert.That(drawButtons[0].GetSiblingIndex(),
    Is.EqualTo(passBlocks[0].GetSiblingIndex() + 1));
~~~

- [ ] **步骤 2：验证 RED**

运行：

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
~~~

预期：该测试报告当前 (646, 140) 或 -850 与期望不符。

- [ ] **步骤 3：最小实现**

在 EnsureBattlePassBlockButton 中使用：

~~~csharp
opponentRect.anchorMin = new Vector2(0.5f, 0.5f);
opponentRect.anchorMax = new Vector2(0.5f, 0.5f);
opponentRect.pivot = new Vector2(0.5f, 0.5f);
opponentRect.anchoredPosition = new Vector2(-380f, -275f);
opponentRect.sizeDelta = new Vector2(280f, 52f);
handRect.anchoredPosition = new Vector2(
    handRect.anchoredPosition.x, -760f);
~~~

按钮依次 SetParent(phaseSection, false) 和 SetAsLastSibling()，先 Pass Block，后 AP Draw。

- [ ] **步骤 4：验证 GREEN**

再次运行 EditMode 命令。预期：全部通过，连续迁移两次不重复且不漂移。

---

### 任务 2：使血区协调幂等

**文件：** 修改 UABattlePresenterTests.cs、UABattlePresenter.cs。

**接口：** 使用 ApplySnapshot(PlayerSnapshot)；产出相同父节点不触发父节点变更，血区始终横置。

- [ ] **步骤 1：添加测试探针**

在测试命名空间内、测试类外加入：

~~~csharp
public sealed class ParentChangeProbe : MonoBehaviour
{
    public int ChangeCount { get; private set; }
    private void OnTransformParentChanged() { ChangeCount++; }
}
~~~

- [ ] **步骤 2：添加失败测试**

~~~csharp
[UnityTest]
public IEnumerator ApDrawSnapshotDoesNotReparentOrMoveLifeCards()
{
    PresenterFixture fixture = CreatePresenterFixture();
    GameObject root = Track(new GameObject("StableLife",
        typeof(RectTransform), typeof(VerticalLayoutGroup)));
    SetField(fixture.Presenter, "playerLife", root.transform);
    SetField(fixture.Presenter, "playerRevealedLife", root.transform);
    CardSnapshot[] life = {
        Card(null, null, "life-a", 0, CardZone.Life, 0),
        Card(null, null, "life-b", 0, CardZone.Life, 1)
    };
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, 3, 2, new ZoneSnapshot(20,
            Array.Empty<CardSnapshot>()), life: Zone(life)),
        Player(1), UAPhase.Start));
    Canvas.ForceUpdateCanvases();
    yield return null;

    Transform first = FindPresented(root.transform, "life-a");
    Transform second = FindPresented(root.transform, "life-b");
    ParentChangeProbe firstProbe =
        first.gameObject.AddComponent<ParentChangeProbe>();
    ParentChangeProbe secondProbe =
        second.gameObject.AddComponent<ParentChangeProbe>();
    Transform firstParent = first.parent;
    int firstIndex = first.GetSiblingIndex();
    Vector3 firstPosition = first.localPosition;

    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0, 3, 1, new ZoneSnapshot(19,
            Array.Empty<CardSnapshot>()),
            hand: Zone(Card("drawn", "DEF/DRAWN", null, 0,
                CardZone.Hand, 0)), life: Zone(life)),
        Player(1), UAPhase.Start));
    Canvas.ForceUpdateCanvases();
    yield return null;

    Assert.That(firstProbe.ChangeCount, Is.Zero);
    Assert.That(secondProbe.ChangeCount, Is.Zero);
    Assert.That(first.parent, Is.SameAs(firstParent));
    Assert.That(first.GetSiblingIndex(), Is.EqualTo(firstIndex));
    Assert.That(first.localPosition, Is.EqualTo(firstPosition));
    Assert.That(Mathf.DeltaAngle(0f, first.localEulerAngles.z),
        Is.EqualTo(-90f).Within(0.1f));
    Assert.That(Mathf.DeltaAngle(0f, second.localEulerAngles.z),
        Is.EqualTo(-90f).Within(0.1f));
}
~~~

- [ ] **步骤 3：验证 RED**

运行：

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
~~~

预期：ChangeCount 大于 0，证明重复 SetParent。

- [ ] **步骤 4：最小实现**

在 ReconcileZone 中替换无条件挂载：

~~~csharp
bool parentChanged = visual.transform.parent != parent;
if (parentChanged)
    visual.transform.SetParent(parent, false);
bool layoutControlled = parent.GetComponent<LayoutGroup>() != null;
if (!layoutControlled)
    visual.transform.localPosition = Vector3.zero;
~~~

保留方向规则：

~~~csharp
visual.transform.localRotation =
    card.Zone == CardZone.Life ||
    card.Zone == CardZone.RevealedLife
        ? Quaternion.Euler(0f, 0f, -90f)
        : card.Orientation == CardOrientation.Rested
            ? Quaternion.Euler(0f, 0f, 90f)
            : Quaternion.identity;
~~~

- [ ] **步骤 5：验证 GREEN**

再次运行 PlayMode 命令。预期：全部通过。

---

### 任务 3：补齐 AP 抽卡边界

**文件：** 修改 UABattlePresenterTests.cs；按失败结果最小调整 UABattlePresenter.cs、UAInputCommandAdapter.cs、UAPhaseSectionUI.cs。

**接口：** RequestDraw() 发 true；RequestAdvancePhaseSkippingExtraDraw() 在本地窗口发 false，否则发 AdvancePhase。

- [ ] **步骤 1：收紧测试**

在现有 AP 抽卡点击断言中加入：

~~~csharp
Assert.That(((DecideExtraDrawCommand)commands[0]).Draw, Is.True);
~~~

在末尾加入：

~~~csharp
var emptyDeck = new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
fixture.Presenter.ApplySnapshot(Snapshot(4,
    Player(0, 3, 2, emptyDeck), Player(1), UAPhase.Start,
    decision: extraDraw));
Assert.That(drawButton.interactable, Is.False);
drawButton.onClick.Invoke();
Assert.That(commands, Is.Empty);
~~~

- [ ] **步骤 2：运行 PlayMode 测试**

运行任务 2 命令。当前工作区已有在制实现；若通过则保留。若失败，按钮谓词必须精确包含：对局进行中、ExtraDraw、本地玩家、AP 至少 1、Deck.Count 大于 0。

- [ ] **步骤 3：核对最小命令实现**

~~~csharp
public void RequestDraw() =>
    Emit(new DecideExtraDrawCommand(true));

public void RequestAdvancePhaseSkippingExtraDraw()
{
    PendingDecisionSnapshot decision = currentSnapshot?.PendingDecision;
    if (decision != null &&
        decision.Kind == DecisionKind.ExtraDraw &&
        decision.Player == LocalPlayer)
    {
        Emit(new DecideExtraDrawCommand(false));
        return;
    }
    Emit(new AdvancePhaseCommand());
}
~~~

UAPhaseSectionUI 在权威表现模式调用 RequestAdvancePhaseSkippingExtraDraw() 后立即 return。

- [ ] **步骤 4：验证 GREEN**

再次运行 PlayMode 命令。预期：阶段、AP、牌库、Draw 布尔值与单命令断言全部通过。

---

### 任务 4：生成场景、完整验证与提交

**文件：** 生成 UA Battle Zone.unity；验证以上所有文件。

- [ ] **步骤 1：执行场景迁移**

~~~powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton'
~~~

预期：退出码 0，场景保存成功。

- [ ] **步骤 2：检查序列化结果**

~~~powershell
rg -n -C 20 "m_Name: Opponent Action Points|m_Name: Player_Hand_Area|m_Name: AP Draw Button" 'Assets/Scenes/UA/UA Battle Zone.unity'
~~~

预期：对手 AP 为 (-380, -275)，手牌 Y 为 -760，AP Draw Button 只有一个。

- [ ] **步骤 3：完整验证**

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check
git status --short
~~~

预期：两组测试 0 失败，diff check 无输出。检查差异只含本需求，其他既有脏文件不变。

- [ ] **步骤 4：提交实现文件**

~~~powershell
git add -- 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: stabilize battle UI and add AP draw action"
~~~

预期：提交成功；无关修改仍未暂存。

