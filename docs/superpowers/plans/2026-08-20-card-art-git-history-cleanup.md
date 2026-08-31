# 卡图 Git 历史清理实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**目标：** 在已验证远程卡图系统和恢复源图分包后，从所有 Git 历史移除约 1.69 GiB 卡图对象，并安全更新唯一开发者使用的 GitHub 仓库。

**架构：** 当前工作目录只作为保留备份；历史改写在独立临时 mirror clone 中使用 `git filter-repo` 完成。先生成并验证 Git Bundle，再 force push，最后以全新普通 clone 验证，不自动删除任何备份。

**技术栈：** Git、git-filter-repo、PowerShell、GitHub HTTPS remote。

## 全局约束

- 必须先完成远程卡图分发计划 Task 10，且公开源图分包可恢复 9,439 张 PNG。
- 必须先正常 push 功能实现提交，并确认本地目标分支 HEAD 与 GitHub 对应分支一致。
- 不在 `C:\Users\Inori\Unity\FYP` 当前工作目录运行 `git filter-repo`。
- 不使用 `git reset --hard`、`git clean` 或自动删除原仓库。
- force push 前必须验证 Git Bundle、mirror 路径、目标 remote 与改写 refs。
- 原工作目录及 Bundle 保留到全新 clone 完成 Unity 与资源恢复验证。

---

### Task 1：建立可恢复备份和改写基线

**文件：**
- 创建（仓库外）：`C:\Users\Inori\Unity\FYP-card-history-backup-2026-08-20.bundle`
- 创建：`docs/card-art-history-cleanup-log.md`

**接口：**
- 产出：可列出全部 refs 的离线 Bundle、改写前 refs/对象体积记录。

- [ ] **Step 1：验证前置条件**

```powershell
git status --short
git ls-files -- Assets/Resources/UA-Cards/images
git count-objects -vH
gh release view --repo JunyuLim2005/FYP
```

预期：旧图片路径无跟踪文件；只有已知的用户工作区修改；Release 可公开访问；源图恢复验证已记录。

- [ ] **Step 2：创建并验证 Bundle**

```powershell
git bundle create 'C:\Users\Inori\Unity\FYP-card-history-backup-2026-08-20.bundle' --all
git bundle verify 'C:\Users\Inori\Unity\FYP-card-history-backup-2026-08-20.bundle'
git bundle list-heads 'C:\Users\Inori\Unity\FYP-card-history-backup-2026-08-20.bundle'
```

预期：verify 输出包含 “The bundle records a complete history”；list-heads 包含当前 `network` 分支及所有需要保留的 refs。

- [ ] **Step 3：记录基线**

把 `git show-ref`、`git remote -v`、`git count-objects -vH`、Release URL、源图索引 SHA-256 写入清理日志并提交：

```powershell
git add docs/card-art-history-cleanup-log.md
git commit -m "docs: record card art history cleanup baseline"
```

### Task 2：在 mirror clone 中改写并审计历史

**文件：**
- 创建（仓库外）：`C:\Users\Inori\Unity\FYP-history-rewrite.git`
- 修改：mirror clone 内所有 refs。

**接口：**
- 消费：Task 1 的完整 Bundle。
- 产出：不含历史卡图路径的 mirror refs。

- [ ] **Step 1：确认工具和目标不存在**

```powershell
git filter-repo --version
Test-Path -LiteralPath 'C:\Users\Inori\Unity\FYP-history-rewrite.git'
```

预期：filter-repo 返回版本；Test-Path 返回 `False`。若目录存在则停止并人工选择新的显式路径，不覆盖。

- [ ] **Step 2：从 GitHub 创建 mirror clone**

```powershell
git clone --mirror https://github.com/JunyuLim2005/FYP.git 'C:\Users\Inori\Unity\FYP-history-rewrite.git'
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' remote -v
```

预期：origin 仅指向 `JunyuLim2005/FYP.git`。

- [ ] **Step 3：执行路径过滤**

```powershell
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' filter-repo --path 'Assets/Resources/UA-Cards/images' --path 'Assets/Resources/UA-Cards/images.meta' --invert-paths --force
```

预期：命令成功；commit hashes 改变。

- [ ] **Step 4：审计改写结果**

```powershell
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' log --all -- 'Assets/Resources/UA-Cards/images'
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' rev-list --objects --all | Select-String 'Assets/Resources/UA-Cards/images'
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' count-objects -vH
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' fsck --full
```

预期：前两项无输出；`fsck` 无错误；size-pack 相比约 1.69 GiB 基线显著下降。`filter-repo` 可能移除 origin，若如此只用下列固定 URL 恢复：

```powershell
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' remote add origin https://github.com/JunyuLim2005/FYP.git
```

### Task 3：人工闸门后更新 GitHub refs

**文件：**
- 修改：GitHub `JunyuLim2005/FYP` 分支和标签 refs。

**接口：**
- 前置：用户查看 Task 2 审计输出并明确批准 force push。
- 产出：GitHub 只保留改写后的可达历史。

- [ ] **Step 1：打印待推送 refs，不执行写操作**

```powershell
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' show-ref
git ls-remote https://github.com/JunyuLim2005/FYP.git
```

逐项对照分支和标签；把差异附到清理日志副本。此处必须暂停并取得用户明确批准。

- [ ] **Step 2：force push mirror**

批准后仅执行：

```powershell
git -C 'C:\Users\Inori\Unity\FYP-history-rewrite.git' push --mirror --force origin
```

预期：所有计划内 refs 更新成功；若 GitHub branch protection 拒绝，停止，不降低保护设置，先向用户报告。

- [ ] **Step 3：远端复核**

```powershell
git ls-remote https://github.com/JunyuLim2005/FYP.git
gh repo view JunyuLim2005/FYP
```

预期：远端 refs 与 mirror 一致，Release assets 仍存在且公开 URL 未变化。

### Task 4：用全新 clone 验证并保留恢复材料

**文件：**
- 创建（仓库外）：`C:\Users\Inori\Unity\FYP-clean-verify`
- 更新：原仓库 `docs/card-art-history-cleanup-log.md`（仅记录结果，不强行同步旧历史）。

**接口：**
- 产出：全新 clone、通过的仓库/Unity/源图恢复检查。

- [ ] **Step 1：创建干净验证 clone**

```powershell
git clone https://github.com/JunyuLim2005/FYP.git 'C:\Users\Inori\Unity\FYP-clean-verify'
git -C 'C:\Users\Inori\Unity\FYP-clean-verify' count-objects -vH
git -C 'C:\Users\Inori\Unity\FYP-clean-verify' log --all -- 'Assets/Resources/UA-Cards/images'
```

预期：历史路径无输出，对象体积显著小于 1.69 GiB。

- [ ] **Step 2：恢复源图并运行 Unity 验证**

在新 clone 运行 `Tools/Card Content/Restore Source Archives`，确认 9,439 PNG 且索引哈希全通过，然后执行 EditMode 与 PlayMode 全套测试。预期零失败。

- [ ] **Step 3：验证玩家下载仍可用**

清空测试玩家缓存，完成一次 Windows 首次下载；断网重启确认旧缓存进入；抽查 Android manifest 公开可访问。

- [ ] **Step 4：记录结果但不删除备份**

记录新 size-pack、测试结果、Release URL 和验证 clone commit。保留：

- `C:\Users\Inori\Unity\FYP`
- `C:\Users\Inori\Unity\FYP-card-history-backup-2026-08-20.bundle`
- `C:\Users\Inori\Unity\FYP-history-rewrite.git`

只有用户之后另行明确要求，才清理这些恢复材料。
