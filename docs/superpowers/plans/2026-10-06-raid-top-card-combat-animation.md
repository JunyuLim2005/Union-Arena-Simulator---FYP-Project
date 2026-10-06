# Raid 顶层卡战斗动画修复实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Raid 状态角色进行攻击或进入格挡演出时，动画代理始终显示最上方 Raid 卡，而不是下方 Body 卡。

**Architecture:** 保留权威攻击 cue、InstanceId、Raid Stack 和战斗结算不变，只修正 `UACombatAnimationController` 从卡牌视觉树选择代理图像的优先级。控制器先选择根卡直接子级中当前启用的 `Front/Image/Back/CardBack`，仅在不存在时沿用现有后代 Graphic fallback。

**Tech Stack:** Unity 6000.3.9f1、C#、UGUI、NUnit PlayMode、PowerShell、Windows Player build verifier。

## Global Constraints

- 不修改 `PendingAttack`、Raid Stack、伤害、阻挡、Trigger、网络命令或快照结构。
- 未阻挡攻击与完整格挡演出都必须使用最上方 Raid 卡图。
- 普通卡、牌库卡背、生命卡以及缺失直接正反面节点的现有 fallback 必须保持可用。
- 严格 TDD：生产代码修改前，旧实现必须因选择 Body Sprite 而出现有效 RED。
- 不暂存或提交 `.superpowers/sdd/**`、`TestResults-PlayMode.xml`、`Assets/AddressableAssetsData/link.xml`、`Assets/AddressableAssetsData/link.xml.meta`。
- 部署不得修改 `D:\FYP\Cards` 或创建/修改 `D:\FYP\FYP.zip`。

---

### Task 1：让战斗代理优先使用 Raid 顶层卡面

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: `UACombatAnimationController.Prepare(IEnumerable<UACombatAnimationCue>, Func<string, GameObject>)` 与 Presenter 生成的直接子级 `Front/Image/Back/CardBack`。
- Produces: `ResolveSourceGraphic(GameObject visual) : Graphic`，供 `CreateProxy` 选择顶层卡面并保留旧 fallback。

- [ ] **Step 1：添加 Raid Attack/Block 的失败测试**

在 `UACombatAnimationTests` 添加参数化测试。测试视觉必须先创建 `RaidLayers/body`，再创建根卡直接子级 `Front`，并给两者不同 Sprite，以重现旧深度遍历先取 Body 的问题：

```csharp
[TestCase(UACombatAnimationCueType.Attack)]
[TestCase(UACombatAnimationCueType.Block)]
public void RaidCombatProxyUsesTopCardFace(
    UACombatAnimationCueType cueType)
{
    GameObject canvas = new GameObject("raid-proxy-canvas",
        typeof(RectTransform), typeof(Canvas));
    GameObject owner = new GameObject("raid-proxy-controller",
        typeof(RectTransform));
    GameObject attacker = new GameObject("raid-attacker",
        typeof(RectTransform));
    GameObject blocker = new GameObject("blocker",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    Texture2D texture = new Texture2D(4, 2);
    Sprite bodySprite = Sprite.Create(texture,
        new Rect(0, 0, 2, 2), Vector2.zero);
    Sprite raidSprite = Sprite.Create(texture,
        new Rect(2, 0, 2, 2), Vector2.zero);
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        attacker.transform.SetParent(canvas.transform, false);
        blocker.transform.SetParent(canvas.transform, false);
        Transform layers = new GameObject("RaidLayers",
            typeof(RectTransform)).transform;
        layers.SetParent(attacker.transform, false);
        Image body = new GameObject("body", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        body.transform.SetParent(layers, false);
        body.sprite = bodySprite;
        Image front = new GameObject("Front", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        front.transform.SetParent(attacker.transform, false);
        front.sprite = raidSprite;
        blocker.GetComponent<Image>().sprite = bodySprite;

        var controller = owner.AddComponent<UACombatAnimationController>();
        string[] keys = cueType == UACombatAnimationCueType.Block
            ? new[] { "instance:raid", "instance:blocker" }
            : new[] { "instance:raid" };
        var cue = new UACombatAnimationCue(cueType,
            new PlayerId(0), new PlayerId(1), keys);
        UACombatPreparedSequence prepared = controller.Prepare(
            new[] { cue }, key => key == "instance:raid"
                ? attacker : blocker);

        Image proxy = prepared.Cues.Single().Proxies
            .Single(item => item.Key == "instance:raid").Image;
        Assert.That(proxy.sprite, Is.SameAs(raidSprite));
        Assert.That(proxy.sprite, Is.Not.SameAs(bodySprite));
    }
    finally
    {
        Object.DestroyImmediate(owner);
        Object.DestroyImmediate(canvas);
        Object.DestroyImmediate(bodySprite);
        Object.DestroyImmediate(raidSprite);
        Object.DestroyImmediate(texture);
    }
}
```

- [ ] **Step 2：运行聚焦测试并确认有效 RED**

以 Unity 6000.3.9f1 batchmode 运行：

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath (Resolve-Path '.').Path `
  -runTests -testPlatform PlayMode `
  -assemblyNames FYP.UA.Networking.Tests `
  -testFilter 'FYP.UA.Networking.Tests.UACombatAnimationTests.RaidCombatProxyUsesTopCardFace' `
  -testResults 'Logs\RaidTopCard-Red.xml' `
  -logFile 'Logs\RaidTopCard-Red.log'
```

