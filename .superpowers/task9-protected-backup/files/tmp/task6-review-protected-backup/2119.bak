# Review package: 7101b8bc..cad05546

## Commits
cad05546 feat: inspect authorized undercards

## Files changed
 .../Network/Presentation/UABattlePresenter.cs      |  31 +++++-
 Assets/Tests/PlayMode/UABattlePresenterTests.cs    | 121 ++++++++++++++++++++-
 2 files changed, 150 insertions(+), 2 deletions(-)

## Diff
diff --git a/Assets/Script/Network/Presentation/UABattlePresenter.cs b/Assets/Script/Network/Presentation/UABattlePresenter.cs
index 2aa6c91c..106f75a1 100644
--- a/Assets/Script/Network/Presentation/UABattlePresenter.cs
+++ b/Assets/Script/Network/Presentation/UABattlePresenter.cs
@@ -843,26 +843,55 @@ public sealed class UABattlePresenter : MonoBehaviour
             .FirstOrDefault(card => string.Equals(
                 SafeKey(card.InstanceId, card.BackToken), presentationKey,
                 StringComparison.Ordinal) &&
                 !string.IsNullOrWhiteSpace(card.DefinitionId));
     }
 
     private IReadOnlyList<string> VisibleUnderCardDefinitionIds(
         CardSnapshot card)
     {
         return card.RaidLayers.Concat(card.FaceDownAttachments)
-            .Select(layer => layer.DefinitionId)
+            .Where(layer => !string.Equals(layer.InstanceId, card.InstanceId,
+                StringComparison.Ordinal))
+            .Select(VisibleLayerDefinitionId)
             .Where(id => !string.IsNullOrWhiteSpace(id)).ToArray();
     }
 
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
     private void OpenUnderCards(CardSnapshot card)
     {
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
     }
 
     private void UpdateBlockDecisionDialog(PlayerSnapshot snapshot,
         bool shouldShow)
     {
         if (!isActiveAndEnabled || !shouldShow)
         {
             HideBlockDecisionDialog();
             return;
         }
diff --git a/Assets/Tests/PlayMode/UABattlePresenterTests.cs b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
index 01e14625..92797595 100644
--- a/Assets/Tests/PlayMode/UABattlePresenterTests.cs
+++ b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
@@ -1694,20 +1694,96 @@ namespace FYP.UA.Networking.Tests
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
         [Test]
         public void AttackButtonSendsOneDeclareAttackCommand()
         {
             PresenterFixture fixture = CreatePresenterFixture();
             UseActionMenuCardPrefab(fixture.Presenter);
             UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                 .AddComponent<UAInputCommandAdapter>();
             var commands = new List<MatchCommand>();
             adapter.Configure(commands.Add, 0);
             SetField(adapter, "localCardTypeResolver",
@@ -3656,20 +3732,58 @@ namespace FYP.UA.Networking.Tests
                 typeof(RectTransform)));
             foreach (string name in new[] { "Front", "Back" })
             {
                 GameObject face = new GameObject(name, typeof(RectTransform),
                     typeof(CanvasRenderer), typeof(Image));
                 face.transform.SetParent(prefab.transform, false);
             }
             SetField(presenter, "cardPrefab", prefab);
         }
 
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
@@ -3754,21 +3868,26 @@ namespace FYP.UA.Networking.Tests
 
         private static Transform FindPresented(Transform root, string safeKey)
         {
             return root.GetComponentsInChildren<Transform>(true)
                 .FirstOrDefault(item => item.name == safeKey);
         }
 
         private static GameObject ActionButton(UABattlePresenter presenter,
             string name)
         {
-            Button button = presenter.GetComponentsInChildren<Button>(true)
+            return ActionButton(presenter.transform, name);
+        }
+
+        private static GameObject ActionButton(Transform root, string name)
+        {
+            Button button = root.GetComponentsInChildren<Button>(true)
                 .FirstOrDefault(item => item.name == name);
             Assert.That(button, Is.Not.Null, $"Missing action button {name}.");
             return button.gameObject;
         }
 
         private static ZoneSnapshot Zone(params CardSnapshot[] cards)
         {
             return new ZoneSnapshot(cards.Length, cards);
         }
 
