# RAID 触发面板、叠放显示与能力状态实施计划

> **供代理执行者使用：** 必须使用 `superpowers:subagent-driven-development`（推荐）或 `superpowers:executing-plans`，逐项执行本计划。所有步骤使用复选框跟踪。

**目标：** 修复血区 RAID 与 EVA-1-105 的效果面板、RAID/卡下完全重叠显示、卡下列表隐私，以及普通登场错误启用 RAID 专属能力的问题。

**架构：** 服务器继续生成并校验现有完整 RAID token；新增一个共享 token 编解码器，让展示层把同一个权威候选集合转换为分步的 `multi effect panel`/`selection panel` 向导。卡牌规则使用按能力类别声明的 RAID 门禁，由注册中心统一检查；场上叠放和卡下查看只调整现有 Presenter 与 Modal，不新增 panel。

**技术栈：** Unity 6、C#、NUnit EditMode/PlayMode、现有权威 MatchCore、UGUI/TMP。

## 全局约束

- 所有用户可见设计与实现文档使用中文。
- 只使用现有 `multi effect panel` 和 `selection panel`，不得创建第三种选择 panel。
- 保持服务器现有 RAID token 格式、候选校验和网络 DTO 兼容。
- RAID body 与所有 `FaceDownAttachments` 在场上完全重叠，不保留错层偏移。
- 卡下列表中 RAID body 对双方显示正面；附属卡对控制者显示正面、对方显示卡背且不可悬停查看详情。
- `[レイド]` 上方效果不要求 RAID 状态；`[レイド]` 与下方效果要求 `RaidAbilitiesEnabled == true`。
- 不覆盖 `Assets/Resources/UA-Cards/ua_cards_cloud.json` 与 `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset` 的现有用户修改。
- 每项产品代码修改必须先有失败测试，再做最小实现。

---

## 文件结构

- 新建 `Assets/Script/Network/Domain/Commands/RaidTriggerChoiceTokenCodec.cs`：唯一负责保持现有 RAID token 的编码与解析。
- 修改 `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`：改用共享编解码器；为 RAID 候选提供可用于卡图选择的 Definition ID。
- 修改 `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`：定义按能力类别的 RAID 门禁并在所有规则入口统一执行。
- 修改 `Assets/Script/Network/Domain/Effects/EvaRules069To085.cs` 与 `Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs`：声明现有三张 RAID 卡的受限能力类别。
- 修改 `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`：通用 Option/Card panel 路由和 RAID 分步向导。
- 修改 `Assets/Script/Network/Presentation/UABattlePresenter.cs`：向效果展示器提供当前快照、取消叠放偏移、构建权限正确的卡下列表。
- 修改 `Assets/Script/Network/Presentation/UABattleUiContracts.cs`：增加只读卡下列表项数据结构。
- 修改 `Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs`：打开时置顶。
- 修改 `Assets/Script/Battle/UA/UACardSelectionModalUI.cs` 与 `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`：复用只读模式显示正面或卡背，并阻止卡背悬停泄露。
- 修改 `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`、`Assets/Tests/EditMode/RaidTests.cs`、`Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`：覆盖 token 兼容与 RAID 能力门禁。
- 修改 `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：覆盖 panel 顺序、旧白色候选消失、叠放坐标和卡下隐私。

---

### 任务 1：共享 RAID token 编解码器并保持服务器行为不变

**文件：**
- 新建：`Assets/Script/Network/Domain/Commands/RaidTriggerChoiceTokenCodec.cs`
- 修改：`Assets/Script/Network/Domain/Engine/UATriggerEngine.cs:253-320,780-873,1134-1215`
- 测试：`Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**接口：**
- 产出：`RaidTriggerChoiceTokenCodec.Encode(RaidTriggerChoice, string, string)`。
- 产出：`RaidTriggerChoiceTokenCodec.TryDecode(string, out RaidTriggerChoiceToken)`。
- 产出：`RaidTriggerChoiceToken.Choice`、`TargetInstanceId`、`ReplacementInstanceId`。
- 后续任务 3 的展示层直接使用以上接口，不复制字符串解析代码。

- [ ] **步骤 1：增加 token 往返与旧格式兼容失败测试**

在 `TriggerAndVictoryTests` 增加：