Expected: 两个 case 都失败；实际 Sprite 为 `bodySprite` 而不是 `raidSprite`。若因 Unity Licensing Client 无法读取用户配置而失败，使用 Windows PowerShell `-NoProfile -ExecutionPolicy Bypass` 在沙箱外重跑；许可证错误不算 RED。

- [ ] **Step 3：实现最小根卡面优先选择**

在 `UACombatAnimationController` 新增：

```csharp
private static Graphic ResolveSourceGraphic(GameObject visual)
{
    foreach (string name in new[] { "Front", "Image", "Back", "CardBack" })
    {
        Transform face = visual.transform.Find(name);
        Graphic graphic = face == null ? null : face.GetComponent<Graphic>();
        if (graphic != null && graphic.gameObject.activeInHierarchy)
            return graphic;
    }

    return visual.GetComponentsInChildren<Graphic>(true)
        .Where(graphic => graphic != null &&
            graphic.gameObject.activeInHierarchy)
        .OrderByDescending(graphic =>
            graphic is Image image && image.sprite != null)
        .FirstOrDefault();
}
```

将 `CreateProxy` 当前的后代 Graphic 查询替换为：

```csharp
Graphic sourceGraphic = ResolveSourceGraphic(visual);
```

不得修改 cue、Raid Snapshot、动画时长或 PlayAttack/PlayBlock coroutine。

- [ ] **Step 4：运行聚焦 GREEN 与现有代理 fallback 测试**

运行新增两个 case，以及 `PreparedAttackCreatesThenRemovesVisualProxy`、`MissingAttackVisualStillShowsFallbackAnimation`、Draw 卡背相关测试。

Expected: 新增 Raid Attack/Block 测试均通过；普通根 Image 和缺失视觉 fallback 仍通过。

- [ ] **Step 5：运行完整 Networking PlayMode 回归**

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' `
  -NoProfile -ExecutionPolicy Bypass `
  -File '.\Tools\RunUnityTests.ps1' `
  -Platform PlayMode `
  -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 当前 505 项加两个参数化 case，共 507/507 passed，0 failed。复制本轮 XML 到 ignored 证据目录后，将根 `TestResults-PlayMode.xml` 恢复到 HEAD。

- [ ] **Step 6：验证 MatchCore 并提交**

```powershell
dotnet restore '.\FYP.UA.MatchCore.csproj' --ignore-failed-sources
dotnet build '.\FYP.UA.MatchCore.csproj' --no-restore
git diff --check -- `
  'Assets/Script/Network/Presentation/UACombatAnimationController.cs' `
  'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git add -- `
  'Assets/Script/Network/Presentation/UACombatAnimationController.cs' `
  'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git commit -m "fix: animate raid attacks with top card"
```

Expected: MatchCore 0 warnings/0 errors；提交只包含上述两个文件。

### Task 2：最终构建、保护性部署与人工验收

**Files:**
- Verify: `FYP.UA.MatchCore.csproj`
- Verify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Generate: `Build/CardContentVerification/Windows/`
- Deploy: `D:\FYP`（保护 `D:\FYP\Cards` 与不存在的 `D:\FYP\FYP.zip`）

**Interfaces:**
- Consumes: Task 1 的已复核提交。
- Produces: 当前 HEAD 的 Windows Player、可恢复备份、逐文件哈希证据和已启动的 `D:\FYP\FYP.exe`。

- [ ] **Step 1：生成并审计当前 HEAD 的干净 Windows Player**

先解析并确认清理目标严格位于仓库 `Build\CardContentVerification\Windows`，再等待式运行：

```powershell
$project = (Resolve-Path '.').Path
$log = Join-Path $project ('Logs\WindowsBuild-RaidTop-' +
    [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '.log')
$arguments = @('-batchmode','-nographics','-projectPath',$project,
    '-executeMethod',
    'FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows',
    '-quit','-logFile',$log)
$process = Start-Process `
    -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' `
    -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
```

Expected: Unity exit 0；本轮 audit 为 `Succeeded`、0 errors、`ForbiddenEntries=[]`；EXE 和 audit 时间均晚于本轮开始。

- [ ] **Step 2：保护 Cards/zip 并部署**

记录 `D:\FYP\Cards` 文件数、总字节数、`active-version.json` SHA-256，以及 `D:\FYP\FYP.zip` 不存在。仅在核对进程路径等于 `D:\FYP\FYP.exe` 后关闭旧 Player，创建新时间戳备份，只替换八个 Player roots。对 original→backup 与 staging→deployed 逐文件计算 SHA-256。

Expected: 两组文件数一致且 0 mismatches；Cards 三项指纹前后完全一致；`FYP.zip` 仍不存在。

- [ ] **Step 3：启动 Player 并复核**

```powershell
$player = Start-Process -FilePath 'D:\FYP\FYP.exe' `
  -WorkingDirectory 'D:\FYP' -PassThru
```

等待 3 秒后确认 PID、实际路径、`HasExited=false`，再比较 deployed 文件与 staging manifest，预期 0 mismatches。清理本轮生成但 HEAD 不存在的 `link.xml` 两项，保持 index clean 和所有既有 `.superpowers/sdd/**` dirty 文件不变。

- [ ] **Step 4：人工验收**

进入对局，让带 Body 的 Raid 角色分别完成一次未阻挡攻击和一次被阻挡攻击。两次移动代理均应显示最上方 Raid 卡；Body 只留在场上叠层，不参与移动。确认攻击、格挡、伤害与 Panel 顺序和此前一致。
