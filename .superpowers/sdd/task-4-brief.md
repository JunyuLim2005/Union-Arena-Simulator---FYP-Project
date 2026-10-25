### Task 4: 完整回归与交付检查

**Files:**
- Verify only: all files changed in Tasks 1-3

**Interfaces:**
- Consumes: Tasks 1-3 的完整目标阶段路径。
- Produces: 可重复的验证证据；本任务不新增生产接口。

- [ ] **Step 1: 运行完整 EditMode 回归**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: exit 0，0 项失败；既有单步阶段、卡牌效果、回合交接与 invariant 测试全部通过。

- [ ] **Step 2: 运行完整 Networking PlayMode 回归**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0，0 项失败；wire、协调器、展示层与生命周期测试全部通过。

- [ ] **Step 3: 验证提交范围与工作区保护**

Run:

```powershell
git diff --check HEAD~3..HEAD
git show --stat --oneline HEAD~3..HEAD
git status --short
```

Expected: 三个功能提交只包含计划列出的代码与测试；`Assets/Scenes/UA/UA Battle Zone.unity` 等用户原有修改仍在工作区、未被提交或覆盖；无新增未跟踪运行时资产。

- [ ] **Step 4: 手动验收交互**

在 Unity 中打开现有 UA Battle Zone 并验证：

1. 默认只显示 `Select Phase`，横向栏不常驻。
2. 点击后显示 `DRAW / MOVE / MAIN / BATTLE / END`。
3. 完成额外抽牌选择后，从 Move 状态点 `MAIN`，只点击一次即进入 Main。
4. 从 Main 点 `BATTLE` 直接进入 Attack，不出现确认框。
5. 点 `END` 时出现确认；No 不提交，Yes 完成本回合或停在必要的手牌上限选择。
6. 对手回合、待处理决定、效果与攻击结算期间不能选择后续阶段。
7. 点击菜单外、禁用界面、恢复连接或开始新比赛后，旧菜单与旧确认回调均失效。

Expected: 七项全部符合规格，控制台无异常或缺失引用。
