# Review package: cad05546..86a119fb

## Commits
86a119fb test: cover raid action menu lifecycle

## Files changed
 .../Network/Presentation/UABattlePresenter.cs      | 33 +++++++++++
 .../Network/Presentation/UAFieldCardActionMenu.cs  |  4 ++
 Assets/Tests/PlayMode/UABattlePresenterTests.cs    | 64 ++++++++++++++++++++++
 3 files changed, 101 insertions(+)

## Diff
diff --git a/Assets/Script/Network/Presentation/UABattlePresenter.cs b/Assets/Script/Network/Presentation/UABattlePresenter.cs
index 106f75a1..4624f09f 100644
--- a/Assets/Script/Network/Presentation/UABattlePresenter.cs
+++ b/Assets/Script/Network/Presentation/UABattlePresenter.cs
@@ -103,34 +103,36 @@ public sealed class UABattlePresenter : MonoBehaviour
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
         {
             wiredInputAdapter.CardClicked -= HandleCardClicked;
             wiredInputAdapter.AttackIntentStateChanged -=
                 HandleAttackIntentStateChanged;
         }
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
@@ -179,20 +181,21 @@ public sealed class UABattlePresenter : MonoBehaviour
 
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
@@ -266,20 +269,21 @@ public sealed class UABattlePresenter : MonoBehaviour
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
@@ -707,20 +711,49 @@ public sealed class UABattlePresenter : MonoBehaviour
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
+        if (snapshot == null || recoveryInProgress ||
+            snapshot.Outcome != MatchOutcome.InProgress ||
+            snapshot.PendingDecision != null ||
+            snapshot.PendingEffectSession != null ||
+            snapshot.PendingTriggerCheck != null ||
+            inputAdapter != null && !inputAdapter.InputEnabled)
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
     }
 
     private void UpdateActionableOutlines(PlayerSnapshot snapshot)
     {
         // Attack presentation intentionally shares the Graphic Outline and
         // has already applied its state above; actionable state is main-phase
         // only so it must not clear attack/block/life-selection outlines.
         if (snapshot == null || snapshot.Phase != UAPhase.Main)
             return;
         ClearActionableOutlines();
diff --git a/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs
index d8a7c745..fd20f374 100644
--- a/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs
+++ b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs
@@ -4,20 +4,24 @@ using UnityEngine;
 using UnityEngine.UI;
 
 public sealed class UAFieldCardActionMenu : MonoBehaviour
 {
     private const float ButtonWidth = 120f;
     private RectTransform selectedCard;
     private Button inspectButton;
     private Button activateButton;
     private Button attackButton;
 
+    public bool IsShowing => gameObject.activeSelf;
+
+    public RectTransform SelectedCard => selectedCard;
+
     public static UAFieldCardActionMenu Create(Transform parent)
     {
         if (parent == null)
             throw new ArgumentNullException(nameof(parent));
 
         GameObject root = new GameObject("Field Card Action Menu",
             typeof(RectTransform), typeof(HorizontalLayoutGroup),
             typeof(UAFieldCardActionMenu));
         RectTransform rect = (RectTransform)root.transform;
         rect.SetParent(parent, false);
diff --git a/Assets/Tests/PlayMode/UABattlePresenterTests.cs b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
index 92797595..47606acc 100644
--- a/Assets/Tests/PlayMode/UABattlePresenterTests.cs
+++ b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
@@ -1694,20 +1694,76 @@ namespace FYP.UA.Networking.Tests
                 .activeSelf, Is.True);
             Assert.That(ActionButton(fixture.Presenter, "Activate Main")
                 .activeSelf, Is.True);
             Assert.That(ActionButton(fixture.Presenter, "Attack").activeSelf,
                 Is.False);
             ActionButton(fixture.Presenter, "Activate Main")
                 .GetComponent<Button>().onClick.Invoke();
             Assert.That(commands.Single(), Is.TypeOf<ActivateMainCommand>());
         }
 
+        [Test]
+        public void FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks()
+        {
+            PresenterFixture fixture = CreatePresenterFixture();
+            UseActionMenuCardPrefab(fixture.Presenter);
+            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
+                .AddComponent<UAInputCommandAdapter>();
+            adapter.Configure(_ => { }, 0);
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
+                Player(0, front: Zone(card)), Player(1)));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);
+
+            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+
+            fixture.Presenter.ApplySnapshot(Snapshot(3,
+                Player(0, front: Zone(card)), Player(1)));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            fixture.Presenter.BeginRecovery();
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+
+            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(4,
+                Player(0, front: Zone(card)), Player(1)));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            fixture.Presenter.ApplySnapshot(Snapshot(5,
+                Player(0, front: Zone(card)), Player(1),
+                decision: new PendingDecisionSnapshot(
+                    DecisionKind.ExtraDraw, new PlayerId(0))));
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+
+            fixture.Presenter.ApplySnapshot(Snapshot(6,
+                Player(0, front: Zone(card)), Player(1)));
+            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
+                "raid-host").gameObject, new PointerEventData(null),
+                ExecuteEvents.pointerClickHandler);
+            fixture.Presenter.enabled = false;
+            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
+        }
+
         [Test]
         public void UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments()
         {
             PresenterFixture fixture = CreatePresenterFixture();
             UseActionMenuCardPrefab(fixture.Presenter);
             GameObject canvas = Track(new GameObject("viewer-canvas",
                 typeof(RectTransform), typeof(Canvas)));
             fixture.Presenter.transform.SetParent(canvas.transform, false);
             Component modal = CreateDefinitionViewer(canvas.transform);
             UAInputCommandAdapter adapter = fixture.Presenter.gameObject
@@ -3871,20 +3927,28 @@ namespace FYP.UA.Networking.Tests
             return root.GetComponentsInChildren<Transform>(true)
                 .FirstOrDefault(item => item.name == safeKey);
         }
 
         private static GameObject ActionButton(UABattlePresenter presenter,
             string name)
         {
             return ActionButton(presenter.transform, name);
         }
 
+        private static GameObject ActionMenuRoot(UABattlePresenter presenter)
+        {
+            UAFieldCardActionMenu menu = GetField<UAFieldCardActionMenu>(
+                presenter, "fieldActionMenu");
+            Assert.That(menu, Is.Not.Null, "Action menu was not created.");
+            return menu.gameObject;
+        }
+
         private static GameObject ActionButton(Transform root, string name)
         {
             Button button = root.GetComponentsInChildren<Button>(true)
                 .FirstOrDefault(item => item.name == name);
             Assert.That(button, Is.Not.Null, $"Missing action button {name}.");
             return button.gameObject;
         }
 
         private static ZoneSnapshot Zone(params CardSnapshot[] cards)
         {
