# 完整格挡动画实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将现有不到 1 秒且可能被跳过的 Block 演出扩展为约 3 秒的完整格挡动画，并保证 fallback 与完成回调同样等待动画结束。

**Architecture:** 复用 `UACombatAnimationPlanner` 已产生的 Block cue、现有视觉代理和 sequence completion 机制。只在 `UACombatAnimationController` 内分段实现 `PlayBlock`，并允许缺少视觉代理的 Block cue 进入队列；不修改领域状态、网络命令或战斗规则。

**Tech Stack:** Unity 6、C#、IEnumerator coroutine、Unity Test Framework、NUnit。

## Global Constraints

- 不改变现有战斗逻辑顺序。
- 只在防守方实际声明阻挡后播放完整格挡动画。
- 防守方选择“不阻挡”时继续使用现有 Attack 与 LifeDamage 演出。
- 不修改阻挡合法性、BP 比较、Sideline、Trigger、生命伤害或判胜规则。
- 所有新增设计、进度与完成报告使用中文。
- 完整视觉与 fallback 的格挡演出都须持续约 3 秒。

---

## 文件结构

- 修改 `Assets/Tests/PlayMode/UACombatAnimationTests.cs`：添加完整视觉与缺失视觉两条时间/回调回归测试。
- 修改 `Assets/Script/Network/Presentation/UACombatAnimationController.cs`：保留缺失视觉的 Block cue，并扩展 `PlayBlock` 五阶段演出。

### Task 1：以 TDD 实现完整格挡与 fallback 行为

**Files:**
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs:624`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: `UACombatAnimationController.Prepare` 与 `Enqueue`。
- Produces: 两条 PlayMode 回归测试，分别约束完整代理路径与零代理 fallback 的 3 秒时长、可见标签及完成回调顺序。

- [ ] **Step 1：添加完整视觉代理的失败测试**

```csharp
[UnityTest]
public IEnumerator FullBlockAnimationLastsAboutThreeSecondsAndDefersCompletion()
{
    GameObject canvas = new GameObject("canvas", typeof(RectTransform),
        typeof(Canvas));
    GameObject owner = new GameObject("controller", typeof(RectTransform));
    GameObject attacker = new GameObject("attacker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    GameObject blocker = new GameObject("blocker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        attacker.transform.SetParent(canvas.transform, false);
        blocker.transform.SetParent(canvas.transform, false);
        ((RectTransform)attacker.transform).anchoredPosition =
            new Vector2(-180f, -120f);
        ((RectTransform)blocker.transform).anchoredPosition =
            new Vector2(180f, 120f);
        UACombatAnimationController controller =
            owner.AddComponent<UACombatAnimationController>();
        controller.Configure(0, null, null);
        var visuals = new Dictionary<string, GameObject>
        {
            ["instance:attacker"] = attacker,
            ["instance:blocker"] = blocker
        };
        var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
            new PlayerId(0), new PlayerId(1),
            new[] { "instance:attacker", "instance:blocker" },
            "instance:blocker");
        bool completed = false;
        float startedAt = Time.realtimeSinceStartup;

        controller.Enqueue(controller.Prepare(new[] { cue }, key =>
            visuals.TryGetValue(key, out GameObject visual) ? visual : null),
            () => completed = true);
        yield return new WaitForSecondsRealtime(1f);

        Assert.That(completed, Is.False,
            "Block resolution must remain deferred during the animation.");
        float timeout = startedAt + 5f;
        while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
            yield return null;
        float elapsed = Time.realtimeSinceStartup - startedAt;

        Assert.That(controller.IsPlaying, Is.False);
        Assert.That(completed, Is.True);
        Assert.That(elapsed, Is.InRange(2.8f, 4.0f));
        Assert.That(controller.LiveProxyCount, Is.Zero);
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(blocker);
        UnityEngine.Object.DestroyImmediate(attacker);
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}
```

- [ ] **Step 2：添加缺失视觉代理的失败测试**

```csharp
[UnityTest]
public IEnumerator MissingBlockVisualStillShowsThreeSecondFallback()
{
    GameObject canvas = new GameObject("canvas", typeof(RectTransform),
        typeof(Canvas));
    GameObject owner = new GameObject("controller", typeof(RectTransform));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        UACombatAnimationController controller =
            owner.AddComponent<UACombatAnimationController>();
        var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
            new PlayerId(0), new PlayerId(1),
            new[] { "instance:missing-attacker", "instance:missing-blocker" });
        bool completed = false;

        UACombatPreparedSequence prepared = controller.Prepare(
            new[] { cue }, _ => null);

        Assert.That(prepared, Is.Not.Null,
            "Block cue must survive missing card visuals.");
        float startedAt = Time.realtimeSinceStartup;
        controller.Enqueue(prepared, () => completed = true);
        yield return null;
        TextMeshProUGUI label = canvas
            .GetComponentsInChildren<TextMeshProUGUI>(true)
            .FirstOrDefault(item => item.text == "BLOCK!");
        Assert.That(label, Is.Not.Null,
            "Fallback block animation must be visibly labelled.");
        Assert.That(completed, Is.False);

        float timeout = startedAt + 5f;
        while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
            yield return null;
        float elapsed = Time.realtimeSinceStartup - startedAt;

        Assert.That(controller.IsPlaying, Is.False);
        Assert.That(completed, Is.True);
        Assert.That(elapsed, Is.InRange(2.8f, 4.0f));
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}
```

- [ ] **Step 3：运行 PlayMode 测试并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 完整动画测试因现有格挡演出不足 2.8 秒而失败；fallback 测试因 `prepared` 为 `null` 而失败。失败原因必须是功能缺失而非编译错误。

#### GREEN 阶段：实现约 3 秒的完整格挡动画

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs:282`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs:342`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs:502`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Task 1 的两条失败测试，以及现有 Block cue、视觉代理、`Flash`、`Popup`、`Animate` 与 sequence completion。
- Produces: `PlayBlock` 的五阶段约 3 秒演出，以及缺少任意视觉代理时的可见 3 秒 fallback。