```csharp
[Test]
public void RaidChoiceTokenCodecPreservesExistingOpaqueFormat()
{
    string token = RaidTriggerChoiceTokenCodec.Encode(
        RaidTriggerChoice.PerformRaidMoveToFront,
        "body|含分隔符",
        "replace:目标");

    Assert.That(token, Is.EqualTo("3|9:body|含分隔符|10:replace:目标"));
    Assert.That(RaidTriggerChoiceTokenCodec.TryDecode(
        token, out RaidTriggerChoiceToken decoded), Is.True);
    Assert.That(decoded.Choice,
        Is.EqualTo(RaidTriggerChoice.PerformRaidMoveToFront));
    Assert.That(decoded.TargetInstanceId, Is.EqualTo("body|含分隔符"));
    Assert.That(decoded.ReplacementInstanceId, Is.EqualTo("replace:目标"));
}

[TestCase("")]
[TestCase("3|broken")]
[TestCase("999|0:|0:")]
public void RaidChoiceTokenCodecRejectsMalformedTokens(string token)
{
    Assert.That(RaidTriggerChoiceTokenCodec.TryDecode(
        token, out _), Is.False);
}
```

- [ ] **步骤 2：运行测试并确认因编解码器尚不存在而失败**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -TestFilter 'FYP.UA.MatchCore.Tests.TriggerAndVictoryTests.RaidChoiceTokenCodec'
```

预期：编译失败，指出 `RaidTriggerChoiceTokenCodec`/`RaidTriggerChoiceToken` 不存在。

- [ ] **步骤 3：实现唯一的共享编解码器**

新文件核心实现：

```csharp
using System;
using System.Globalization;

namespace FYP.UA.MatchCore
{
    internal readonly struct RaidTriggerChoiceToken
    {
        internal RaidTriggerChoiceToken(RaidTriggerChoice choice,
            string targetInstanceId, string replacementInstanceId)
        {
            Choice = choice;
            TargetInstanceId = targetInstanceId;
            ReplacementInstanceId = replacementInstanceId;
        }

        internal RaidTriggerChoice Choice { get; }
        internal string TargetInstanceId { get; }
        internal string ReplacementInstanceId { get; }
    }

    internal static class RaidTriggerChoiceTokenCodec
    {
        internal static string Encode(RaidTriggerChoice choice,
            string targetInstanceId, string replacementInstanceId) =>
            string.Join("|", ((int)choice).ToString(
                    CultureInfo.InvariantCulture),
                EncodeNullable(targetInstanceId),
                EncodeNullable(replacementInstanceId));

        internal static bool TryDecode(string token,
            out RaidTriggerChoiceToken decoded)
        {
            decoded = default;
            if (string.IsNullOrWhiteSpace(token))
                return false;
            int choiceEnd = token.IndexOf('|');
            if (choiceEnd <= 0 || !int.TryParse(token.Substring(0, choiceEnd),
                    NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out int value) ||
                !Enum.IsDefined(typeof(RaidTriggerChoice), value))
                return false;
            int offset = choiceEnd + 1;
            if (!TryReadNullable(token, ref offset, out string target) ||
                offset >= token.Length || token[offset++] != '|' ||
                !TryReadNullable(token, ref offset, out string replacement) ||
                offset != token.Length)
                return false;
            decoded = new RaidTriggerChoiceToken(
                (RaidTriggerChoice)value, target, replacement);
            return true;
        }

        private static string EncodeNullable(string value) => value == null
            ? "-1:"
            : value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value;

        private static bool TryReadNullable(string token, ref int offset,
            out string value)
        {
            value = null;
            int colon = token.IndexOf(':', offset);
            if (colon < offset || !int.TryParse(
                    token.Substring(offset, colon - offset),
                    NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out int length) || length < -1)
                return false;
            offset = colon + 1;
            if (length == -1)
                return true;
            if (length > token.Length - offset)
                return false;
            value = token.Substring(offset, length);
            offset += length;
            return true;
        }
    }
}
```

在 `UATriggerEngine` 中用 `Encode`/`TryDecode` 替换原私有方法并删除重复实现。`ResolveRaidTrigger` 从解码结果读取三个字段。`OpenRaidSession` 的 `SetCandidates` 为 RAID 候选写入 body 的 `TopDefinition.CardId`；非 RAID 候选保持空 Definition ID。

- [ ] **步骤 4：运行 token 与既有 RAID Trigger 测试**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -TestFilter 'FYP.UA.MatchCore.Tests.TriggerAndVictoryTests'
```

