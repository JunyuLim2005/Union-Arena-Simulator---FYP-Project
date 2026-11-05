# Review package: fd377d56..7101b8bc

## Commits
7101b8bc feat: choose field card actions from menu

## Files changed
 .../Network/Presentation/UABattlePresenter.cs      |  69 +++++++++++
 .../Network/Presentation/UAFieldCardActionMenu.cs  | 126 +++++++++++++++++++++
 .../Presentation/UAFieldCardActionMenu.cs.meta     |   2 +
 .../Network/Presentation/UAInputCommandAdapter.cs  |  43 ++++---
 Assets/Tests/PlayMode/UABattlePresenterTests.cs    |  93 +++++++++++++++
 5 files changed, 315 insertions(+), 18 deletions(-)

## Diff
diff --git a/Assets/Script/Network/Presentation/UABattlePresenter.cs b/Assets/Script/Network/Presentation/UABattlePresenter.cs
index 5f25fe3d..2aa6c91c 100644
--- a/Assets/Script/Network/Presentation/UABattlePresenter.cs
+++ b/Assets/Script/Network/Presentation/UABattlePresenter.cs
@@ -69,20 +69,21 @@ public sealed class UABattlePresenter : MonoBehaviour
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
@@ -105,22 +106,25 @@ public sealed class UABattlePresenter : MonoBehaviour
         UpdateAttackPresentation(snapshot: null);
         if (apDrawCardButton != null)
             apDrawCardButton.gameObject.SetActive(false);
     }
 
     private void OnDestroy()
     {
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
         if (extraDrawDialog != null)
             extraDrawDialog.Hide();
         HideBlockDecisionDialog();
     }
@@ -771,31 +775,96 @@ public sealed class UABattlePresenter : MonoBehaviour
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
+            .Select(layer => layer.DefinitionId)
+            .Where(id => !string.IsNullOrWhiteSpace(id)).ToArray();
+    }
+
+    private void OpenUnderCards(CardSnapshot card)
+    {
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
index 00000000..d8a7c745
--- /dev/null
+++ b/Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs
@@ -0,0 +1,126 @@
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
index d071a0ea..01e14625 100644
--- a/Assets/Tests/PlayMode/UABattlePresenterTests.cs
+++ b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
@@ -1656,20 +1656,91 @@ namespace FYP.UA.Networking.Tests
 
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
@@ -3572,20 +3643,33 @@ namespace FYP.UA.Networking.Tests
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
         private T Track<T>(T item) where T : UnityEngine.Object
         {
             cleanup.Add(item);
             return item;
         }
 
         private static Transform Child(GameObject parent, string name,
             int slots = 0)
         {
             GameObject child = new GameObject(name);
@@ -3667,20 +3751,29 @@ namespace FYP.UA.Networking.Tests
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
+            Button button = presenter.GetComponentsInChildren<Button>(true)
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
 
