### Task 4: 重建场景并收紧全项目英文 UI 审计

**Files:**
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity`
- Modify: `Assets/Scenes/UA/UA Online Lobby.unity`
- Verify only: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Consumes: 两个 Builder 生成的最终场景、Task 1–3 的运行时英文文案。
- Produces: 所有 Build Settings 运行场景统一英文的自动审计；只豁免两个精确卡牌原文正文路径。

- [ ] **Step 1: 移除整个 Online Lobby 的英文审计豁免，形成 RED**

把 `AllRuntimeSceneUiCopyIsEnglishExceptBigImageEffectBodyAndOnlineLobby` 改名为
`AllRuntimeSceneUiCopyIsEnglishExceptCardEffectBodies`，删除循环中的：

```csharp
if (path == "Assets/Scenes/UA/UA Online Lobby.unity")
    continue;
```

同样从 `EveryActualSceneOwnedUiStringUsesSentenceCase` 删除 Online Lobby skip。

删除 `OnlineLobbyPrimaryFontHasChineseFallback` 与
`OnlineLobbyHasChineseCopyAndOnlyThatSceneIsExempt`，新增：

```csharp
[Test]
public void OnlineLobbyUsesRequiredEnglishCopy()
{
    const string onlinePath = "Assets/Scenes/UA/UA Online Lobby.unity";
    Scene scene = EditorSceneManager.OpenScene(onlinePath, OpenSceneMode.Single);
    string[] copy = UiStrings(scene).Select(item => item.Value).ToArray();
    foreach (string label in new[]
    {
        "Online lobby", "Player name", "Room name", "Create room",
        "Public rooms", "Refresh", "Back", "Ready", "Leave room",
        "No rooms available", "Creating room"
    })
        Assert.That(copy, Does.Contain(label), label);
    foreach (string value in copy.Where(value =>
                 !string.IsNullOrWhiteSpace(value)))
        Assert.That(value, Does.Not.Match(
            "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
            value);
}
```

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: 若场景尚未由最新 Builder 写入英文／Modal，测试明确列出 `UA Online Lobby.unity` 的中文或缺少标签；不是编译错误。

- [ ] **Step 2: 用权威 Builder 重建两个目标场景**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

Expected: 两个命令 exit 0；Download comparison scene 保持 byte-identical，Online Lobby 两次输出 byte-identical，Build Settings 仍为六个既定场景。

- [ ] **Step 3: 运行完整相关验证**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 五个命令均 exit 0，并输出对应 `tests passed:`；英文 UI 审计没有 CJK 违规，网络与下载行为测试没有回归。

- [ ] **Step 4: 做最终可见文字与差异检查**

Run:

```powershell
rg -n '无法|房间|牌组|线上|玩家名称|刷新|返回|准备|离开|正在|卡图|详情|当前资源包' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity' 'Assets/Scenes/UA/UA Online Lobby.unity'
git diff --check
git diff --stat
git status --short
```

Expected: `rg` 无输出；`git diff --check` 无错误；差异只包含计划列出的测试、生产代码与两个生成场景。卡牌内容资产及两个被允许的卡牌效果正文不在扫描目标中。

- [ ] **Step 5: 提交场景与最终英文审计**

```powershell
git add -- 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "test: enforce English runtime UI copy"
```

- [ ] **Step 6: 记录真实 Player 验收边界**

实现完成报告必须明确区分自动验证与人工验收：

```text
Automated: English scene audit, Download presentation tests, Online session/UI tests,
builder idempotency and serialized-reference validation passed.
Manual Player check still required: create a public room against the development UGS
environment, observe the blocking modal, then confirm success and forced-failure recovery.
```

不得把未执行的真实 Dashboard／双公网 Player 流程宣称为已通过。
