### Task 1：建立 Addressables 与可测试程序集边界

**文件：**
- 修改：`Packages/manifest.json`
- 修改：`Packages/packages-lock.json`（由 Unity 解析后生成）
- 创建：`Assets/CardContent/Runtime/FYP.CardContent.Runtime.asmdef`
- 创建：`Assets/CardContent/Editor/FYP.CardContent.Editor.asmdef`
- 创建：`Assets/CardContent/Tests/EditMode/FYP.CardContent.EditModeTests.asmdef`
- 创建：`Assets/CardContent/Tests/PlayMode/FYP.CardContent.PlayModeTests.asmdef`

**接口：**
- 产出：运行时命名空间 `FYP.CardContent`、Editor 命名空间 `FYP.CardContent.Editor`。

- [ ] **Step 1：添加 Addressables 依赖**

在 `Packages/manifest.json` 的 dependencies 中加入：

```json
"com.unity.addressables": "2.7.6"
```

- [ ] **Step 2：创建四个 asmdef**

运行时 asmdef 引用 `Unity.Addressables` 与 `Unity.ResourceManager`；Editor asmdef 引用运行时程序集、`Unity.Addressables.Editor` 并设为 Editor 平台；EditMode/PlayMode 测试程序集引用运行时程序集、NUnit，并设置 `optionalUnityReferences: ["TestAssemblies"]`。

- [ ] **Step 3：让 Unity 解析包并验证编译**

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -logFile Logs/card-content-package.log
```

预期：退出码 `0`，`Packages/packages-lock.json` 出现 `com.unity.addressables`，日志没有 `error CS`。

- [ ] **Step 4：运行空测试程序集**

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -runTests -testPlatform EditMode -testResults Logs/card-content-editmode.xml -logFile Logs/card-content-editmode.log
```

预期：退出码 `0`，测试结果文件生成且没有失败。

- [ ] **Step 5：提交**

```powershell
git add Packages/manifest.json Packages/packages-lock.json Assets/CardContent
git commit -m "build: add addressables card content assemblies"
```