- [ ] **Step 1：以五个常量替换现有短格挡时长**

```csharp
private const float BlockChargeDuration = 0.7f;
private const float BlockInterceptDuration = 0.7f;
private const float BlockImpactDuration = 0.7f;
private const float BlockResultDuration = 0.6f;
private const float BlockReturnDuration = 0.3f;
private const float BlockTotalDuration = BlockChargeDuration +
    BlockInterceptDuration + BlockImpactDuration + BlockResultDuration +
    BlockReturnDuration;
```

- [ ] **Step 2：让缺失视觉的 Block cue 保留在 prepared sequence 中**

```csharp
if (proxies.Count > 0 ||
    cue.Type == UACombatAnimationCueType.Attack ||
    cue.Type == UACombatAnimationCueType.Block ||
    cue.Type == UACombatAnimationCueType.LifeDamage)
{
    prepared.Add(new UACombatPreparedCue(cue, proxies));
}
```

- [ ] **Step 3：以完整五阶段 coroutine 替换 `PlayBlock`**

```csharp
private IEnumerator PlayBlock(UACombatPreparedCue prepared)
{
    var shieldColor = new Color(0.24f, 0.78f, 1f, 1f);
    if (prepared.Proxies.Count < 2)
    {
        Vector2 fallbackPosition = Vector2.zero;
        StartCoroutine(Flash(fallbackPosition, shieldColor));
        StartCoroutine(Popup("BLOCK!", fallbackPosition, shieldColor,
            BlockTotalDuration));
        yield return Animate(BlockTotalDuration, _ => { });
        yield break;
    }

    UACombatVisualProxy attacker = prepared.Proxies[0];
    UACombatVisualProxy blocker = prepared.Proxies[1];
    attacker.Rect.gameObject.SetActive(true);
    blocker.Rect.gameObject.SetActive(true);
    Vector2 attackerStart = attacker.Rect.anchoredPosition;
    Vector2 blockerStart = blocker.Rect.anchoredPosition;
    Vector3 attackerScale = attacker.Rect.localScale;
    Vector3 blockerScale = blocker.Rect.localScale;
    Color attackerColor = attacker.Image.color;
    Vector2 midpoint = (attackerStart + blockerStart) * 0.5f;
    Vector2 attackerReady = Vector2.Lerp(attackerStart, midpoint, 0.62f);
    Vector2 attackerHit = Vector2.Lerp(midpoint, attackerStart, 0.08f);
    Vector2 blockerHit = Vector2.Lerp(midpoint, blockerStart, 0.08f);

    yield return Animate(BlockChargeDuration, t =>
    {
        float eased = EaseOut(t);
        attacker.Rect.anchoredPosition = Vector2.LerpUnclamped(
            attackerStart, attackerReady, eased);
        attacker.Rect.localScale = attackerScale *
            (1f + Mathf.Sin(t * Mathf.PI) * 0.08f);
        attacker.Image.color = Color.Lerp(attackerColor, Color.white,
            Mathf.Sin(t * Mathf.PI) * 0.35f);
    });

    yield return Animate(BlockInterceptDuration, t =>
    {
        float eased = EaseOut(t);
        attacker.Rect.anchoredPosition = Vector2.LerpUnclamped(
            attackerReady, attackerHit, eased);
        blocker.Rect.anchoredPosition = Vector2.LerpUnclamped(
            blockerStart, blockerHit, eased);
        blocker.Rect.localScale = blockerScale *
            (1f + Mathf.Sin(t * Mathf.PI) * 0.1f);
    });

    StartCoroutine(Flash(midpoint, shieldColor));
    StartCoroutine(Popup("BLOCK!", midpoint, shieldColor,
        BlockImpactDuration + BlockResultDuration));
    yield return Animate(BlockImpactDuration, t =>
    {
        float shake = Mathf.Sin(t * Mathf.PI * 12f) * (1f - t) * 10f;
        attacker.Rect.anchoredPosition = attackerHit + Vector2.right * shake;
        blocker.Rect.anchoredPosition = blockerHit - Vector2.right * shake;
        float punch = 1f + Mathf.Sin(t * Mathf.PI) * 0.1f;
        attacker.Rect.localScale = attackerScale * punch;
        blocker.Rect.localScale = blockerScale * punch;
    });

    UACombatVisualProxy defeated = prepared.Proxies.FirstOrDefault(proxy =>
        string.Equals(proxy.Key, prepared.Cue.DefeatedKey,
            StringComparison.Ordinal));
    if (defeated != null)
    {
        Vector2 defeatedStart = defeated.Rect.anchoredPosition;
        float horizontal = defeatedStart.x >= midpoint.x ? 1f : -1f;
        Vector2 exit = defeatedStart + new Vector2(horizontal * 220f, 70f);
        yield return Animate(BlockResultDuration, t =>
        {
            float eased = EaseOut(t);
            defeated.Rect.anchoredPosition = Vector2.LerpUnclamped(
                defeatedStart, exit, eased);
            defeated.Rect.localRotation = Quaternion.Euler(
                0f, 0f, horizontal * -28f * eased);
            defeated.Group.alpha = 1f - t;
        });
    }
    else
    {
        yield return Animate(BlockResultDuration, t =>
        {
            float recoil = Mathf.Sin(t * Mathf.PI) * 24f;
            attacker.Rect.anchoredPosition = Vector2.MoveTowards(
                attackerHit, attackerStart, recoil);
            blocker.Rect.anchoredPosition = Vector2.MoveTowards(
                blockerHit, blockerStart, recoil);
        });
    }

    Vector2 attackerReturn = attacker.Rect.anchoredPosition;
    Vector2 blockerReturn = blocker.Rect.anchoredPosition;
    yield return Animate(BlockReturnDuration, t =>
    {
        float eased = EaseOut(t);
        attacker.Rect.anchoredPosition = Vector2.LerpUnclamped(
            attackerReturn, attackerStart, eased);
        if (defeated != blocker)
        {
            blocker.Rect.anchoredPosition = Vector2.LerpUnclamped(
                blockerReturn, blockerStart, eased);
        }
        attacker.Rect.localScale = Vector3.LerpUnclamped(
            attacker.Rect.localScale, attackerScale, t);
        blocker.Rect.localScale = Vector3.LerpUnclamped(
            blocker.Rect.localScale, blockerScale, t);
    });
    attacker.Rect.gameObject.SetActive(false);
    blocker.Rect.gameObject.SetActive(false);
}
```

