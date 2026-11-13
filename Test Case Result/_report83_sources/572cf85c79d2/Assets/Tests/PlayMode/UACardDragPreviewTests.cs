using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace FYP.UA.Networking.Tests
{
    public sealed class UACardDragPreviewTests
    {
        private GameObject root;
        private Canvas canvas;
        private Camera camera;
        private RectTransform hand, card;
        private Image face;
        private UAInputCommandAdapter adapter;
        private UAPresentedCardIntentRelay relay;
        private Sprite sprite;
        private Texture2D texture;
        private readonly List<MatchCommand> commands = new List<MatchCommand>();

        [TearDown]
        public void TearDown()
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            if (camera != null) UnityEngine.Object.DestroyImmediate(camera.gameObject);
            if (sprite != null) UnityEngine.Object.DestroyImmediate(sprite);
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            commands.Clear();
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        public void LocalHandDragFollowsPointerWithoutReparentingOrSubmitting(float scale, bool cameraMode)
        {
            Create(scale, cameraMode);
            Transform originalParent = card.parent;
            Vector3 originalPosition = card.localPosition;
            var pointer = Pointer();
            Vector2 originalCenter = ScreenCenter(face.rectTransform);
            relay.OnBeginDrag(pointer);
            Image ghost = Ghost();
            Assert.That(ghost, Is.Not.Null, "Dragging needs a visual above the hand's layout and mask.");
            Assert.That(ghost.sprite, Is.SameAs(sprite));
            pointer.position += new Vector2(160, 85);
            relay.OnDrag(pointer);
            Assert.That(Vector2.Distance(ScreenCenter(ghost.rectTransform), originalCenter + new Vector2(160, 85)), Is.LessThan(.1f));
            Assert.That(card.parent, Is.SameAs(originalParent));
            Assert.That(card.localPosition, Is.EqualTo(originalPosition));
            Assert.That(hand.childCount, Is.EqualTo(1));
            Assert.That(ghost.raycastTarget, Is.False);
            Assert.That(card.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(commands, Is.Empty);
            relay.OnEndDrag(pointer);
            Assert.That(ghost.gameObject.activeInHierarchy, Is.False);
            Assert.That(card.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
            Assert.That(card.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(commands, Is.Empty);
        }

        [TestCase(UAPhase.Move, CardZone.Hand, 0)]
        [TestCase(UAPhase.Attack, CardZone.FrontLine, 0)]
        [TestCase(UAPhase.Main, CardZone.Hand, 1)]
        [TestCase(UAPhase.Main, CardZone.Outside, 0)]
        [TestCase(UAPhase.Main, CardZone.Removed, 0)]
        public void ReadOnlyCardsCannotStartNativeDrag(UAPhase phase, CardZone zone, int active)
        {
            Create();
            adapter.ApplySnapshot(Snapshot(phase, active, zone));
            var pointer = Pointer();
            relay.OnBeginDrag(pointer);
            Assert.That(Ghost(), Is.Null);
            Assert.That(pointer.pointerDrag, Is.Null, "Denied native drags must not reach field slots.");
            Assert.That(commands, Is.Empty);
        }

        [TestCase("hidden")]
        [TestCase("opponent")]
        [TestCase("input")]
        [TestCase("finished")]
        public void UnavailableCardsCannotStartDrag(string reason)
        {
            Create();
            if (reason == "hidden") relay.BindDetail(null, null, false);
            if (reason == "opponent") relay.Bind(adapter, "back:opponent-secret");
            if (reason == "input") adapter.SetInputEnabled(false);
            if (reason == "finished") adapter.ApplySnapshot(Snapshot(outcome: MatchOutcome.PlayerZeroWon));
            var pointer = Pointer();
            relay.OnBeginDrag(pointer);
            Assert.That(Ghost(), Is.Null);
            Assert.That(pointer.pointerDrag, Is.Null);
        }

        [TestCase("input")]
        [TestCase("rejection")]
        [TestCase("disable")]
        [TestCase("rebind")]
        [TestCase("snapshot")]
        public void CancellationRestoresSourceAndPreventsLaterDrop(string reason)
        {
            Create();
            int ended = 0;
            adapter.CardDragEnded += _ => ended++;
            CanvasGroup group = card.GetComponent<CanvasGroup>();
            group.alpha = .7f;
            var pointer = Pointer();
            relay.OnBeginDrag(pointer);
            Assert.That(Ghost().gameObject.activeSelf, Is.True);
            switch (reason)
            {
                case "input": adapter.SetInputEnabled(false); break;
                case "rejection": adapter.NotifyCommandRejected(RejectReason.WrongPhase); break;
                case "disable": card.gameObject.SetActive(false); break;
                case "rebind": relay.Bind(adapter, "instance:other"); break;
                case "snapshot": relay.ResetHover(); break;
            }
            Assert.That(Ghost().gameObject.activeSelf, Is.False);
            Assert.That(pointer.pointerDrag, Is.Null);
            Assert.That(ended, Is.EqualTo(1), "Cancellation must end tutorial drag state even when native endDrag is suppressed.");
            Assert.That(group.alpha, Is.EqualTo(.7f).Within(.001f));
            Assert.That(group.blocksRaycasts, Is.True);
            relay.OnEndDrag(pointer);
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(commands, Is.Empty);
        }

        [UnityTest]
        public IEnumerator PhaseChangeCancelsEvenWithoutPresenterReconciliation()
        {
            Create();
            var pointer = Pointer();
            relay.OnBeginDrag(pointer);
            adapter.ApplySnapshot(Snapshot(UAPhase.Attack));
            yield return null;
            Assert.That(Ghost().gameObject.activeSelf, Is.False);
            Assert.That(pointer.pointerDrag, Is.Null);
        }

        [Test]
        public void AnotherPointerCannotMoveOrEndTheActivePreview()
        {
            Create();
            int ended = 0;
            adapter.CardDragEnded += _ => ended++;
            var first = Pointer();
            relay.OnBeginDrag(first);
            Vector2 position = ScreenCenter(Ghost().rectTransform);
            var second = Pointer();
            second.pointerId = 2;
            second.position += new Vector2(300, 150);
            relay.OnBeginDrag(second);
            relay.OnDrag(second);
            relay.OnEndDrag(second);
            Assert.That(second.pointerDrag, Is.Null);
            Assert.That(first.pointerDrag, Is.SameAs(card.gameObject));
            Assert.That(Ghost().gameObject.activeSelf, Is.True);
            Assert.That(ended, Is.Zero);
            Assert.That(Vector2.Distance(ScreenCenter(Ghost().rectTransform), position), Is.LessThan(.1f));
            relay.OnEndDrag(first);
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(Ghost().gameObject.activeSelf, Is.False);
        }

        [Test]
        public void DisclosedCardCanDragWhileArtworkIsStillLoading()
        {
            Create();
            face.sprite = null;
            int started = 0;
            adapter.CardDragStarted += _ => started++;
            var pointer = Pointer();
            relay.OnBeginDrag(pointer);
            Assert.That(started, Is.EqualTo(1));
            Assert.That(pointer.pointerDrag, Is.SameAs(card.gameObject));
            Assert.That(Ghost(), Is.Not.Null);
            Assert.That(Ghost().sprite, Is.Null);
        }

        [Test]
        public void FieldMoveKeepsNativePayloadAndUsesExistingDropCommand()
        {
            Create();
            adapter.ApplySnapshot(Snapshot(UAPhase.Move, zone: CardZone.FrontLine));
            card.localRotation = Quaternion.Euler(0, 0, 90);
            var pointer = Pointer();
            relay.OnBeginDrag(pointer);
            Assert.That(Quaternion.Angle(Ghost().transform.rotation, face.transform.rotation), Is.LessThan(.1f));
            Assert.That(pointer.pointerDrag, Is.SameAs(card.gameObject));
            Assert.That(commands, Is.Empty);
            adapter.ReportDropIntent("instance:own-hand", CardZone.EnergyLine, targetSlot: 2);
            relay.OnEndDrag(pointer);
            Assert.That(commands.Count, Is.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<MoveCardsCommand>());
            Assert.That(card.parent, Is.SameAs(hand));
        }

        [Test]
        public void HoveredDragKeepsPickedSizeAndReusesPreviewOnNextDrag()
        {
            Create();
            Vector3 basePosition = card.localPosition;
            relay.OnPointerEnter(Pointer());
            var pointer = Pointer();
            Vector2 pickedCenter = ScreenCenter(face.rectTransform);
            relay.OnBeginDrag(pointer);
            Image ghost = Ghost();
            Assert.That(ghost.rectTransform.rect.size, Is.EqualTo(new Vector2(120, 168)));
            Assert.That(Vector2.Distance(ScreenCenter(ghost.rectTransform), pickedCenter), Is.LessThan(.1f));
            Assert.That(card.localScale, Is.EqualTo(Vector3.one));
            Assert.That(card.localPosition, Is.EqualTo(basePosition));
            relay.OnEndDrag(pointer);
            relay.OnBeginDrag(Pointer());
            Assert.That(Ghost(), Is.SameAs(ghost));
            Assert.That(ghost.rectTransform.rect.size, Is.EqualTo(new Vector2(100, 140)));
        }

        private void Create(float scale = 1, bool cameraMode = false)
        {
            root = new GameObject("drag-canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = scale;
            if (cameraMode)
            {
                camera = new GameObject("drag-camera", typeof(Camera)).GetComponent<Camera>();
                camera.orthographic = true;
                camera.transform.position = new Vector3(0, 0, -10);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
            }
            adapter = root.AddComponent<UAInputCommandAdapter>();
            adapter.Configure(commands.Add, 0);
            adapter.ApplySnapshot(Snapshot());
            hand = Rect(root.transform, "Hand", new Vector2(-120, -120), new Vector2(500, 180));
            hand.gameObject.AddComponent<HorizontalLayoutGroup>().childControlWidth = false;
            card = Rect(hand, "Card", Vector2.zero, new Vector2(100, 140));
            card.gameObject.AddComponent<CanvasGroup>();
            RectTransform imageRect = Rect(card, "Front", Vector2.zero, new Vector2(100, 140));
            face = imageRect.gameObject.AddComponent<Image>();
            texture = new Texture2D(2, 3);
            sprite = Sprite.Create(texture, new Rect(0, 0, 2, 3), new Vector2(.5f, .5f));
            face.sprite = sprite;
            relay = card.gameObject.AddComponent<UAPresentedCardIntentRelay>();
            relay.Bind(adapter, "instance:own-hand");
            relay.BindDetail(null, "DEF/OWN", true);
            scaler.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
            Canvas.ForceUpdateCanvases();
        }
        private PointerEventData Pointer() => new PointerEventData(null)
        {
            pointerId = -1, pointerDrag = card.gameObject,
            position = ScreenCenter(face.rectTransform) + new Vector2(14, -18),
            pressPosition = ScreenCenter(face.rectTransform) + new Vector2(14, -18),
            button = PointerEventData.InputButton.Left
        };
        private Image Ghost() => root.GetComponentsInChildren<Image>(true).FirstOrDefault(image => image.name == "Card Drag Preview");
        private Vector2 ScreenCenter(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
        private static PlayerSnapshot Snapshot(UAPhase phase = UAPhase.Main, int active = 0,
            CardZone zone = CardZone.Hand, MatchOutcome outcome = MatchOutcome.InProgress)
        {
            var id = new PlayerId(0);
            var card = new CardSnapshot("own-hand", "DEF/OWN", null, id, id, zone, -1,
                CardOrientation.Active, false, Array.Empty<CardLayerSnapshot>(), Array.Empty<CardLayerSnapshot>(), Array.Empty<CardModifierSnapshot>());
            ZoneSnapshot empty = new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
            ZoneSnapshot one = new ZoneSnapshot(1, new[] { card });
            var own = new PlayerStateSnapshot(id, 3, 3, 0, 1, empty,
                zone == CardZone.Hand ? one : empty, empty, empty,
                zone == CardZone.FrontLine ? one : empty, zone == CardZone.EnergyLine ? one : empty,
                zone == CardZone.Outside ? one : empty, zone == CardZone.Removed ? one : empty);
            var opponent = new PlayerStateSnapshot(new PlayerId(1), 3, 3, 0, 1, empty, empty, empty, empty, empty, empty, empty, empty);
            return new PlayerSnapshot("drag-test", 1, 2, new PlayerId(active), phase, AttackStep.None,
                outcome, null, new[] { own, opponent }, null, null, null, null, null, null, null);
        }
    }
}
