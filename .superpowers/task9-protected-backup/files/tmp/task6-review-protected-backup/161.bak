# Review package: 320cb094..2fb6a018

## Commits
2fb6a018 fix: guard field action menu eligibility
86a119fb test: cover raid action menu lifecycle
cad05546 feat: inspect authorized undercards
7101b8bc feat: choose field card actions from menu
fd377d56 fix: keep reused raid layers under card
baaed973 fix: present raid undercards upright
80c7615c docs: plan raid effect display
00cd056b docs: design raid effect display

## Files changed
 .superpowers/sdd/final-fix-report.md               | 122 +++++++
 .../Network/Presentation/UABattlePresenter.cs      | 186 +++++++++-
 .../Network/Presentation/UAFieldCardActionMenu.cs  | 133 +++++++
 .../Presentation/UAFieldCardActionMenu.cs.meta     |   2 +
 .../Network/Presentation/UAInputCommandAdapter.cs  |  43 ++-
 Assets/Tests/PlayMode/UABattlePresenterTests.cs    | 386 +++++++++++++++++++-
 .../plans/2026-09-06-raid-effect-display.md        | 392 +++++++++++++++++++++
 .../specs/2026-09-06-raid-effect-display-design.md | 142 ++++++++
 8 files changed, 1370 insertions(+), 36 deletions(-)

## Diff
diff --git a/.superpowers/sdd/final-fix-report.md b/.superpowers/sdd/final-fix-report.md
new file mode 100644
index 00000000..5c28c309
--- /dev/null
+++ b/.superpowers/sdd/final-fix-report.md
@@ -0,0 +1,122 @@
+# Final Review Fix Report
+
+## Scope
+
+- Branch: `raid-effect-display`
+- Base commit: `86a119fb`
+- Production files changed:
+  - `Assets/Script/Network/Presentation/UABattlePresenter.cs`
+  - `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
+- Test file changed:
+  - `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
+
+The presenter now uses one `CanShowFieldActionMenu` predicate when refreshing
+an already-open menu and when receiving a field-card click. It checks the
+presenter enabled state, recovery, match outcome, pending decision/effect/
+trigger state, and adapter input availability. Action labels use bounded TMP
+auto-sizing (12--24pt).
+
+## TDD record
+
+### RED
+
+Command:
+
+```powershell
+& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
+```
+
+Output:
+
+```text
+exit code: 1
+stdout: (empty)
+```
+
+This ran after adding the regression assertions and before modifying
+production code. The pre-fix code had no click-entry eligibility guard and
+left TMP auto-sizing disabled, which are the two assertions introduced by the
+test. The scripted runner did not retain its generated result XML in the
+workspace after returning; its Unity log records that it saved the results.
+
+### GREEN (initial full Networking run)
+
+Command:
+
+```powershell
+& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -assemblyNames 'FYP.UA.Networking.Tests' -testResults 'C:\Users\Inori\Unity\FYP\TestResults-FinalFix-Focused.xml' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-FinalFix-Focused.log'
+```
+
+Result XML output:
+
+```text
+total: 313
+passed: 313
+failed: 0
+inconclusive: 0
+skipped: 0
+duration: 8.3877064
+```
+
+## Requested final verification
+
+### Focused affected tests
+
+Command:
+
+```powershell
+& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -assemblyNames 'FYP.UA.Networking.Tests' -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks|FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuLabelsFitTheirButtonsAfterLayoutRebuild' -testResults 'C:\Users\Inori\Unity\FYP\TestResults-FinalFix-FocusedOnly.xml' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-FinalFix-FocusedOnly.log'
+```
+
+Result XML output:
+
+```text
+total: 2
+passed: 2
+failed: 0
+inconclusive: 0
+skipped: 0
+duration: 0.3126485
+```
+
+### Full Networking PlayMode
+
+Command:
+
+```powershell
+& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP' -runTests -testPlatform PlayMode -assemblyNames 'FYP.UA.Networking.Tests' -testResults 'C:\Users\Inori\Unity\FYP\TestResults-FinalFix-Full.xml' -logFile 'C:\Users\Inori\Unity\FYP\Logs\UnityTests-FinalFix-Full.log'
+```
+
+Result XML output:
+
+```text
+total: 313
+passed: 313
+failed: 0
+inconclusive: 0
+skipped: 0
+duration: 8.1976844
+```
+
+`MatchCore` was not run: production changes are presentation-only and do not
+touch MatchCore.
+
+## Self-review
+
+- Shared predicate is used for both refresh and click entry; blocked clicks
+  hide the menu before any action callbacks are created.
+- Regression coverage clicks the field card again after recovery, pending
+  decision, and presenter-disable transitions, and checks that the menu stays
+  closed with no command emitted.
+- Layout coverage activates the real runtime menu, forces layout rebuild, and
+  checks each TMP label's rendered bounds against its button rectangle.
+- No scene, prefab, DTO, state, rules, or dependency changes were made.
+- `git diff --check` completed with no whitespace errors.
+
+## Concerns
+
+- Unity's direct batch process detaches from the shell in this environment;
+  verification above is based on its completed result XML and log, not the
+  immediate launcher return code.
+- Generated `TestResults-FinalFix-*.xml` files are intentionally untracked
+  verification artifacts and are excluded from the commit.
diff --git a/Assets/Script/Network/Presentation/UABattlePresenter.cs b/Assets/Script/Network/Presentation/UABattlePresenter.cs
index 4d91512b..6d81cb20 100644
--- a/Assets/Script/Network/Presentation/UABattlePresenter.cs
+++ b/Assets/Script/Network/Presentation/UABattlePresenter.cs
@@ -8,20 +8,22 @@ using UnityEngine;
 using UnityEngine.EventSystems;
 using UnityEngine.UI;
 
 public interface IUACardDefinitionArtResolver
 {
     string Resolve(string definitionId);
 }
 
 public sealed class UABattlePresenter : MonoBehaviour
 {
+    private const float UnderCardOffset = 20f;
+
     [Header("Authoritative Source")]
     [SerializeField] private int localPlayerSeat;
     [SerializeField] private UAInputCommandAdapter inputAdapter;
     [SerializeField] private UAEffectSessionPresenter effectSessionPresenter;
     [SerializeField] private GameObject cardPrefab;
     [SerializeField] private MonoBehaviour definitionArtResolverProvider;
     [SerializeField] private MonoBehaviour cardDetailPresenterProvider;
 
     [Header("Local Zones")]
     [SerializeField] private Transform playerHand;
@@ -67,20 +69,21 @@ public sealed class UABattlePresenter : MonoBehaviour
     private long snapshotRevision = -1;
     private long eventRevision = -1;
     private int eventIndex = -1;
     private string currentMatchId;
     private PlayerSnapshot latestAcceptedSnapshot;
     private bool recoveryInProgress;
     private bool legacyVisualsRetired;
     private bool canPassBlock;
     private Button wiredPassBlockButton;
     private UAInputCommandAdapter wiredInputAdapter;
+    private UAFieldCardActionMenu fieldActionMenu;
     private UAYesNoConfirmationDialog blockDecisionDialog;
     private UAYesNoConfirmationDialog extraDrawDialog;
     private GameObject mulliganDialog;
     private Button mulliganRedrawButton;
     private Button mulliganKeepButton;
 
     [NonSerialized] internal IUACardDefinitionArtResolver
         definitionArtResolver;
     [NonSerialized] internal IUACardDetailPresenter cardDetailPresenter;
     [NonSerialized] internal IUAAuthoritativeZonePanelView localZonePanel;
@@ -100,31 +103,36 @@ public sealed class UABattlePresenter : MonoBehaviour
         if (opponentZonePanelProvider != null)
             opponentZonePanel =
                 opponentZonePanelProvider as IUAAuthoritativeZonePanelView;
         UpdateAttackPresentation(snapshot: null);
         if (apDrawCardButton != null)
             apDrawCardButton.gameObject.SetActive(false);
     }
 
     private void OnDestroy()
     {
+        fieldActionMenu?.Hide();
         if (wiredPassBlockButton != null)
             wiredPassBlockButton.onClick.RemoveListener(HandlePassBlock);
         if (wiredInputAdapter != null)
+        {
+            wiredInputAdapter.CardClicked -= HandleCardClicked;
             wiredInputAdapter.AttackIntentStateChanged -=
                 HandleAttackIntentStateChanged;
+        }
         DestroyBlockDecisionDialog();
         DestroyExtraDrawDialog();
     }
 
     private void OnDisable()
     {
+        fieldActionMenu?.Hide();
         if (extraDrawDialog != null)
             extraDrawDialog.Hide();
         HideBlockDecisionDialog();
     }
 
     private void OnEnable()
     {
         if (!recoveryInProgress && latestAcceptedSnapshot != null)
         {
             UpdateExtraDrawDialog(latestAcceptedSnapshot);
@@ -173,20 +181,21 @@ public sealed class UABattlePresenter : MonoBehaviour
 
     public void ConfigureLocalPlayer(PlayerId player)
     {
         localPlayerSeat = player.Value;
     }
 
     public void BeginRecovery()
     {
         recoveryInProgress = true;
         ClearActionableOutlines();
+        fieldActionMenu?.Hide();
         extraDrawDialog?.Hide();
         HideBlockDecisionDialog();
         inputAdapter?.SetInputEnabled(false);
         effectSessionPresenter?.SetInteractionEnabled(false);
     }
 
     public void ShowConnectionStatus(string status)
     {
         SetText(matchStatusText, status ?? string.Empty);
     }
@@ -260,20 +269,21 @@ public sealed class UABattlePresenter : MonoBehaviour
             effectSessionPresenter?.ApplySnapshot(
                 snapshot.PendingEffectSession, new PlayerId(localPlayerSeat));
             inputAdapter?.SetInputEnabled(true);
         }
         RefreshPresentation();
     }
 
     private void ResetForNewMatch()
     {
         ClearActionableOutlines();
+        fieldActionMenu?.Hide();
         effectSessionPresenter?.ResetForNewMatch();
         extraDrawDialog?.Hide();
         HideBlockDecisionDialog();
         foreach (GameObject visual in visuals.Values
             .Where(item => item != null).Distinct())
         {
             visual.transform.SetParent(null, false);
             if (Application.isPlaying)
                 Destroy(visual);
             else
@@ -409,23 +419,24 @@ public sealed class UABattlePresenter : MonoBehaviour
             }
         }
         visual.name = DisplayKey(card.InstanceId, card.BackToken);
 
         string visibleDefinition = card.DefinitionId;
         if (string.IsNullOrWhiteSpace(visibleDefinition) &&
             !string.IsNullOrWhiteSpace(card.BackToken))
             identityCache.TryGetValue(card.BackToken, out visibleDefinition);
         ApplyIdentity(visual, visibleDefinition);
         relay?.BindDetail(cardDetailPresenter, visibleDefinition, liftOnHover);