- [ ] **Step 4：运行 PlayMode 测试并确认 GREEN**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 新增两条测试通过，完整 `FYP.UA.Networking.Tests` PlayMode 测试集 0 failed。

- [ ] **Step 5：检查 diff 并只提交实现文件**

```powershell
git diff --check
git diff -- Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs
git add -- Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs
git commit -m "feat: add full block animation"
```

Expected: 提交不包含过程报告、测试结果 XML 或 `link.xml`。

### Task 2：完整验证、构建、部署与人工验收

**Files:**
- Verify: `FYP.UA.MatchCore.csproj`
- Verify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Generate: `Build/CardContentVerification/Windows/`
- Deploy: `D:\FYP`（保护 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`）

**Interfaces:**
- Consumes: Task 2 的提交与现有 Windows Player verifier。
- Produces: 通过测试与审计的 Windows Player，以及可由用户直接测试的 `D:\FYP\FYP.exe`。

- [ ] **Step 1：验证 MatchCore 编译**

```powershell
dotnet restore '.\FYP.UA.MatchCore.csproj' --ignore-failed-sources
dotnet build '.\FYP.UA.MatchCore.csproj' --no-restore
```

Expected: 0 warnings、0 errors。

- [ ] **Step 2：重新运行完整 Networking PlayMode 测试**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 0 failed；记录 passed 数量，并恢复测试生成的 `TestResults-PlayMode.xml`。

- [ ] **Step 3：生成并审计干净 Windows Player**

精确清除 `Build\CardContentVerification\Windows` 生成目录，再以 Unity 6000.3.9f1 等待式运行：

```powershell
$project = (Resolve-Path '.').Path
$log = Join-Path $project ('Logs\WindowsBuild-' +
    [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '.log')
$arguments = @('-batchmode','-nographics','-projectPath',$project,
    '-executeMethod',
    'FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows',
    '-quit','-logFile',$log)
$process = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
```

Expected: Unity exit code 0；新 EXE 与审计报告时间戳属于本轮；审计 `BuildResult` 为 `Succeeded` 且 `ForbiddenEntries` 为空。

- [ ] **Step 4：保护卡图资料并部署**

确认 `D:\FYP\FYP.exe` 未运行，记录 `D:\FYP\Cards` 文件数、总字节数与 `active-version.json` SHA-256；创建时间戳备份目录，只替换 Player 程序项，并在部署后重新核对三项 Cards 指标完全一致。

Expected: 新 Player 与 staging 逐文件 SHA-256 一致；`D:\FYP\Cards` 与 `D:\FYP\FYP.zip` 未改变；旧 Player 可从时间戳备份恢复。

- [ ] **Step 5：启动 Player 进行人工验收**

```powershell
Start-Process -FilePath 'D:\FYP\FYP.exe' -WorkingDirectory 'D:\FYP'
```

人工验收顺序：攻击方选择战斗 → 防守方选择阻挡 → 攻击卡冲锋 → 防守卡拦截 → 盾光与 `BLOCK!` → 败者飞出或双方返回 → 动画结束后继续现有 Trigger/伤害/攻击结束流程。

Expected: 演出约 3 秒且肉眼清晰；后续 Panel 或结算不提前；不阻挡路径保持原样。