预期：全部通过；既有加入手牌、送入场外、留线、移线与替换行为不变。

- [ ] **步骤 5：提交任务 1**

```powershell
git add 'Assets/Script/Network/Domain/Commands/RaidTriggerChoiceTokenCodec.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs'
git commit -m 'refactor: share raid trigger token codec'
```

---

### 任务 2：统一 RAID 专属能力门禁

**文件：**
- 修改：`Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs:12-150,320-520`
- 修改：`Assets/Script/Network/Domain/Effects/EvaRules069To085.cs:654-748`
- 修改：`Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs:192-380,385-540`
- 测试：`Assets/Tests/EditMode/RaidTests.cs`
- 测试：`Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`

**接口：**
- 产出：`EvaAbilityKind` flags enum。
- 产出：`EvaRedCardRule.RaidRequiredAbilities`，默认 `None`。
- 产出：注册中心私有 `AbilityEnabled(CardState, EvaRedCardRule, EvaAbilityKind)`。
- 队列约定：只有离场当刻已经通过门禁的退场效果才进入 `PendingSidelinedEffectInstanceIds`；已入队即代表已授权，延迟执行时不根据拆分后的独立顶卡重新判断。

- [ ] **步骤 1：写普通登场不得获得 RAID 专属能力的失败测试**

在现有测试夹具中分别普通登场三张 RAID 卡，断言：

```csharp
[Test]
public void NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities()
{
    MatchState state = ReadyMainState();
    CardState eva105 = AddStandaloneToFront(state,
        "normal-105", Eva105);
    CardState eva079 = AddStandaloneToFront(state,
        "normal-079", Eva079);

    Assert.That(eva105.RaidAbilitiesEnabled, Is.False);
    Assert.That(EvaRedRuleRegistry.Shared.HasKeyword(
        eva105, Keyword.DoubleBlock), Is.False);
    Assert.That(EvaRedRuleRegistry.Shared.CurrentBp(state, eva079),
        Is.EqualTo(eva079.TopDefinition.BP));
    Assert.That(EvaRedRuleRegistry.Shared.CurrentImpactDamage(
        state, eva079), Is.Zero);
    Assert.That(EvaRedRuleRegistry.Shared.FindAttackEndSources(
        state, AttackFor(eva079)), Is.Empty);
}
```

再增加普通登场 EVA-080 起动 Main 被拒绝、普通登场 EVA-105 退场不摸二、普通登场 EVA-079 不开启登场附加会话的断言。测试应复用文件中已有 `ReadyMainState`、卡牌构造和 RAID 堆叠辅助方法，不新建第二套夹具。

- [ ] **步骤 2：写真正 RAID 后能力仍生效且延迟退场不丢失的失败测试**

```csharp
[Test]
public void RaidStateAuthorizesQueuedEva105SidelinedEffectAtEventTime()
{
    MatchState state = ReadyMainState();
    CardState raided105 = AddRaidStackToFront(state,
        "rei-body", "raid-105", Eva105);
    OpenBlockingEffectSession(state);

    UAAttackEngine.Sideline(state, raided105,
        EvaRedRuleRegistry.Shared);

    Assert.That(state.PendingSidelinedEffectInstanceIds,
        Is.EqualTo(new[] { "raid-105" }));
    CompleteBlockingEffectAndResolve(state);
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo("eva.105.when-sidelined.discard"));
}
```

同时保留/扩展既有 RAID EVA-079 BP、Impact、保护、攻击结束、登场附加测试，确保门禁不会禁用合法 RAID。

- [ ] **步骤 3：运行定向测试并确认普通登场断言失败**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -TestFilter 'FYP.UA.MatchCore.Tests.RaidTests|FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests'
```

预期：新增普通登场测试失败，显示当前仍授予关键字、BP/Impact 或开启效果会话。

- [ ] **步骤 4：实现按能力类别声明的集中门禁**

在 `EvaRedRuleRegistry.cs` 增加：

```csharp
[Flags]
internal enum EvaAbilityKind
{
    None = 0,
    OnPlayed = 1 << 0,
    ActivateMain = 1 << 1,
    WhenAttacking = 1 << 2,
    AttackEnd = 1 << 3,
    OnSidelined = 1 << 4,
    Keyword = 1 << 5,
    Bp = 1 << 6,
    Impact = 1 << 7,
    TriggerProtection = 1 << 8,
    BeforeMainEnds = 1 << 9
}

