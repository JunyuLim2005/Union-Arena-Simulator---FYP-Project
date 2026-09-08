### Task 3: 复用只读面板并落实卡下隐私

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `UACardSelectionModalUI.OpenDefinitionViewer(string viewerKey, string title, IReadOnlyList<string> definitionIds)`。
- Produces: `private IReadOnlyList<string> VisibleUnderCardDefinitionIds(CardSnapshot card)` 和 `private void OpenUnderCards(CardSnapshot card)`。

- [ ] **Step 1: 写 viewer 隐私失败测试**

增加 `UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments`。建立同一 owner 卡的两份 viewer 快照表达：

- 本地 viewer：base RAID 定义、top RAID 定义、己方 attachment 定义；
- 对手 viewer：base RAID 定义、top RAID 定义、attachment 只有 back token。

分别点击并调用“查看卡下”，验证 modal 生成的定义 ID：本地为 base 与 attachment，对手只有 base；top 不重复。另加 `OpponentHiddenAttachmentAloneDoesNotOfferViewer`，验证只有不透明 back token 时不显示查看按钮。

```csharp
Assert.That(ViewerDefinitionIds(modal),
    Is.EqualTo(new[] { "DEF/BASE", "DEF/PRIVATE" }));
Assert.That(ViewerDefinitionIds(opponentModal),
    Is.EqualTo(new[] { "DEF/BASE" }));
```

- [ ] **Step 2: 运行测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments'
```

Expected: FAIL；Presenter 尚未构造卡下 viewer。

- [ ] **Step 3: 实现可见定义列表与 modal 查找**

列表必须排除顶层实例，并且仅接受快照直接公开或已通过 `identityCache` 权威展示的定义：

```csharp
private IReadOnlyList<string> VisibleUnderCardDefinitionIds(CardSnapshot card)
{
    return card.RaidLayers.Concat(card.FaceDownAttachments)
        .Where(layer => !string.Equals(layer.InstanceId, card.InstanceId,
            StringComparison.Ordinal))
        .Select(VisibleLayerDefinitionId)
        .Where(id => !string.IsNullOrWhiteSpace(id))
        .ToArray();
}
```

`VisibleLayerDefinitionId` 优先返回 `DefinitionId`；只有 `identityCache` 已包含该 `BackToken` 时才返回缓存身份。`OpenUnderCards` 从 Presenter 所属 Canvas 中惰性查找 `UACardSelectionModalUI`，然后调用：

```csharp
modal.OpenDefinitionViewer(
    "under-card:" + card.InstanceId,
    "卡下列表",
    VisibleUnderCardDefinitionIds(card));
```

- [ ] **Step 4: 运行隐私与面板测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.OpponentHiddenAttachmentAloneDoesNotOfferViewer'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.PlayerSnapshotPrivacyTests.RaidLayersStayPublicWhileAttachmentsAreOwnerPrivate'
```

Expected: 全部 PASS；现有快照隐私不变。

- [ ] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: inspect authorized undercards"
```

---

