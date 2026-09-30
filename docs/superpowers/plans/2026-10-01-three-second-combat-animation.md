# 三秒战斗动画实施计划

> **供代理执行：** 必须使用 `superpowers:subagent-driven-development`（推荐）或 `superpowers:executing-plans`，逐项执行本计划。步骤使用复选框（`- [ ]`）跟踪。

**目标：** 将单张未阻挡 Life 伤害的 `Attack → LifeDamage` 主序列从约 0.74 秒延长到约 3.0 秒，使演出可以被肉眼清楚观察。

**架构：** 保留既有 planner、cue、视觉代理、coroutine 与 Trigger Panel 完成回调，只修改 `UACombatAnimationController` 内三个既有时长常量。用真实 PlayMode coroutine 测试测量整段 `Attack → LifeDamage` 的墙钟时间，先证明旧值过短，再证明新值落在约 3 秒范围内。

**技术栈：** Unity 6、C#、UGUI、Unity coroutine、Unity Test Framework。

## 全局约束

- 不修改 MatchCore 战斗逻辑、命令、快照、DTO 或网络时序。
- 可见顺序保持为：防守方选择不阻挡 → `Attack` → `LifeDamage` → Trigger Panel。
- 时长固定为：`AttackDuration = 1.2f`、`LifeFlipDuration = 0.6f`、`LifeMoveDuration = 1.2f`。
- 不增加新依赖、配置项、Animator Controller 或新抽象。
- 不修改阻挡动画时长。
- 不暂存或覆盖 `.plastic/plastic.changes`、`.plastic/plastic.wktree`、`.superpowers/sdd/progress.md`。

---

### Task 1（任务 1）：锁定并延长未阻挡伤害主序列

**文件：**
- 修改：`Assets/Script/Network/Presentation/UACombatAnimationController.cs:269-273`
- 测试：`Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**接口：**
- 输入：包含一个 `Attack` cue 和一个 `LifeDamage` cue 的 `UACombatPreparedSequence`。
- 输出：`UACombatAnimationController.Enqueue(...)` 按原有顺序播放，两段主序列合计约 3 秒；`IsPlaying` 在结束后变为 `false`。

- [ ] **步骤 1：写入失败的真实时长测试**

在 `UACombatAnimationTests` 的 coroutine 测试区新增：

```csharp
[UnityTest]
public IEnumerator UnblockedAttackAndLifeDamageLastAboutThreeSeconds()
{
    GameObject canvas = new GameObject("canvas", typeof(RectTransform),
        typeof(Canvas));
    GameObject owner = new GameObject("controller", typeof(RectTransform));
    GameObject attacker = new GameObject("attacker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    GameObject life = new GameObject("life", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        attacker.transform.SetParent(canvas.transform, false);
        life.transform.SetParent(canvas.transform, false);
        UACombatAnimationController controller =
            owner.AddComponent<UACombatAnimationController>();
        controller.Configure(0, null, null);
        var visuals = new Dictionary<string, GameObject>
        {
            ["instance:attacker"] = attacker,
            ["back:life"] = life
        };
        var cues = new[]
        {
            new UACombatAnimationCue(UACombatAnimationCueType.Attack,
                new PlayerId(0), new PlayerId(1),
                new[] { "instance:attacker" }),
            new UACombatAnimationCue(UACombatAnimationCueType.LifeDamage,
                new PlayerId(0), new PlayerId(1),
                new[] { "back:life" })
        };
        UACombatPreparedSequence prepared = controller.Prepare(cues,
            key => visuals.TryGetValue(key, out GameObject visual)
                ? visual
                : null);

        float startedAt = Time.realtimeSinceStartup;
        controller.Enqueue(prepared);
        float timeout = startedAt + 5f;
        while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
            yield return null;
        float elapsed = Time.realtimeSinceStartup - startedAt;

        Assert.That(controller.IsPlaying, Is.False,
            "Combat animation did not finish within five seconds.");
        Assert.That(elapsed, Is.InRange(2.8f, 4.0f));
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(life);
        UnityEngine.Object.DestroyImmediate(attacker);
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}
```

- [ ] **步骤 2：运行 PlayMode assembly 并确认 RED**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：新增测试失败，实际时长约 0.74 秒，低于 `2.8f` 下限；失败原因必须是时长断言，而不是编译错误或空代理。

- [ ] **步骤 3：实施最小常量调整**

将 Controller 中三个常量改为：

```csharp
private const float AttackDuration = 1.2f;
private const float LifeFlipDuration = 0.6f;
private const float LifeMoveDuration = 1.2f;
```

保持 `BlockMoveDuration`、`BlockExitDuration` 和所有 coroutine 顺序不变。

- [ ] **步骤 4：重新运行 PlayMode assembly 并确认 GREEN**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：新增约 3 秒时长测试通过，完整 Networking PlayMode assembly 零失败。

- [ ] **步骤 5：检查范围并提交**

运行：

```powershell
git diff --check
git diff -- 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git status --short
```

确认仅代码、测试和本计划属于本次工作后提交：

```powershell
git add -- 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs' 'docs/superpowers/plans/2026-10-01-three-second-combat-animation.md'
git commit -m "fix: extend unblocked combat animation"
```