internal virtual EvaAbilityKind RaidRequiredAbilities =>
    EvaAbilityKind.None;
```

注册中心所有对应入口调用同一判断：

```csharp
private static bool AbilityEnabled(CardState card, EvaRedCardRule rule,
    EvaAbilityKind kind) =>
    (rule.RaidRequiredAbilities & kind) == 0 ||
    card.RaidAbilitiesEnabled;
```

例如 `HasKeyword`、`CurrentBp` 与 `OnSidelined`：

```csharp
internal bool HasKeyword(CardState card, Keyword keyword) =>
    card.TopDefinition.HasKeyword(keyword) ||
    card.Modifiers.Any(modifier =>
        modifier.GrantedKeywords.Contains(keyword)) ||
    (TryGetRule(card.TopDefinition.CardId, out EvaRedCardRule rule) &&
     AbilityEnabled(card, rule, EvaAbilityKind.Keyword) &&
     rule.GrantsKeyword(keyword));

internal int CurrentBp(MatchState state, CardState card)
{
    int value = card.TopDefinition.BP +
        card.Modifiers.Sum(modifier => modifier.BPDelta);
    return TryGetRule(card.TopDefinition.CardId, out EvaRedCardRule rule) &&
        AbilityEnabled(card, rule, EvaAbilityKind.Bp)
            ? rule.AdjustCurrentBp(state, card, value)
            : value;
}

internal void OnSidelined(MatchState state, CardState source)
{
    if (!TryGetRule(source.TopDefinition.CardId,
            out EvaRedCardRule rule) ||
        !AbilityEnabled(source, rule, EvaAbilityKind.OnSidelined))
        return;
    if (rule.DeferWhenNestedSidelined &&
        (state.PendingEffectSession != null ||
         state.CompletedEffectSession != null ||
         (state.PendingAttack != null &&
          state.AttackStep != AttackStep.AttackEnd)))
    {
        state.QueueSidelinedEffect(source.TopInstanceId);
        return;
    }
    rule.OnSidelined(state, source);
}
```

延迟队列消费继续直接调用已授权的 `sidelinedRule.OnSidelined`，不得对拆分后的独立卡再次检查 `RaidAbilitiesEnabled`。

三张现有 RAID 规则分别声明实际用到的 flags：

```csharp
// EVA-080
internal override EvaAbilityKind RaidRequiredAbilities =>
    EvaAbilityKind.ActivateMain | EvaAbilityKind.OnSidelined;

// EVA-105
internal override EvaAbilityKind RaidRequiredAbilities =>
    EvaAbilityKind.Keyword | EvaAbilityKind.OnSidelined;

// UAPR EVA-079
internal override EvaAbilityKind RaidRequiredAbilities =>
    EvaAbilityKind.OnPlayed | EvaAbilityKind.Keyword |
    EvaAbilityKind.Bp | EvaAbilityKind.Impact |
    EvaAbilityKind.TriggerProtection | EvaAbilityKind.AttackEnd;
```

- [ ] **步骤 5：运行相关 EditMode 测试**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -TestFilter 'FYP.UA.MatchCore.Tests.RaidTests|FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests|FYP.UA.MatchCore.Tests.AttackResolutionTests'
```

预期：全部通过；普通登场能力关闭，RAID 登场及已授权延迟退场能力保持正常。

- [ ] **步骤 6：提交任务 2**

```powershell
git add 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs' 'Assets/Script/Network/Domain/Effects/EvaRules069To085.cs' 'Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs' 'Assets/Tests/EditMode/RaidTests.cs' 'Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs'
git commit -m 'fix: gate post-raid abilities by raid state'
```

---

### 任务 3：用两个现有 panel 实现 RAID 分步向导并移除白色候选

