### Task 1: Download Bootstrap 运行时 UI 全英文

**Files:**
- Modify: `Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- Modify: `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity`

**Interfaces:**
- Consumes: `CardDownloadPresentation.FromProgress(CardContentProgress, double)` 与 `FromResult(CardContentResult)`。
- Produces: Download Bootstrap 的稳定英文状态文字；不改变 Progress、按钮显示或场景跳转行为。

- [ ] **Step 1: 把 PlayMode 预期改为英文，形成 RED**

将现有中文断言与 TestCase 改为以下精确文案，并同步把测试名中的 `ChineseStatus`／`MapsChineseStatus` 改为 `EnglishStatus`／`MapsEnglishStatus`：

```csharp
Assert.That(presentation.StatusText, Is.EqualTo(
    "The first installation requires card content. Please retry.\n" +
    "Details: Invalid path in AssetBundleProvider: '<undefined>'."));

Assert.That(presentation.StatusText,
    Is.EqualTo("Downloading card image resources..."));
Assert.That(presentation.BundleText,
    Is.EqualTo("Current bundle: cards-ua44bt.bundle"));

[TestCase(CardContentState.AwaitingMobileConsent,
    "Mobile data detected. Confirm to start downloading.", true, false, true)]
[TestCase(CardContentState.InsufficientSpace,
    "Not enough storage space to download card content.", false, true, true)]
[TestCase(CardContentState.RetryableFailure,
    "Card content update failed. Please retry.", false, true, true)]
[TestCase(CardContentState.FatalFirstInstallFailure,
    "The first installation requires card content. Please retry.", false, true, true)]
```

把 Ready fallback 断言改为：

```csharp
Assert.That(presentation.StatusText,
    Is.EqualTo("Update failed. Using the installed card content."));
```

- [ ] **Step 2: 运行 Download PlayMode 测试并确认正确失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: exit 非 0；失败集中在 `CardDownloadViewTests` 的中文实际值与英文预期不一致，下载数值与按钮可见性测试仍通过。

- [ ] **Step 3: 用最小替换实现英文 Download Presentation**

在 `CardDownloadView.cs` 使用以下精确实现：

```csharp
string bundle = downloading &&
    !string.IsNullOrWhiteSpace(progress.CurrentBundleName)
        ? "Current bundle: " + progress.CurrentBundleName
        : string.Empty;
```

```csharp
return new CardDownloadPresentation(
    presentation.StatusText + "\nDetails: " +
    result.ErrorMessage.Trim(),
    presentation.BundleText,
    presentation.BytesText,
    presentation.SpeedText,
    presentation.Progress01,
    presentation.ShowMobileConsent,
    presentation.ShowRetry,
    presentation.ShowExit);
```

```csharp
private static string StatusFor(CardContentState state)
{
    switch (state)
    {
        case CardContentState.Checking:
            return "Checking card image resources...";
        case CardContentState.AwaitingMobileConsent:
            return "Mobile data detected. Confirm to start downloading.";
        case CardContentState.InsufficientSpace:
            return "Not enough storage space to download card content.";
        case CardContentState.Downloading:
            return "Downloading card image resources...";
        case CardContentState.Validating:
            return "Validating card image resources...";
        case CardContentState.Ready:
            return "Card content is ready.";
        case CardContentState.ReadyWithOldVersion:
            return "Update failed. Using the installed card content.";
        case CardContentState.RetryableFailure:
            return "Card content update failed. Please retry.";
        case CardContentState.FatalFirstInstallFailure:
            return "The first installation requires card content. Please retry.";
        default:
            throw new ArgumentOutOfRangeException(nameof(state), state,
                "Unknown card-content state.");
    }
}
```

- [ ] **Step 4: 以场景内容审计替换过时的中文字形测试**

在 `CardContentBootstrapSceneBuilderTests.cs` 删除
`CardContentChineseUiTextIsCoveredByTheConfiguredFont`，加入必要的
`UnityEditor.SceneManagement`、`UnityEngine.SceneManagement`、`UnityEngine.UI`
using，并新增：

```csharp
[Test]
public void BuiltBootstrapSceneUsesEnglishUiCopy()
{
    FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
    Scene scene = EditorSceneManager.OpenScene(
        FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.ScenePath,
        OpenSceneMode.Single);
    GameObject[] roots = scene.GetRootGameObjects();
    string[] copy = roots.SelectMany(root =>
            root.GetComponentsInChildren<TMP_Text>(true))
        .Select(text => text.text)
        .Concat(roots.SelectMany(root =>
            root.GetComponentsInChildren<Text>(true))
            .Select(text => text.text))
        .ToArray();

    Assert.That(copy, Does.Contain("Checking card image resources..."));
    Assert.That(copy, Does.Contain("Confirm download"));
    Assert.That(copy, Does.Contain("Retry"));
    Assert.That(copy, Does.Contain("Exit"));
    foreach (string value in copy.Where(value =>
                 !string.IsNullOrWhiteSpace(value)))
        Assert.That(value, Does.Not.Match(
            "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
            value);
}
```

保留 `CardContentBootstrapSceneBuilder.TranslateBootstrapCopy` 对旧场景中文字的迁移映射；这些字符串只用于 Editor 建场迁移，不会出现在 Player UI。

- [ ] **Step 5: 运行 Download EditMode 与 PlayMode 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: 两个命令均 exit 0，并输出 `Unity EditMode tests passed:`／`Unity PlayMode tests passed:`；没有中文预期失败。

- [ ] **Step 6: 提交 Download Bootstrap 英文化**

```powershell
git add -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity'
git commit -m "feat: make card download UI English"
```

---

