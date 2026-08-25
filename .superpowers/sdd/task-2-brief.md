### Task 2：实现确定性卡图分组与源图索引

**文件：**
- 创建：`Assets/CardContent/Editor/CardContentNaming.cs`
- 创建：`Assets/CardContent/Editor/CardContentGroupConfigurator.cs`
- 创建：`Assets/CardContent/Editor/CardSourceArchiveTool.cs`
- 创建：`Assets/CardContent/Editor/card-source-index.json`
- 创建：`Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs`
- 创建：`Assets/CardContent/Tests/EditMode/CardSourceIndexTests.cs`
- 修改：`Assets/Editor/Cardtextureimporter.cs`
- 修改：`.gitignore`

**接口：**
- 产出：`CardContentNaming.GetPrefix(string fileName): string`、`GetAddress(string assetPath): string`、`GetGroupName(string prefix): string`。
- 产出：Editor 菜单 `Tools/Card Content/Configure Groups`、`Pack Source Archives`、`Restore Source Archives`。

- [ ] **Step 1：先写命名失败测试**

```csharp
[TestCase("UA44BT_EVA-1-001C.png", "UA44BT")]
[TestCase("UAPR_EVA-1-001.png", "UAPR")]
public void GetPrefix_ReturnsTextBeforeFirstUnderscore(string file, string expected)
    => Assert.That(CardContentNaming.GetPrefix(file), Is.EqualTo(expected));

[Test]
public void GetAddress_PreservesExistingJsonContract()
    => Assert.That(
        CardContentNaming.GetAddress("Assets/RemoteContent/UA-Cards/images/UA44BT_EVA-1-001C.png"),
        Is.EqualTo("images/UA44BT_EVA-1-001C"));
```

- [ ] **Step 2：运行测试确认失败**

运行 Task 1 的 EditMode 命令。预期：`CardContentNaming` 不存在导致编译失败。

- [ ] **Step 3：实现命名规则**

```csharp
public static class CardContentNaming
{
    public const string SourceRoot = "Assets/RemoteContent/UA-Cards/images";
    public const string Label = "ua-card-images";

    public static string GetPrefix(string fileName)
    {
        int split = Path.GetFileNameWithoutExtension(fileName).IndexOf('_');
        if (split <= 0) throw new ArgumentException($"Invalid card image name: {fileName}");
        return Path.GetFileNameWithoutExtension(fileName)[..split].ToUpperInvariant();
    }

    public static string GetAddress(string assetPath)
        => "images/" + Path.GetFileNameWithoutExtension(assetPath);

    public static string GetGroupName(string prefix)
        => "cards-" + prefix.ToLowerInvariant();
}
```

- [ ] **Step 4：实现组配置器并测试幂等性**

配置器枚举 `SourceRoot` 下 PNG，按 prefix 创建远程 group，设置 `BundleMode.PackTogether`，添加稳定 address 与 `ua-card-images` 标签。测试连续执行两次后 group、entry、label 数量不变，并验证所有 JSON `ImageUrl` 都存在对应 address。

- [ ] **Step 5：实现源图分包和索引**

索引格式固定为：

```json
{
  "schemaVersion": 1,
  "archives": [
    {
      "prefix": "UA44BT",
      "fileName": "source-ua44bt.zip",
      "url": "https://github.com/JunyuLim2005/FYP/releases/download/cards-v2026.08.20.1/source-ua44bt.zip",
      "sha256": "64-lowercase-hex-characters"
    }
  ]
}
```

打包必须按 prefix 排序、ZIP entry 使用正斜线；恢复先验证 SHA-256，再解压到 `SourceRoot`，拒绝包含 `..` 或绝对路径的 entry。

- [ ] **Step 6：迁移导入规则与 ignore**

让 `CardTextureImporter` 同时匹配新 `SourceRoot`；在 `.gitignore` 加入：

```gitignore
/Assets/RemoteContent/UA-Cards/images/
/ServerData/
/CardContentPublish/
```

此任务只准备目标目录和工具，不删除旧 `Resources` 图片。

- [ ] **Step 7：运行测试并提交**

预期：EditMode 全部通过；`Configure Groups` 第二次运行无 diff。

```powershell
git add .gitignore Assets/CardContent Assets/Editor/Cardtextureimporter.cs
git commit -m "feat: configure deterministic remote card groups"
```