**文件：**
- 修改：`Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:1-690`
- 修改：`Assets/Script/Network/Presentation/UABattlePresenter.cs` 中调用 `ApplySnapshot` 的位置
- 修改：`Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs:88-170`
- 测试：`Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**接口：**
- 修改：`UAEffectSessionPresenter.ApplySnapshot(EffectSessionSnapshot, PlayerId, PlayerSnapshot snapshot = null)`。
- 消费任务 1 的 `RaidTriggerChoiceTokenCodec.TryDecode`。
- 现有 `IUAEffectOptionSelectionView` 与 `IUAEffectCardSelectionView` 接口保持不变。
- `UABattlePresenter` 把当前完整 `PlayerSnapshot` 传给效果展示器，供 RAID body/替换目标解析公开 Definition ID。

- [ ] **步骤 1：把旧 Option 路由测试改成所有 Option 均使用 multi effect panel**

将 `NonEva085OptionSessionKeepsLegacyCandidateUi` 改为：

```csharp
[Test]
public void EveryOptionSessionUsesOptionModalWithoutLegacyCandidates()
{
    GameObject owner = Track(new GameObject("other-option-presenter"));
    UAEffectSessionPresenter presenter =
        owner.AddComponent<UAEffectSessionPresenter>();
    GameObject sessionRoot = Track(new GameObject("session-root"));
    GameObject candidatesRoot = Track(new GameObject("candidates"));
    var optionView = new RecordingEffectOptionView();
    SetField(presenter, "sessionRoot", sessionRoot);
    SetField(presenter, "candidateRoot", candidatesRoot.transform);
    SetField(presenter, "optionSelectionView", optionView);
    EffectSessionSnapshot session = CreateOptionSession(
        "eva.105.when-sidelined.line",
        ("front-token", "front"), ("energy-token", "energy"));

    presenter.ApplySnapshot(session, new PlayerId(0));

    Assert.That(optionView.Request.Options.Select(item => item.Text),
        Is.EqualTo(new[] { "front", "energy" }));
    Assert.That(sessionRoot.activeSelf, Is.False);
    Assert.That(candidatesRoot.childCount, Is.Zero);
}
```

- [ ] **步骤 2：写 RAID 首屏与无 body 分支失败测试**

用真实 codec 构造候选：

```csharp
[Test]
public void RaidTriggerStartsWithThreeWayOptionAndHidesLegacyUi()
{
    PresenterFixture ui = CreateEffectPresenterFixture();
    EffectSessionSnapshot session = RaidSession(
        AddToHandToken(), SendToSidelineToken(),
        RaidStayToken("front-body", "DEF/BODY"));

    ui.Presenter.ApplySnapshot(session, new PlayerId(0),
        SnapshotWithFront("front-body", "DEF/BODY"));

    Assert.That(ui.OptionView.Request.Options.Select(x => x.Text),
        Is.EqualTo(new[] { "RAID", "加入手牌", "不发动触发，送入场外" }));
    Assert.That(ui.CardView.Request, Is.Null);
    Assert.That(ui.SessionRoot.activeSelf, Is.False);
    Assert.That(ui.CandidateRoot.childCount, Is.Zero);
}

[Test]
public void RaidTriggerWithoutEligibleBodyOmitsRaidOption()
{
    PresenterFixture ui = CreateEffectPresenterFixture();
    ui.Presenter.ApplySnapshot(
        RaidSession(AddToHandToken(), SendToSidelineToken()),
        new PlayerId(0), EmptyBoardSnapshot());

    Assert.That(ui.OptionView.Request.Options.Select(x => x.Text),
        Is.EqualTo(new[] { "加入手牌", "不发动触发，送入场外" }));
}
```

- [ ] **步骤 3：写完整向导四种分支和快照清理失败测试**

覆盖并断言只在最终步骤生成一条 `ResolveRaidTriggerCommand`：

```csharp
[TestCase(false, false, 0)] // 前线 body，直接提交
[TestCase(true, false, 0)]  // 能量线 body，留在能量线
[TestCase(true, true, 3)]   // 能量线 body，移到未满前线
[TestCase(true, true, 4)]   // 能量线 body，选替换目标后提交
public void RaidWizardSubmitsOnlyTheServerCandidateChosenByItsSteps(
    bool energyBody, bool move, int frontCount)
{
    PresenterFixture ui = CreateRaidWizardFixture(
        energyBody, frontCount);

    ui.OptionView.Choose("raid");
    Assert.That(ui.CardView.Request.Candidates.Select(x => x.Token),
        Is.EqualTo(new[] { "body" }));
    ui.CardView.Confirm("body");

    if (energyBody)
        ui.OptionView.Choose(move ? "move" : "stay");
    if (energyBody && move && frontCount == 4)
        ui.CardView.Confirm("replacement-2");

    Assert.That(ui.Commands, Has.Count.EqualTo(1));
    Assert.That(((ResolveRaidTriggerCommand)ui.Commands.Single())
        .CandidateToken, Is.EqualTo(ui.ExpectedFinalToken));
}
```

另测：同一会话快照重复应用不重开 panel；session ID 或候选指纹变化会关闭旧 panel 并回到新首屏；`ApplySnapshot(null, ...)` 与 `ResetForNewMatch()` 清空向导和回调。

- [ ] **步骤 4：运行 PlayMode 定向测试并确认失败**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -TestFilter 'UABattlePresenterTests.RaidTrigger|UABattlePresenterTests.RaidWizard|UABattlePresenterTests.EveryOptionSession'
```

