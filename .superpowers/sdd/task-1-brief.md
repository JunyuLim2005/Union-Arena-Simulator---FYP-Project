### Task 1: 修正 RAID 与盖卡叠放几何

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`

**Interfaces:**
- Consumes: `CardSnapshot.RaidLayers`、`CardSnapshot.FaceDownAttachments`、`CardSnapshot.Orientation`。
- Produces: `private int ReconcileLayers(GameObject visual, string groupName, IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired, int depth)`，返回下一层深度。

- [ ] **Step 1: 写失败的双方视角叠放测试**

在 `UABattlePresenterTests` 增加 `RaidBodyStaysUprightAndBehindRestedTopForBothViews`。为本地和对手前线各创建一张 `Rested` RAID host，`RaidLayers` 为 base、top；应用快照后验证：

```csharp
Assert.That(localHost.localRotation.eulerAngles.z,
    Is.EqualTo(90f).Within(0.1f));
Transform localBase = localHost.Find("RaidLayers/local-base");
Assert.That(localBase.rotation.eulerAngles.z,
    Is.EqualTo(0f).Within(0.1f));
Assert.That(localBase.localPosition.y, Is.LessThan(0f));
Assert.That(localBase.parent.GetSiblingIndex(),
    Is.LessThan(localHost.Find("Image").GetSiblingIndex()));

Transform opponentBase = opponentHost.Find("RaidLayers/opponent-base");
Assert.That(opponentBase.rotation.eulerAngles.z,
    Is.EqualTo(0f).Within(0.1f));
Assert.That(opponentBase.localPosition.y, Is.LessThan(0f));
```

同一测试加入一个盖卡并断言其纵向偏移量比 RAID base 更深，避免两组层完全重合。

- [ ] **Step 2: 运行测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.RaidBodyStaysUprightAndBehindRestedTopForBothViews'
```

Expected: FAIL；当前 base 继承 90° 旋转，且没有负向 Y 偏移。

- [ ] **Step 3: 实现最小层布局**

在 `ReconcileCard` 中连续传递深度：

```csharp
int depth = ReconcileLayers(visual, "RaidLayers", card.RaidLayers,
    desired, 0);
ReconcileLayers(visual, "Attachments", card.FaceDownAttachments,
    desired, depth);
```

在 `ReconcileLayers` 中让 group 抵消 host 的旋转、位于卡面之前，并重置每个复用层的几何：

```csharp
private const float UnderCardOffset = 20f;

private int ReconcileLayers(GameObject visual, string groupName,
    IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired, int depth)
{
    Transform group = EnsureMarker(visual.transform, groupName);
    group.SetAsFirstSibling();
    group.localPosition = Vector3.zero;
    group.localRotation = Quaternion.Inverse(visual.transform.localRotation);
    group.localScale = Vector3.one;
    foreach (CardLayerSnapshot layer in layers)
    {
        string safeKey = SafeKey(layer.InstanceId, layer.BackToken);
        string name = DisplayKey(layer.InstanceId, layer.BackToken);
        if (safeKey == null || name == null || !desired.Add(safeKey))
            continue;
        GameObject layerVisual = GetOrCreateVisual(safeKey);
        layerVisual.name = name;
        layerVisual.transform.SetParent(group, false);
        layerVisual.transform.localPosition =
            new Vector3(0f, -UnderCardOffset * ++depth, 0f);
        layerVisual.transform.localRotation = Quaternion.identity;
        layerVisual.transform.localScale = Vector3.one;
        SetCardInteraction(layerVisual, false);
        ApplyLayerIdentity(layerVisual, layer);
    }
    return depth;
}
```

`ApplyLayerIdentity` 使用 `DefinitionId`，或在 `BackToken` 已经存在于 `identityCache` 时使用被权威展示过的身份；详情 hover 绑定同一个最终可见定义 ID。

- [ ] **Step 4: 运行目标测试及现有层复用测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests'
```

Expected: PASS；`RealPrefabNamesAndLayerCardsAreReconciled` 继续复用相同视觉实例。

- [ ] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: present raid undercards upright"
```

---

