# Review package: 80c7615c..fd377d56

## Commits
fd377d56 fix: keep reused raid layers under card
baaed973 fix: present raid undercards upright

## Files changed
 .../Network/Presentation/UABattlePresenter.cs      | 43 ++++++++++-----
 Assets/Tests/PlayMode/UABattlePresenterTests.cs    | 62 +++++++++++++++++++---
 2 files changed, 87 insertions(+), 18 deletions(-)

## Diff
diff --git a/Assets/Script/Network/Presentation/UABattlePresenter.cs b/Assets/Script/Network/Presentation/UABattlePresenter.cs
index 4d91512b..5f25fe3d 100644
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
@@ -409,23 +411,24 @@ public sealed class UABattlePresenter : MonoBehaviour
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
@@ -518,47 +521,63 @@ public sealed class UABattlePresenter : MonoBehaviour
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
diff --git a/Assets/Tests/PlayMode/UABattlePresenterTests.cs b/Assets/Tests/PlayMode/UABattlePresenterTests.cs
index 9e2f30aa..d071a0ea 100644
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
@@ -2802,20 +2799,73 @@ namespace FYP.UA.Networking.Tests
 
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