预期：现有 RaidTrigger 测试仍走旧白色按钮；新增 Option 与分步向导测试失败。

- [ ] **步骤 5：实现通用正式 panel 路由**

将路由条件收敛为：

```csharp
private bool UsesRaidTriggerWizard() => currentSession != null &&
    currentSession.RuleId == EffectSessionKind.RaidTriggerChoice.ToString() &&
    optionSelectionView != null && cardSelectionView != null;

private bool UsesCardSelectionView() => currentSession != null &&
    !UsesAttackEndDialog() && !UsesRaidTriggerWizard() &&
    currentSession.ChoiceKind != EffectChoiceKind.Option &&
    cardSelectionView != null;

private bool UsesOptionSelectionView() => currentSession != null &&
    !UsesAttackEndDialog() && !UsesRaidTriggerWizard() &&
    currentSession.ChoiceKind == EffectChoiceKind.Option &&
    optionSelectionView != null;
```

`sessionRoot.SetActive` 与 `ReconcileCandidates` 对以上三种正式视图均返回空候选。`BuildOptionDisplayText` 对 EVA-085 保留专用文案，其余优先使用非空 `DisplayText`，再退回 `StepId`/`Token`，保证没有空白项。

在 `UAOptionSelectionModalUI.Show()` 加：

```csharp
gameObject.SetActive(true);
transform.SetAsLastSibling();
```

- [ ] **步骤 6：实现 RAID 本地向导状态机**

在 `UAEffectSessionPresenter` 保存：当前完整快照、向导 session 指纹、所选 body、所选移动方式和 presentation version。解析候选时只接受 codec 可解码且组合唯一的 token。

核心决策结构：

```csharp
private sealed class RaidCandidate
{
    internal string Token;
    internal RaidTriggerChoice Choice;
    internal string TargetId;
    internal string ReplacementId;
}

private void PresentRaidRoot(IReadOnlyList<RaidCandidate> candidates)
{
    var options = new List<UAEffectOptionSelectionItem>();
    if (candidates.Any(x => x.TargetId != null))
        options.Add(new("raid", "RAID"));
    options.Add(new("hand", "加入手牌"));
    options.Add(new("sideline", "不发动触发，送入场外"));
    OpenRaidOptions("选择 RAID Trigger 效果", options,
        ResolveRaidRootChoice);
}

private void ResolveRaidRootChoice(string choice)
{
    if (choice == "hand" || choice == "sideline")
    {
        SubmitUniqueRaidCandidate(choice == "hand"
            ? RaidTriggerChoice.AddToHand
            : RaidTriggerChoice.SendToSideline, null, null);
        return;
    }
    PresentUniqueRaidBodies();
}
```

`PresentUniqueRaidBodies` 按 `TargetId` 分组，从传入的 `PlayerSnapshot` 查找公开 Definition ID，并用 `UAEffectCardSelectionRequest` 打开 `selection panel`。选择前线 body 时提交 `PerformRaidStay`；同时存在 stay/move token 的 body 视为能量线 body，打开留线/移线 Option。选择移线时：没有 replacement 的唯一 token直接提交；有 replacement 时按 `ReplacementId` 从快照构建卡牌选择，最后提交精确 token。