-        ReconcileLayers(visual, "RaidLayers", card.RaidLayers, desired);
+        int depth = ReconcileLayers(visual, "RaidLayers", card.RaidLayers,
+            desired, 0);
         ReconcileLayers(visual, "Attachments", card.FaceDownAttachments,
-            desired);
+            desired, depth);
     }
 
     private void PlaceZonePreview(GameObject visual, Transform root)
     {
         if (previewVisuals.Add(visual))
             CaptureNormalRectTransformGeometry(visual);
         visual.transform.SetParent(root, false);
         if (visual.transform is RectTransform rect)
         {
             rect.anchorMin = Vector2.zero;
@@ -518,47 +529,63 @@ public sealed class UABattlePresenter : MonoBehaviour
             (!boundArtAddresses.TryGetValue(image, out string boundAddress) ||
              !string.Equals(boundAddress, address, StringComparison.Ordinal)))
         {
             CardArtBinder binder = front.GetComponent<CardArtBinder>() ??
                 front.gameObject.AddComponent<CardArtBinder>();
             binder.Bind(image, address);
             boundArtAddresses[image] = address;
         }
     }
 
-    private void ReconcileLayers(GameObject visual, string groupName,
-        IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired)
+    private int ReconcileLayers(GameObject visual, string groupName,
+        IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired,
+        int depth)
     {
         Transform group = EnsureMarker(visual.transform, groupName);
+        group.SetAsFirstSibling();
+        group.localPosition = Vector3.zero;
+        group.localRotation = Quaternion.Inverse(visual.transform.localRotation);
+        group.localScale = Vector3.one;
         foreach (CardLayerSnapshot layer in layers)
         {
             string safeKey = SafeKey(layer.InstanceId, layer.BackToken);
             string name = DisplayKey(layer.InstanceId, layer.BackToken);
             if (safeKey == null || name == null || !desired.Add(safeKey))
                 continue;
             GameObject layerVisual = GetOrCreateVisual(safeKey);
             layerVisual.name = name;
             UAPresentedCardIntentRelay relay =
                 layerVisual.GetComponent<UAPresentedCardIntentRelay>();
             relay?.ResetHover();
             if (previewVisuals.Remove(layerVisual))
                 RestoreNormalRectTransformGeometry(layerVisual);
-            CanvasGroup canvasGroup = layerVisual.GetComponent<CanvasGroup>();
-            if (canvasGroup != null)
-            {
-                canvasGroup.blocksRaycasts = true;
-                canvasGroup.interactable = true;
-            }
             layerVisual.transform.SetParent(group, false);
-            ApplyIdentity(layerVisual, layer.DefinitionId);
-            relay?.BindDetail(cardDetailPresenter, layer.DefinitionId, false);
+            layerVisual.transform.localPosition =
+                new Vector3(0f, -UnderCardOffset * ++depth, 0f);
+            layerVisual.transform.localRotation = Quaternion.identity;
+            layerVisual.transform.localScale = Vector3.one;
+            SetCardInteraction(layerVisual, false);
+            string visibleDefinition = ApplyLayerIdentity(layerVisual, layer);
+            relay?.BindDetail(cardDetailPresenter, visibleDefinition, false);
         }
+        return depth;
+    }
+
+    private string ApplyLayerIdentity(GameObject visual,
+        CardLayerSnapshot layer)
+    {
+        string visibleDefinition = layer.DefinitionId;
+        if (string.IsNullOrWhiteSpace(visibleDefinition) &&
+            !string.IsNullOrWhiteSpace(layer.BackToken))
+            identityCache.TryGetValue(layer.BackToken, out visibleDefinition);
+        ApplyIdentity(visual, visibleDefinition);
+        return visibleDefinition;
     }
 
     private void ProcessSnapshotEvents(
         IReadOnlyList<PlayerSnapshotEvent> events)
     {
         foreach (PlayerSnapshotEvent item in events
             .OrderBy(item => item.Revision)
             .ThenBy(item => item.EventIndex))
         {
             if (item.Type != PlayerSnapshotEventType.ForgetRevealedIdentity ||
@@ -684,20 +711,55 @@ public sealed class UABattlePresenter : MonoBehaviour
     {
         foreach (GameObject visual in visuals.Values.Where(item => item != null))
             visual.GetComponent<UAActionableCardOutline>()?.SetState(
                 ActionableOutlineState.None);
     }
 
     private void RefreshPresentation()
     {
         UpdateAttackPresentation(latestAcceptedSnapshot);
         UpdateActionableOutlines(latestAcceptedSnapshot);
+        UpdateFieldActionMenu(latestAcceptedSnapshot);
+    }
+
+    private void UpdateFieldActionMenu(PlayerSnapshot snapshot)
+    {
+        if (fieldActionMenu == null || !fieldActionMenu.IsShowing)
+            return;
+        if (!CanShowFieldActionMenu(snapshot))
+        {
+            fieldActionMenu.Hide();
+            return;
+        }
+
+        RectTransform selected = fieldActionMenu.SelectedCard;
+        string selectedKey = visuals.FirstOrDefault(item =>
+            item.Value != null && item.Value.transform == selected).Key;
+        if (string.IsNullOrWhiteSpace(selectedKey) ||
+            FieldCardForKey(selectedKey) == null)
+        {
+            fieldActionMenu.Hide();
+            return;
+        }
+
+        HandleCardClicked(selectedKey);
+    }
+
+    private bool CanShowFieldActionMenu(PlayerSnapshot snapshot)
+    {
+        return isActiveAndEnabled && snapshot != null &&
+            !recoveryInProgress &&
+            snapshot.Outcome == MatchOutcome.InProgress &&
+            snapshot.PendingDecision == null &&
+            snapshot.PendingEffectSession == null &&
+            snapshot.PendingTriggerCheck == null &&
+            (inputAdapter == null || inputAdapter.InputEnabled);
     }
 
     private void UpdateActionableOutlines(PlayerSnapshot snapshot)
     {
         // Attack presentation intentionally shares the Graphic Outline and
         // has already applied its state above; actionable state is main-phase
         // only so it must not clear attack/block/life-selection outlines.
         if (snapshot == null || snapshot.Phase != UAPhase.Main)
             return;
         ClearActionableOutlines();
@@ -752,31 +814,131 @@ public sealed class UABattlePresenter : MonoBehaviour
         if (latestAcceptedSnapshot != null)
             RefreshPresentation();
     }
 
     private void WireInputAdapter()
     {
         if (wiredInputAdapter == inputAdapter)
             return;
         if (wiredInputAdapter != null)
         {
+            wiredInputAdapter.CardClicked -= HandleCardClicked;
             wiredInputAdapter.AttackIntentStateChanged -=
                 HandleAttackIntentStateChanged;
         }
         wiredInputAdapter = inputAdapter;
         if (wiredInputAdapter != null)
         {
+            wiredInputAdapter.CardClicked += HandleCardClicked;
             wiredInputAdapter.AttackIntentStateChanged +=
                 HandleAttackIntentStateChanged;
         }
     }
 
+    private void HandleCardClicked(string presentationKey)
+    {
+        if (!CanShowFieldActionMenu(latestAcceptedSnapshot))
+        {
+            fieldActionMenu?.Hide();
+            return;
+        }
+
+        CardSnapshot card = FieldCardForKey(presentationKey);
+        if (card == null || !visuals.TryGetValue(presentationKey,
+                out GameObject visual) || visual == null ||
+            !(visual.transform is RectTransform target))
+        {
+            fieldActionMenu?.Hide();
+            return;
+        }
+
+        bool canActivate = latestAcceptedSnapshot.ActivatableMainInstanceIds
+            .Contains(card.InstanceId);
+        bool canAttack = inputAdapter != null &&
+            inputAdapter.CanRequestAttack(card);
+        IReadOnlyList<string> visibleUnderCards =
+            VisibleUnderCardDefinitionIds(card);
+        bool canInspect = visibleUnderCards.Count > 0;
+        if (!canInspect && !canActivate && !canAttack)
+        {
+            fieldActionMenu?.Hide();
+            return;
+        }
+
+        if (fieldActionMenu == null)
+        {
+            Canvas canvas = CanvasOf(matchStatusText) ??
+                CanvasOf(eventLogText) ?? GetComponentInParent<Canvas>();
+            fieldActionMenu = UAFieldCardActionMenu.Create(
+                canvas != null ? canvas.transform : transform);
+        }
+        fieldActionMenu.Show(target, canInspect, canActivate, canAttack,
+            () => OpenUnderCards(card),
+            () => inputAdapter?.RequestActivateMain(card.InstanceId),
+            () => inputAdapter?.RequestAttack(card.InstanceId));
+    }
+
+    private CardSnapshot FieldCardForKey(string presentationKey)
+    {
+        if (latestAcceptedSnapshot == null ||
+            string.IsNullOrWhiteSpace(presentationKey))
+            return null;
+
+        return latestAcceptedSnapshot.Players.SelectMany(player =>
+                player.FrontLine.Cards.Concat(player.EnergyLine.Cards))
+            .FirstOrDefault(card => string.Equals(
+                SafeKey(card.InstanceId, card.BackToken), presentationKey,
+                StringComparison.Ordinal) &&
+                !string.IsNullOrWhiteSpace(card.DefinitionId));
+    }
+
+    private IReadOnlyList<string> VisibleUnderCardDefinitionIds(
+        CardSnapshot card)
+    {
+        return card.RaidLayers.Concat(card.FaceDownAttachments)
+            .Where(layer => !string.Equals(layer.InstanceId, card.InstanceId,
+                StringComparison.Ordinal))
+            .Select(VisibleLayerDefinitionId)
+            .Where(id => !string.IsNullOrWhiteSpace(id)).ToArray();
+    }
+
+    private string VisibleLayerDefinitionId(CardLayerSnapshot layer)
+    {
+        if (!string.IsNullOrWhiteSpace(layer.DefinitionId))
+            return layer.DefinitionId;
+        return !string.IsNullOrWhiteSpace(layer.BackToken) &&
+            identityCache.TryGetValue(layer.BackToken, out string definitionId)
+            ? definitionId
+            : null;
+    }
+
+    private void OpenUnderCards(CardSnapshot card)
+    {
+        Canvas canvas = GetComponentInParent<Canvas>() ??
+            CanvasOf(matchStatusText) ?? CanvasOf(eventLogText);
+        Type modalType = Type.GetType(
+            "UACardSelectionModalUI, Assembly-CSharp");
+        Component modal = canvas == null || modalType == null
+            ? null
+            : canvas.GetComponentsInChildren(modalType, true)
+                .FirstOrDefault();
+        if (modal == null)
+            return;
+        modalType.GetMethod("OpenDefinitionViewer")?.Invoke(modal,
+            new object[]
+            {
+                "under-card:" + card.InstanceId,
+                "卡下列表",
+                VisibleUnderCardDefinitionIds(card)
+            });
+    }
+
     private void UpdateBlockDecisionDialog(PlayerSnapshot snapshot,
         bool shouldShow)
     {
         if (!isActiveAndEnabled || !shouldShow)
         {
             HideBlockDecisionDialog();
             return;
         }
 
         if (blockDecisionDialog == null)
diff --git a/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs
new file mode 100644
index 00000000..bf8a5b8f
--- /dev/null
+++ b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs
@@ -0,0 +1,133 @@
+using System;
+using TMPro;
+using UnityEngine;
+using UnityEngine.UI;
+
+public sealed class UAFieldCardActionMenu : MonoBehaviour
+{
+    private const float ButtonWidth = 120f;
+    private RectTransform selectedCard;
+    private Button inspectButton;
+    private Button activateButton;
+    private Button attackButton;
+
+    public bool IsShowing => gameObject.activeSelf;
+
+    public RectTransform SelectedCard => selectedCard;
+
+    public static UAFieldCardActionMenu Create(Transform parent)
+    {
+        if (parent == null)
+            throw new ArgumentNullException(nameof(parent));
+
+        GameObject root = new GameObject("Field Card Action Menu",
+            typeof(RectTransform), typeof(HorizontalLayoutGroup),
+            typeof(UAFieldCardActionMenu));
+        RectTransform rect = (RectTransform)root.transform;
+        rect.SetParent(parent, false);
+        rect.pivot = new Vector2(0.5f, 0f);
+        rect.sizeDelta = new Vector2(ButtonWidth * 3f, 48f);
+        HorizontalLayoutGroup layout = root.GetComponent<HorizontalLayoutGroup>();
+        layout.childAlignment = TextAnchor.MiddleCenter;
+        layout.childControlWidth = false;
+        layout.childControlHeight = false;
+        layout.spacing = 4f;
+
+        UAFieldCardActionMenu menu = root.GetComponent<UAFieldCardActionMenu>();
+        menu.inspectButton = menu.CreateButton("Inspect Under Cards", "查看卡下");
+        menu.activateButton = menu.CreateButton("Activate Main", "发动效果");
+        menu.attackButton = menu.CreateButton("Attack", "攻击");
+        root.SetActive(false);
+        return menu;
+    }
+
+    public void Show(RectTransform target, bool canInspect, bool canActivate,
+        bool canAttack, Action inspect, Action activate, Action attack)
+    {
+        if (target == null)
+        {
+            Hide();
+            return;
+        }
+
+        selectedCard = target;
+        SetAction(inspectButton, canInspect, inspect);
+        SetAction(activateButton, canActivate, activate);
+        SetAction(attackButton, canAttack, attack);
+        if (!canInspect && !canActivate && !canAttack)
+        {
+            Hide();
+            return;
+        }
+
+        RectTransform rect = (RectTransform)transform;
+        rect.position = target.TransformPoint(new Vector3(target.rect.center.x,
+            target.rect.yMax, 0f));
+        gameObject.SetActive(true);
+        transform.SetAsLastSibling();
+    }
+
+    public void Hide()
+    {
+        selectedCard = null;
+        gameObject.SetActive(false);
+    }
+
+    private void Update()
+    {
+        if (!Input.GetMouseButtonDown(0))
+            return;
+
+        RectTransform rect = (RectTransform)transform;
+        if (!RectTransformUtility.RectangleContainsScreenPoint(rect,
+                Input.mousePosition) &&
+            (selectedCard == null ||
+             !RectTransformUtility.RectangleContainsScreenPoint(selectedCard,
+                Input.mousePosition)))
+            Hide();
+    }
+
+    private Button CreateButton(string name, string caption)
+    {
+        GameObject item = new GameObject(name, typeof(RectTransform),
+            typeof(CanvasRenderer), typeof(Image), typeof(Button));
+        item.transform.SetParent(transform, false);
+        RectTransform rect = (RectTransform)item.transform;
+        rect.sizeDelta = new Vector2(ButtonWidth, 44f);
+        Image image = item.GetComponent<Image>();
+        image.color = new Color(1f, 0.74f, 0.12f, 1f);
+        LayoutElement layout = item.AddComponent<LayoutElement>();
+        layout.preferredWidth = ButtonWidth;
+        layout.preferredHeight = 44f;
+
+        GameObject label = new GameObject("Label", typeof(RectTransform),
+            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
+        label.transform.SetParent(item.transform, false);
+        RectTransform labelRect = (RectTransform)label.transform;
+        labelRect.anchorMin = Vector2.zero;
+        labelRect.anchorMax = Vector2.one;
+        labelRect.offsetMin = Vector2.zero;
+        labelRect.offsetMax = Vector2.zero;
+        TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
+        text.text = caption;
+        text.alignment = TextAlignmentOptions.Center;
+        text.enableAutoSizing = true;
+        text.fontSizeMin = 12f;
+        text.fontSizeMax = 24f;
+        text.color = Color.black;
+        text.raycastTarget = false;
+        return item.GetComponent<Button>();
+    }
+
+    private void SetAction(Button button, bool available, Action action)
+    {
+        button.onClick.RemoveAllListeners();
+        button.gameObject.SetActive(available);
+        if (available)
+            button.onClick.AddListener(() =>
+            {
+                Hide();
+                action?.Invoke();
+            });
+    }
+}
diff --git a/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta
new file mode 100644
index 00000000..8443cb7a
--- /dev/null
+++ b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta
@@ -0,0 +1,2 @@
+fileFormatVersion: 2
+guid: 7a7d7f342ec646a49d037f644448786a
diff --git a/Assets/Script/Network/Presentation/UAInputCommandAdapter.cs b/Assets/Script/Network/Presentation/UAInputCommandAdapter.cs
index 7793ee60..e170ddee 100644
--- a/Assets/Script/Network/Presentation/UAInputCommandAdapter.cs
+++ b/Assets/Script/Network/Presentation/UAInputCommandAdapter.cs
@@ -147,20 +147,23 @@ public sealed class UAInputCommandAdapter : MonoBehaviour
         int targetSlot = -1) =>
         Emit(new MoveCardsCommand(
             new[] { new MoveSelection(instanceId, targetZone, targetSlot) },
             replacementInstanceIds));
 
     public void RequestAdvancePhase() => Emit(new AdvancePhaseCommand());
 
     public void RequestAttack(string instanceId) =>
         Emit(new DeclareAttackCommand(instanceId));
 
+    public void RequestActivateMain(string instanceId) =>
+        Emit(new ActivateMainCommand(instanceId));
+
     public void RequestBeginBlockSelection() =>
         EmitAttackIntent(new BeginBlockSelectionCommand(),
             AttackStep.AwaitingBlockDecision);
 
     public void RequestBlock(string instanceId) => EmitAttackIntent(
         new DeclareBlockCommand(instanceId), AttackStep.SelectingBlocker);
 
     public void RequestPassBlock() => EmitAttackIntent(
         new PassBlockCommand(), AttackStep.AwaitingBlockDecision,
         AttackStep.SelectingBlocker);
@@ -194,44 +197,30 @@ public sealed class UAInputCommandAdapter : MonoBehaviour
 
     public void RequestEffectOrder(string sessionId,
         IEnumerable<string> candidateTokens) =>
         Emit(new OrderCardsCommand(sessionId, candidateTokens));
 
     public void RequestCancelOptionalEffect(string sessionId) =>
         Emit(new CancelOptionalChoiceCommand(sessionId));
 
     public void ReportCardClick(string presentationKey)
     {
-        CardClicked?.Invoke(presentationKey);
         string instanceId = InstanceIdFromKey(presentationKey);
-        if (instanceId == null || currentSnapshot == null ||
-            !localCards.TryGetValue(instanceId, out CardSnapshot card) ||
-            card.Zone != CardZone.FrontLine)
-            return;
-
-        PendingAttackSnapshot attack = currentSnapshot.PendingAttack;
-        if (currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
+        if (instanceId != null && currentSnapshot != null &&
+            localCards.TryGetValue(instanceId, out CardSnapshot card) &&
+            currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
         {
             if (CanSelectBlocker(card))
                 RequestBlock(instanceId);
             return;
         }
-        if (currentSnapshot.ActivePlayer == LocalPlayer &&
-            currentSnapshot.Phase == UAPhase.Attack)
-        {
-            RequestAttack(instanceId);
-        }
-        else if (currentSnapshot.ActivePlayer == LocalPlayer &&
-            currentSnapshot.Phase == UAPhase.Main)
-        {
-            Emit(new ActivateMainCommand(instanceId));
-        }
+        CardClicked?.Invoke(presentationKey);
     }
 
     public void ReportCardDragStarted(string presentationKey)
     {
         CardDragStarted?.Invoke(presentationKey);
     }
 
     public void ReportCardDragged(string presentationKey)
     {
         CardDragged?.Invoke(presentationKey);
@@ -290,20 +279,38 @@ public sealed class UAInputCommandAdapter : MonoBehaviour
         PendingAttackSnapshot attack = currentSnapshot?.PendingAttack;
         return inputEnabled && !attackIntentPending && card != null &&
             attack != null && attack.DefendingPlayer == LocalPlayer &&
             currentSnapshot.AttackStep == AttackStep.SelectingBlocker &&
             card.Controller == LocalPlayer &&
             card.Zone == CardZone.FrontLine &&
             card.Orientation == CardOrientation.Active &&
             ResolveLocalCardType(card) == CardType.Character;
     }
 
+    public bool CanRequestAttack(CardSnapshot card)
+    {
+        return inputEnabled && !attackIntentPending && card != null &&
+            currentSnapshot != null &&
+            currentSnapshot.Outcome == MatchOutcome.InProgress &&
+            currentSnapshot.ActivePlayer == LocalPlayer &&
+            currentSnapshot.Phase == UAPhase.Attack &&
+            currentSnapshot.PendingDecision == null &&
+            currentSnapshot.PendingEffectSession == null &&
+            currentSnapshot.PendingAttackEnd == null &&
+            (currentSnapshot.PendingAttack == null ||
+             currentSnapshot.AttackStep == AttackStep.AttackEnd) &&
+            card.Controller == LocalPlayer &&
+            card.Zone == CardZone.FrontLine &&
+            card.Orientation == CardOrientation.Active &&
+            ResolveLocalCardType(card) == CardType.Character;
+    }
+
     private void EmitAttackIntent(MatchCommand command,
         params AttackStep[] authoritativeSteps)
     {
         PendingAttackSnapshot attack = currentSnapshot?.PendingAttack;
         bool authoritativeWindow = currentSnapshot != null &&
             currentSnapshot.Phase == UAPhase.Attack && attack != null &&
             attack.DefendingPlayer == LocalPlayer &&
             authoritativeSteps.Contains(currentSnapshot.AttackStep);
         if (!authoritativeWindow)
         {
diff --git a/Assets/Tests/PlayMode/UABattlePresenterTests.cs b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
index 9e2f30aa..dcc721f7 100644
--- a/Assets/Tests/PlayMode/UABattlePresenterTests.cs
+++ b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
@@ -649,27 +649,24 @@ namespace FYP.UA.Networking.Tests
             fixture.Presenter.ApplySnapshot(Snapshot(1,
                 Player(0, outside: Zone(preview)), Player(1)));
             Transform original = FindPresented(fixture.PlayerOutside, "reused");
 
             fixture.Presenter.ApplySnapshot(Snapshot(2,
                 Player(0, front: Zone(host)), Player(1)));
 
             RectTransform layer = FindPresented(fixture.PlayerFront, "host")
                 .Find("RaidLayers/reused") as RectTransform;
             Assert.That(layer, Is.SameAs(original));
-            Assert.That(layer.anchorMin, Is.EqualTo(prefabRect.anchorMin));
-            Assert.That(layer.anchorMax, Is.EqualTo(prefabRect.anchorMax));
-            Assert.That(layer.offsetMin, Is.EqualTo(prefabRect.offsetMin));
-            Assert.That(layer.offsetMax, Is.EqualTo(prefabRect.offsetMax));
+            Assert.That(layer.localPosition.y, Is.EqualTo(-20f).Within(0.1f));
             CanvasGroup group = layer.GetComponent<CanvasGroup>();
-            Assert.That(group.blocksRaycasts, Is.True);
-            Assert.That(group.interactable, Is.True);
+            Assert.That(group.blocksRaycasts, Is.False);
+            Assert.That(group.interactable, Is.False);
         }
 
         [Test]
         public void SameAndOlderRevisionsAreIdempotentlyIgnored()
         {
             PresenterFixture fixture = CreatePresenterFixture();
             fixture.Presenter.ApplySnapshot(Snapshot(3,
                 Player(0, hand: Zone(Card("stable", "DEF/STABLE", null, 0,
                     CardZone.Hand, 0))), Player(1)));
             Transform original = FindPresented(fixture.PlayerHand, "stable");
@@ -1659,20 +1656,271 @@ namespace FYP.UA.Networking.Tests
 
             Assert.That(commands, Has.Count.EqualTo(2));
             Assert.That(commands.OfType<DecideExtraDrawCommand>()
                 .Select(command => command.Draw), Is.EqualTo(new[]
                 {
                     true,
                     false
                 }));
         }
 
+        [Test]
+        public void FieldClickShowsApplicableActionsWithoutSendingCommand()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            UseActionMenuCardPrefab(fixture.Presenter);
+            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
+                .AddComponent<UAInputCommandAdapter>();
+            var commands = new List<MatchCommand>();
+            adapter.Configure(commands.Add, 0);
+            SetField(adapter, "localCardTypeResolver",
+                new RecordingCardTypeResolver(new Dictionary<string, CardType>
+                {
+                    ["DEF/RAID"] = CardType.Character
+                }));
+            SetField(fixture.Presenter, "inputAdapter", adapter);
+            CardSnapshot card = Card("raid-host", "DEF/RAID", null, 0,
+                CardZone.FrontLine, 0, CardOrientation.Active,
+                new[] { Layer("under-card", "DEF/UNDER", null, 0) });
+            fixture.Presenter.ApplySnapshot(Snapshot(1,
+                Player(0, front: Zone(card)), Player(1),
+                activatableMain: new[] { "raid-host" }));
+
+            Transform host = FindPresented(fixture.PlayerFront, "raid-host");
+            ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+
+            Assert.That(commands, Is.Empty);
+            Assert.That(ActionButton(fixture.Presenter, "Inspect Under Cards")
+                .activeSelf, Is.True);
+            Assert.That(ActionButton(fixture.Presenter, "Activate Main")
+                .activeSelf, Is.True);
+            Assert.That(ActionButton(fixture.Presenter, "Attack").activeSelf,
+                Is.False);
+            ActionButton(fixture.Presenter, "Activate Main")
+                .GetComponent<Button>().onClick.Invoke();
+            Assert.That(commands.Single(), Is.TypeOf<ActivateMainCommand>());
+        }
+
+        [Test]
+        public void FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            UseActionMenuCardPrefab(fixture.Presenter);
+            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
+                .AddComponent<UAInputCommandAdapter>();
+            var commands = new List<MatchCommand>();
+            adapter.Configure(commands.Add, 0);
+            SetField(adapter, "localCardTypeResolver",
+                new RecordingCardTypeResolver(new Dictionary<string, CardType>
+                {
+                    ["DEF/RAID"] = CardType.Character
+                }));
+            SetField(fixture.Presenter, "inputAdapter", adapter);
+            CardSnapshot card = Card("raid-host", "DEF/RAID", null, 0,
+                CardZone.FrontLine, 0,
+                raid: new[] { Layer("under-card", "DEF/UNDER", null, 0) });
+
+            fixture.Presenter.ApplySnapshot(Snapshot(1,
+                Player(0, front: Zone(card)), Player(1),
+                activatableMain: new[] { "raid-host" }));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);
+
+            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+
+            fixture.Presenter.ApplySnapshot(Snapshot(3,
+                Player(0, front: Zone(card)), Player(1),
+                activatableMain: new[] { "raid-host" }));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            fixture.Presenter.BeginRecovery();
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+            Assert.That(commands, Is.Empty);
+
+            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(4,
+                Player(0, front: Zone(card)), Player(1),
+                activatableMain: new[] { "raid-host" }));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            fixture.Presenter.ApplySnapshot(Snapshot(5,
+                Player(0, front: Zone(card)), Player(1),
+                decision: new PendingDecisionSnapshot(
+                    DecisionKind.ExtraDraw, new PlayerId(0)),
+                activatableMain: new[] { "raid-host" }));
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+            Assert.That(commands, Is.Empty);
+
+            fixture.Presenter.ApplySnapshot(Snapshot(6,
+                Player(0, front: Zone(card)), Player(1),
+                activatableMain: new[] { "raid-host" }));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            fixture.Presenter.enabled = false;
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+            Assert.That(commands, Is.Empty);
+        }
+
+        [Test]
+        public void FieldActionMenuLabelsFitTheirButtonsAfterLayoutRebuild()
+        {
+            GameObject canvas = Track(new GameObject("action-menu-canvas",
+                typeof(RectTransform), typeof(Canvas)));
+            UAFieldCardActionMenu menu = UAFieldCardActionMenu.Create(
+                canvas.transform);
+            menu.gameObject.SetActive(true);
+
+            LayoutRebuilder.ForceRebuildLayoutImmediate(
+                menu.GetComponent<RectTransform>());
+            Canvas.ForceUpdateCanvases();
+
+            foreach (Button button in menu.GetComponentsInChildren<Button>(true))
+            {
+                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
+                Assert.That(label, Is.Not.Null);
+                Assert.That(label.enableAutoSizing, Is.True);
+                Assert.That(label.textBounds.size.x,
+                    Is.LessThanOrEqualTo(button.GetComponent<RectTransform>()
+                        .rect.width + 0.01f));
+                Assert.That(label.textBounds.size.y,
+                    Is.LessThanOrEqualTo(button.GetComponent<RectTransform>()
+                        .rect.height + 0.01f));
+            }
+        }
+
+        [Test]
+        public void UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            UseActionMenuCardPrefab(fixture.Presenter);
+            GameObject canvas = Track(new GameObject("viewer-canvas",
+                typeof(RectTransform), typeof(Canvas)));
+            fixture.Presenter.transform.SetParent(canvas.transform, false);
+            Component modal = CreateDefinitionViewer(canvas.transform);
+            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
+                .AddComponent<UAInputCommandAdapter>();
+            adapter.Configure(_ => { }, 0);
+            SetField(fixture.Presenter, "inputAdapter", adapter);
+            CardSnapshot local = Card("top", "DEF/TOP", null, 0,
+                CardZone.FrontLine, 0, CardOrientation.Active,
+                new[]
+                {
+                    Layer("base", "DEF/BASE", null, 0),
+                    Layer("top", "DEF/TOP", null, 0)
+                },
+                new[] { Layer("private", "DEF/PRIVATE", null, 0) });
+
+            fixture.Presenter.ApplySnapshot(Snapshot(1,
+                Player(0, front: Zone(local)), Player(1)));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront, "top")
+                .gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            ActionButton(canvas.transform, "Inspect Under Cards")
+                .GetComponent<Button>().onClick.Invoke();
+
+            Assert.That(ViewerDefinitionIds(modal),
+                Is.EqualTo(new[] { "DEF/BASE", "DEF/PRIVATE" }));
+
+            CardSnapshot opponent = Card("opponent-top", "DEF/TOP", null,
+                1, CardZone.FrontLine, 0, CardOrientation.Active,
+                new[]
+                {
+                    Layer("opponent-base", "DEF/BASE", null, 1),
+                    Layer("opponent-top", "DEF/TOP", null, 1)
+                },
+                new[] { Layer(null, null, "opaque-private", 1) });
+            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
+                Player(1, front: Zone(opponent))));
+            ExecuteEvents.Execute(FindPresented(fixture.OpponentFront,
+                "opponent-top").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            ActionButton(canvas.transform, "Inspect Under Cards")
+                .GetComponent<Button>().onClick.Invoke();
+
+            Assert.That(ViewerDefinitionIds(modal),
+                Is.EqualTo(new[] { "DEF/BASE" }));
+        }
+
+        [Test]
+        public void OpponentHiddenAttachmentAloneDoesNotOfferViewer()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            UseActionMenuCardPrefab(fixture.Presenter);
+            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
+                .AddComponent<UAInputCommandAdapter>();
+            adapter.Configure(_ => { }, 0);
+            SetField(fixture.Presenter, "inputAdapter", adapter);
+            CardSnapshot opponent = Card("opponent-top", "DEF/TOP", null,
+                1, CardZone.FrontLine, 0, CardOrientation.Active, null,
+                new[] { Layer(null, null, "opaque-private", 1) });
+
+            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
+                Player(1, front: Zone(opponent))));
+            ExecuteEvents.Execute(FindPresented(fixture.OpponentFront,
+                "opponent-top").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+
+            Assert.That(GetField<UAFieldCardActionMenu>(fixture.Presenter,
+                "fieldActionMenu"), Is.Null);
+        }
+
+        [Test]
+        public void AttackButtonSendsOneDeclareAttackCommand()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            UseActionMenuCardPrefab(fixture.Presenter);
+            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
+                .AddComponent<UAInputCommandAdapter>();
+            var commands = new List<MatchCommand>();
+            adapter.Configure(commands.Add, 0);
+            SetField(adapter, "localCardTypeResolver",
+                new RecordingCardTypeResolver(new Dictionary<string, CardType>
+                {
+                    ["DEF/ATTACKER"] = CardType.Character
+                }));
+            SetField(fixture.Presenter, "inputAdapter", adapter);
+            CardSnapshot card = Card("attacker", "DEF/ATTACKER", null, 0,
+                CardZone.FrontLine, 0);
+            fixture.Presenter.ApplySnapshot(Snapshot(1,
+                Player(0, front: Zone(card)), Player(1), UAPhase.Attack,
+                new PlayerId(0)));
+
+            Transform host = FindPresented(fixture.PlayerFront, "attacker");
+            ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+
+            Assert.That(commands, Is.Empty);
+            Assert.That(ActionButton(fixture.Presenter, "Attack").activeSelf,
+                Is.True);
+            ActionButton(fixture.Presenter, "Attack")
+                .GetComponent<Button>().onClick.Invoke();
+            Assert.That(commands.Single(), Is.TypeOf<DeclareAttackCommand>());
+        }
+
         [Test]
         public void CharacterClickCannotBlockBeforeYesAndOnlyActiveCharacterBlocks()
         {
             GameObject owner = Track(new GameObject("adapter-click"));
             UAInputCommandAdapter adapter =
                 owner.AddComponent<UAInputCommandAdapter>();
             var commands = new List<MatchCommand>();
             adapter.Configure(commands.Add, 1);
             SetField(adapter, "localCardTypeResolver",
                 new RecordingCardTypeResolver(new Dictionary<string, CardType>
@@ -2802,20 +3050,73 @@ namespace FYP.UA.Networking.Tests
 
             fixture.Presenter.ApplySnapshot(Snapshot(2,
                 Player(0, front: Zone(card)), Player(1)));
             Assert.That(host.Find("RaidLayers/raid"), Is.SameAs(raid),
                 "Raid layers must reconcile by their safe visual key.");
             Assert.That(host.Find("Attachments/hidden-layer"),
                 Is.SameAs(attachment),
                 "Face-down attachments must reconcile by back token.");
         }
 
+        [Test]
+        public void RaidBodyStaysUprightAndBehindRestedTopForBothViews()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            GameObject prefab = Track(new GameObject("LayerGeometryPrefab"));
+            new GameObject("Image").transform.SetParent(prefab.transform);
+            new GameObject("CardBack").transform.SetParent(prefab.transform);
+            SetField(fixture.Presenter, "cardPrefab", prefab);
+
+            CardSnapshot localHost = Card("local-host", "DEF/LOCAL", null, 0,
+                CardZone.FrontLine, 0, CardOrientation.Rested,
+                new[]
+                {
+                    Layer("local-base", "DEF/LOCAL-BASE", null, 0),
+                    Layer("local-top", "DEF/LOCAL-TOP", null, 0)
+                },
+                new[] { Layer(null, null, "local-attachment", 0) });
+            CardSnapshot opponentHost = Card("opponent-host", "DEF/OPPONENT",
+                null, 1, CardZone.FrontLine, 0, CardOrientation.Rested,
+                new[]
+                {
+                    Layer("opponent-base", "DEF/OPPONENT-BASE", null, 1),
+                    Layer("opponent-top", "DEF/OPPONENT-TOP", null, 1)
+                });
+
+            fixture.Presenter.ApplySnapshot(Snapshot(1,
+                Player(0, front: Zone(localHost)),
+                Player(1, front: Zone(opponentHost))));
+
+            Transform localHostVisual = FindPresented(fixture.PlayerFront,
+                "local-host");
+            Transform localBase = localHostVisual.Find("RaidLayers/local-base");
+            Transform localAttachment = localHostVisual.Find(
+                "Attachments/local-attachment");
+            Assert.That(localHostVisual.localRotation.eulerAngles.z,
+                Is.EqualTo(90f).Within(0.1f));
+            Assert.That(localBase.rotation.eulerAngles.z,
+                Is.EqualTo(0f).Within(0.1f));
+            Assert.That(localBase.localPosition.y, Is.LessThan(0f));
+            Assert.That(localBase.parent.GetSiblingIndex(),
+                Is.LessThan(localHostVisual.Find("Image").GetSiblingIndex()));
+            Assert.That(localAttachment.localPosition.y,
+                Is.LessThan(localBase.localPosition.y));
+
+            Transform opponentHostVisual = FindPresented(fixture.OpponentFront,
+                "opponent-host");
+            Transform opponentBase = opponentHostVisual.Find(
+                "RaidLayers/opponent-base");
+            Assert.That(opponentBase.rotation.eulerAngles.z,
+                Is.EqualTo(0f).Within(0.1f));
+            Assert.That(opponentBase.localPosition.y, Is.LessThan(0f));
+        }
+
         [Test]
         public void LegacyCardAndSlotExposeIntentWithoutMovingVisuals()
         {
             GameObject adapterObject = Track(new GameObject("adapter"));
             UAInputCommandAdapter adapter =
                 adapterObject.AddComponent<UAInputCommandAdapter>();
             var commands = new List<MatchCommand>();
             adapter.Configure(commands.Add, 0);
             SetField(adapter, "localCardTypeResolver",
                 new RecordingCardTypeResolver(
@@ -3522,20 +3823,71 @@ namespace FYP.UA.Networking.Tests
             GameObject prefab = Track(new GameObject("GraphicCardPrefab"));
             foreach (string name in new[] { "Front", "Back" })
             {
                 GameObject face = new GameObject(name, typeof(RectTransform),
                     typeof(CanvasRenderer), typeof(Image));
                 face.transform.SetParent(prefab.transform, false);
             }
             SetField(presenter, "cardPrefab", prefab);
         }
 
+        private void UseActionMenuCardPrefab(UABattlePresenter presenter)
+        {
+            GameObject prefab = Track(new GameObject("ActionMenuCardPrefab",
+                typeof(RectTransform)));
+            foreach (string name in new[] { "Front", "Back" })
+            {
+                GameObject face = new GameObject(name, typeof(RectTransform),
+                    typeof(CanvasRenderer), typeof(Image));
+                face.transform.SetParent(prefab.transform, false);
+            }
+            SetField(presenter, "cardPrefab", prefab);
+        }
+
+        private Component CreateDefinitionViewer(Transform parent)
+        {
+            GameObject root = Track(new GameObject("Under Card Viewer",
+                typeof(RectTransform), typeof(CanvasGroup)));
+            root.transform.SetParent(parent, false);
+            Type modalType = Type.GetType(
+                "UACardSelectionModalUI, Assembly-CSharp");
+            Type optionType = Type.GetType(
+                "UACardSelectionOptionUI, Assembly-CSharp");
+            Assert.That(modalType, Is.Not.Null);
+            Assert.That(optionType, Is.Not.Null);
+            Component modal = root.AddComponent(modalType);
+            SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
+            SetField(modal, "titleText", TmpChild(root, "Title"));
+            SetField(modal, "descriptionText", TmpChild(root, "Description"));
+            SetField(modal, "selectedCountText", TmpChild(root, "Count"));
+            SetField(modal, "cardGridContent", Child(root, "Cards"));
+            SetField(modal, "cancelButton", ButtonChild(root, "Cancel"));
+            SetField(modal, "confirmButton", ButtonChild(root, "Confirm"));
+            GameObject option = Track(new GameObject("Viewer Option",
+                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
+                typeof(Button)));
+            Component optionPrefab = option.AddComponent(optionType);
+            SetField(optionPrefab, "cardImage", option.GetComponent<Image>());
+            SetField(optionPrefab, "button", option.GetComponent<Button>());
+            SetField(modal, "optionPrefab", optionPrefab);
+            return modal;
+        }
+
+        private static IReadOnlyList<string> ViewerDefinitionIds(Component modal)
+        {
+            return ((System.Collections.IEnumerable)GetField<object>(modal,
+                    "optionUIs")).Cast<object>()
+                .Select(option => GetField<string>(option,
+                    "authoritativeDefinitionId"))
+                .ToArray();
+        }
+
         private T Track<T>(T item) where T : UnityEngine.Object
         {
             cleanup.Add(item);
             return item;
         }
 
         private static Transform Child(GameObject parent, string name,
             int slots = 0)
         {
             GameObject child = new GameObject(name);
@@ -3617,20 +3969,42 @@ namespace FYP.UA.Networking.Tests
             ExecuteEvents.ExecuteHierarchy(hit, pointer,
                 ExecuteEvents.pointerClickHandler);
         }
 
         private static Transform FindPresented(Transform root, string safeKey)
         {
             return root.GetComponentsInChildren<Transform>(true)
                 .FirstOrDefault(item => item.name == safeKey);
         }
 
+        private static GameObject ActionButton(UABattlePresenter presenter,
+            string name)
+        {
+            return ActionButton(presenter.transform, name);
+        }
+
+        private static GameObject ActionMenuRoot(UABattlePresenter presenter)
+        {
+            UAFieldCardActionMenu menu = GetField<UAFieldCardActionMenu>(
+                presenter, "fieldActionMenu");
+            Assert.That(menu, Is.Not.Null, "Action menu was not created.");
+            return menu.gameObject;
+        }
+
+        private static GameObject ActionButton(Transform root, string name)
+        {
+            Button button = root.GetComponentsInChildren<Button>(true)
+                .FirstOrDefault(item => item.name == name);
+            Assert.That(button, Is.Not.Null, $"Missing action button {name}.");
+            return button.gameObject;
+        }
+
         private static ZoneSnapshot Zone(params CardSnapshot[] cards)
         {
             return new ZoneSnapshot(cards.Length, cards);
         }
 
         private static ZoneSnapshot EmptyZone()
         {
             return new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
         }
 
diff --git a/docs/superpowers/plans/2026-09-06-raid-effect-display.md b/docs/superpowers/plans/2026-09-06-raid-effect-display.md
new file mode 100644
index 00000000..02d5dcb5
--- /dev/null
+++ b/docs/superpowers/plans/2026-09-06-raid-effect-display.md
@@ -0,0 +1,392 @@
+# RAID Effect Display Implementation Plan
+
+> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
+
+**Goal:** 修正双方视角的 RAID 卡下叠放显示，并将场上卡牌点击改为带隐私保护的“查看卡下／发动效果／攻击”黄色按钮菜单。
+
+**Architecture:** 保持 MatchCore、快照协议和服务端权威规则不变。`UABattlePresenter` 负责从 viewer 专属快照布局卡下层、选择场上卡牌及生成操作请求；新的 `UAFieldCardActionMenu` 只负责运行时按钮 UI；`UAInputCommandAdapter` 继续负责命令发送，但普通场上点击不再直接发送命令。
+
+**Tech Stack:** Unity 6000.3.9f1、C#、uGUI、TextMeshPro、NUnit PlayMode tests。
+
+## Global Constraints
+
+- 蓝本为 `card-effect-visualization` 提交 `320cb094`，功能分支为 `raid-effect-display`。
+- 不新增网络 DTO、MatchState 字段、卡牌规则或第三方依赖。
+- RAID 正面底牌双方可见；己方盖卡身份可见；对手未展示盖卡身份不可见。
+- 点击场上卡牌本身不得直接发动 `[启动·主要]` 或发起攻击。
+- 阻挡选择保留现有直接点击行为。
+- 复用 `UACardSelectionModalUI.OpenDefinitionViewer`，不修改场景或 Prefab。
+- 以最小改动完成，不进行无关重构。
+
+---
+
+## File Map
+
+- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs` — 运行时黄色操作菜单，只管理三个按钮、定位和关闭。
+- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta` — Unity 脚本资源 metadata。
+- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs` — 卡下层布局、点击选择、按钮可用性、查看列表和菜单生命周期。
+- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs` — 普通点击只广播选择事件，暴露显式启动命令和可攻击查询；阻挡点击保持原状。
+- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs` — 覆盖叠放朝向、菜单命令、生命周期和卡下隐私。
+
+---
+
+### Task 1: 修正 RAID 与盖卡叠放几何
+
+**Files:**
+- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
+- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
+
+**Interfaces:**
+- Consumes: `CardSnapshot.RaidLayers`、`CardSnapshot.FaceDownAttachments`、`CardSnapshot.Orientation`。
+- Produces: `private int ReconcileLayers(GameObject visual, string groupName, IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired, int depth)`，返回下一层深度。
+
+- [ ] **Step 1: 写失败的双方视角叠放测试**
+
+在 `UABattlePresenterTests` 增加 `RaidBodyStaysUprightAndBehindRestedTopForBothViews`。为本地和对手前线各创建一张 `Rested` RAID host，`RaidLayers` 为 base、top；应用快照后验证：
+
+```csharp
+Assert.That(localHost.localRotation.eulerAngles.z,
+    Is.EqualTo(90f).Within(0.1f));
+Transform localBase = localHost.Find("RaidLayers/local-base");
+Assert.That(localBase.rotation.eulerAngles.z,
+    Is.EqualTo(0f).Within(0.1f));
+Assert.That(localBase.localPosition.y, Is.LessThan(0f));
+Assert.That(localBase.parent.GetSiblingIndex(),
+    Is.LessThan(localHost.Find("Image").GetSiblingIndex()));
+
+Transform opponentBase = opponentHost.Find("RaidLayers/opponent-base");
+Assert.That(opponentBase.rotation.eulerAngles.z,
+    Is.EqualTo(0f).Within(0.1f));
+Assert.That(opponentBase.localPosition.y, Is.LessThan(0f));
+```
+
+同一测试加入一个盖卡并断言其纵向偏移量比 RAID base 更深，避免两组层完全重合。
+
+- [ ] **Step 2: 运行测试并确认失败**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.RaidBodyStaysUprightAndBehindRestedTopForBothViews'
+```
+
+Expected: FAIL；当前 base 继承 90° 旋转，且没有负向 Y 偏移。
+
+- [ ] **Step 3: 实现最小层布局**
+
+在 `ReconcileCard` 中连续传递深度：
+
+```csharp
+int depth = ReconcileLayers(visual, "RaidLayers", card.RaidLayers,
+    desired, 0);
+ReconcileLayers(visual, "Attachments", card.FaceDownAttachments,
+    desired, depth);
+```
+
+在 `ReconcileLayers` 中让 group 抵消 host 的旋转、位于卡面之前，并重置每个复用层的几何：
+
+```csharp
+private const float UnderCardOffset = 20f;
+
+private int ReconcileLayers(GameObject visual, string groupName,
+    IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired, int depth)
+{
+    Transform group = EnsureMarker(visual.transform, groupName);
+    group.SetAsFirstSibling();
+    group.localPosition = Vector3.zero;
+    group.localRotation = Quaternion.Inverse(visual.transform.localRotation);
+    group.localScale = Vector3.one;
+    foreach (CardLayerSnapshot layer in layers)
+    {
+        string safeKey = SafeKey(layer.InstanceId, layer.BackToken);
+        string name = DisplayKey(layer.InstanceId, layer.BackToken);
+        if (safeKey == null || name == null || !desired.Add(safeKey))
+            continue;
+        GameObject layerVisual = GetOrCreateVisual(safeKey);
+        layerVisual.name = name;
+        layerVisual.transform.SetParent(group, false);
+        layerVisual.transform.localPosition =
+            new Vector3(0f, -UnderCardOffset * ++depth, 0f);
+        layerVisual.transform.localRotation = Quaternion.identity;
+        layerVisual.transform.localScale = Vector3.one;
+        SetCardInteraction(layerVisual, false);
+        ApplyLayerIdentity(layerVisual, layer);
+    }
+    return depth;
+}
+```
+
+`ApplyLayerIdentity` 使用 `DefinitionId`，或在 `BackToken` 已经存在于 `identityCache` 时使用被权威展示过的身份；详情 hover 绑定同一个最终可见定义 ID。
+
+- [ ] **Step 4: 运行目标测试及现有层复用测试**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests'
+```
+
+Expected: PASS；`RealPrefabNamesAndLayerCardsAreReconciled` 继续复用相同视觉实例。
+
+- [ ] **Step 5: 提交**
+
+```powershell
+git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
+git commit -m "fix: present raid undercards upright"
+```
+
+---
+
+### Task 2: 将场上点击改为黄色操作菜单
+
+**Files:**
+- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
+- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta`
+- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
+- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
+- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
+
+**Interfaces:**
+- Produces: `UAFieldCardActionMenu.Create(Transform parent)`；`Show(RectTransform target, bool canInspect, bool canActivate, bool canAttack, Action inspect, Action activate, Action attack)`；`Hide()`。
+- Produces: `UAInputCommandAdapter.RequestActivateMain(string instanceId)`；`UAInputCommandAdapter.CanRequestAttack(CardSnapshot card)`。
+- Consumes: `PlayerSnapshot.ActivatableMainInstanceIds` 和现有 `RequestAttack`。
+
+- [ ] **Step 1: 写点击不直接发命令与按钮可用性的失败测试**
+
+增加 `FieldClickShowsApplicableActionsWithoutSendingCommand`：主要阶段快照包含一张位于 `ActivatableMainInstanceIds` 的本地 RAID 前线卡。执行 pointer click 后验证命令列表为空、“查看卡下”和“发动效果”按钮可见、“攻击”不可见；调用“发动效果”按钮后只出现一个 `ActivateMainCommand`。
+
+增加 `AttackButtonSendsOneDeclareAttackCommand`：攻击阶段、本地 active 前线 Character，点击后命令为空；“攻击”按钮可见，调用后只出现一个 `DeclareAttackCommand`。
+
+```csharp
+ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
+    ExecuteEvents.pointerClickHandler);
+Assert.That(commands, Is.Empty);
+Assert.That(ActionButton(fixture.Presenter, "Inspect Under Cards").activeSelf,
+    Is.True);
+Assert.That(ActionButton(fixture.Presenter, "Activate Main").activeSelf,
+    Is.True);
+ActionButton(fixture.Presenter, "Activate Main")
+    .GetComponent<Button>().onClick.Invoke();
+Assert.That(commands.Single(), Is.TypeOf<ActivateMainCommand>());
+```
+
+- [ ] **Step 2: 运行两个测试并确认失败**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand'
+```
+
+Expected: FAIL；当前点击立即发送 `ActivateMainCommand`，且菜单不存在。
+
+- [ ] **Step 3: 修改命令适配器的点击边界**
+
+保留阻挡选择直接执行；其他点击只广播 `CardClicked`：
+
+```csharp
+public void ReportCardClick(string presentationKey)
+{
+    string instanceId = InstanceIdFromKey(presentationKey);
+    if (instanceId != null && currentSnapshot != null &&
+        localCards.TryGetValue(instanceId, out CardSnapshot card) &&
+        currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
+    {
+        if (CanSelectBlocker(card))
+            RequestBlock(instanceId);
+        return;
+    }
+    CardClicked?.Invoke(presentationKey);
+}
+
+public void RequestActivateMain(string instanceId) =>
+    Emit(new ActivateMainCommand(instanceId));
+```
+
+`CanRequestAttack` 必须检查：输入启用、没有 pending attack intent、进行中的对局、本地为 active player、Attack 阶段、没有 pending decision/effect/attack-end、没有未完成攻击（或处于 `AttackEnd`）、卡由本地控制、位于 FrontLine、Active 且定义类型为 Character。
+
+- [ ] **Step 4: 创建专用运行时菜单组件**
+
+`UAFieldCardActionMenu` 使用一个带 `HorizontalLayoutGroup` 的 `RectTransform` 和三个黄色 `Button`。按钮固定命名及中文文字：
+
+```csharp
+("Inspect Under Cards", "查看卡下")
+("Activate Main", "发动效果")
+("Attack", "攻击")
+```
+
+`Show` 替换 listener、设置 active 状态、把菜单定位在 target 上方；`Hide` 关闭根对象。`Update` 在鼠标点击落在菜单和所选卡之外时关闭。按钮颜色使用现有金色轮廓对应的 `new Color(1f, 0.74f, 0.12f, 1f)`。
+
+- [ ] **Step 5: Presenter 接管卡牌选择**
+
+`WireInputAdapter` 订阅和取消订阅 `CardClicked`。`HandleCardClicked` 从最近快照的 FrontLine/EnergyLine 中按安全 presentation key 查找顶层卡，拒绝隐藏层和非场上卡，然后计算：
+
+```csharp
+bool canActivate = snapshot.ActivatableMainInstanceIds.Contains(
+    card.InstanceId);
+bool canAttack = inputAdapter != null &&
+    inputAdapter.CanRequestAttack(card);
+IReadOnlyList<string> visibleUnderCards =
+    VisibleUnderCardDefinitionIds(card);
+bool canInspect = visibleUnderCards.Count > 0;
+```
+
+三个回调分别调用 `OpenUnderCards(card)`、`RequestActivateMain(card.InstanceId)` 和 `RequestAttack(card.InstanceId)`；如果三个动作均不可用则保持菜单关闭。
+
+- [ ] **Step 6: 运行目标测试**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand'
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.AttackButtonSendsOneDeclareAttackCommand'
+```
+
+Expected: 两个测试均 PASS。
+
+- [ ] **Step 7: 提交**
+
+```powershell
+git add -- 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
+git commit -m "feat: choose field card actions from menu"
+```
+
+---
+
+### Task 3: 复用只读面板并落实卡下隐私
+
+**Files:**
+- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
+- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
+
+**Interfaces:**
+- Consumes: `UACardSelectionModalUI.OpenDefinitionViewer(string viewerKey, string title, IReadOnlyList<string> definitionIds)`。
+- Produces: `private IReadOnlyList<string> VisibleUnderCardDefinitionIds(CardSnapshot card)` 和 `private void OpenUnderCards(CardSnapshot card)`。
+
+- [ ] **Step 1: 写 viewer 隐私失败测试**
+
+增加 `UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments`。建立同一 owner 卡的两份 viewer 快照表达：
+
+- 本地 viewer：base RAID 定义、top RAID 定义、己方 attachment 定义；
+- 对手 viewer：base RAID 定义、top RAID 定义、attachment 只有 back token。
+
+分别点击并调用“查看卡下”，验证 modal 生成的定义 ID：本地为 base 与 attachment，对手只有 base；top 不重复。另加 `OpponentHiddenAttachmentAloneDoesNotOfferViewer`，验证只有不透明 back token 时不显示查看按钮。
+
+```csharp
+Assert.That(ViewerDefinitionIds(modal),
+    Is.EqualTo(new[] { "DEF/BASE", "DEF/PRIVATE" }));
+Assert.That(ViewerDefinitionIds(opponentModal),
+    Is.EqualTo(new[] { "DEF/BASE" }));
+```
+
+- [ ] **Step 2: 运行测试并确认失败**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments'
+```
+
+Expected: FAIL；Presenter 尚未构造卡下 viewer。
+
+- [ ] **Step 3: 实现可见定义列表与 modal 查找**
+
+列表必须排除顶层实例，并且仅接受快照直接公开或已通过 `identityCache` 权威展示的定义：
+
+```csharp
+private IReadOnlyList<string> VisibleUnderCardDefinitionIds(CardSnapshot card)
+{
+    return card.RaidLayers.Concat(card.FaceDownAttachments)
+        .Where(layer => !string.Equals(layer.InstanceId, card.InstanceId,
+            StringComparison.Ordinal))
+        .Select(VisibleLayerDefinitionId)
+        .Where(id => !string.IsNullOrWhiteSpace(id))
+        .ToArray();
+}
+```
+
+`VisibleLayerDefinitionId` 优先返回 `DefinitionId`；只有 `identityCache` 已包含该 `BackToken` 时才返回缓存身份。`OpenUnderCards` 从 Presenter 所属 Canvas 中惰性查找 `UACardSelectionModalUI`，然后调用：
+
+```csharp
+modal.OpenDefinitionViewer(
+    "under-card:" + card.InstanceId,
+    "卡下列表",
+    VisibleUnderCardDefinitionIds(card));
+```
+
+- [ ] **Step 4: 运行隐私与面板测试**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments'
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.OpponentHiddenAttachmentAloneDoesNotOfferViewer'
+& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.PlayerSnapshotPrivacyTests.RaidLayersStayPublicWhileAttachmentsAreOwnerPrivate'
+```
+
+Expected: 全部 PASS；现有快照隐私不变。
+
+- [ ] **Step 5: 提交**
+
+```powershell
+git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
+git commit -m "feat: inspect authorized undercards"
+```
+
+---
+
+### Task 4: 菜单生命周期与完整回归
+
+**Files:**
+- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
+- Modify: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
+- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
+
+**Interfaces:**
+- Consumes: Task 2 的 `UAFieldCardActionMenu.Hide()`。
+- Produces: 快照、恢复、禁用和阻塞状态下不会遗留过期菜单。
+
+- [ ] **Step 1: 写生命周期失败测试**
+
+增加 `FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks`，依次显示菜单并验证以下操作都会关闭：新快照删除所选卡、`BeginRecovery()`、含 `PendingDecision` 的快照、Presenter `enabled = false`。
+
+```csharp
+Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);
+fixture.Presenter.BeginRecovery();
+Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+```
+
+- [ ] **Step 2: 运行测试并确认失败**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks'
+```
+
+Expected: FAIL；至少一个生命周期入口仍保留菜单。
+
+- [ ] **Step 3: 在所有状态边界统一关闭菜单**
+
+在 `BeginRecovery`、`ResetForNewMatch`、`OnDisable`、`OnDestroy` 调用 `fieldActionMenu?.Hide()`。每次接受快照后，如果 selected key 不再对应场上顶牌，或快照存在 pending decision/effect/trigger、对局结束、输入禁用，则关闭；否则重新计算当前按钮状态。
+
+- [ ] **Step 4: 运行完整验证**
+
+Run:
+
+```powershell
+& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
+& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
+git diff --check
+git status --short
+```
+
+Expected: 两个测试程序集 0 failures；`git diff --check` 无输出；状态仅包含本计划预期的修改（若已逐任务提交则工作区干净）。
+
+- [ ] **Step 5: 提交最终生命周期修正**
+
+```powershell
+git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
+git commit -m "test: cover raid action menu lifecycle"
+```
+
diff --git a/docs/superpowers/specs/2026-09-06-raid-effect-display-design.md b/docs/superpowers/specs/2026-09-06-raid-effect-display-design.md
new file mode 100644
index 00000000..b6e7cccf
--- /dev/null
+++ b/docs/superpowers/specs/2026-09-06-raid-effect-display-design.md
@@ -0,0 +1,142 @@
+# RAID 叠放与卡下查看设计
+
+- 日期：2026-09-06
+- 状态：已在对话中批准
+- 蓝本分支：`card-effect-visualization`，提交 `320cb094`
+- 功能分支：`raid-effect-display`
+- Unity：`6000.3.9f1`
+
+## 目标
+
+修正权威对战界面中 RAID 卡组的显示，并为场上卡牌提供明确的操作按钮：
+
+1. 自己与对手看到的 RAID 叠放都必须正确。顶层 RAID 卡保留当前横置或竖直状态，底层 body 卡始终竖直，并在顶卡下方露出一小段。
+2. 点击场上卡牌不再立即发动 `[启动·主要]` 或发起攻击，而是显示当前适用的黄色操作按钮。
+3. 玩家可以通过只读列表查看所有公开的 RAID 底牌，以及自己场上卡牌下方盖卡的身份；对手未展示的盖卡身份必须保持隐藏。
+
+本功能以 `card-effect-visualization` 已提供的权威可发动效果数据和现有卡牌显示管线为蓝本，不增加新的卡牌规则。
+
+## 现状与根因
+
+`PlayerSnapshotBuilder` 已正确区分公开与私密资料：
+
+- RAID 叠放层通过 `RaidLayers` 向双方公开；
+- 自己控制的场上卡下盖卡通过 `FaceDownAttachments` 携带实例和定义身份；
+- 对手的盖卡只携带不透明的卡背 token，不携带实例 ID 或定义 ID。
+
+显示错误发生在 `UABattlePresenter.ReconcileLayers`。当前代码把卡下层挂到顶牌下，但没有为层设置独立位置、缩放和旋转。因此底牌与顶牌完全重合，并继承顶牌的横置旋转。自己与对手使用同一 Presenter 路径，所以两个视角都会出现同一错误。
+
+现有点击 relay 会把场上卡牌点击直接交给 `UAInputCommandAdapter.ReportCardClick`；该方法在主要阶段立即发送 `ActivateMainCommand`，在攻击阶段立即发送 `DeclareAttackCommand`。这与需要先显示操作按钮的交互不符。
+
+## 方案选择
+
+采用方案 A：由 `UABattlePresenter` 管理一个运行时场上卡牌操作菜单，复用现有快照、命令适配器和 `UACardSelectionModalUI`。
+
+不采用以下方案：
+
+- 不新增“可攻击卡 ID”或“可查看层”网络字段。攻击仍使用现有客户端入口条件和服务端权威校验，避免扩大 DTO、隐私扫描和传输协议修改。
+- 不新增场景或 Prefab 绑定。菜单在运行时生成，避免产生大范围 Unity 场景序列化差异。
+
+## RAID 叠放显示
+
+Presenter 继续以顶层卡作为场上主视觉，并将其余 `RaidLayers` 放在专用容器中。每个底层公开卡执行统一布局：
+
+- 层级在顶层 RAID 卡之后，不能遮住顶卡；
+- 本地旋转固定为零，不能继承顶牌的横置视觉；
+- 本地缩放保持卡牌正常比例；
+- 沿竖直方向按层序错开，使每张底牌露出一小段；
+- 附着的盖卡使用相同的堆叠方向，但继续显示卡背或允许的正面身份。
+
+顶牌横置时只旋转顶牌本身的显示，不改变卡下层的最终屏幕朝向。快照更新时复用现有视觉对象，防止闪烁和重复实例。
+
+## 场上卡牌操作菜单
+
+点击一个场上顶层卡牌时，Presenter 选择该卡并在卡牌附近显示黄色操作菜单。点击本身不发送游戏命令。菜单按当前快照只显示适用按钮：
+
+### 查看卡下
+
+满足以下任一条件时显示：
+
+- 卡牌存在公开的 RAID 底牌；
+- 卡牌由本地玩家控制，且存在本地玩家有权查看身份的盖卡。
+
+按钮打开只读“卡下列表”面板。列表顺序与权威快照中的层顺序一致；顶层场上卡自身不重复出现在列表中。
+
+### 发动效果
+
+当所选卡牌实例 ID 位于 `PlayerSnapshot.ActivatableMainInstanceIds` 时显示。点击后才调用现有 `[启动·主要]` 命令入口。
+
+按钮沿用图示的黄色视觉语言，并与 `card-effect-visualization` 的金色可发动轮廓保持一致。
+
+### 攻击
+
+仅在本地玩家的攻击阶段、没有待处理攻击或其他阻塞选择、输入可用，且所选卡是本地前线的竖直角色时显示。点击后调用现有攻击命令入口；服务端仍执行最终权威合法性校验。
+
+阻挡选择继续使用现有点击流程，不改为此菜单，以免破坏攻击响应窗口。
+
+### 生命周期
+
+出现以下情况时关闭菜单：
+
+- 选择另一张卡；
+- 点击菜单按钮；
+- 接收新快照后所选卡已消失或相应操作不再合法；
+- 进入恢复状态、待处理决定、效果选择或其他禁止输入状态；
+- Presenter 被禁用或销毁。
+
+## 卡下查看与隐私
+
+查看列表直接复用墓地和移除区使用的 `UACardSelectionModalUI.OpenDefinitionViewer`，保持只读且不可选择。
+
+列表内容由当前 viewer 的快照构造：
+
+- RAID 正面底牌：双方都显示卡面与详情；
+- 自己场上的盖卡：显示真实卡面与详情；
+- 对手场上的盖卡：完全排除，不显示卡面、名称或可推导身份的数据；
+- 对手卡只有未展示盖卡而没有公开 RAID 底牌时，不显示“查看卡下”按钮。
+
+不使用本地数据库、缓存或卡背 token 反查对手盖卡。Presenter 只消费快照已经允许公开的 `DefinitionId`，因此不会绕过既有隐私边界。
+
+## 组件与数据流
+
+1. `PlayerSnapshotBuilder` 继续生成 viewer 专属的 `RaidLayers` 与 `FaceDownAttachments`。
+2. `UABattlePresenter` 对顶牌及卡下层进行布局，并保存最近接受的快照。
+3. `UAPresentedCardIntentRelay` 把顶层场上卡点击交给 Presenter 的菜单选择入口。
+4. Presenter 根据所选 `CardSnapshot`、阶段和权威可发动 ID 集合生成按钮。
+5. “查看卡下”把允许公开的定义 ID 传给现有只读 modal；“发动效果”和“攻击”分别调用现有命令适配器方法。
+
+不改变 `MatchState`、RAID 规则引擎、卡牌定义或网络命令格式。
+
+## 异常与降级处理
+
+- 卡牌没有可公开的卡下定义 ID 时，不打开空列表。
+- 缺少 modal 绑定时，“查看卡下”不执行操作，也不影响其他按钮。
+- 缺少 Canvas 或卡牌矩形信息时，菜单使用 Presenter 所在 Canvas 的安全默认位置。
+- 快照变化导致所选实例失效时立即关闭菜单，不保留过期操作。
+- 未知卡牌类型不通过菜单猜测合法性；攻击命令仍由服务端拒绝非法请求。
+
+## 验证
+
+PlayMode 测试覆盖：
+
+- 自己与对手视角下，RAID body 都位于顶牌之后、竖直显示并具有稳定错位；
+- 顶层 RAID 卡攻击后横置时，body 仍保持竖直；
+- 重复快照继续复用已有卡层视觉；
+- 点击场上卡牌不会直接发送攻击或 `[启动·主要]` 命令；
+- 可发动卡显示黄色“发动效果”按钮，点击后只发送一次对应命令；
+- 可攻击卡显示“攻击”按钮，点击后只发送一次攻击命令；
+- RAID 卡和己方有盖卡的场上卡显示“查看卡下”；
+- 己方列表包含公开 RAID 底牌与己方盖卡身份；
+- 对手列表只包含公开 RAID 底牌，不包含未展示盖卡身份；
+- 对手卡只有盖卡时不显示查看按钮；
+- 快照变化、恢复和阻塞选择会关闭菜单。
+
+最后运行相关 PlayMode 测试、完整 Networking PlayMode 测试和必要的 MatchCore EditMode 隐私测试。
+
+## 不在范围内
+
+- 修改 RAID 的规则合法性、费用、触发时序或离场处理；
+- 允许查看对手未展示盖卡；
+- 为卡下列表增加选择、排序、拖动或展示给对手功能；
+- 新增动画、音效或新的网络协议字段；
+- 重做现有墓地/移除区 modal。