每个 callback 捕获 session ID 与 presentation version；不匹配当前会话时直接返回。打开一种 panel 前关闭另一种。提交命令后设置 awaiting 状态并禁用当前 panel，直到快照推进。

`UABattlePresenter` 调用改为：

```csharp
effectSessionPresenter?.ApplySnapshot(
    snapshot.PendingEffectSession, localPlayer, snapshot);
```

- [ ] **步骤 7：运行 PlayMode 定向测试**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -TestFilter 'UABattlePresenterTests.RaidTrigger|UABattlePresenterTests.RaidWizard|UABattlePresenterTests.EveryOptionSession|UABattlePresenterTests.Eva085Option'
```

预期：全部通过；任何 Option/Card 正式视图期间 `sessionRoot` 与旧候选为空。

- [ ] **步骤 8：提交任务 3**

```powershell
git add 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'fix: present raid triggers through existing modals'
```

---

### 任务 4：完全重叠场上卡层并按查看者权限显示卡下列表

**文件：**
- 修改：`Assets/Script/Network/Presentation/UABattlePresenter.cs:18,440-590,880-960`
- 修改：`Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- 修改：`Assets/Script/Battle/UA/UACardSelectionModalUI.cs:300-390`
- 修改：`Assets/Script/Battle/UA/UACardSelectionOptionUI.cs:130-165`
- 测试：`Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**接口：**
- 产出：`UAUnderCardViewerItem(string definitionId, bool showCardBack)`。
- 产出：`UACardSelectionModalUI.OpenUnderCardViewer(string viewerKey, string title, IReadOnlyList<UAUnderCardViewerItem> items)`。
- 保留现有 `OpenDefinitionViewer` 给 Graveyard、Remove 等公开区域使用。

- [ ] **步骤 1：写 RAID body 与所有附属卡局部坐标相同的失败测试**

扩展现有快照渲染测试：

```csharp
[Test]
public void RaidBodyAndFaceDownAttachmentsFullyOverlapTopCard()
{
    UABattlePresenter presenter = CreatePresenterWithCardPrefab();
    presenter.ApplySnapshot(SnapshotWithRaidAndAttachments(
        bodyId: "body", topId: "raid",
        attachmentIds: new[] { "under-a", "under-b" }));

    Transform top = FindVisual("raid").transform;
    Vector3[] positions = top.Find("RaidLayers").Cast<Transform>()
        .Concat(top.Find("Attachments").Cast<Transform>())
        .Select(x => x.localPosition).ToArray();
    Assert.That(positions, Is.All.EqualTo(Vector3.zero));
}
```

- [ ] **步骤 2：写本方看正面、对方看卡背且无详情的失败测试**

```csharp
[Test]
public void UnderCardViewerShowsAttachmentFrontOnlyToController()
{
    UACardSelectionModalUI modal = CreateSelectionModal();
    UABattlePresenter local = CreatePresenter(modal, localSeat: 0);
    local.ApplySnapshot(SnapshotWithOwnedHiddenAttachment("DEF/REI"));
    OpenUnderCards(local);
    Assert.That(VisibleOptionUsesCardArt("DEF/REI"), Is.True);

    UABattlePresenter opponent = CreatePresenter(modal, localSeat: 1);
    opponent.ApplySnapshot(SnapshotWithOpponentHiddenAttachment());
    OpenUnderCards(opponent);
    UACardSelectionOptionUI back = FindUnderCardBackOption();
    Assert.That(GetField<Image>(back, "cardImage").sprite,
        Is.EqualTo(GetField<Sprite>(back, "unresolvedCardBack")));
    Assert.That(GetField<UACardTemplate>(back, "viewCardData"), Is.Null,
        "卡背项不得持有可被悬停详情读取的正面数据。");
}
```

同一测试明确断言 RAID body 对两名查看者都使用正面卡图，且卡下列表项数量等于 body 数加附属卡数。

- [ ] **步骤 3：运行 PlayMode 定向测试并确认失败**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -TestFilter 'UABattlePresenterTests.RaidBodyAndFaceDownAttachments|UABattlePresenterTests.UnderCardViewer'
```

预期：叠层仍有 `-20/-40` 偏移；对方隐藏附属卡没有列表项或本方/对方显示权限不符合断言。

- [ ] **步骤 4：移除所有场上卡下偏移**

删除 `UnderCardOffset`。保留现有层对象创建、身份绑定、父子关系和禁用交互逻辑，只把 `ReconcileLayers` 中计算错层坐标的语句替换为：

```csharp
layerVisual.transform.localPosition = Vector3.zero;
```

`depth` 可继续用于保持现有方法签名与调用范围最小，但不得再影响任何层的坐标。

- [ ] **步骤 5：实现权限明确的只读卡下列表**

在 UI contract 增加：

```csharp
public sealed class UAUnderCardViewerItem
{
    public UAUnderCardViewerItem(string definitionId, bool showCardBack)
    {
        DefinitionId = definitionId;
        ShowCardBack = showCardBack;
    }

    public string DefinitionId { get; }
    public bool ShowCardBack { get; }
}
```

`UABattlePresenter` 构建列表时：排除顶层 RAID 卡；其余 `RaidLayers` 添加 `showCardBack: false`；每个 `FaceDownAttachments` 都添加一项，并以 `string.IsNullOrWhiteSpace(layer.DefinitionId)` 决定是否显示卡背。不要过滤 Definition ID 为空的背面项。

`UACardSelectionModalUI.OpenUnderCardViewer` 逐项调用：

```csharp
option.InitAuthoritative(card, item.DefinitionId, null, this,
    item.ShowCardBack);
option.GetComponent<Button>().interactable = false;
```

`UACardSelectionOptionUI.InitAuthoritative` 必须避免背面详情泄露：

```csharp
viewCardData = showCardBack ? null : cardData;
```

并保持 `cardImage.sprite = unresolvedCardBack`；只有 `!showCardBack && cardData != null` 时绑定正面图片。

- [ ] **步骤 6：运行叠放、卡下查看与快照隐私测试**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -TestFilter 'UABattlePresenterTests.RaidBodyAndFaceDownAttachments|UABattlePresenterTests.UnderCardViewer'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -TestFilter 'FYP.UA.MatchCore.Tests.PlayerSnapshotPrivacyTests|FYP.UA.MatchCore.Tests.SnapshotPrivacyScannerTests'
```

预期：全部通过；对方快照不泄露附属卡 Definition ID，UI 仍为每个隐藏附件渲染一张卡背。

- [ ] **步骤 7：提交任务 4**

```powershell
git add 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'fix: overlap raid layers and preserve under-card privacy'
```

---

### 任务 5：完整回归与工作区保护检查

**文件：**
- 不新增产品文件。
- 如完整回归暴露本次改动导致的失败，只修改前四项任务已经列出的文件及其对应测试。

**接口：**
- 消费前四项任务的最终实现。
- 产出：完整 EditMode/PlayMode 测试证据与干净的任务范围 diff。

- [ ] **步骤 1：运行所有 EditMode 测试**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

预期：进程退出码为 0，失败数为 0。

- [ ] **步骤 2：运行所有 PlayMode 测试**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode
```

预期：进程退出码为 0，失败数为 0。

- [ ] **步骤 3：检查 diff、空白错误和用户文件保护**

```powershell
git diff --check
git status --short
git diff -- 'Assets/Resources/UA-Cards/ua_cards_cloud.json' 'Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset'
```

预期：`git diff --check` 无输出；两项用户文件仍保持任务开始前的用户修改，未被本计划提交；其余未提交修改只可能是测试运行生成且已确认无须提交的产物。

- [ ] **步骤 4：检查提交与最终范围**

```powershell
git log --oneline -5
git diff --stat HEAD~4..HEAD
```

预期：能看到任务 1–4 的四个独立提交；范围只包含本计划列出的代码、测试与计划/规格文档。

- [ ] **步骤 5：若回归修复产生必要改动，单独提交**

仅当步骤 1 或 2 暴露由本任务导致的回归时执行：

```powershell
git add 'Assets/Script/Network/Domain/Commands/RaidTriggerChoiceTokenCodec.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs' 'Assets/Script/Network/Domain/Effects/EvaRules069To085.cs' 'Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs' 'Assets/Tests/EditMode/RaidTests.cs' 'Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'test: complete raid interaction regression coverage'
```

预期：提交不包含两项受保护的用户文件。
