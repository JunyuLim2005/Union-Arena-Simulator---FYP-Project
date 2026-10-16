using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using FYP.CardContent;
using FYP.UA.MatchCore;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.Networking.Tests
{
    public sealed class UACombatAnimationTests
    {
        [UnityTest]
        public IEnumerator RetirementLiftsFlashesAndReachesLocalOutside() =>
            CheckRetirementFlight(0, 0, true);

        [UnityTest]
        public IEnumerator RetirementReachesOpponentOutside() =>
            CheckRetirementFlight(0, 1, true);

        [UnityTest]
        public IEnumerator RetirementUsesLocalOutsideWhenLocalSeatIsOne() =>
            CheckRetirementFlight(1, 1, true);

        [UnityTest]
        public IEnumerator RetirementWithoutOutsideAnchorUsesTimedEdgeFlight() =>
            CheckRetirementFlight(0, 0, false);

        private static IEnumerator CheckRetirementFlight(int localSeat, int owner,
            bool configureAnchors)
        {
            var f = new EntryControllerFixture(configureAnchors, localSeat);
            try
            {
                f.Target.anchoredPosition = new Vector2(-140f, owner == localSeat ? -40f : 40f);
                f.Anchors[owner == localSeat ? 2 : 3].pivot = Vector2.zero;
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:retiring", owner) }, _ => f.Target.gameObject);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Vector2 start = proxy.Rect.anchoredPosition;
                Vector3 scale = proxy.Rect.localScale;
                var overlay = (RectTransform)proxy.Rect.parent;
                Vector2 outside = configureAnchors
                    ? (Vector2)overlay.InverseTransformPoint(f.Anchors[owner == localSeat ? 2 : 3]
                        .TransformPoint(f.Anchors[owner == localSeat ? 2 : 3].rect.center))
                    : new Vector2(overlay.rect.xMin * 0.72f,
                        (owner == localSeat ? overlay.rect.yMin : overlay.rect.yMax) * 0.72f);
                int completed = 0;
                float began = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed++);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(proxy.Rect != null, Is.True, "Retirement must retain its proxy while lifting.");
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
                Assert.That((proxy.Rect.anchoredPosition.y - start.y) *
                    (owner == localSeat ? 1f : -1f), Is.GreaterThan(20f));
                Assert.That(proxy.Rect.localScale.x, Is.GreaterThan(scale.x));
                Assert.That(f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Any(label => label.text == "RETIRE!"), Is.True);
                Vector2 lifted = proxy.Rect.anchoredPosition;
                yield return new WaitForSecondsRealtime(0.35f);
                Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, lifted), Is.GreaterThan(2f));
                Assert.That(proxy.Rect.localScale.x, Is.LessThan(scale.x));
                while (Time.realtimeSinceStartup - began < 1.12f)
                    yield return null;
                Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, outside),
                    Is.LessThan(Vector2.Distance(start, outside) * 0.2f));
                Assert.That(proxy.Group.alpha, Is.LessThan(0.4f));
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 2f)
                    yield return null;
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(Time.realtimeSinceStartup - began, Is.InRange(1.1f, 1.55f));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
                Assert.That(f.Target.anchoredPosition, Is.EqualTo(start));
                Assert.That(f.Target.parent, Is.SameAs(f.Canvas.transform));
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator RetirementWithoutVisualShowsTimedOutsideFallback() =>
            CheckRetirementFallback(true);

        [UnityTest]
        public IEnumerator RetirementWithoutVisualOrAnchorShowsTimedEdgeFallback() =>
            CheckRetirementFallback(false);

        private static IEnumerator CheckRetirementFallback(bool configureAnchors)
        {
            var f = new EntryControllerFixture(configureAnchors);
            try
            {
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:missing", 1) }, _ => null);
                Assert.That(sequence, Is.Not.Null, "Missing visuals must retain Retirement cues.");
                int completed = 0;
                int cueCompleted = 0;
                float began = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed++, onCueCompleted: _ => cueCompleted++);
                TextMeshProUGUI label = f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Single(item => item.text == "RETIRE!");
                var overlay = (RectTransform)label.rectTransform.parent;
                Vector2 expected = configureAnchors
                    ? (Vector2)overlay.InverseTransformPoint(f.Anchors[3].TransformPoint(f.Anchors[3].rect.center))
                    : new Vector2(overlay.rect.xMin * 0.72f, overlay.rect.yMax * 0.72f);
                Assert.That(Vector2.Distance(label.rectTransform.anchoredPosition, expected), Is.LessThan(0.01f));
                Assert.That(f.Canvas.GetComponentsInChildren<Image>(true)
                    .Any(image => image.name == "Combat Impact Flash"), Is.True);
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.That(completed, Is.Zero);
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 2f)
                    yield return null;
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(cueCompleted, Is.EqualTo(1));
                Assert.That(Time.realtimeSinceStartup - began, Is.InRange(1.1f, 1.55f));
                yield return null;
                Assert.That(label == null, Is.True);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator RetirementCuesPlaySequentiallyAndNotifyInOrder()
        {
            var f = new EntryControllerFixture();
            try
            {
                string[] keys = { "instance:first", "instance:second" };
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    keys.Select(key => RetirementCue(key, 0)),
                    key => key == keys[0] ? f.Target.gameObject : f.SecondTarget.gameObject);
                var completedKeys = new List<string>();
                int completed = 0;
                float began = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed++,
                    onCueCompleted: cue => completedKeys.Add(cue.DestinationKey));
                yield return new WaitForSecondsRealtime(0.7f);
                Assert.That(sequence.Cues[0].Proxies.Single().Rect != null, Is.True);
                Assert.That(sequence.Cues[0].Proxies.Single().Rect.gameObject.activeSelf, Is.True);
                Assert.That(sequence.Cues[1].Proxies.Single().Rect.gameObject.activeSelf, Is.False);
                Assert.That(completedKeys, Is.Empty);
                yield return new WaitForSecondsRealtime(0.75f);
                Assert.That(completedKeys, Is.EqualTo(keys.Take(1)));
                Assert.That(sequence.Cues[0].Proxies.Single().Rect.gameObject.activeSelf, Is.False);
                Assert.That(sequence.Cues[1].Proxies.Single().Rect.gameObject.activeSelf, Is.True);
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 3f)
                    yield return null;
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(completedKeys, Is.EqualTo(keys));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator RetirementCancellationClearsProxiesAndNotifiesOnlyOnce()
        {
            var f = new EntryControllerFixture();
            try
            {
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:retiring", 0) }, _ => f.Target.gameObject);
                int cancelled = 0;
                int completed = 0;
                f.Controller.Enqueue(sequence, () => completed++, () => cancelled++);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(f.Controller.IsPlaying, Is.True);
                f.Controller.CancelAll();
                f.Controller.CancelAll();
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
                Assert.That(cancelled, Is.EqualTo(1));
                Assert.That(completed, Is.Zero);
                yield return null;
                Assert.That(f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true), Is.Empty);
            }
            finally { f.Dispose(); }
        }

        [Test]
        public void RetirementRaidCopiesWholeStackIntoOneNonInteractiveProxy()
        {
            var f = new EntryControllerFixture();
            try
            {
                var layers = new GameObject("RaidLayers", typeof(RectTransform));
                layers.transform.SetParent(f.Target, false);
                var body = new GameObject("body", typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(Image), typeof(CanvasGroup), typeof(Button));
                body.transform.SetParent(layers.transform, false);
                body.GetComponent<Image>().sprite = f.Face;
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:raid", 0) }, _ => f.Target.gameObject);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Assert.That(f.Controller.LiveProxyCount, Is.EqualTo(1));
                Transform clone = proxy.Rect.Find("Retirement Stack");
                Assert.That(clone, Is.Not.Null, "Retirement must copy the visual root, including RaidLayers.");
                Assert.That(clone.Find("RaidLayers/body"), Is.Not.Null);
                Assert.That(clone.GetComponentsInChildren<Image>(true).Length, Is.EqualTo(2));
                Assert.That(proxy.Image, Is.SameAs(clone.GetComponent<Image>()));
                Assert.That(proxy.SourceImage, Is.SameAs(f.Target.GetComponent<Image>()));
                Assert.That(clone.GetComponentsInChildren<Image>(true).All(image => image.enabled && !image.raycastTarget), Is.True);
                Assert.That(clone.GetComponentsInChildren<CanvasGroup>(true).All(group => !group.blocksRaycasts && !group.interactable), Is.True);
                Assert.That(clone.GetComponentInChildren<Button>(true).enabled, Is.False);
                Assert.That(f.Target.Find("RaidLayers/body"), Is.SameAs(body.transform));
                Assert.That(f.Target.parent, Is.SameAs(f.Canvas.transform));
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator RetirementRaidWaitsForLoadingTopCardWhenBodyAlreadyHasSprite()
        {
            var f = new EntryControllerFixture();
            var pending = new CancellationTokenSource();
            Sprite topFace = Sprite.Create(f.Face.texture, new Rect(0, 0, 2, 2), Vector2.one);
            try
            {
                Image top = f.Target.GetComponent<Image>();
                top.sprite = null;
                CardArtBinder binder = f.Target.gameObject.AddComponent<CardArtBinder>();
                SetField(binder, "bindCancellation", pending);
                var layers = new GameObject("RaidLayers", typeof(RectTransform));
                layers.transform.SetParent(f.Target, false);
                var body = new GameObject("body", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                body.transform.SetParent(layers.transform, false);
                body.GetComponent<Image>().sprite = f.Face;
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:raid", 0) }, _ => f.Target.gameObject);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Vector2 start = proxy.Rect.anchoredPosition;
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(proxy.Rect.anchoredPosition, Is.EqualTo(start),
                    "The loaded Body must not bypass the Raid top card's art wait.");
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.False);
                Assert.That(proxy.SourceImage, Is.SameAs(top));
                Transform clone = proxy.Rect.Find("Retirement Stack");
                Image clonedTop = clone.GetComponent<Image>();
                Image clonedBody = clone.Find("RaidLayers/body").GetComponent<Image>();
                Assert.That(proxy.Image, Is.SameAs(clonedTop));
                Assert.That(clonedBody.sprite, Is.SameAs(f.Face));
                top.sprite = topFace;
                SetField(binder, "bindCancellation", null);
                yield return null;
                yield return null;
                Assert.That(clonedTop.sprite, Is.SameAs(topFace));
                Assert.That(clonedBody.sprite, Is.SameAs(f.Face));
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
                float began = Time.realtimeSinceStartup;
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 2f)
                    yield return null;
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally
            {
                f.Dispose();
                pending.Dispose();
                UnityEngine.Object.DestroyImmediate(topFace);
            }
        }

        [UnityTest]
        public IEnumerator RetirementRaidWaitsForLoadingBodyAndCopiesFinalSprite()
        {
            var f = new EntryControllerFixture();
            var pending = new CancellationTokenSource();
            Sprite bodyFace = Sprite.Create(f.Face.texture,
                new Rect(0, 0, 2, 2), Vector2.one);
            try
            {
                var layers = new GameObject("RaidLayers", typeof(RectTransform));
                layers.transform.SetParent(f.Target, false);
                var body = new GameObject("body", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                body.transform.SetParent(layers.transform, false);
                Image sourceBody = body.GetComponent<Image>();
                sourceBody.sprite = null;
                CardArtBinder binder = body.AddComponent<CardArtBinder>();
                SetField(binder, "bindCancellation", pending);
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:raid", 1) },
                    _ => f.Target.gameObject);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Image clonedTop = proxy.Rect.Find("Retirement Stack")
                    .GetComponent<Image>();
                Image clonedBody = proxy.Rect.Find("Retirement Stack/RaidLayers/body")
                    .GetComponent<Image>();
                Vector2 start = proxy.Rect.anchoredPosition;
                f.Controller.Enqueue(sequence);

                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(proxy.Rect.anchoredPosition, Is.EqualTo(start));
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.False,
                    "A ready top card must not start moving before its Raid Body art loads.");
                sourceBody.sprite = bodyFace;
                SetField(binder, "bindCancellation", null);
                yield return null;
                yield return null;
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
                Assert.That(clonedBody.sprite, Is.SameAs(bodyFace));
                Assert.That(clonedTop.sprite, Is.SameAs(f.Face));
                f.Controller.CancelAll();
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally
            {
                f.Dispose();
                pending.Dispose();
                UnityEngine.Object.DestroyImmediate(bodyFace);
            }
        }

        [UnityTest]
        public IEnumerator RetirementWaitsForPublicArtAndCopiesFinalSprite()
        {
            var f = new EntryControllerFixture();
            var pending = new CancellationTokenSource();
            try
            {
                Image source = f.Target.GetComponent<Image>();
                source.sprite = null;
                CardArtBinder binder = f.Target.gameObject.AddComponent<CardArtBinder>();
                SetField(binder, "bindCancellation", pending);
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:retiring", 0) }, _ => f.Target.gameObject);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Vector2 start = proxy.Rect.anchoredPosition;
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(proxy.Rect != null, Is.True);
                Assert.That(proxy.Rect.anchoredPosition, Is.EqualTo(start));
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.False);
                source.sprite = f.Face;
                SetField(binder, "bindCancellation", null);
                yield return null;
                yield return null;
                Assert.That(proxy.Image.sprite, Is.SameAs(f.Face));
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
                float began = Time.realtimeSinceStartup;
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 2f)
                    yield return null;
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); pending.Dispose(); }
        }

        [UnityTest]
        public IEnumerator DefeatedBlockerReachesOpponentOutsideDuringExistingResult() =>
            CheckBlockOutside(false);

        [TestCase(false)]
        [TestCase(true)]
        public void RaidBlockCopiesOnlyDefeatedStackIntoOneLogicalProxy(bool attackerDefeated)
        {
            var f = new EntryControllerFixture();
            try
            {
                foreach (RectTransform target in new[] { f.Target, f.SecondTarget })
                {
                    var layers = new GameObject("RaidLayers", typeof(RectTransform));
                    layers.transform.SetParent(target, false);
                    var body = new GameObject("body", typeof(RectTransform), typeof(Image));
                    body.transform.SetParent(layers.transform, false);
                    body.transform.localPosition = new Vector3(0f, -16f);
                    body.GetComponent<Image>().sprite = f.Face;
                }
                string defeated = attackerDefeated ? "instance:attacker" : "instance:blocker";
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker", "instance:blocker" }, defeated);
                UACombatPreparedSequence sequence = f.Controller.Prepare(new[] { cue },
                    key => key == "instance:attacker" ? f.Target.gameObject : f.SecondTarget.gameObject);
                Assert.That(sequence.Cues.Select(item => item.Cue.Type),
                    Is.EqualTo(new[] { UACombatAnimationCueType.Block }));
                Assert.That(f.Controller.LiveProxyCount, Is.EqualTo(2));
                UACombatVisualProxy loser = sequence.Cues.Single().Proxies.Single(proxy => proxy.Key == defeated);
                Transform stack = loser.Rect.Find("Retirement Stack");
                Assert.That(stack, Is.Not.Null, "A Raid defeated by Block must carry its Body.");
                Assert.That(stack.Find("RaidLayers/body").localPosition.y, Is.EqualTo(-16f));
                Assert.That(stack.GetComponentsInChildren<Image>().Length, Is.EqualTo(2));
                Assert.That(sequence.Cues.Single().Proxies.Single(proxy => proxy.Key != defeated)
                    .Rect.Find("Retirement Stack"), Is.Null, "The survivor keeps the existing single-image proxy.");
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator OrdinaryBlockWaitsForDefeatedPublicTopArtAtResult()
        {
            var f = new EntryControllerFixture();
            var pending = new CancellationTokenSource();
            try
            {
                Image source = f.SecondTarget.GetComponent<Image>();
                source.sprite = null;
                CardArtBinder binder = source.gameObject.AddComponent<CardArtBinder>();
                SetField(binder, "bindCancellation", pending);
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker", "instance:blocker" }, "instance:blocker");
                UACombatPreparedSequence sequence = f.Controller.Prepare(new[] { cue },
                    key => key == "instance:attacker" ? f.Target.gameObject : f.SecondTarget.gameObject);
                UACombatVisualProxy loser = sequence.Cues.Single().Proxies.Last();
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(2.4f);
                Assert.That(loser.Group.alpha, Is.EqualTo(1f), "Public art must be ready before the result flight.");
                Vector2 impact = loser.Rect.anchoredPosition;
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(loser.Rect.anchoredPosition, Is.EqualTo(impact));
                source.sprite = f.Face;
                SetField(binder, "bindCancellation", null);
                yield return null;
                yield return null;
                Assert.That(loser.Image.sprite, Is.SameAs(f.Face));
                float deadline = Time.realtimeSinceStartup + 1.5f;
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); pending.Dispose(); }
        }

        [UnityTest]
        public IEnumerator BlockPublicArtWaitCancelClearsProxies() => CheckBlockArtWaitCancellation("cancel");

        [UnityTest]
        public IEnumerator BlockPublicArtWaitDisableClearsProxies() => CheckBlockArtWaitCancellation("disable");

        [UnityTest]
        public IEnumerator BlockPublicArtWaitDestroyClearsProxies() => CheckBlockArtWaitCancellation("destroy");

        private static IEnumerator CheckBlockArtWaitCancellation(string action)
        {
            var f = new EntryControllerFixture();
            var pending = new CancellationTokenSource();
            try
            {
                CardArtBinder binder = f.SecondTarget.gameObject.AddComponent<CardArtBinder>();
                SetField(binder, "bindCancellation", pending);
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker", "instance:blocker" }, "instance:blocker");
                UACombatPreparedSequence sequence = f.Controller.Prepare(new[] { cue },
                    key => key == "instance:attacker" ? f.Target.gameObject : f.SecondTarget.gameObject);
                int completed = 0;
                int cancelled = 0;
                f.Controller.Enqueue(sequence, () => completed++, () => cancelled++);
                yield return new WaitForSecondsRealtime(2.4f);
                Assert.That(sequence.Cues.Single().Proxies.Last().Group.alpha, Is.EqualTo(1f));
                if (action == "cancel") f.Controller.CancelAll();
                else if (action == "disable") f.Controller.enabled = false;
                else UnityEngine.Object.Destroy(f.Controller);
                yield return null;
                Assert.That(cancelled, Is.EqualTo(1));
                Assert.That(completed, Is.Zero);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Canvas.GetComponentsInChildren<Transform>(true)
                    .Any(rect => rect.name.StartsWith("Combat Proxy ", StringComparison.Ordinal)), Is.False);
            }
            finally { f.Dispose(); pending.Dispose(); }
        }

        [UnityTest]
        public IEnumerator DefeatedAttackerReachesLocalOutsideAndStaysThereDuringReturn() =>
            CheckBlockOutside(true);

        [UnityTest]
        public IEnumerator SurvivingBlockPairReturnsToOriginalPositions() =>
            CheckBlockOutside(null);

        private static IEnumerator CheckBlockOutside(bool? attackerDefeated)
        {
            var f = new EntryControllerFixture();
            try
            {
                f.Target.anchoredPosition = new Vector2(-180f, -120f);
                f.SecondTarget.anchoredPosition = new Vector2(180f, 120f);
                string defeated = attackerDefeated.HasValue
                    ? (attackerDefeated.Value ? "instance:attacker" : "instance:blocker") : null;
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker", "instance:blocker" }, defeated);
                UACombatPreparedSequence sequence = f.Controller.Prepare(new[] { cue },
                    key => key == "instance:attacker" ? f.Target.gameObject : f.SecondTarget.gameObject);
                var attacker = sequence.Cues.Single().Proxies[0];
                var blocker = sequence.Cues.Single().Proxies[1];
                Vector2 attackerStart = attacker.Rect.anchoredPosition;
                Vector2 blockerStart = blocker.Rect.anchoredPosition;
                float began = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence);
                while (Time.realtimeSinceStartup - began < 2.82f)
                    yield return null;
                if (attackerDefeated.HasValue)
                {
                    UACombatVisualProxy loser = attackerDefeated.Value ? attacker : blocker;
                    RectTransform anchor = f.Anchors[attackerDefeated.Value ? 2 : 3];
                    Vector2 outside = loser.Rect.parent.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
                    Assert.That(Vector2.Distance(loser.Rect.anchoredPosition, outside), Is.LessThan(1f));
                    Assert.That(loser.Rect.localScale.x, Is.EqualTo(0.42f).Within(0.01f));
                    Assert.That(loser.Group.alpha, Is.Zero);
                }
                else
                {
                    while (Time.realtimeSinceStartup - began < 2.99f)
                        yield return null;
                    Assert.That(Vector2.Distance(attacker.Rect.anchoredPosition, attackerStart), Is.LessThan(2f));
                    Assert.That(Vector2.Distance(blocker.Rect.anchoredPosition, blockerStart), Is.LessThan(2f));
                }
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 3.6f)
                    yield return null;
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(Time.realtimeSinceStartup - began, Is.InRange(2.8f, 3.5f));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        private static UACombatAnimationCue RetirementCue(string key, int owner) =>
            new UACombatAnimationCue(UACombatAnimationCueType.Retirement,
                new PlayerId(owner), new PlayerId(owner), new[] { key },
                destinationKey: key, retirementSourceZone: CardZone.FrontLine,
                retirementSourceSlot: 1);

        [UnityTest]
        public IEnumerator EntrySlidesFromAnchorAndSettlesInAboutOnePointTwoSeconds()
        {
            var f = new EntryControllerFixture();
            try
            {
                f.Anchors[0].anchoredPosition = new Vector2(0f, -260f);
                f.Target.anchoredPosition = new Vector2(120f, 40f);
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { EntryCue("instance:entry", 0, CardZone.Hand) },
                    _ => f.Target.gameObject);
                bool completed = false;
                float started = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed = true);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Assert.That(proxy.Rect, Is.Not.Null, "Entry must retain its moving proxy.");
                Assert.That(proxy.Group.alpha, Is.Zero);
                Assert.That(proxy.Rect.localScale.x,
                    Is.EqualTo(f.Target.localScale.x * 0.84f).Within(0.001f));
                Assert.That(proxy.Image.sprite, Is.SameAs(f.Face));
                yield return null;
                Assert.That(proxy.Rect, Is.Not.Null, "Entry must animate rather than complete immediately.");
                Assert.That(proxy.Rect.anchoredPosition.y, Is.LessThan(-180f));
                float peakScale = 0f;
                bool sawFlash = false;
                while (Time.realtimeSinceStartup - started < 0.82f)
                {
                    peakScale = Mathf.Max(peakScale,
                        proxy.Rect.localScale.x / f.Target.localScale.x);
                    sawFlash |= f.Canvas.GetComponentsInChildren<Image>(true)
                        .Any(image => image.name == "Combat Impact Flash" &&
                            image.gameObject.activeInHierarchy && image.color.a > 0f);
                    yield return null;
                }
                Assert.That(peakScale, Is.EqualTo(1.08f).Within(0.01f),
                    "Entry must reach about 108% before settling.");
                Assert.That(sawFlash, Is.True, "Arrival must show the impact Flash.");
                Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition,
                    f.Target.anchoredPosition), Is.LessThan(30f));
                Assert.That(proxy.Rect.localScale.x,
                    Is.GreaterThan(f.Target.localScale.x * 1.02f));
                Assert.That(proxy.Group.alpha, Is.EqualTo(1f));
                while (Time.realtimeSinceStartup - started < 1.12f)
                    yield return null;
                Assert.That(f.Canvas.GetComponentsInChildren<Image>(true)
                    .Any(image => image.name == "Combat Impact Flash"), Is.False,
                    "The arrival Flash must disappear before the hold finishes.");
                Assert.That(proxy.Rect.localScale.x,
                    Is.EqualTo(f.Target.localScale.x).Within(0.001f));
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True,
                    "The settled card must hold before it disappears.");
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - started < 2f)
                    yield return null;
                Assert.That(completed, Is.True);
                Assert.That(Time.realtimeSinceStartup - started, Is.InRange(1.1f, 1.5f));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator EntryUsesLocalHandAnchor() => EntryStartsAtSource(0, CardZone.Hand);

        [UnityTest]
        public IEnumerator EntryUsesRemoteHandAnchor() => EntryStartsAtSource(1, CardZone.Hand);

        [UnityTest]
        public IEnumerator EntryUsesLocalOutsideAnchor() => EntryStartsAtSource(0, CardZone.Outside);

        [UnityTest]
        public IEnumerator EntryUsesRemoteOutsideAnchor() => EntryStartsAtSource(1, CardZone.Outside);

        [UnityTest]
        public IEnumerator EntryUsesLocalRemovedAnchor() => EntryStartsAtSource(0, CardZone.Removed);

        [UnityTest]
        public IEnumerator EntryUsesRemoteRemovedAnchor() => EntryStartsAtSource(1, CardZone.Removed);

        private static IEnumerator EntryStartsAtSource(int seat, CardZone zone)
        {
            var f = new EntryControllerFixture();
            try
            {
                int index = (zone == CardZone.Hand ? 0 : zone == CardZone.Outside ? 2 : 4) + seat;
                // Use a non-centred pivot to verify the area centre, not its origin.
                f.Anchors[index].pivot = Vector2.zero;
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { EntryCue("instance:entry", seat, zone) }, _ => f.Target.gameObject);
                f.Controller.Enqueue(sequence);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Assert.That(proxy.Rect, Is.Not.Null, "Entry must play from the selected source.");
                Vector2 expected = proxy.Rect.parent.InverseTransformPoint(
                    f.Anchors[index].TransformPoint(f.Anchors[index].rect.center));
                Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, expected), Is.LessThan(0.01f));
                Assert.That(proxy.Image.sprite, Is.SameAs(f.Face));
                if (seat == 1 && zone == CardZone.Hand)
                    Assert.That(proxy.Rect.anchoredPosition.y, Is.GreaterThan(180f));
                yield return null;
                f.Controller.CancelAll();
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator EntryWithoutLocalAnchorStartsAtLowerOverlayEdge() => EntryStartsAtEdge(1);

        [UnityTest]
        public IEnumerator EntryWithoutRemoteAnchorStartsAtUpperOverlayEdge() => EntryStartsAtEdge(0);

        private static IEnumerator EntryStartsAtEdge(int seat)
        {
            var f = new EntryControllerFixture(configureAnchors: false, localSeat: 1);
            try
            {
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { EntryCue("instance:entry", seat, CardZone.Hand) }, _ => f.Target.gameObject);
                f.Controller.Enqueue(sequence);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                Assert.That(proxy.Rect, Is.Not.Null, "Entry must support absent scene anchors.");
                var overlay = (RectTransform)proxy.Rect.parent;
                Assert.That(proxy.Rect.anchoredPosition.x, Is.Zero);
                Assert.That(proxy.Rect.anchoredPosition.y,
                    Is.EqualTo(seat == 1 ? overlay.rect.yMin : overlay.rect.yMax).Within(0.01f));
                yield return null;
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator EntryCuesPlayOneCardAtATimeAndNotifyInOrder()
        {
            var f = new EntryControllerFixture();
            try
            {
                var keys = new[] { "instance:first", "instance:second" };
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    keys.Select(key => EntryCue(key, 0, CardZone.Hand)),
                    key => key == keys[0] ? f.Target.gameObject : f.SecondTarget.gameObject);
                var completedKeys = new List<string>();
                bool completed = false;
                float started = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed = true,
                    onCueCompleted: cue => completedKeys.Add(cue.DestinationKey));
                yield return new WaitForSecondsRealtime(0.7f);
                Assert.That(sequence.Cues[0].Proxies.Single().Rect != null, Is.True,
                    "Entry queue must retain the first proxy while it plays.");
                Assert.That(sequence.Cues[0].Proxies.Single().Rect.gameObject.activeSelf, Is.True);
                Assert.That(sequence.Cues[1].Proxies.Single().Rect.gameObject.activeSelf, Is.False);
                Assert.That(completedKeys, Is.Empty);
                while (Time.realtimeSinceStartup - started < 1.5f)
                    yield return null;
                Assert.That(sequence.Cues[0].Proxies.Single().Rect.gameObject.activeSelf, Is.False);
                Assert.That(sequence.Cues[1].Proxies.Single().Rect.gameObject.activeSelf, Is.True);
                Assert.That(completedKeys, Is.EqualTo(keys.Take(1)));
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - started < 3f)
                    yield return null;
                Assert.That(completed, Is.True);
                Assert.That(completedKeys, Is.EqualTo(keys));
                Assert.That(Time.realtimeSinceStartup - started, Is.InRange(2.2f, 3f));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator EntryWithoutTargetShowsTimedPlayFallbackAtSourceAndCompletes()
        {
            var f = new EntryControllerFixture();
            try
            {
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { EntryCue("instance:missing", 1, CardZone.Removed) }, _ => null);
                Assert.That(sequence, Is.Not.Null, "Entry must retain fallback cues without a proxy.");
                int completed = 0;
                int cueCompleted = 0;
                float started = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed++, onCueCompleted: _ => cueCompleted++);
                TextMeshProUGUI label = f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Single(item => item.text == "PLAY!");
                Vector2 expected = label.rectTransform.parent.InverseTransformPoint(
                    f.Anchors[5].TransformPoint(f.Anchors[5].rect.center));
                Assert.That(Vector2.Distance(label.rectTransform.anchoredPosition, expected), Is.LessThan(0.01f));
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.That(completed, Is.Zero);
                Assert.That(label, Is.Not.Null);
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - started < 2f)
                    yield return null;
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(cueCompleted, Is.EqualTo(1));
                Assert.That(Time.realtimeSinceStartup - started, Is.InRange(1.1f, 1.5f));
                yield return null;
                Assert.That(label == null, Is.True,
                    "Completed PLAY! fallback must destroy its transient by the next frame.");
                Assert.That(f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Any(item => item.text == "PLAY!"), Is.False);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator EntryCancellationClearsCurrentQueuedProxiesAndFallback()
        {
            var f = new EntryControllerFixture();
            try
            {
                UACombatPreparedSequence first = f.Controller.Prepare(
                    new[] { EntryCue("instance:first", 0, CardZone.Hand) }, _ => f.Target.gameObject);
                UACombatPreparedSequence second = f.Controller.Prepare(
                    new[] { EntryCue("instance:second", 0, CardZone.Outside) }, _ => f.SecondTarget.gameObject);
                int cancelled = 0;
                int completed = 0;
                f.Controller.Enqueue(first, () => completed++, () => cancelled++);
                f.Controller.Enqueue(second, () => completed++, () => cancelled++);
                yield return null;
                Assert.That(f.Controller.LiveProxyCount, Is.EqualTo(2));
                f.Controller.CancelAll();
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
                Assert.That(cancelled, Is.EqualTo(2));
                Assert.That(completed, Is.Zero);
                UACombatPreparedSequence fallback = f.Controller.Prepare(
                    new[] { EntryCue("instance:missing", 0, CardZone.Hand) }, _ => null);
                f.Controller.Enqueue(fallback, () => completed++, () => cancelled++);
                yield return null;
                Assert.That(f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Any(item => item.text == "PLAY!"), Is.True);
                f.Controller.CancelAll();
                yield return null;
                Assert.That(f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true), Is.Empty);
                Assert.That(cancelled, Is.EqualTo(3));
                Assert.That(completed, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        private static UACombatAnimationCue EntryCue(string key, int seat, CardZone source) =>
            new UACombatAnimationCue(UACombatAnimationCueType.Entry,
                new PlayerId(seat), new PlayerId(seat), new[] { key },
                destinationKey: key, entrySourceZone: source);

        private sealed class EntryControllerFixture : IDisposable
        {
            internal readonly GameObject Canvas;
            internal readonly UACombatAnimationController Controller;
            internal readonly RectTransform[] Anchors;
            internal readonly RectTransform Target;
            internal readonly RectTransform SecondTarget;
            internal readonly Sprite Face;
            private readonly Texture2D texture;

            internal EntryControllerFixture(bool configureAnchors = true, int localSeat = 0)
            {
                Canvas = new GameObject("entry-canvas", typeof(RectTransform), typeof(Canvas));
                Canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var owner = new GameObject("entry-controller", typeof(RectTransform));
                owner.transform.SetParent(Canvas.transform, false);
                Controller = owner.AddComponent<UACombatAnimationController>();
                Controller.Configure(localSeat, null, null);
                Anchors = Enumerable.Range(0, 6).Select(index =>
                {
                    var rect = (RectTransform)new GameObject("entry-anchor-" + index,
                        typeof(RectTransform)).transform;
                    rect.SetParent(Canvas.transform, false);
                    rect.sizeDelta = new Vector2(80f, 40f);
                    rect.anchoredPosition = new Vector2(index * 40f,
                        index % 2 == 0 ? -260f : 260f);
                    return rect;
                }).ToArray();
                // Reflection keeps RED executable before the new internal API exists.
                if (configureAnchors)
                    typeof(UACombatAnimationController).GetMethod("ConfigureEntryAnchors",
                        BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(Controller,
                        Anchors.Cast<object>().ToArray());
                texture = new Texture2D(2, 2);
                Face = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
                Target = CreateTarget("entry-target", new Vector2(120f, 40f));
                SecondTarget = CreateTarget("entry-second-target", new Vector2(-120f, 40f));
                UnityEngine.Canvas.ForceUpdateCanvases();
            }

            private RectTransform CreateTarget(string name, Vector2 position)
            {
                var rect = (RectTransform)new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image)).transform;
                rect.SetParent(Canvas.transform, false);
                rect.anchoredPosition = position;
                rect.sizeDelta = new Vector2(100f, 140f);
                rect.GetComponent<Image>().sprite = Face;
                return rect;
            }

            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(Canvas);
                UnityEngine.Object.DestroyImmediate(Face);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void EntryPlannerFindsHandOutsideRemovedAndRaidCharacters()
        {
            PlayerSnapshot before = EntrySnapshot(1,
                EntryPlayer(0,
                    hand: EntryZone(EntryCard("hand", 0, CardZone.Hand, 0),
                        EntryCard("raid", 0, CardZone.Hand, 1)),
                    outside: EntryZone(EntryCard("outside", 0,
                        CardZone.Outside, 0)),
                    removed: EntryZone(EntryCard("removed", 0,
                        CardZone.Removed, 0)),
                    front: EntryZone(EntryCard("body", 0,
                        CardZone.FrontLine, 2))), EntryPlayer(1));
            PlayerSnapshot after = EntrySnapshot(2,
                EntryPlayer(0,
                    front: EntryZone(
                        EntryCard("hand", 0, CardZone.FrontLine, 0),
                        EntryCard("raid", 0, CardZone.FrontLine, 2,
                            new[] { EntryLayer("body", 0), EntryLayer("raid", 0) })),
                    energy: EntryZone(
                        EntryCard("outside", 0, CardZone.EnergyLine, 0),
                        EntryCard("removed", 0, CardZone.EnergyLine, 1))),
                EntryPlayer(1));

            UACombatAnimationCue[] cues = UAEntryAnimationPlanner.Build(
                before, after, new PlayerId(0), 2, 2).ToArray();

            Assert.That(cues.Select(c => c.DestinationKey), Is.EqualTo(new[]
            {
                "instance:hand", "instance:raid",
                "instance:outside", "instance:removed"
            }));
            Assert.That(cues.Select(c => c.EntrySourceZone), Is.EqualTo(new[]
            {
                CardZone.Hand, CardZone.Hand,
                CardZone.Outside, CardZone.Removed
            }));
            Assert.That(cues.All(c => c.Type == UACombatAnimationCueType.Entry &&
                c.AttackingPlayer == new PlayerId(0) &&
                c.DefendingPlayer == new PlayerId(0)), Is.True);
            Assert.That(cues.Single(c => c.DestinationKey == "instance:raid")
                .SourceKeys, Is.EqualTo(new[] { "instance:raid" }));
        }

        [Test]
        public void EntryPlannerUsesOpponentHiddenHandCount()
        {
            PlayerSnapshot before = EntrySnapshot(4, EntryPlayer(0),
                EntryPlayer(1, hand: new ZoneSnapshot(2, new[]
                {
                    HiddenEntryCard("back-a", 1, 0),
                    HiddenEntryCard("back-b", 1, 1)
                })));
            PlayerSnapshot after = EntrySnapshot(5, EntryPlayer(0),
                EntryPlayer(1,
                    hand: new ZoneSnapshot(1,
                        new[] { HiddenEntryCard("back-b", 1, 0) }),
                    front: EntryZone(EntryCard("public", 1,
                        CardZone.FrontLine, 0))));

            UACombatAnimationCue cue = UAEntryAnimationPlanner.Build(
                before, after, new PlayerId(0), 5).Single();
            Assert.That(cue.EntrySourceZone, Is.EqualTo(CardZone.Hand));
            Assert.That(cue.AttackingPlayer, Is.EqualTo(new PlayerId(1)));
        }

        [TestCase(false, -1, -1, 1, 1)]
        [TestCase(false, 5, -1, 1, 2)]
        [TestCase(false, -1, 5, 1, 2)]
        [TestCase(false, 4, 4, 1, 0)]
        [TestCase(false, 6, 6, 1, 0)]
        [TestCase(false, 5, 5, 0, 0)]
        [TestCase(true, 5, 5, 1, 0)]
        public void EntryPlannerLimitsUnresolvedHandInference(bool local,
            long playedRevision, long raidRevision, int handDecrease,
            int expectedCount)
        {
            int owner = local ? 0 : 1;
            PlayerStateSnapshot old = EntryPlayer(owner,
                hand: new ZoneSnapshot(2, new[]
                {
                    HiddenEntryCard("back-a", owner, 0),
                    HiddenEntryCard("back-b", owner, 1)
                }));
            // A known Outside card must not count as an unresolved candidate.
            PlayerStateSnapshot next = EntryPlayer(owner,
                hand: new ZoneSnapshot(2 - handDecrease,
                    Array.Empty<CardSnapshot>()),
                front: EntryZone(EntryCard("public-a", owner,
                    CardZone.FrontLine, 0), EntryCard("public-b", owner,
                    CardZone.FrontLine, 1)));
            if (playedRevision == -1 && raidRevision == -1)
            {
                old = EntryPlayer(owner, hand: old.Hand,
                    outside: EntryZone(EntryCard("public-b", owner,
                        CardZone.Outside, 0)));
            }
            PlayerSnapshot before = EntrySnapshot(4,
                local ? old : EntryPlayer(0), local ? EntryPlayer(1) : old);
            PlayerSnapshot after = EntrySnapshot(5,
                local ? next : EntryPlayer(0), local ? EntryPlayer(1) : next);

            UACombatAnimationCue[] cues = UAEntryAnimationPlanner.Build(
                before, after, new PlayerId(0), playedRevision,
                raidRevision).ToArray();

            Assert.That(cues.Count(c => c.EntrySourceZone == CardZone.Hand),
                Is.EqualTo(expectedCount));
            if (playedRevision == -1 && raidRevision == -1)
                Assert.That(cues.Single(c => c.DestinationKey ==
                    "instance:public-b").EntrySourceZone,
                    Is.EqualTo(CardZone.Outside));
        }

        [Test]
        public void EntryPlannerIgnoresFieldEventAndBoardMovement()
        {
            PlayerSnapshot before = EntrySnapshot(1,
                EntryPlayer(0,
                    hand: EntryZone(
                        EntryCard("field", 0, CardZone.Hand, 0, printedBP: null),
                        EntryCard("event", 0, CardZone.Hand, 1, printedBP: null)),
                    front: EntryZone(EntryCard("moved", 0,
                        CardZone.FrontLine, 0))), EntryPlayer(1));
            PlayerSnapshot after = EntrySnapshot(2,
                EntryPlayer(0,
                    front: EntryZone(EntryCard("field", 0,
                        CardZone.FrontLine, 1, printedBP: null)),
                    energy: EntryZone(
                        EntryCard("event", 0, CardZone.EnergyLine, 1,
                            printedBP: null),
                        EntryCard("moved", 0, CardZone.EnergyLine, 0))),
                EntryPlayer(1));

            Assert.That(UAEntryAnimationPlanner.Build(before, after,
                new PlayerId(0), 2, 2), Is.Empty);
        }

        [Test]
        public void EntryPlannerOrdersPlayersZonesSlotsAndInstanceIds()
        {
            CardSnapshot[] hand = new[] { "z", "a", "b", "e", "f" }
                .Select((id, slot) => EntryCard(id, 0, CardZone.Hand, slot))
                .ToArray();
            PlayerSnapshot before = EntrySnapshot(1,
                EntryPlayer(1, hand: EntryZone(EntryCard("opponent", 1,
                    CardZone.Hand, 0))),
                EntryPlayer(0, hand: EntryZone(hand)));
            PlayerSnapshot after = EntrySnapshot(2,
                EntryPlayer(1, front: EntryZone(EntryCard("opponent", 1,
                    CardZone.FrontLine, 0))),
                EntryPlayer(0,
                    front: EntryZone(EntryCard("z", 0, CardZone.FrontLine, 2),
                        EntryCard("b", 0, CardZone.FrontLine, 1),
                        EntryCard("a", 0, CardZone.FrontLine, 1)),
                    energy: EntryZone(EntryCard("f", 0, CardZone.EnergyLine, 1),
                        EntryCard("e", 0, CardZone.EnergyLine, 0))));

            Assert.That(UAEntryAnimationPlanner.Build(before, after,
                new PlayerId(0)).Select(c => c.DestinationKey), Is.EqualTo(new[]
                {
                    "instance:a", "instance:b", "instance:z",
                    "instance:e", "instance:f", "instance:opponent"
                }));
        }

        [TestCase(2, "entry-animation-test")]
        [TestCase(1, "entry-animation-test")]
        [TestCase(3, "other-match")]
        public void EntryPlannerRejectsDuplicateOldRevisionAndDifferentMatch(
            long revision, string matchId)
        {
            PlayerSnapshot before = EntrySnapshot(2,
                EntryPlayer(0, hand: EntryZone(EntryCard("entry", 0,
                    CardZone.Hand, 0))), EntryPlayer(1));
            PlayerSnapshot after = EntrySnapshot(revision,
                EntryPlayer(0, front: EntryZone(EntryCard("entry", 0,
                    CardZone.FrontLine, 0))), EntryPlayer(1), matchId);

            Assert.That(UAEntryAnimationPlanner.Build(before, after,
                new PlayerId(0), revision, revision), Is.Empty);
            Assert.That(UAEntryAnimationPlanner.Build(null, after,
                new PlayerId(0)), Is.Empty);
            Assert.That(UAEntryAnimationPlanner.Build(before, null,
                new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void RetirementPlannerOrdersLocalThenOpponentFrontThenEnergyByOldSlot()
        {
            PlayerSnapshot before = EntrySnapshot(10,
                EntryPlayer(0,
                    front: EntryZone(
                        EntryCard("remote-front-2", 0, CardZone.FrontLine, 2),
                        EntryCard("remote-front-0", 0, CardZone.FrontLine, 0))),
                EntryPlayer(1,
                    front: EntryZone(
                        EntryCard("local-front-3", 1, CardZone.FrontLine, 3),
                        EntryCard("local-front-1", 1, CardZone.FrontLine, 1)),
                    energy: EntryZone(
                        EntryCard("local-energy-0", 1, CardZone.EnergyLine, 0))));
            PlayerSnapshot after = EntrySnapshot(11,
                EntryPlayer(0, outside: EntryZone(
                    EntryCard("remote-front-0", 0, CardZone.Outside, 0),
                    EntryCard("remote-front-2", 0, CardZone.Outside, 1))),
                EntryPlayer(1, outside: EntryZone(
                    EntryCard("local-front-1", 1, CardZone.Outside, 0),
                    EntryCard("local-front-3", 1, CardZone.Outside, 1),
                    EntryCard("local-energy-0", 1, CardZone.Outside, 2))));

            UACombatAnimationCue[] cues = UARetirementAnimationPlanner.Build(
                before, after, new PlayerId(1)).ToArray();

            Assert.That(cues.Select(cue => cue.DestinationKey), Is.EqualTo(new[]
            {
                "instance:local-front-1", "instance:local-front-3",
                "instance:local-energy-0",
                "instance:remote-front-0", "instance:remote-front-2"
            }));
            Assert.That(cues.Select(cue => cue.RetirementSourceZone), Is.EqualTo(new[]
            {
                CardZone.FrontLine, CardZone.FrontLine, CardZone.EnergyLine,
                CardZone.FrontLine, CardZone.FrontLine
            }));
            Assert.That(cues.Select(cue => cue.RetirementSourceSlot),
                Is.EqualTo(new[] { 1, 3, 0, 0, 2 }));
            Assert.That(cues.All(cue =>
                cue.Type == UACombatAnimationCueType.Retirement &&
                cue.AttackingPlayer == cue.DefendingPlayer), Is.True);
            Assert.That(cues.Select(cue => cue.AttackingPlayer.Value),
                Is.EqualTo(new[] { 1, 1, 1, 0, 0 }));
        }

        [Test]
        public void RetirementPlannerTreatsRaidStackAsOneCueAndFiltersBlockDefeat()
        {
            CardSnapshot raid = EntryCard("raid", 0, CardZone.FrontLine, 0,
                new[] { EntryLayer("body", 0), EntryLayer("raid", 0) });
            CardSnapshot blocker = EntryCard("blocker", 1, CardZone.FrontLine, 1);
            PlayerSnapshot before = EntrySnapshot(20,
                EntryPlayer(0, front: EntryZone(raid)),
                EntryPlayer(1, front: EntryZone(blocker)));
            PlayerSnapshot after = EntrySnapshot(21,
                EntryPlayer(0, outside: EntryZone(
                    EntryCard("raid", 0, CardZone.Outside, 0),
                    EntryCard("body", 0, CardZone.Outside, 1))),
                EntryPlayer(1, outside: EntryZone(
                    EntryCard("blocker", 1, CardZone.Outside, 0))));

            UACombatAnimationCue cue = UARetirementAnimationPlanner.Build(
                before, after, new PlayerId(0),
                new[] { "instance:blocker" }).Single();

            Assert.That(cue.SourceKeys, Is.EqualTo(new[] { "instance:raid" }));
            Assert.That(cue.DestinationKey, Is.EqualTo("instance:raid"));
        }

        [Test]
        public void RetirementPlannerBreaksEqualSlotTiesByOrdinalInstanceId()
        {
            PlayerSnapshot before = EntrySnapshot(1,
                EntryPlayer(0, front: EntryZone(
                    EntryCard("b", 0, CardZone.FrontLine, 1),
                    EntryCard("a", 0, CardZone.FrontLine, 1))), EntryPlayer(1));
            PlayerSnapshot after = EntrySnapshot(2,
                EntryPlayer(0, outside: EntryZone(
                    EntryCard("b", 0, CardZone.Outside, 0),
                    EntryCard("a", 0, CardZone.Outside, 1))), EntryPlayer(1));

            Assert.That(UARetirementAnimationPlanner.Build(before, after,
                new PlayerId(0)).Select(cue => cue.DestinationKey),
                Is.EqualTo(new[] { "instance:a", "instance:b" }));
        }

        [TestCase("front-removed")]
        [TestCase("energy-removed")]
        [TestCase("hand")]
        [TestCase("deck")]
        [TestCase("missing")]
        [TestCase("slot")]
        [TestCase("board-zone")]
        [TestCase("non-character")]
        [TestCase("already-outside")]
        [TestCase("blank-instance")]
        [TestCase("null-previous")]
        [TestCase("null-current")]
        [TestCase("different-match")]
        [TestCase("same-revision")]
        [TestCase("old-revision")]
        public void RetirementPlannerIgnoresNonRetirementTransitions(string scenario)
        {
            string id = scenario == "blank-instance" ? " " : "retiring";
            CardZone source = scenario == "energy-removed"
                ? CardZone.EnergyLine : CardZone.FrontLine;
            CardSnapshot card = EntryCard(id, 0, source, 0,
                printedBP: scenario == "non-character" ? (int?)null : 4000);
            PlayerStateSnapshot old = source == CardZone.FrontLine
                ? EntryPlayer(0, front: EntryZone(card))
                : EntryPlayer(0, energy: EntryZone(card));
            PlayerStateSnapshot next = EntryPlayer(0,
                outside: EntryZone(EntryCard(id, 0, CardZone.Outside, 0)));
            switch (scenario)
            {
                case "front-removed":
                case "energy-removed":
                    next = EntryPlayer(0, removed: EntryZone(
                        EntryCard(id, 0, CardZone.Removed, 0)));
                    break;
                case "hand":
                    next = EntryPlayer(0, hand: EntryZone(
                        EntryCard(id, 0, CardZone.Hand, 0)));
                    break;
                case "deck":
                    next = new PlayerStateSnapshot(new PlayerId(0), 3, 3, 0, 1,
                        EntryZone(EntryCard(id, 0, CardZone.Deck, 0)),
                        EmptyZone(), EmptyZone(), EmptyZone(), EmptyZone(),
                        EmptyZone(), EmptyZone(), EmptyZone());
                    break;
                case "missing":
                    next = EntryPlayer(0);
                    break;
                case "slot":
                    next = EntryPlayer(0, front: EntryZone(
                        EntryCard(id, 0, CardZone.FrontLine, 2)));
                    break;
                case "board-zone":
                    next = EntryPlayer(0, energy: EntryZone(
                        EntryCard(id, 0, CardZone.EnergyLine, 0)));
                    break;
                case "already-outside":
                    old = next;
                    break;
            }
            PlayerSnapshot before = scenario == "null-previous" ? null
                : EntrySnapshot(2, old, EntryPlayer(1));
            long revision = scenario == "same-revision" ? 2
                : scenario == "old-revision" ? 1 : 3;
            PlayerSnapshot after = scenario == "null-current" ? null
                : EntrySnapshot(revision, next, EntryPlayer(1),
                    scenario == "different-match" ? "other-match" : "entry-animation-test");

            Assert.That(UARetirementAnimationPlanner.Build(before, after,
                new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void ReturnControllerExposesAllExistingSourceAnchors()
        {
            MethodInfo method = typeof(UACombatAnimationController).GetMethod(
                "ConfigureReturnToDeckAnchors",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            Assert.That(method.GetParameters().Length, Is.EqualTo(13));
        }

        [UnityTest]
        public IEnumerator ReturnControllerDisableCancelsSequenceAndClearsProxies()
        {
            var f = new ReturnControllerFixture();
            try
            {
                f.AddCard("instance:disable-return", new Vector2(-200f, -100f));
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:disable-return",
                        UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckDestination.Top, 0, 0));
                int cancelled = 0;
                f.Controller.Enqueue(sequence, null, () => cancelled++);
                yield return null;

                f.Controller.enabled = false;

                Assert.That(cancelled, Is.EqualTo(1));
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [Test]
        public void RemoteMissingReturnUsesRemoteSourceAndDeckAnchors()
        {
            var f = new ReturnControllerFixture();
            try
            {
                UAReturnToDeckAnimationItem item = f.Item(
                    "missing-remote-hand", UAReturnToDeckSourceKind.Hand,
                    UAReturnToDeckDestination.Top, 0, 0);
                UACombatPreparedSequence sequence = f.PrepareForOwner(1, item);
                UACombatVisualProxy card = f.Proxy(sequence,
                    "missing-remote-hand");
                UACombatVisualProxy deck = f.Proxy(sequence, "deck-back:1");
                Vector2 expectedCard = card.Rect.parent.InverseTransformPoint(
                    f.SourceAnchor(UAReturnToDeckSourceKind.Hand, 1)
                        .TransformPoint(f.SourceAnchor(
                            UAReturnToDeckSourceKind.Hand, 1).rect.center));
                Vector2 expectedDeck = deck.Rect.parent.InverseTransformPoint(
                    f.Anchors[1].TransformPoint(f.Anchors[1].rect.center));

                Assert.That(Vector2.Distance(card.Rect.anchoredPosition,
                    expectedCard), Is.LessThan(0.01f));
                Assert.That(Vector2.Distance(deck.Rect.anchoredPosition,
                    expectedDeck), Is.LessThan(0.01f));
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator MixedReturnArrangesAllThenCompletesTopBeforeBottom()
        {
            var f = new ReturnControllerFixture();
            try
            {
                f.AddCard("instance:top", new Vector2(-320f, -120f));
                f.AddCard("instance:bottom", new Vector2(300f, 180f));
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:top", UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckDestination.Top, 0, 0),
                    f.Item("instance:bottom", UAReturnToDeckSourceKind.Outside,
                        UAReturnToDeckDestination.Bottom, 0, 0));
                UACombatVisualProxy top = f.Proxy(sequence, "instance:top");
                UACombatVisualProxy bottom = f.Proxy(sequence, "instance:bottom");

                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(0.78f);

                Assert.That(top.Rect, Is.Not.Null);
                Assert.That(bottom.Rect, Is.Not.Null);
                Assert.That(top.Rect.gameObject.activeSelf, Is.True);
                Assert.That(bottom.Rect.gameObject.activeSelf, Is.True,
                    "Bottom must stay visible while Top starts returning.");
                Assert.That(f.IsInsideArrangementBand(top.Rect.anchoredPosition),
                    Is.True);
                Assert.That(f.IsInsideArrangementBand(bottom.Rect.anchoredPosition),
                    Is.True);

                float deadline = Time.realtimeSinceStartup + 2f;
                while (top.Rect != null && top.Rect.gameObject.activeSelf &&
                    Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(bottom.Rect.gameObject.activeSelf, Is.True,
                        "Bottom cannot start before every Top card finishes.");
                    yield return null;
                }
                Assert.That(top.Rect != null && top.Rect.gameObject.activeSelf,
                    Is.False);
                Assert.That(bottom.Rect != null && bottom.Rect.gameObject.activeSelf,
                    Is.True);

                while (f.Controller.IsPlaying &&
                    Time.realtimeSinceStartup < deadline + 3f)
                    yield return null;
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator ReturnOrderIsTopDescendingThenBottomAscending()
        {
            var f = new ReturnControllerFixture();
            try
            {
                UAReturnToDeckAnimationItem[] items =
                {
                    f.Item("instance:top-0", UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckDestination.Top, 0, 0),
                    f.Item("instance:top-1", UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckDestination.Top, 1, 1),
                    f.Item("instance:bottom-0", UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckDestination.Bottom, 0, 2),
                    f.Item("instance:bottom-1", UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckDestination.Bottom, 1, 3)
                };
                foreach (UAReturnToDeckAnimationItem item in items)
                    f.AddCard(item.SourceKey, new Vector2(item.SourceSlot * 70f, -220f));
                UACombatPreparedSequence sequence = f.Prepare(items);
                Dictionary<string, UACombatVisualProxy> proxies = items.ToDictionary(
                    item => item.SourceKey, item => f.Proxy(sequence, item.SourceKey));
                var completed = new List<string>();
                var wasActive = proxies.ToDictionary(pair => pair.Key, _ => false);

                f.Controller.Enqueue(sequence);
                float deadline = Time.realtimeSinceStartup + 8f;
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                {
                    foreach (KeyValuePair<string, UACombatVisualProxy> pair in proxies)
                    {
                        bool active = pair.Value.Rect != null &&
                            pair.Value.Rect.gameObject.activeSelf;
                        if (wasActive[pair.Key] && !active &&
                            !completed.Contains(pair.Key))
                            completed.Add(pair.Key);
                        wasActive[pair.Key] = active;
                    }
                    yield return null;
                }

                Assert.That(completed, Is.EqualTo(new[]
                {
                    "instance:top-1", "instance:top-0",
                    "instance:bottom-0", "instance:bottom-1"
                }));
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator ReturnFlipsToDeckBackBeforeTopFlight()
        {
            var f = new ReturnControllerFixture();
            try
            {
                f.AddCard("instance:face", new Vector2(-260f, -100f));
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:face", UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckDestination.Top, 0, 0));
                UACombatVisualProxy proxy = f.Proxy(sequence, "instance:face");
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(0.74f);
                Vector2 arranged = proxy.Rect.anchoredPosition;
                float deadline = Time.realtimeSinceStartup + 0.5f;
                while (proxy.Rect != null && proxy.Image.sprite != f.Back &&
                    Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That(proxy.Image.sprite, Is.SameAs(f.Back));
                Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, arranged),
                    Is.LessThan(2f), "The card must finish flipping before flight.");
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator BottomReturnLiftsDeckProxyAndRestoresDeckSource()
        {
            var f = new ReturnControllerFixture();
            try
            {
                f.AddCard("instance:bottom", new Vector2(260f, -160f));
                Vector2 sourceDeckPosition = f.LocalDeck.anchoredPosition;
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:bottom", UAReturnToDeckSourceKind.Removed,
                        UAReturnToDeckDestination.Bottom, 0, 0));
                UACombatVisualProxy deck = f.Proxy(sequence, "deck-back:0");
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(1.12f);

                Assert.That(deck.Rect, Is.Not.Null);
                Assert.That(deck.Rect.gameObject.activeSelf, Is.True);
                Assert.That(deck.Rect.anchoredPosition.y,
                    Is.GreaterThan(sourceDeckPosition.y + 10f));
                while (f.Controller.IsPlaying)
                    yield return null;
                Assert.That(f.LocalDeck.anchoredPosition,
                    Is.EqualTo(sourceDeckPosition));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [Test]
        public void ReturnMissingSourcesUseConfiguredAnchorsAndDeckBack()
        {
            var f = new ReturnControllerFixture();
            try
            {
                UAReturnToDeckAnimationItem[] items =
                {
                    f.Item("missing-hand", UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckDestination.Top, 0, 0),
                    f.Item("missing-front", UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckDestination.Top, 1, 1),
                    f.Item("missing-energy", UAReturnToDeckSourceKind.EnergyLine,
                        UAReturnToDeckDestination.Top, 2, 2),
                    f.Item("missing-outside", UAReturnToDeckSourceKind.Outside,
                        UAReturnToDeckDestination.Top, 3, 3),
                    f.Item("missing-removed", UAReturnToDeckSourceKind.Removed,
                        UAReturnToDeckDestination.Top, 4, 4),
                    f.Item("missing-effect", UAReturnToDeckSourceKind.EffectSelection,
                        UAReturnToDeckDestination.Top, 5, 5)
                };
                UACombatPreparedSequence sequence = f.Prepare(items);

                Assert.That(sequence, Is.Not.Null);
                foreach (UAReturnToDeckAnimationItem item in items)
                {
                    UACombatVisualProxy proxy = f.Proxy(sequence, item.SourceKey);
                    RectTransform expected = f.SourceAnchor(item.SourceKind, 0);
                    Vector2 expectedPosition = proxy.Rect.parent.InverseTransformPoint(
                        expected.TransformPoint(expected.rect.center));
                    Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition,
                        expectedPosition), Is.LessThan(0.01f));
                    Assert.That(proxy.Image.sprite, Is.SameAs(f.Back));
                    Assert.That(proxy.Image.raycastTarget, Is.False);
                    Assert.That(proxy.Group.blocksRaycasts, Is.False);
                    Assert.That(proxy.Group.interactable, Is.False);
                }
            }
            finally { f.Dispose(); }
        }

        [Test]
        public void ReturnRaidUsesWholeStackWithTopCardAsPrimaryVisual()
        {
            var f = new ReturnControllerFixture();
            try
            {
                RectTransform raid = f.AddCard("instance:raid",
                    new Vector2(-160f, -80f));
                Transform layers = new GameObject("RaidLayers",
                    typeof(RectTransform)).transform;
                layers.SetParent(raid, false);
                Image body = new GameObject("body", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                body.transform.SetParent(layers, false);
                body.sprite = f.Back;
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:raid", UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckDestination.Top, 0, 0, true));
                UACombatVisualProxy proxy = f.Proxy(sequence, "instance:raid");

                Assert.That(proxy.Rect.Find("Retirement Stack/RaidLayers/body"),
                    Is.Not.Null);
                Assert.That(proxy.Image.sprite, Is.SameAs(f.Face));
                Assert.That(proxy.SourceImage,
                    Is.SameAs(raid.GetComponent<Image>()));
                Assert.That(raid.Find("RaidLayers/body"), Is.SameAs(body.transform));
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator ReturnWaitsForPublicArtAndTimesOutToDeckBack()
        {
            var f = new ReturnControllerFixture();
            var pending = new CancellationTokenSource();
            try
            {
                RectTransform source = f.AddCard("instance:loading",
                    new Vector2(-180f, -120f), null);
                source.GetComponent<Image>().sprite = null;
                CardArtBinder binder = source.gameObject.AddComponent<CardArtBinder>();
                SetField(binder, "bindCancellation", pending);
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:loading", UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckDestination.Top, 0, 0));
                UACombatVisualProxy proxy = f.Proxy(sequence, "instance:loading");
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.False);
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True,
                    "A stuck art request must not block the sequence forever.");
                Assert.That(proxy.Image.sprite, Is.SameAs(f.Back));
            }
            finally
            {
                f.Dispose();
                pending.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator ReturnCancelIsIdempotentAndCleansDeckLift()
        {
            var f = new ReturnControllerFixture();
            try
            {
                f.AddCard("instance:bottom", new Vector2(220f, -150f));
                Vector2 deckPosition = f.LocalDeck.anchoredPosition;
                UACombatPreparedSequence sequence = f.Prepare(
                    f.Item("instance:bottom", UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckDestination.Bottom, 0, 0));
                int cancelled = 0;
                int completed = 0;
                f.Controller.Enqueue(sequence, () => completed++, () => cancelled++);
                yield return new WaitForSecondsRealtime(1.05f);
                f.Controller.CancelAll();
                f.Controller.CancelAll();

                Assert.That(cancelled, Is.EqualTo(1));
                Assert.That(completed, Is.Zero);
                Assert.That(f.Controller.IsPlaying, Is.False);
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
                Assert.That(f.LocalDeck.anchoredPosition, Is.EqualTo(deckPosition));
            }
            finally { f.Dispose(); }
        }

        private sealed class ReturnControllerFixture : IDisposable
        {
            internal readonly GameObject Canvas;
            internal readonly UACombatAnimationController Controller;
            internal readonly RectTransform[] Anchors;
            internal readonly RectTransform LocalDeck;
            internal readonly Sprite Face;
            internal readonly Sprite Back;
            private readonly Texture2D texture;
            private readonly Dictionary<string, GameObject> visuals = new();

            internal ReturnControllerFixture()
            {
                Canvas = new GameObject("return-canvas", typeof(RectTransform),
                    typeof(Canvas));
                Canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)Canvas.transform).sizeDelta = new Vector2(1200f, 800f);
                var owner = new GameObject("return-controller", typeof(RectTransform));
                owner.transform.SetParent(Canvas.transform, false);
                Controller = owner.AddComponent<UACombatAnimationController>();
                Controller.Configure(0, null, null);
                Anchors = Enumerable.Range(0, 13).Select(index =>
                {
                    var rect = (RectTransform)new GameObject("return-anchor-" + index,
                        typeof(RectTransform)).transform;
                    rect.SetParent(Canvas.transform, false);
                    rect.sizeDelta = new Vector2(100f, 140f);
                    rect.anchoredPosition = AnchorPosition(index);
                    return rect;
                }).ToArray();
                LocalDeck = Anchors[0];
                texture = new Texture2D(4, 2);
                Face = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
                Back = Sprite.Create(texture, new Rect(2, 0, 2, 2), Vector2.zero);
                Face.name = "Return Face";
                Back.name = "Return Back";
                Image localDeckImage = LocalDeck.gameObject.AddComponent<Image>();
                localDeckImage.sprite = Back;
                Image remoteDeckImage = Anchors[1].gameObject.AddComponent<Image>();
                remoteDeckImage.sprite = Back;
                visuals["deck-back:0"] = LocalDeck.gameObject;
                visuals["deck-back:1"] = Anchors[1].gameObject;
                typeof(UACombatAnimationController).GetMethod(
                    "ConfigureReturnToDeckAnchors",
                    BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(
                    Controller, Anchors.Cast<object>().ToArray());
                UnityEngine.Canvas.ForceUpdateCanvases();
            }

            internal RectTransform AddCard(string key, Vector2 position,
                Sprite sprite = null)
            {
                var rect = (RectTransform)new GameObject("return-card-" + key,
                    typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(Image)).transform;
                rect.SetParent(Canvas.transform, false);
                rect.sizeDelta = new Vector2(100f, 140f);
                rect.anchoredPosition = position;
                rect.GetComponent<Image>().sprite = sprite ?? Face;
                visuals[key] = rect.gameObject;
                return rect;
            }

            internal UAReturnToDeckAnimationItem Item(string key,
                UAReturnToDeckSourceKind source,
                UAReturnToDeckDestination destination, int order, int slot,
                bool raid = false) => new UAReturnToDeckAnimationItem(key,
                    source, destination, order, slot, raid);

            internal UACombatPreparedSequence Prepare(
                params UAReturnToDeckAnimationItem[] items)
            {
                return PrepareForOwner(0, items);
            }

            internal UACombatPreparedSequence PrepareForOwner(int owner,
                params UAReturnToDeckAnimationItem[] items)
            {
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.ReturnToDeck,
                    new PlayerId(owner), new PlayerId(owner),
                    items.Select(item => item.SourceKey)
                        .Concat(new[] { "deck-back:" + owner }),
                    returnToDeckItems: items);
                return Controller.Prepare(new[] { cue }, Resolve);
            }

            internal UACombatVisualProxy Proxy(UACombatPreparedSequence sequence,
                string key) => sequence.Cues.Single().Proxies.Single(proxy =>
                    string.Equals(proxy.Key, key, StringComparison.Ordinal));

            internal RectTransform SourceAnchor(
                UAReturnToDeckSourceKind source, int owner) => source switch
                {
                    UAReturnToDeckSourceKind.Hand => Anchors[2 + owner],
                    UAReturnToDeckSourceKind.FrontLine => Anchors[4 + owner],
                    UAReturnToDeckSourceKind.EnergyLine => Anchors[6 + owner],
                    UAReturnToDeckSourceKind.Outside => Anchors[8 + owner],
                    UAReturnToDeckSourceKind.Removed => Anchors[10 + owner],
                    _ => Anchors[12]
                };

            internal bool IsInsideArrangementBand(Vector2 position) =>
                Mathf.Abs(position.y) < 25f && Mathf.Abs(position.x) < 360f;

            private GameObject Resolve(string key) =>
                visuals.TryGetValue(key, out GameObject visual) ? visual : null;

            private static Vector2 AnchorPosition(int index) => index switch
            {
                0 => new Vector2(-500f, -300f),
                1 => new Vector2(500f, 300f),
                2 => new Vector2(0f, -330f),
                3 => new Vector2(0f, 330f),
                4 => new Vector2(0f, -150f),
                5 => new Vector2(0f, 150f),
                6 => new Vector2(250f, -250f),
                7 => new Vector2(-250f, 250f),
                8 => new Vector2(-500f, -120f),
                9 => new Vector2(500f, 120f),
                10 => new Vector2(500f, -120f),
                11 => new Vector2(-500f, 120f),
                _ => Vector2.zero
            };

            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(Canvas);
                UnityEngine.Object.DestroyImmediate(Face);
                UnityEngine.Object.DestroyImmediate(Back);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void ReturnPlannerGroupsTopBeforeBottomWithoutLeakingHiddenHand()
        {
            PlayerSnapshot before = ReturnSnapshot(10,
                ReturnPlayer(0), ReturnPlayer(1,
                    hand: ReturnZone(HiddenEntryCard("back-a", 1, 0)),
                    front: ReturnZone(EntryCard("front-b", 1,
                        CardZone.FrontLine, 3))));
            PlayerSnapshot after = ReturnSnapshot(11,
                ReturnPlayer(0), ReturnPlayer(1, deckCount: 2));
            var hints = new[]
            {
                ReturnHint(1, UAReturnToDeckSourceKind.Hand, 0,
                    UAReturnToDeckDestination.Bottom, 0),
                ReturnHint(1, UAReturnToDeckSourceKind.FrontLine, 3,
                    UAReturnToDeckDestination.Top, 0)
            };

            UACombatAnimationCue cue = UAReturnToDeckAnimationPlanner.Build(
                before, after, new PlayerId(0), after.Revision, false, hints,
                Array.Empty<UAReturnToDeckSelectionVisual>()).Single();

            Assert.That(cue.Type,
                Is.EqualTo(UACombatAnimationCueType.ReturnToDeck));
            Assert.That(cue.ReturnToDeckItems.Select(item => item.Destination),
                Is.EqualTo(new[]
                {
                    UAReturnToDeckDestination.Top,
                    UAReturnToDeckDestination.Bottom
                }));
            Assert.That(cue.ReturnToDeckItems.Select(item => item.SourceKey),
                Is.EqualTo(new[] { "instance:front-b", "back:back-a" }));
            Assert.That(cue.SourceKeys, Is.EqualTo(new[]
            {
                "instance:front-b", "back:back-a", "deck-back:1"
            }));
            Assert.That(string.Join("|", cue.SourceKeys),
                Does.Not.Contain("DEF/").And.Not.Contain("token"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReturnPlannerResolvesEverySourceByOrdinalOrBoardSlot(bool collapsed)
        {
            GameObject operation = new GameObject("return-operation", typeof(RectTransform));
            GameObject selection = new GameObject("return-selection", typeof(RectTransform));
            selection.transform.SetParent(operation.transform, false);
            UACollapsiblePanel panel = UACollapsiblePanel.Attach(operation, selection, null);
            panel.BeginOperation("effect:order-session:0:top", "Order cards");
            if (collapsed)
                panel.Collapse();
            try
            {
                EffectSessionSnapshot session = ReturnOrderSession(
                    "order-session", 0, 2);
                CardSnapshot raid = EntryCard("raid", 0,
                    CardZone.FrontLine, 3, new[]
                    {
                        EntryLayer("body", 0), EntryLayer("raid", 0)
                    });
                PlayerSnapshot before = ReturnSnapshot(20,
                    ReturnPlayer(0,
                        hand: ReturnZone(EntryCard("hand", 0,
                            CardZone.Hand, 5)),
                        front: ReturnZone(raid),
                        energy: ReturnZone(EntryCard("energy", 0,
                            CardZone.EnergyLine, 2)),
                        outside: ReturnZone(EntryCard("outside", 0,
                            CardZone.Outside, 4)),
                        removed: ReturnZone(EntryCard("removed", 0,
                            CardZone.Removed, 7))),
                    ReturnPlayer(1), session);
                PlayerSnapshot after = ReturnSnapshot(21,
                    ReturnPlayer(0, deckCount: 6), ReturnPlayer(1));
                var hints = new[]
                {
                    ReturnHint(0, UAReturnToDeckSourceKind.Removed, 0,
                        UAReturnToDeckDestination.Top, 4),
                    ReturnHint(0, UAReturnToDeckSourceKind.FrontLine, 3,
                        UAReturnToDeckDestination.Top, 1),
                    ReturnHint(0, UAReturnToDeckSourceKind.EffectSelection, 1,
                        UAReturnToDeckDestination.Top, 5),
                    ReturnHint(0, UAReturnToDeckSourceKind.Hand, 0,
                        UAReturnToDeckDestination.Top, 0),
                    ReturnHint(0, UAReturnToDeckSourceKind.Outside, 0,
                        UAReturnToDeckDestination.Top, 3),
                    ReturnHint(0, UAReturnToDeckSourceKind.EnergyLine, 2,
                        UAReturnToDeckDestination.Top, 2)
                };
                var visuals = new[]
                {
                    new UAReturnToDeckSelectionVisual(1,
                        "return-selection:order-session:1", selection)
                };

                UACombatAnimationCue cue = UAReturnToDeckAnimationPlanner.Build(
                    before, after, new PlayerId(0), after.Revision, false,
                    hints, visuals).Single();

                Assert.That(cue.ReturnToDeckItems.Select(item => item.SourceKind),
                    Is.EqualTo(new[]
                    {
                        UAReturnToDeckSourceKind.Hand,
                        UAReturnToDeckSourceKind.FrontLine,
                        UAReturnToDeckSourceKind.EnergyLine,
                        UAReturnToDeckSourceKind.Outside,
                        UAReturnToDeckSourceKind.Removed,
                        UAReturnToDeckSourceKind.EffectSelection
                    }));
                Assert.That(cue.ReturnToDeckItems.Select(item => item.SourceKey),
                    Is.EqualTo(new[]
                    {
                        "instance:hand", "instance:raid", "instance:energy",
                        "instance:outside", "instance:removed",
                        "return-selection:order-session:1"
                    }));
                Assert.That(cue.ReturnToDeckItems.Select(item => item.SourceSlot),
                    Is.EqualTo(new[] { 5, 3, 2, 4, 7, 1 }));
                Assert.That(cue.ReturnToDeckItems.Select(item => item.IsRaidStack),
                    Is.EqualTo(new[] { false, true, false, false, false, false }));
                Assert.That(visuals[0].Visual, Is.SameAs(selection));
                Assert.That(selection.transform.parent, Is.SameAs(operation.transform));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(operation);
            }
        }

        [Test]
        public void ReturnPlannerRejectsInvalidOrUntrustedGroupsAsAWhole()
        {
            EffectSessionSnapshot session = ReturnOrderSession(
                "invalid-order", 0, 1);
            PlayerSnapshot before = ReturnSnapshot(30,
                ReturnPlayer(0,
                    hand: ReturnZone(EntryCard("hand", 0,
                        CardZone.Hand, 0)),
                    outside: ReturnZone(EntryCard("outside", 0,
                        CardZone.Outside, 0))),
                ReturnPlayer(1), session);
            PlayerSnapshot after = ReturnSnapshot(31,
                ReturnPlayer(0, deckCount: 2), ReturnPlayer(1));
            UAReturnToDeckEventItem valid = ReturnHint(0,
                UAReturnToDeckSourceKind.Hand, 0,
                UAReturnToDeckDestination.Top, 0);
            var noVisuals = Array.Empty<UAReturnToDeckSelectionVisual>();

            Assert.That(UAReturnToDeckAnimationPlanner.Build(null, after,
                new PlayerId(0), after.Revision, false, new[] { valid },
                noVisuals), Is.Empty);
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, null,
                new PlayerId(0), after.Revision, false, new[] { valid },
                noVisuals), Is.Empty);
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before,
                ReturnSnapshot(30, ReturnPlayer(0), ReturnPlayer(1)),
                new PlayerId(0), 30, false, new[] { valid }, noVisuals),
                Is.Empty);
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before,
                ReturnSnapshot(31, ReturnPlayer(0), ReturnPlayer(1),
                    matchId: "another-match"), new PlayerId(0),
                31, false, new[] { valid }, noVisuals), Is.Empty);
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false,
                Array.Empty<UAReturnToDeckEventItem>(), noVisuals), Is.Empty);
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false, new[]
                {
                    valid,
                    ReturnHint(1, UAReturnToDeckSourceKind.Outside, 0,
                        UAReturnToDeckDestination.Bottom, 0)
                }, noVisuals), Is.Empty, "Mixed owners must reject the group.");
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false, new[]
                {
                    valid,
                    ReturnHint(0, UAReturnToDeckSourceKind.Hand, 0,
                        UAReturnToDeckDestination.Bottom, 0)
                }, noVisuals), Is.Empty, "Duplicate sources must reject the group.");
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false, new[]
                {
                    valid,
                    ReturnHint(0, UAReturnToDeckSourceKind.Outside, 0,
                        UAReturnToDeckDestination.Top, 0)
                }, noVisuals), Is.Empty,
                "Duplicate destination order must reject the group.");
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false, new[]
                {
                    ReturnHint(0, UAReturnToDeckSourceKind.FrontLine, 99,
                        UAReturnToDeckDestination.Top, 0)
                }, noVisuals), Is.Empty);
            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false, new[]
                {
                    ReturnHint(0, UAReturnToDeckSourceKind.EffectSelection, 0,
                        UAReturnToDeckDestination.Top, 0)
                }, noVisuals), Is.Empty,
                "Selection hints require the captured visual.");

            PlayerSnapshot wrongCardOwner = ReturnSnapshot(30,
                ReturnPlayer(0, hand: ReturnZone(EntryCard("borrowed", 1,
                    CardZone.Hand, 0))), ReturnPlayer(1));
            Assert.That(UAReturnToDeckAnimationPlanner.Build(wrongCardOwner,
                after, new PlayerId(0), after.Revision, false,
                new[] { valid }, noVisuals), Is.Empty,
                "A hint owner must own the resolved card.");
        }

        [Test]
        public void ReturnPlannerRejectsStaleHintWhenSourceDidNotLeave()
        {
            CardSnapshot card = EntryCard("still-here", 0,
                CardZone.Hand, 0);
            PlayerSnapshot before = ReturnSnapshot(40,
                ReturnPlayer(0, hand: ReturnZone(card)), ReturnPlayer(1));
            PlayerSnapshot after = ReturnSnapshot(41,
                ReturnPlayer(0, hand: ReturnZone(card)), ReturnPlayer(1));

            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), after.Revision, false, new[]
                {
                    ReturnHint(0, UAReturnToDeckSourceKind.Hand, 0,
                        UAReturnToDeckDestination.Top, 0)
                }, Array.Empty<UAReturnToDeckSelectionVisual>()), Is.Empty);
        }

        [Test]
        public void ReturnPlannerRejectsHintFromDifferentRevision()
        {
            PlayerSnapshot before = ReturnSnapshot(50,
                ReturnPlayer(0, hand: ReturnZone(EntryCard("returning", 0,
                    CardZone.Hand, 0))), ReturnPlayer(1));
            PlayerSnapshot after = ReturnSnapshot(51,
                ReturnPlayer(0, deckCount: 1), ReturnPlayer(1));

            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), 50, false,
                new[]
                {
                    ReturnHint(0, UAReturnToDeckSourceKind.Hand, 0,
                        UAReturnToDeckDestination.Top, 0)
                }, Array.Empty<UAReturnToDeckSelectionVisual>()), Is.Empty);
        }

        [Test]
        public void ReturnPlannerRejectsRecoveryContext()
        {
            PlayerSnapshot before = ReturnSnapshot(60,
                ReturnPlayer(0, hand: ReturnZone(EntryCard("returning", 0,
                    CardZone.Hand, 0))), ReturnPlayer(1));
            PlayerSnapshot after = ReturnSnapshot(61,
                ReturnPlayer(0, deckCount: 1), ReturnPlayer(1));

            Assert.That(UAReturnToDeckAnimationPlanner.Build(before, after,
                new PlayerId(0), 61, true,
                new[]
                {
                    ReturnHint(0, UAReturnToDeckSourceKind.Hand, 0,
                        UAReturnToDeckDestination.Top, 0)
                }, Array.Empty<UAReturnToDeckSelectionVisual>()), Is.Empty);
        }

        [TestCase(UACombatAnimationCueType.Attack)]
        [TestCase(UACombatAnimationCueType.Block)]
        public void RaidCombatProxyUsesTopCardFace(object cueTypeValue)
        {
            var cueType = (UACombatAnimationCueType)cueTypeValue;
            GameObject canvas = new GameObject("raid-proxy-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("raid-proxy-controller",
                typeof(RectTransform));
            GameObject attacker = new GameObject("raid-attacker",
                typeof(RectTransform));
            GameObject blocker = new GameObject("blocker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Texture2D texture = new Texture2D(4, 2);
            Sprite bodySprite = Sprite.Create(texture,
                new Rect(0, 0, 2, 2), Vector2.zero);
            Sprite raidSprite = Sprite.Create(texture,
                new Rect(2, 0, 2, 2), Vector2.zero);
            bodySprite.name = "Body Sprite";
            raidSprite.name = "Raid Sprite";
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                attacker.transform.SetParent(canvas.transform, false);
                blocker.transform.SetParent(canvas.transform, false);
                Transform layers = new GameObject("RaidLayers",
                    typeof(RectTransform)).transform;
                layers.SetParent(attacker.transform, false);
                Image body = new GameObject("body", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                body.transform.SetParent(layers, false);
                body.sprite = bodySprite;
                Image front = new GameObject("Front", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                front.transform.SetParent(attacker.transform, false);
                front.sprite = raidSprite;
                blocker.GetComponent<Image>().sprite = bodySprite;

                var controller = owner.AddComponent<UACombatAnimationController>();
                string[] keys = cueType == UACombatAnimationCueType.Block
                    ? new[] { "instance:raid", "instance:blocker" }
                    : new[] { "instance:raid" };
                var cue = new UACombatAnimationCue(cueType,
                    new PlayerId(0), new PlayerId(1), keys);
                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, key => key == "instance:raid"
                        ? attacker : blocker);

                Image proxy = prepared.Cues.Single().Proxies
                    .Single(item => item.Key == "instance:raid").Image;
                Assert.That(proxy.sprite, Is.SameAs(raidSprite));
                Assert.That(proxy.sprite, Is.Not.SameAs(bodySprite));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
                UnityEngine.Object.DestroyImmediate(bodySprite);
                UnityEngine.Object.DestroyImmediate(raidSprite);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [UnityTest]
        public IEnumerator LocalDrawRevealsFaceAndCompletesAfterOneAndHalfSeconds() =>
            PlayDrawSequence(true, null, 1);

        [UnityTest]
        public IEnumerator OpponentDrawKeepsDeckBackThroughoutFlight() =>
            PlayDrawSequence(false, null, 1);

        [UnityTest]
        public IEnumerator TwoDrawsNotifyEachDestinationInOrder() =>
            PlayDrawSequence(true, null, 2);

        [UnityTest]
        public IEnumerator MissingDeckDrawShowsTimedFallback() =>
            PlayDrawSequence(true, "deck", 1);

        [UnityTest]
        public IEnumerator MissingDestinationDrawShowsTimedFallback() =>
            PlayDrawSequence(true, "destination", 1);

        [UnityTest]
        public IEnumerator MissingBothDrawVisualsShowsTimedFallback() =>
            PlayDrawSequence(true, "both", 1);

        private static IEnumerator PlayDrawSequence(bool reveal, string missing,
            int count)
        {
            var canvas = new GameObject("draw-canvas", typeof(RectTransform),
                typeof(Canvas));
            var owner = new GameObject("draw-controller", typeof(RectTransform));
            var deck = new GameObject("deck", typeof(RectTransform), typeof(Image));
            var target = new GameObject("hand", typeof(RectTransform), typeof(Image));
            var texture = new Texture2D(2, 2);
            Sprite back = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
            Sprite face = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                deck.transform.SetParent(canvas.transform, false);
                target.transform.SetParent(canvas.transform, false);
                deck.GetComponent<Image>().sprite = back;
                target.GetComponent<Image>().sprite = face;
                ((RectTransform)target.transform).anchoredPosition = new Vector2(200, -100);
                var controller = owner.AddComponent<UACombatAnimationController>();
                controller.Configure(0, null, null);
                int seat = reveal ? 0 : 1;
                string deckKey = "deck-back:" + seat;
                var keys = Enumerable.Range(0, count).Select(index =>
                    "instance:drawn" + (index == 0 ? "" : index.ToString())).ToArray();
                // Destination first deliberately verifies lookup by key, not proxy order.
                var cues = keys.Select(key => new UACombatAnimationCue(
                    UACombatAnimationCueType.Draw, new PlayerId(seat),
                    new PlayerId(1 - seat), new[] { key, deckKey },
                    destinationKey: key, revealDestinationFace: reveal)).ToArray();
                var prepared = controller.Prepare(cues, key =>
                    key == deckKey
                        ? (missing == "deck" || missing == "both" ? null : deck)
                        : (missing == "destination" || missing == "both" ? null : target));
                Assert.That(prepared, Is.Not.Null, "Draw must retain fallback cues.");
                var completedKeys = new List<string>();
                var completionTimes = new List<float>();
                bool completed = false;
                float startedAt = Time.realtimeSinceStartup;
                Action<UACombatAnimationCue> onCueCompleted = cue =>
                {
                    completedKeys.Add(cue.DestinationKey);
                    completionTimes.Add(Time.realtimeSinceStartup - startedAt);
                };
                controller.Enqueue(prepared, () => completed = true,
                    onCueCompleted: onCueCompleted);
                Assert.That(controller.IsPlaying, Is.True);
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.That(completed, Is.False, "Draw cannot complete before one second.");
                if (missing != null)
                {
                    Assert.That(canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                        .Any(label => label.text == "DRAW!"), Is.True);
                }
                else
                {
                    Image moving = prepared.Cues[0].Proxies.Single(proxy =>
                        proxy.Key == deckKey).Image;
                    Assert.That(moving.sprite, Is.SameAs(reveal ? face : back));
                    Assert.That(moving.gameObject.activeSelf, Is.True);
                }
                float timeout = startedAt + count * 2.2f;
                while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
                {
                    if (!reveal && missing == null)
                        foreach (var proxy in prepared.Cues.SelectMany(cue => cue.Proxies)
                            .Where(proxy => proxy.Key == deckKey))
                            Assert.That(proxy.Image.sprite, Is.SameAs(back));
                    yield return null;
                }
                Assert.That(completed, Is.True);
                Assert.That(Time.realtimeSinceStartup - startedAt,
                    Is.InRange(count * 1.35f, count * 2.2f));
                Assert.That(completedKeys, Is.EqualTo(keys));
                for (int index = 0; index < count; index++)
                    Assert.That(completionTimes[index],
                        Is.InRange((index + 1) * 1.35f, (index + 1) * 2.2f));
                Assert.That(controller.LiveProxyCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
                UnityEngine.Object.DestroyImmediate(back);
                UnityEngine.Object.DestroyImmediate(face);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void LocalDeckDecreaseAndNewHandCardProducesFaceUpDrawCue()
        {
            CardSnapshot existing = HandCard("old", null, 0, 0);
            CardSnapshot drawn = HandCard("drawn", null, 0, 1);
            PlayerSnapshot before = DrawSnapshot(1,
                DrawPlayer(0, 20, existing), DrawPlayer(1, 20));
            PlayerSnapshot after = DrawSnapshot(2,
                DrawPlayer(0, 19, existing, drawn), DrawPlayer(1, 20));

            UACombatAnimationCue cue = UADrawAnimationPlanner.Build(
                before, after, new PlayerId(0)).Single();

            Assert.That(cue.Type, Is.EqualTo(UACombatAnimationCueType.Draw));
            Assert.That(cue.SourceKeys,
                Is.EqualTo(new[] { "deck-back:0", "instance:drawn" }));
            Assert.That(cue.DestinationKey, Is.EqualTo("instance:drawn"));
            Assert.That(cue.RevealDestinationFace, Is.True);
        }

        [Test]
        public void OpponentMultiDrawUsesBackTokensInSlotOrder()
        {
            CardSnapshot second = HandCard(null, "new-b", 1, 2);
            CardSnapshot first = HandCard(null, "new-a", 1, 1);
            PlayerSnapshot before = DrawSnapshot(4,
                DrawPlayer(0, 20), DrawPlayer(1, 20));
            PlayerSnapshot after = DrawSnapshot(5,
                DrawPlayer(0, 20), DrawPlayer(1, 18, second, first));

            UACombatAnimationCue[] cues = UADrawAnimationPlanner.Build(
                before, after, new PlayerId(0)).ToArray();

            Assert.That(cues.Select(item => item.DestinationKey),
                Is.EqualTo(new[] { "back:new-a", "back:new-b" }));
            Assert.That(cues.All(item => !item.RevealDestinationFace), Is.True);
        }

        [Test]
        public void MulliganAndOtherZoneReturnDoNotProduceDrawCues()
        {
            CardSnapshot returned = HandCard("returned", null, 0, 0);
            PlayerSnapshot mulliganBefore = DrawSnapshot(1,
                DrawPlayer(0, 20), DrawPlayer(1, 20),
                new PendingDecisionSnapshot(DecisionKind.Mulligan,
                    new PlayerId(0)));
            PlayerSnapshot mulliganAfter = DrawSnapshot(2,
                DrawPlayer(0, 13, returned), DrawPlayer(1, 20),
                new PendingDecisionSnapshot(DecisionKind.Mulligan,
                    new PlayerId(1)));
            Assert.That(UADrawAnimationPlanner.Build(mulliganBefore,
                mulliganAfter, new PlayerId(0)), Is.Empty);

            PlayerStateSnapshot zoneBefore = DrawPlayer(0, 20,
                outside: new ZoneSnapshot(1, new[] { returned }));
            PlayerSnapshot returnBefore = DrawSnapshot(3, zoneBefore,
                DrawPlayer(1, 20));
            PlayerSnapshot returnAfter = DrawSnapshot(4,
                DrawPlayer(0, 19, returned), DrawPlayer(1, 20));
            Assert.That(UADrawAnimationPlanner.Build(returnBefore,
                returnAfter, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void FirstRecoveryEquivalentOrInvalidSnapshotProducesNoDrawCue()
        {
            PlayerSnapshot snapshot = DrawSnapshot(2,
                DrawPlayer(0, 19, HandCard("drawn", null, 0, 0)),
                DrawPlayer(1, 20));
            Assert.That(UADrawAnimationPlanner.Build(null, snapshot,
                new PlayerId(0)), Is.Empty);
            Assert.That(UADrawAnimationPlanner.Build(snapshot, snapshot,
                new PlayerId(0)), Is.Empty);
            Assert.That(UADrawAnimationPlanner.Build(snapshot,
                DrawSnapshot(3, DrawPlayer(0, 18), DrawPlayer(1, 20),
                    matchId: "other-match"), new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void AttackDeclarationWaitsForBlockDecision()
        {
            CardSnapshot active = Card("attacker", 0, CardZone.FrontLine, 0);
            CardSnapshot rested = Card("attacker", 0, CardZone.FrontLine, 0,
                CardOrientation.Rested);
            PlayerSnapshot previous = Snapshot(1,
                Player(0, front: Zone(active)), Player(1));
            PlayerSnapshot current = Snapshot(2,
                Player(0, front: Zone(rested)), Player(1),
                new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
                    "attacker", null, 1), AttackStep.SelectingInitialLife);

            Assert.That(UACombatAnimationPlanner.Build(previous, current),
                Is.Empty);
        }

        [Test]
        public void RestedDefenderProducesBlockCue()
        {
            CardSnapshot attacker = Card("attacker", 0,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            CardSnapshot activeBlocker = Card("blocker", 1,
                CardZone.FrontLine, 0);
            CardSnapshot restedBlocker = Card("blocker", 1,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            var pendingBefore = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            var pendingAfter = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", "blocker", 1);
            PlayerSnapshot previous = Snapshot(1,
                Player(0, front: Zone(attacker)),
                Player(1, front: Zone(activeBlocker)), pendingBefore,
                AttackStep.SelectingBlocker);
            PlayerSnapshot current = Snapshot(2,
                Player(0, front: Zone(attacker)),
                Player(1, front: Zone(restedBlocker)), pendingAfter,
                AttackStep.AttackEnd);

            UACombatAnimationCue cue = UACombatAnimationPlanner
                .Build(previous, current).Single();

            Assert.That(cue.Type, Is.EqualTo(UACombatAnimationCueType.Block));
            Assert.That(cue.SourceKeys, Is.EqualTo(new[]
            {
                "instance:attacker", "instance:blocker"
            }));
            Assert.That(cue.DefeatedKey, Is.Null);
        }

        [Test]
        public void SidelinedDefenderMarksBlockerAsDefeated()
        {
            CardSnapshot attacker = Card("attacker", 0,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            CardSnapshot blocker = Card("blocker", 1,
                CardZone.FrontLine, 0);
            CardSnapshot sidelined = Card("blocker", 1,
                CardZone.Outside, 0, CardOrientation.Rested);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            PlayerSnapshot previous = Snapshot(1,
                Player(0, front: Zone(attacker)),
                Player(1, front: Zone(blocker)), pending,
                AttackStep.SelectingBlocker);
            PlayerSnapshot current = Snapshot(2,
                Player(0, front: Zone(attacker)),
                Player(1, outside: Zone(sidelined)), null,
                AttackStep.None);

            UACombatAnimationCue cue = UACombatAnimationPlanner
                .Build(previous, current).Single();

            Assert.That(cue.Type, Is.EqualTo(UACombatAnimationCueType.Block));
            Assert.That(cue.DefeatedKey, Is.EqualTo("instance:blocker"));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void SurvivingFirstDoubleBlockHasIndistinguishablePublicSnapshots(
            int viewerSeat)
        {
            var attackerOwner = new PlayerId(0);
            var defenderOwner = new PlayerId(1);
            var state = new MatchState("double-block-evidence", 1,
                new PlayerMatchState(attackerOwner),
                new PlayerMatchState(defenderOwner))
            {
                Phase = UAPhase.Attack,
                AttackStep = AttackStep.SelectingBlocker,
                Revision = 1,
                PendingAttack = new PendingAttackState(attackerOwner,
                    defenderOwner, "attacker")
            };
            CardDefinition Definition(string id, int bp,
                params Keyword[] keywords) => new CardDefinition(id,
                    CardType.Character, bp, 0, EnergyRequirement.None,
                    EnergyRequirement.None, string.Empty, string.Empty,
                    TriggerKind.None, string.Empty, keywords);
            state.Player(0).FrontLine.Add(new CardState("attacker",
                Definition("TEST/ATTACKER", 1000), attackerOwner,
                CardZone.FrontLine)
                { Slot = 0, Orientation = CardOrientation.Rested });
            for (int index = 0; index < 2; index++)
            {
                state.Player(1).FrontLine.Add(new CardState("blocker-" + index,
                    Definition("TEST/DOUBLE", 4000, Keyword.DoubleBlock),
                    defenderOwner, CardZone.FrontLine) { Slot = index });
            }
            state.Player(1).Life.Add(new CardState("reserved-life",
                Definition("TEST/LIFE", 1000), defenderOwner, CardZone.Life)
                { Slot = 0 });
            state.PendingAttack.SetReservedLife(new[] { "reserved-life" });

            MatchState otherBlockerState = state.DeepClone();
            var viewer = new PlayerId(viewerSeat);
            PlayerSnapshot before = PlayerSnapshotBuilder.Build(state, viewer);
            string Json(object value) =>
                Newtonsoft.Json.JsonConvert.SerializeObject(value);
            Assert.That(Json(PlayerSnapshotBuilder.Build(otherBlockerState,
                viewer)), Is.EqualTo(Json(before)));

            var engine = new UAAttackEngine();
            Assert.That(engine.DeclareBlock(state, defenderOwner, "blocker-0")
                .Accepted, Is.True);
            Assert.That(engine.DeclareBlock(otherBlockerState, defenderOwner,
                "blocker-1").Accepted, Is.True);
            state.Revision++;
            otherBlockerState.Revision++;
            PlayerSnapshot after = PlayerSnapshotBuilder.Build(state, viewer);
            PlayerSnapshot otherAfter = PlayerSnapshotBuilder.Build(
                otherBlockerState, viewer);

            Assert.That(state.DoubleBlockUsedInstanceIds,
                Is.EqualTo(new[] { "blocker-0" }));
            Assert.That(otherBlockerState.DoubleBlockUsedInstanceIds,
                Is.EqualTo(new[] { "blocker-1" }));
            Assert.That(Json(after), Is.EqualTo(Json(otherAfter)),
                "Different authoritative blockers produce identical public snapshots.");
            Assert.That(Json(after.Players), Is.EqualTo(Json(before.Players)));
            Assert.That(after.PendingAttack, Is.Null);
            Assert.That(after.PendingAttackEnd, Is.Null);
            Assert.That(after.PendingEffectSession, Is.Null);
            Assert.That(after.PendingTriggerCheck, Is.Null);
            Assert.That(after.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(after.Events, Is.Empty);
            // The public snapshots cannot distinguish the chosen blocker.
            // Keep this limitation explicit instead of guessing an animation.
            Assert.That(UACombatAnimationPlanner.Build(before, after), Is.Empty);
            UACombatAnimationCue cue = UACombatAnimationPlanner
                .Build(before, after, "blocker-0").Single();
            Assert.That(cue.Type, Is.EqualTo(UACombatAnimationCueType.Block));
            Assert.That(cue.SourceKeys, Is.EqualTo(new[]
            {
                "instance:attacker", "instance:blocker-0"
            }));
            Assert.That(cue.DefeatedKey, Is.Null);
        }

        [Test]
        public void RemovedDefendingLifeProducesLifeDamageCue()
        {
            CardSnapshot damaged = HiddenLife("life-back-a", 1, 0);
            CardSnapshot remaining = HiddenLife("life-back-b", 1, 1);
            CardSnapshot revealed = Card("life-a", 1,
                CardZone.RevealedLife, 0);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1,
                new[] { "life-back-a" }, 1);
            PlayerSnapshot previous = Snapshot(1, Player(0),
                Player(1, life: Zone(damaged, remaining)), pending,
                AttackStep.AwaitingBlockDecision);
            PlayerSnapshot current = Snapshot(2, Player(0),
                Player(1, life: Zone(remaining), revealed: Zone(revealed)),
                pending, AttackStep.AttackEnd);

            IReadOnlyList<UACombatAnimationCue> cues =
                UACombatAnimationPlanner.Build(previous, current);

            Assert.That(cues.Select(cue => cue.Type).ToArray(), Is.EqualTo(new[]
            {
                UACombatAnimationCueType.Attack,
                UACombatAnimationCueType.LifeDamage
            }));
            UACombatAnimationCue cue = cues[1];
            Assert.That(cue.SourceKeys,
                Is.EqualTo(new[] { "back:life-back-a" }));
            Assert.That(cue.DefendingPlayer, Is.EqualTo(new PlayerId(1)));
        }

        [Test]
        public void UnblockedLifeDamageQueuesAttackBeforeLifeDamage()
        {
            CardSnapshot attacker = Card("attacker", 0, CardZone.FrontLine, 0,
                CardOrientation.Rested);
            CardSnapshot damaged = HiddenLife("life-back", 1, 0);
            CardSnapshot revealed = Card("life-card", 1,
                CardZone.RevealedLife, 0);
            var attack = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1,
                new[] { "life-back" }, 1);
            PlayerSnapshot previous = Snapshot(1,
                Player(0, front: Zone(attacker)), Player(1, life: Zone(damaged)),
                attack, AttackStep.AwaitingBlockDecision);
            PlayerSnapshot current = Snapshot(2,
                Player(0, front: Zone(attacker)),
                Player(1, revealed: Zone(revealed)), attack,
                AttackStep.TriggerCheck);

            Assert.That(UACombatAnimationPlanner.Build(previous, current)
                .Select(cue => cue.Type).ToArray(), Is.EqualTo(new[]
                {
                    UACombatAnimationCueType.Attack,
                    UACombatAnimationCueType.LifeDamage
                }));
        }

        [Test]
        public void TriggerSnapshotWithoutPendingAttackQueuesFallbackAttack()
        {
            CardSnapshot damaged = HiddenLife("life-back", 1, 0);
            CardSnapshot revealed = Card("life-card", 1,
                CardZone.RevealedLife, 0);
            var trigger = new TriggerCheckSnapshot(new PlayerId(0),
                new PlayerId(1), new[] { "life-card" },
                Array.Empty<string>(), 0, null);
            PlayerSnapshot previous = Snapshot(1, Player(0),
                Player(1, life: Zone(damaged)));
            PlayerSnapshot current = Snapshot(2, Player(0),
                Player(1, revealed: Zone(revealed)), null,
                AttackStep.TriggerCheck, trigger);

            IReadOnlyList<UACombatAnimationCue> cues =
                UACombatAnimationPlanner.Build(previous, current);

            Assert.That(cues.Select(cue => cue.Type).ToArray(),
                Is.EqualTo(new[]
                {
                    UACombatAnimationCueType.Attack,
                    UACombatAnimationCueType.LifeDamage
                }));
            Assert.That(cues[0].SourceKeys, Is.Empty,
                "Missing attack identity must use the visible fallback.");
        }

        [Test]
        public void BlockedLifeDamageDoesNotAddUnblockedAttackCue()
        {
            CardSnapshot attacker = Card("attacker", 0, CardZone.FrontLine, 0,
                CardOrientation.Rested);
            CardSnapshot damaged = HiddenLife("life-back", 1, 0);
            CardSnapshot revealed = Card("life-card", 1,
                CardZone.RevealedLife, 0);
            var attack = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", "blocker", 1,
                new[] { "life-back" }, 1);
            PlayerSnapshot previous = Snapshot(1,
                Player(0, front: Zone(attacker)), Player(1, life: Zone(damaged)),
                attack, AttackStep.AttackEnd);
            PlayerSnapshot current = Snapshot(2,
                Player(0, front: Zone(attacker)),
                Player(1, revealed: Zone(revealed)), attack,
                AttackStep.TriggerCheck);

            IReadOnlyList<UACombatAnimationCue> cues =
                UACombatAnimationPlanner.Build(previous, current);

            Assert.That(cues.Any(cue =>
                cue.Type == UACombatAnimationCueType.Attack), Is.False);
            Assert.That(cues.Any(cue =>
                cue.Type == UACombatAnimationCueType.LifeDamage), Is.True);
        }

        [Test]
        public void LifeChangeWithoutPendingAttackDoesNotAnimate()
        {
            PlayerSnapshot previous = Snapshot(1, Player(0),
                Player(1, life: Zone(HiddenLife("life-back", 1, 0))));
            PlayerSnapshot current = Snapshot(2, Player(0), Player(1));

            Assert.That(UACombatAnimationPlanner.Build(previous, current),
                Is.Empty);
        }

        [UnityTest]
        public IEnumerator EnqueueRaisesOverlayAboveLaterDialog()
        {
            GameObject canvasObject = new GameObject("combat-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("combat-animation",
                typeof(RectTransform));
            GameObject card = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            GameObject dialog = new GameObject("later-dialog",
                typeof(RectTransform));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                card.transform.SetParent(canvasObject.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker" });
                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, _ => card);
                Transform overlay = canvasObject.transform.Find(
                    "Combat Animation Overlay");
                dialog.transform.SetParent(canvasObject.transform, false);
                dialog.transform.SetAsLastSibling();
                Assert.That(dialog.transform.GetSiblingIndex(),
                    Is.EqualTo(canvasObject.transform.childCount - 1),
                    "The reproduction requires a dialog created after the overlay.");

                controller.Enqueue(prepared);

                Assert.That(overlay.GetSiblingIndex(),
                    Is.EqualTo(canvasObject.transform.childCount - 1),
                    "Combat animation must remain visible above later dialogs.");
                controller.CancelAll();
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dialog);
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator CueLessUpdateRestoresActiveOverlayOrdering()
        {
            GameObject canvasObject = new GameObject("combat-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("combat-animation",
                typeof(RectTransform));
            GameObject card = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            GameObject dialog = new GameObject("later-dialog",
                typeof(RectTransform));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                card.transform.SetParent(canvasObject.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker" });
                controller.Enqueue(controller.Prepare(
                    new[] { cue }, _ => card));
                Transform overlay = canvasObject.transform.Find(
                    "Combat Animation Overlay");
                dialog.transform.SetParent(canvasObject.transform, false);
                dialog.transform.SetAsLastSibling();

                controller.Enqueue(null);

                Assert.That(overlay.GetSiblingIndex(),
                    Is.EqualTo(canvasObject.transform.childCount - 1),
                    "A cue-less UI refresh must not cover an active animation.");
                controller.CancelAll();
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dialog);
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator DisabledControllerDiscardsPreparedSequence()
        {
            GameObject canvasObject = new GameObject("combat-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("combat-animation",
                typeof(RectTransform));
            GameObject card = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                card.transform.SetParent(canvasObject.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker" });
                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, _ => card);
                controller.enabled = false;

                controller.Enqueue(prepared);

                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(controller.LiveProxyCount, Is.Zero,
                    "Disabled presentation must not retain stale proxies.");
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator DestroyingControllerRemovesCanvasOverlay()
        {
            GameObject canvasObject = new GameObject("combat-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("combat-animation",
                typeof(RectTransform));
            GameObject card = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                card.transform.SetParent(canvasObject.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                controller.Prepare(new[]
                {
                    new UACombatAnimationCue(
                        UACombatAnimationCueType.Attack,
                        new PlayerId(0), new PlayerId(1),
                        new[] { "instance:attacker" })
                }, _ => card);
                Assert.That(canvasObject.transform.Find(
                    "Combat Animation Overlay"), Is.Not.Null);

                UnityEngine.Object.Destroy(owner);
                yield return null;

                Assert.That(canvasObject.transform.Find(
                    "Combat Animation Overlay"), Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator LifePopupUsesAuthoritativeDamageCount()
        {
            GameObject canvasObject = new GameObject("combat-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("combat-animation",
                typeof(RectTransform));
            GameObject card = new GameObject("life-card",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                card.transform.SetParent(canvasObject.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.LifeDamage,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "back:one", "back:two" });
                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, key => key == "back:one" ? card : null);

                controller.Enqueue(prepared);
                yield return null;

                TextMeshProUGUI popup = canvasObject
                    .GetComponentsInChildren<TextMeshProUGUI>(true)
                    .FirstOrDefault(item =>
                        item.gameObject.name == "Combat Animation Label");
                Assert.That(popup, Is.Not.Null);
                Assert.That(popup.text, Is.EqualTo("-2 LIFE"));
                controller.CancelAll();
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator PreparedAttackCreatesThenRemovesVisualProxy()
        {
            GameObject canvasObject = new GameObject("combat-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("combat-animation",
                typeof(RectTransform));
            GameObject card = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                card.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)card.transform).sizeDelta =
                    new Vector2(80f, 112f);
                card.GetComponent<Image>().color = Color.cyan;
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                controller.Configure(0, null, null);
                var visualMap = new Dictionary<string, GameObject>
                {
                    ["instance:attacker"] = card
                };
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker" });

                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, key => visualMap.TryGetValue(key,
                        out GameObject visual) ? visual : null);

                Assert.That(prepared, Is.Not.Null);
                Assert.That(controller.LiveProxyCount, Is.EqualTo(1));
                Assert.That(card.activeSelf, Is.True,
                    "Preparing animation must not hide authoritative visuals.");

                controller.Enqueue(prepared);
                Assert.That(controller.IsPlaying, Is.True);
                float timeout = Time.realtimeSinceStartup + 2f;
                while (controller.IsPlaying &&
                    Time.realtimeSinceStartup < timeout)
                {
                    yield return null;
                }

                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(controller.LiveProxyCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator UnblockedAttackAndLifeDamageLastAboutThreeSeconds()
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject owner = new GameObject("controller",
                typeof(RectTransform));
            GameObject attacker = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            GameObject life = new GameObject("life", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                attacker.transform.SetParent(canvas.transform, false);
                life.transform.SetParent(canvas.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                controller.Configure(0, null, null);
                var visuals = new Dictionary<string, GameObject>
                {
                    ["instance:attacker"] = attacker,
                    ["back:life"] = life
                };
                var cues = new[]
                {
                    new UACombatAnimationCue(UACombatAnimationCueType.Attack,
                        new PlayerId(0), new PlayerId(1),
                        new[] { "instance:attacker" }),
                    new UACombatAnimationCue(
                        UACombatAnimationCueType.LifeDamage,
                        new PlayerId(0), new PlayerId(1),
                        new[] { "back:life" })
                };
                UACombatPreparedSequence prepared = controller.Prepare(cues,
                    key => visuals.TryGetValue(key, out GameObject visual)
                        ? visual
                        : null);

                float startedAt = Time.realtimeSinceStartup;
                controller.Enqueue(prepared);
                float timeout = startedAt + 5f;
                while (controller.IsPlaying &&
                    Time.realtimeSinceStartup < timeout)
                {
                    yield return null;
                }
                float elapsed = Time.realtimeSinceStartup - startedAt;

                Assert.That(controller.IsPlaying, Is.False,
                    "Combat animation did not finish within five seconds.");
                Assert.That(elapsed, Is.InRange(2.8f, 4.0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(life);
                UnityEngine.Object.DestroyImmediate(attacker);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator BlockerIsRestedDuringInterceptAndImpact() =>
            CheckBlockerRotation(0f, 1.55f, 90f);

        [UnityTest]
        public IEnumerator ReactivatedDoubleBlockerReturnsUprightBeforeCompletion() =>
            CheckBlockerRotation(0f, 2.95f, 0f);

        [UnityTest]
        public IEnumerator OrdinarySurvivingBlockerRemainsRestedBeforeCompletion() =>
            CheckBlockerRotation(90f, 2.95f, 90f);

        private static IEnumerator CheckBlockerRotation(float finalSourceAngle,
            float sampleTime, float expectedAngle)
        {
            GameObject canvas = new GameObject("rotation-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("rotation-controller",
                typeof(RectTransform));
            GameObject attacker = new GameObject("attacker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            GameObject blocker = new GameObject("blocker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                attacker.transform.SetParent(canvas.transform, false);
                blocker.transform.SetParent(canvas.transform, false);
                ((RectTransform)attacker.transform).anchoredPosition =
                    new Vector2(-180f, -120f);
                ((RectTransform)blocker.transform).anchoredPosition =
                    new Vector2(180f, 120f);
                var controller = owner.AddComponent<UACombatAnimationController>();
                controller.Configure(0, null, null);
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker", "instance:blocker" });
                UACombatPreparedSequence prepared = controller.Prepare(new[] { cue },
                    key => key == "instance:attacker" ? attacker : blocker);
                UACombatVisualProxy blockerProxy = prepared.Cues.Single().Proxies
                    .Single(proxy => proxy.Key == "instance:blocker");
                blocker.transform.rotation = Quaternion.Euler(0f, 0f,
                    finalSourceAngle);

                float startedAt = Time.realtimeSinceStartup;
                controller.Enqueue(prepared);
                while (Time.realtimeSinceStartup - startedAt < sampleTime)
                    yield return null;

                Assert.That(Quaternion.Angle(blockerProxy.Rect.rotation,
                    Quaternion.Euler(0f, 0f, expectedAngle)), Is.LessThan(8f));
                controller.CancelAll();
                yield return null;
                Assert.That(controller.LiveProxyCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(blocker);
                UnityEngine.Object.DestroyImmediate(attacker);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator FullBlockAnimationLastsAboutThreeSecondsAndDefersCompletion()
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject owner = new GameObject("controller", typeof(RectTransform));
            GameObject attacker = new GameObject("attacker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            GameObject blocker = new GameObject("blocker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                attacker.transform.SetParent(canvas.transform, false);
                blocker.transform.SetParent(canvas.transform, false);
                ((RectTransform)attacker.transform).anchoredPosition =
                    new Vector2(-180f, -120f);
                ((RectTransform)blocker.transform).anchoredPosition =
                    new Vector2(180f, 120f);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                controller.Configure(0, null, null);
                var visuals = new Dictionary<string, GameObject>
                {
                    ["instance:attacker"] = attacker,
                    ["instance:blocker"] = blocker
                };
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker", "instance:blocker" },
                    "instance:blocker");
                bool completed = false;
                float startedAt = Time.realtimeSinceStartup;

                controller.Enqueue(controller.Prepare(new[] { cue }, key =>
                    visuals.TryGetValue(key, out GameObject visual) ? visual : null),
                    () => completed = true);
                yield return new WaitForSecondsRealtime(1f);

                Assert.That(completed, Is.False,
                    "Block resolution must remain deferred during the animation.");
                float timeout = startedAt + 5f;
                while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
                    yield return null;
                float elapsed = Time.realtimeSinceStartup - startedAt;

                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(completed, Is.True);
                Assert.That(elapsed, Is.InRange(2.8f, 4.0f));
                Assert.That(controller.LiveProxyCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(blocker);
                UnityEngine.Object.DestroyImmediate(attacker);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator MissingBlockVisualStillShowsThreeSecondFallback()
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject owner = new GameObject("controller", typeof(RectTransform));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:missing-attacker", "instance:missing-blocker" });
                bool completed = false;

                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, _ => null);

                Assert.That(prepared, Is.Not.Null,
                    "Block cue must survive missing card visuals.");
                float startedAt = Time.realtimeSinceStartup;
                controller.Enqueue(prepared, () => completed = true);
                yield return null;
                TextMeshProUGUI label = canvas
                    .GetComponentsInChildren<TextMeshProUGUI>(true)
                    .FirstOrDefault(item => item.text == "BLOCK!");
                Assert.That(label, Is.Not.Null,
                    "Fallback block animation must be visibly labelled.");
                Assert.That(completed, Is.False);

                float timeout = startedAt + 5f;
                while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
                    yield return null;
                float elapsed = Time.realtimeSinceStartup - startedAt;

                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(completed, Is.True);
                Assert.That(elapsed, Is.InRange(2.8f, 4.0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator MissingBlockVisualFlashesAtDefeatedAttackerOutside() =>
            CheckMissingBlockDefeatedPosition(0, 0);

        [UnityTest]
        public IEnumerator MissingBlockVisualFlashesAtDefeatedBlockerOutside() =>
            CheckMissingBlockDefeatedPosition(0, 1);

        [UnityTest]
        public IEnumerator MissingBlockVisualUsesDefeatedOutsideWithLocalSeatOne() =>
            CheckMissingBlockDefeatedPosition(1, 1);

        private static IEnumerator CheckMissingBlockDefeatedPosition(int localSeat, int defeatedOwner)
        {
            var f = new EntryControllerFixture(localSeat: localSeat);
            try
            {
                string[] keys = { "instance:attacker", "instance:blocker" };
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
                    new PlayerId(0), new PlayerId(1), keys, defeatedKey: keys[defeatedOwner]);
                // Keep one source to cover partial, rather than only entirely missing, visuals.
                UACombatPreparedSequence sequence = f.Controller.Prepare(new[] { cue },
                    key => key == keys[0] ? f.Target.gameObject : null);
                Assert.That(sequence.Cues.Count, Is.EqualTo(1));
                int completed = 0;
                int cueCompleted = 0;
                float began = Time.realtimeSinceStartup;
                f.Controller.Enqueue(sequence, () => completed++, onCueCompleted: _ => cueCompleted++);
                Image flash = f.Canvas.GetComponentsInChildren<Image>(true)
                    .Single(image => image.name == "Combat Impact Flash");
                TextMeshProUGUI label = f.Canvas.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Single(item => item.text == "BLOCK!");
                var overlay = (RectTransform)flash.transform.parent;
                RectTransform anchor = f.Anchors[defeatedOwner == localSeat ? 2 : 3];
                Vector2 expected = overlay.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
                Assert.That(Vector2.Distance(flash.rectTransform.anchoredPosition, expected), Is.LessThan(0.01f));
                Assert.That(Vector2.Distance(label.rectTransform.anchoredPosition, expected), Is.LessThan(0.01f));
                yield return new WaitForSecondsRealtime(1f);
                Assert.That(completed, Is.Zero);
                while (f.Controller.IsPlaying && Time.realtimeSinceStartup - began < 5f) yield return null;
                Assert.That(Time.realtimeSinceStartup - began, Is.InRange(2.8f, 4f));
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(cueCompleted, Is.EqualTo(1));
                Assert.That(f.Controller.LiveProxyCount, Is.Zero);
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator RetirementProxyHidesPlayableOutline() =>
            CheckRetirementActionableOutline(false);

        [UnityTest]
        public IEnumerator RetirementRaidProxyHidesActivatableOutline() =>
            CheckRetirementActionableOutline(true);

        private static IEnumerator CheckRetirementActionableOutline(bool raid)
        {
            var f = new EntryControllerFixture();
            try
            {
                var front = new GameObject("Front", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                front.transform.SetParent(f.Target, false);
                front.GetComponent<Image>().sprite = f.Face;
                UAActionableCardOutline outline = f.Target.gameObject.AddComponent<UAActionableCardOutline>();
                outline.SetState(raid ? ActionableOutlineState.ActivatableMain : ActionableOutlineState.Playable);
                Image sourceBorder = f.Target.Find("ActionableOutline").GetComponent<Image>();
                Assert.That(sourceBorder.enabled, Is.True);
                if (raid)
                {
                    var layers = new GameObject("RaidLayers", typeof(RectTransform));
                    layers.transform.SetParent(f.Target, false);
                    var body = new GameObject("body", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    body.transform.SetParent(layers.transform, false);
                    body.GetComponent<Image>().sprite = f.Face;
                }
                UACombatPreparedSequence sequence = f.Controller.Prepare(
                    new[] { RetirementCue("instance:retiring", 0) }, _ => f.Target.gameObject);
                UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
                f.Controller.Enqueue(sequence);
                yield return new WaitForSecondsRealtime(0.3f);
                Transform clone = proxy.Rect.Find("Retirement Stack");
                Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
                Assert.That(clone.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.name == "ActionableOutline")
                    .All(graphic => !graphic.isActiveAndEnabled), Is.True,
                    "Disabling the outline behaviour alone cannot hide its independent Graphic.");
                Assert.That(clone.GetComponent<UAActionableCardOutline>().enabled, Is.False);
                Assert.That(proxy.Image.enabled, Is.True);
                Assert.That(proxy.Image.sprite, Is.SameAs(f.Face));
                if (raid)
                {
                    Image body = clone.Find("RaidLayers/body").GetComponent<Image>();
                    Assert.That(body.enabled, Is.True);
                    Assert.That(body.sprite, Is.SameAs(f.Face));
                }
                Assert.That(sourceBorder.enabled, Is.True, "Only the clone's actionable border should be hidden.");
                f.Controller.CancelAll();
            }
            finally { f.Dispose(); }
        }

        [UnityTest]
        public IEnumerator MissingAttackVisualStillShowsFallbackAnimation()
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject owner = new GameObject("controller",
                typeof(RectTransform));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:missing-attacker" });

                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, _ => null);

                Assert.That(prepared, Is.Not.Null,
                    "Attack cue must survive a missing card visual.");
                controller.Enqueue(prepared);
                yield return null;

                TextMeshProUGUI label = canvas
                    .GetComponentsInChildren<TextMeshProUGUI>(true)
                    .FirstOrDefault(item => item.text == "ATTACK!");
                Assert.That(label, Is.Not.Null,
                    "Fallback attack animation must be visibly labelled.");
                controller.CancelAll();
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator ControllerOutsideCanvasUsesSceneCanvasForOverlay()
        {
            return CheckControllerOutsideCanvasOverlay(prepareEmptyFirst: true);
        }

        [UnityTest]
        public IEnumerator MissingSourceBeforeValidSourceUsesBattleCanvasForOverlay()
        {
            return CheckControllerOutsideCanvasOverlay(prepareEmptyFirst: false);
        }

        private IEnumerator CheckControllerOutsideCanvasOverlay(bool prepareEmptyFirst)
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject unrelatedCanvas = new GameObject("unrelated-canvas",
                typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().sortingOrder = short.MinValue;
            unrelatedCanvas.GetComponent<Canvas>().sortingOrder = short.MaxValue;
            GameObject owner = new GameObject("controller",
                typeof(RectTransform));
            GameObject card = new GameObject("attacker",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                card.transform.SetParent(canvas.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                Transform fallbackOverlay = null;
                if (prepareEmptyFirst)
                {
                    Assert.That(controller.Prepare(
                        Array.Empty<UACombatAnimationCue>(), _ => card), Is.Null);
                    Assert.That(controller.IsPlaying, Is.False);
                    Assert.That(controller.LiveProxyCount, Is.Zero);
                    fallbackOverlay = (RectTransform)typeof(
                        UACombatAnimationController).GetField("overlay",
                            BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(controller);
                    Assert.That(fallbackOverlay, Is.Not.Null,
                        "An empty batch still creates the fallback overlay.");
                    Assert.That(fallbackOverlay.parent,
                        Is.Not.SameAs(canvas.transform));
                }
                else
                {
                    LogAssert.Expect(LogType.Warning,
                        "[UACombatAnimation] Missing visual for Attack key 'missing'.");
                }
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    prepareEmptyFirst ? new[] { "instance:attacker" } :
                        new[] { "missing", "instance:attacker" });

                UACombatPreparedSequence prepared = controller.Prepare(
                    new[] { cue }, key => key == "instance:attacker" ? card : null);

                Assert.That(prepared, Is.Not.Null);
                Transform overlay = canvas.transform.Find(
                    "Combat Animation Overlay");
                Assert.That(overlay, Is.Not.Null,
                    "A root-level presenter must place its overlay under " +
                    "the scene Canvas so UGUI can render it.");
                Assert.That(unrelatedCanvas.transform.Find(
                    "Combat Animation Overlay"), Is.Null,
                    "Correcting fallback ownership must leave no overlay on the unrelated Canvas.");
                if (prepareEmptyFirst)
                    Assert.That(overlay, Is.SameAs(fallbackOverlay),
                        "The existing fallback overlay must move to the battle Canvas.");
                Canvas overlayCanvas = overlay.GetComponent<Canvas>();
                Assert.That(overlayCanvas, Is.Not.Null);
                Assert.That(overlayCanvas.overrideSorting, Is.True);
                Assert.That(overlayCanvas.sortingOrder,
                    Is.EqualTo(short.MaxValue));
                controller.CancelAll();
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
                UnityEngine.Object.DestroyImmediate(unrelatedCanvas);
            }
        }

        [UnityTest]
        public IEnumerator PresenterWaitsForDamageBeforeAttackAndRecoveryCancelsIt()
        {
            GameObject canvasObject = new GameObject("presenter-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("presenter",
                typeof(RectTransform));
            GameObject front = new GameObject("player-front",
                typeof(RectTransform));
            GameObject revealed = new GameObject("player-revealed",
                typeof(RectTransform));
            GameObject opponentRevealed = new GameObject("opponent-revealed",
                typeof(RectTransform));
            GameObject prefab = new GameObject("card-prefab",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvasObject.transform, false);
                front.transform.SetParent(canvasObject.transform, false);
                revealed.transform.SetParent(canvasObject.transform, false);
                opponentRevealed.transform.SetParent(
                    canvasObject.transform, false);
                for (int index = 0; index < 4; index++)
                {
                    new GameObject("slot-" + index, typeof(RectTransform))
                        .transform.SetParent(front.transform, false);
                }
                ((RectTransform)prefab.transform).sizeDelta =
                    new Vector2(80f, 112f);
                prefab.GetComponent<Image>().color = Color.cyan;
                UABattlePresenter presenter =
                    owner.AddComponent<UABattlePresenter>();
                SetField(presenter, "cardPrefab", prefab);
                SetField(presenter, "playerFrontLine", front.transform);
                SetField(presenter, "opponentFrontLine", front.transform);
                SetField(presenter, "playerRevealedLife", revealed.transform);
                SetField(presenter, "opponentRevealedLife",
                    opponentRevealed.transform);
                presenter.ConfigureLocalPlayer(new PlayerId(1));

                CardSnapshot active = Card("attacker", 0,
                    CardZone.FrontLine, 0);
                CardSnapshot rested = Card("attacker", 0,
                    CardZone.FrontLine, 0, CardOrientation.Rested);
                CardSnapshot damaged = HiddenLife("life-back", 1, 0);
                CardSnapshot revealedCard = Card("life-card", 1,
                    CardZone.RevealedLife, 0);
                var pendingAttack = new PendingAttackSnapshot(
                    new PlayerId(0), new PlayerId(1), "attacker", null, 1);
                presenter.ApplySnapshot(Snapshot(1,
                    Player(0, front: Zone(active)),
                    Player(1, life: Zone(damaged))));
                UACombatAnimationController controller =
                    owner.GetComponent<UACombatAnimationController>();
                Assert.That(controller, Is.Not.Null);
                Assert.That(controller.IsPlaying, Is.False,
                    "The first authoritative snapshot must not animate.");

                presenter.ApplySnapshot(Snapshot(2,
                    Player(0, front: Zone(rested)),
                    Player(1, life: Zone(damaged)), pendingAttack,
                    AttackStep.AwaitingBlockDecision));

                Assert.That(controller.IsPlaying, Is.False,
                    "Attack declaration must wait for the block decision.");
                Assert.That(controller.LiveProxyCount, Is.Zero);
                Transform overlay = canvasObject.transform.Find(
                    "Combat Animation Overlay");
                Assert.That(overlay, Is.Not.Null);
                Assert.That(canvasObject.transform.Find("Block Confirmation"),
                    Is.Not.Null);
                presenter.ApplySnapshot(Snapshot(3,
                    Player(0, front: Zone(rested)),
                    Player(1, revealed: Zone(revealedCard)), pendingAttack,
                    AttackStep.TriggerCheck));
                Assert.That(controller.IsPlaying, Is.True,
                    "Unblocked damage must start the attack cue.");
                Assert.That(controller.LiveProxyCount, Is.EqualTo(1));
                Assert.That(overlay.GetSiblingIndex(),
                    Is.EqualTo(canvasObject.transform.childCount - 1),
                    "The active animation must remain above the block prompt.");
                presenter.BeginRecovery();
                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(controller.LiveProxyCount, Is.Zero);
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(front);
                UnityEngine.Object.DestroyImmediate(revealed);
                UnityEngine.Object.DestroyImmediate(opponentRevealed);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator CompletionRunsOnlyAfterSequenceFinishes()
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject owner = new GameObject("controller", typeof(RectTransform));
            GameObject card = new GameObject("attacker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                card.transform.SetParent(canvas.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker" });
                bool completed = false;

                controller.Enqueue(controller.Prepare(new[] { cue }, _ => card),
                    () => completed = true);

                Assert.That(completed, Is.False);
                while (controller.IsPlaying)
                    yield return null;
                Assert.That(completed, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator CancellationDropsCompletionCallback()
        {
            GameObject canvas = new GameObject("canvas", typeof(RectTransform),
                typeof(Canvas));
            GameObject owner = new GameObject("controller", typeof(RectTransform));
            GameObject card = new GameObject("attacker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                card.transform.SetParent(canvas.transform, false);
                UACombatAnimationController controller =
                    owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(UACombatAnimationCueType.Attack,
                    new PlayerId(0), new PlayerId(1),
                    new[] { "instance:attacker" });
                bool completed = false;

                controller.Enqueue(controller.Prepare(new[] { cue }, _ => card),
                    () => completed = true);
                controller.CancelAll();
                yield return null;

                Assert.That(completed, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(card);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator PresenterRevealsLifeAndTriggerOnlyAfterAnimation()
        {
            return CheckDeferredLifeTrigger(verifyRevealTiming: true);
        }

        [UnityTest]
        public IEnumerator ReenableRestoresDeferredLifeTriggerWithoutNewRevision()
        {
            return CheckDeferredLifeTrigger(reenable: true);
        }

        [UnityTest]
        public IEnumerator EarlierNonTriggerDamageCannotRevealQueuedTrigger()
        {
            return CheckDeferredLifeTrigger(queueEarlierDamage: true);
        }

        [UnityTest]
        public IEnumerator InactiveOwnerCannotLeaveDeferredTriggerForLaterRevision()
        {
            return CheckDeferredLifeTrigger(receiveTriggerWhileInactive: true);
        }

        [UnityTest]
        public IEnumerator DisablingControllerClearsDeferredTriggerForLaterRevision()
        {
            return CheckDeferredLifeTrigger(disableControllerBeforeHigherRevision: true);
        }

        [UnityTest]
        public IEnumerator CancelAllRestoresLatestLifeCardWithoutNewRevision()
        {
            return CheckDeferredLifeTrigger(verifyRevealTiming: true,
                cancelMode: "cancel");
        }

        [UnityTest]
        public IEnumerator DisablingControllerRestoresLatestLifeCardWithoutNewRevision()
        {
            return CheckDeferredLifeTrigger(verifyRevealTiming: true,
                cancelMode: "disable");
        }

        [UnityTest]
        public IEnumerator RecoveryCancellationDoesNotReopenDeferredLifeCard()
        {
            return CheckDeferredLifeTrigger(cancelMode: "recovery");
        }

        [UnityTest]
        public IEnumerator NewMatchCancellationDoesNotReopenPreviousLifeCard()
        {
            return CheckDeferredLifeTrigger(cancelMode: "new-match");
        }

        [UnityTest]
        public IEnumerator StaleCancellationCannotOpenNewDeferredLifeCard()
        {
            return CheckDeferredLifeTrigger(cancelMode: "stale");
        }

        [UnityTest]
        public IEnumerator CancellationCannotReplaceNewLifeTriggerConfirmation()
        {
            return CheckDeferredLifeTrigger(
                confirmationRuleId: UATriggerEngine.LifeTriggerActivationRuleId,
                cancelMode: "cancel");
        }

        [UnityTest]
        public IEnumerator LifeCardSidelineConfirmationOpensWithoutNewCombatCue()
        {
            return CheckDeferredLifeTrigger(
                confirmationRuleId: UATriggerEngine.LifeCardSidelineRuleId);
        }

        [UnityTest]
        public IEnumerator LifeTriggerActivationConfirmationOpensWithoutNewCombatCue()
        {
            return CheckDeferredLifeTrigger(
                confirmationRuleId: UATriggerEngine.LifeTriggerActivationRuleId);
        }

        [UnityTest]
        public IEnumerator ActiveTriggerTargetWaitsForDamageAnimationAfterConfirmation()
        {
            return CheckDeferredLifeTrigger(
                confirmationRuleId: UATriggerEngine.LifeTriggerActivationRuleId,
                targetRuleId: nameof(EffectSessionKind.ActiveTriggerTarget));
        }

        private IEnumerator CheckDeferredLifeTrigger(bool reenable = false,
            bool queueEarlierDamage = false,
            bool receiveTriggerWhileInactive = false,
            bool disableControllerBeforeHigherRevision = false,
            bool verifyRevealTiming = false,
            string confirmationRuleId = null,
            string cancelMode = null,
            string targetRuleId = null)
        {
            GameObject canvas = new GameObject("presenter-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("presenter", typeof(RectTransform));
            GameObject front = new GameObject("front", typeof(RectTransform));
            GameObject life = new GameObject("life", typeof(RectTransform));
            GameObject revealed = new GameObject("revealed", typeof(RectTransform));
            GameObject prefab = new GameObject("card-prefab",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                front.transform.SetParent(canvas.transform, false);
                life.transform.SetParent(canvas.transform, false);
                revealed.transform.SetParent(canvas.transform, false);
                for (int index = 0; index < 4; index++)
                {
                    new GameObject("slot-" + index, typeof(RectTransform))
                        .transform.SetParent(front.transform, false);
                }

                UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
                UAEffectSessionPresenter effectPresenter =
                    owner.AddComponent<UAEffectSessionPresenter>();
                var cardView = new RecordingEffectCardView();
                var optionView = new RecordingEffectOptionView();
                SetField(presenter, "cardPrefab", prefab);
                SetField(presenter, "playerFrontLine", front.transform);
                SetField(presenter, "opponentFrontLine", front.transform);
                SetField(presenter, "playerLife", life.transform);
                SetField(presenter, "playerRevealedLife", revealed.transform);
                SetField(presenter, "opponentRevealedLife", revealed.transform);
                SetField(presenter, "effectSessionPresenter", effectPresenter);
                SetField(effectPresenter, "cardSelectionView", cardView);
                SetField(effectPresenter, "optionSelectionView", optionView);
                presenter.ConfigureLocalPlayer(new PlayerId(1));

                CardSnapshot attacker = Card("attacker", 0, CardZone.FrontLine, 0,
                    CardOrientation.Rested);
                CardSnapshot damaged = HiddenLife("life-back", 1, 0);
                CardSnapshot revealedCard = Card("life-card", 1,
                    CardZone.RevealedLife, 0);
                var attack = new PendingAttackSnapshot(new PlayerId(0),
                    new PlayerId(1), "attacker", null, 1,
                    new[] { "life-back" }, 1);
                var trigger = new TriggerCheckSnapshot(new PlayerId(0),
                    new PlayerId(1), new[] { "life-card" }, Array.Empty<string>(),
                    0, null);
                var candidate = new EffectSessionCandidateSnapshot("life-card",
                    "DEF/life-card", "Trigger");
                var session = new EffectSessionSnapshot("life-card-choice",
                    UATriggerEngine.LifeCardChoiceRuleId, "life-card",
                    new PlayerId(1), 0, "card", EffectChoiceKind.Cards,
                    1, 1, false, null, new[] { candidate });

                long revision = 1;
                if (queueEarlierDamage)
                {
                    CardSnapshot firstAttacker = Card("first-attacker", 0,
                        CardZone.FrontLine, 1, CardOrientation.Rested);
                    var firstAttack = new PendingAttackSnapshot(new PlayerId(0),
                        new PlayerId(1), "first-attacker", null, 1);
                    presenter.ApplySnapshot(Snapshot(revision++,
                        Player(0, front: Zone(firstAttacker, attacker)),
                        Player(1, life: Zone(damaged,
                            HiddenLife("first-life", 1, 1))), firstAttack,
                        AttackStep.AwaitingBlockDecision));
                    presenter.ApplySnapshot(Snapshot(revision++,
                        Player(0, front: Zone(firstAttacker, attacker)),
                        Player(1, life: Zone(damaged))));
                    Assert.That(owner.GetComponent<UACombatAnimationController>()
                        .IsPlaying, Is.True);
                    Assert.That(cardView.IsOpen, Is.False);
                }

                presenter.ApplySnapshot(Snapshot(revision++,
                    Player(0, front: Zone(attacker)),
                    Player(1, life: Zone(damaged)), attack,
                    AttackStep.AwaitingBlockDecision));
                PlayerSnapshot damage = Snapshot(revision++,
                    Player(0, front: Zone(attacker)),
                    Player(1, revealed: Zone(revealedCard)), attack,
                    AttackStep.TriggerCheck, trigger, session);
                Assert.That(prefab.GetComponent<CanvasGroup>() == null, Is.True,
                    "The presenter must create the missing CanvasGroup using Unity null semantics.");
                if (receiveTriggerWhileInactive)
                    owner.SetActive(false);
                presenter.ApplySnapshot(damage);

                CanvasGroup revealedLifeGroup = null;
                if (verifyRevealTiming)
                {
                    Transform revealedLifeVisual = revealed.transform.Find(
                        "life-card");
                    Assert.That(revealedLifeVisual, Is.Not.Null);
                    revealedLifeGroup =
                        revealedLifeVisual.GetComponent<CanvasGroup>();
                    Assert.That(revealedLifeGroup, Is.Not.Null,
                        "The authoritative revealed-life visual must be held " +
                        "behind the damage animation.");
                    Assert.That(revealedLifeGroup.alpha, Is.Zero,
                        "Revealed life must stay hidden while the animation plays.");
                    Assert.That(cardView.IsOpen, Is.False,
                        "Life card Panel must stay hidden during Attack/LifeDamage animation.");
                }

                if (receiveTriggerWhileInactive)
                {
                    owner.SetActive(true);
                    Assert.That(cardView.IsOpen, Is.True,
                        "OnEnable must restore the accepted Life Trigger.");
                }

                UACombatAnimationController controller =
                    owner.GetComponent<UACombatAnimationController>();
                Assert.That(controller.IsPlaying,
                    Is.EqualTo(!receiveTriggerWhileInactive));
                Assert.That(cardView.IsOpen,
                    Is.EqualTo(receiveTriggerWhileInactive));
                Assert.That(damage.PendingEffectSession, Is.SameAs(session));
                var deferredSequence = (UACombatPreparedSequence)typeof(
                    UABattlePresenter).GetField("deferredTriggerSequence",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(presenter);

                if (confirmationRuleId != null)
                {
                    bool activation = confirmationRuleId ==
                        UATriggerEngine.LifeTriggerActivationRuleId;
                    var confirmation = new EffectSessionSnapshot("life-confirmation",
                        confirmationRuleId, "life-card", new PlayerId(1), 0,
                        "confirm", EffectChoiceKind.Option, activation ? 0 : 1,
                        1, activation,
                        null, new[] { new EffectSessionCandidateSnapshot(
                            activation ? "activate" : "confirm", null, "Confirm") });
                    var selectedTrigger = new TriggerCheckSnapshot(new PlayerId(0),
                        new PlayerId(1), new[] { "life-card" },
                        new[] { "life-card" }, 0, "life-card");
                    PlayerSnapshot confirmed = Snapshot(revision++,
                        Player(0, front: Zone(attacker)),
                        Player(1, revealed: Zone(revealedCard)), attack,
                        AttackStep.TriggerCheck, selectedTrigger, confirmation);
                    Assert.That(UACombatAnimationPlanner.Build(damage, confirmed),
                        Is.Empty, "Choosing a life card must not replay combat cues.");

                    presenter.ApplySnapshot(confirmed);

                    Assert.That(controller.IsPlaying, Is.True);
                    Assert.That(cardView.IsOpen, Is.False);
                    Assert.That(optionView.IsOpen, Is.True,
                        "Life confirmation must open immediately, even during an existing sequence.");
                    Assert.That(optionView.Request.AllowCancel, Is.EqualTo(activation));
                    if (targetRuleId != null)
                    {
                        var target = new EffectSessionSnapshot("active-trigger-target",
                            targetRuleId, "life-card", new PlayerId(1), 0,
                            "legacy", EffectChoiceKind.Cards, 1, 1, false,
                            null, new[]
                            {
                                new EffectSessionCandidateSnapshot(
                                    "friendly-target", "DEF/friendly", "Friendly")
                            });
                        PlayerSnapshot targetSnapshot = Snapshot(revision++,
                            Player(0, front: Zone(attacker)),
                            Player(1, revealed: Zone(revealedCard)), attack,
                            AttackStep.TriggerCheck, selectedTrigger, target);

                        presenter.ApplySnapshot(targetSnapshot);

                        Assert.That(optionView.IsOpen, Is.False,
                            "The consumed activation confirmation must close.");
                        Assert.That(cardView.IsOpen, Is.False,
                            "The target Panel must remain behind the active damage sequence.");
                        float targetDeadline = Time.realtimeSinceStartup + 5f;
                        while (controller.IsPlaying &&
                            Time.realtimeSinceStartup < targetDeadline)
                            yield return null;
                        Assert.That(controller.IsPlaying, Is.False);
                        Assert.That(cardView.IsOpen, Is.True,
                            "Animation completion must present the latest Active Trigger target.");
                        Assert.That(cardView.Request.SessionId, Is.EqualTo(target.Id));
                        Assert.That(cardView.InteractionEnabled, Is.True);
                        yield break;
                    }
                    if (cancelMode != null)
                    {
                        controller.CancelAll();
                        typeof(UABattlePresenter).GetMethod(
                            "CancelDeferredTriggerPanel",
                            BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(presenter, new object[] { deferredSequence });
                    }
                    float confirmationDeadline = Time.realtimeSinceStartup + 5f;
                    while (controller.IsPlaying &&
                        Time.realtimeSinceStartup < confirmationDeadline)
                        yield return null;

                    Assert.That(controller.IsPlaying, Is.False);
                    Assert.That(cardView.IsOpen, Is.False,
                        "The completed damage callback must not reopen the choice Panel.");
                    Assert.That(optionView.IsOpen, Is.True);
                    Assert.That(optionView.OpenCount, Is.EqualTo(1));
                    yield break;
                }

                if (disableControllerBeforeHigherRevision)
                {
                    controller.enabled = false;
                    Assert.That(controller.IsPlaying, Is.False);
                    controller.enabled = true;
                }

                var latestSession = new EffectSessionSnapshot("latest-life-card-choice",
                    UATriggerEngine.LifeCardChoiceRuleId, "life-card",
                    new PlayerId(1), 0, "card", EffectChoiceKind.Cards,
                    1, 1, false, null, new[] { candidate });
                presenter.ApplySnapshot(Snapshot(revision++,
                    Player(0, front: Zone(attacker)),
                    Player(1, revealed: Zone(revealedCard)), attack,
                    AttackStep.TriggerCheck, trigger, latestSession));
                Assert.That(cardView.IsOpen, Is.EqualTo(
                    receiveTriggerWhileInactive || disableControllerBeforeHigherRevision),
                    "A cancelled sequence must not leave a trigger deferral behind.");
                if (verifyRevealTiming)
                {
                    Assert.That(revealedLifeGroup.alpha, Is.Zero);
                    Assert.That(revealedLifeGroup.blocksRaycasts, Is.False,
                        "A newer snapshot without combat cues must keep hidden life non-interactive.");
                    Assert.That(revealedLifeGroup.interactable, Is.False);
                }

                if (cancelMode != null)
                {
                    if (cancelMode == "recovery")
                    {
                        presenter.BeginRecovery();
                        Assert.That(cardView.IsOpen, Is.False);
                        Assert.That(cardView.OpenCount, Is.Zero,
                            "Recovery must not transiently reopen the old Panel.");
                        yield break;
                    }
                    if (cancelMode == "new-match")
                    {
                        presenter.ApplySnapshot(Snapshot(1,
                            Player(0, front: Zone(attacker)),
                            Player(1, revealed: Zone(revealedCard)), attack,
                            AttackStep.TriggerCheck, trigger, latestSession,
                            matchId: "next-combat-animation-test"));
                        Assert.That(cardView.OpenCount, Is.EqualTo(1),
                            "Only the new match Panel may open during reset.");
                    }
                    else if (cancelMode == "stale")
                    {
                        presenter.ApplySnapshot(Snapshot(revision++,
                            Player(0, front: Zone(attacker)),
                            Player(1, life: Zone(damaged)), attack,
                            AttackStep.AwaitingBlockDecision));
                        presenter.ApplySnapshot(Snapshot(revision++,
                            Player(0, front: Zone(attacker)),
                            Player(1, revealed: Zone(revealedCard)), attack,
                            AttackStep.TriggerCheck, trigger, latestSession));
                        typeof(UABattlePresenter).GetMethod(
                            "CancelDeferredTriggerPanel",
                            BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(presenter, new object[] { deferredSequence });
                        Assert.That(cardView.IsOpen, Is.False,
                            "An obsolete sequence cannot release a newer deferral.");
                        Assert.That(cardView.OpenCount, Is.Zero);
                        controller.CancelAll();
                    }
                    else if (cancelMode == "disable")
                        controller.enabled = false;
                    else
                        controller.CancelAll();

                    Assert.That(controller.IsPlaying, Is.False);
                    Assert.That(cardView.IsOpen, Is.True,
                        "Cancellation must restore the latest accepted Panel without another snapshot.");
                    Assert.That(cardView.Request.SessionId,
                        Is.EqualTo(latestSession.Id));
                    Assert.That(cardView.InteractionEnabled, Is.True);
                    Assert.That(cardView.OpenCount, Is.EqualTo(1));
                    if (verifyRevealTiming)
                    {
                        Assert.That(revealedLifeGroup.alpha, Is.EqualTo(1f));
                        Assert.That(revealedLifeGroup.blocksRaycasts, Is.True);
                        Assert.That(revealedLifeGroup.interactable, Is.True);
                    }
                    yield break;
                }

                if (reenable)
                {
                    owner.SetActive(false);
                    Assert.That(controller.IsPlaying, Is.False);
                    owner.SetActive(true);
                    Assert.That(cardView.IsOpen, Is.True,
                        "Re-enable must restore the latest trigger without another revision.");
                    Assert.That(cardView.InteractionEnabled, Is.True);
                }

                float deadline = Time.realtimeSinceStartup +
                    (queueEarlierDamage ? 8f : 5f);
                while (controller.IsPlaying &&
                    Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(cardView.IsOpen, Is.False,
                        "An earlier sequence must not reveal the queued trigger.");
                    if (verifyRevealTiming)
                        Assert.That(revealedLifeGroup.alpha, Is.Zero);
                    yield return null;
                }

                Assert.That(controller.IsPlaying, Is.False);
                if (verifyRevealTiming)
                {
                    Assert.That(revealedLifeGroup.alpha, Is.EqualTo(1f),
                        "Revealed life must become visible when the animation ends.");
                    Assert.That(revealedLifeGroup.blocksRaycasts, Is.True);
                    Assert.That(revealedLifeGroup.interactable, Is.True);
                }
                Assert.That(cardView.IsOpen, Is.True);
                Assert.That(cardView.Request.Title, Is.EqualTo("Choose a life card"));
                Assert.That(cardView.Request.SessionId,
                    Is.EqualTo("latest-life-card-choice"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(front);
                UnityEngine.Object.DestroyImmediate(life);
                UnityEngine.Object.DestroyImmediate(revealed);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [UnityTest]
        public IEnumerator DirectRecoverySnapshotCancelsDeferredTriggerCallback()
        {
            GameObject canvas = new GameObject("recovery-presenter-canvas",
                typeof(RectTransform), typeof(Canvas));
            GameObject owner = new GameObject("recovery-presenter",
                typeof(RectTransform));
            GameObject front = new GameObject("recovery-front",
                typeof(RectTransform));
            GameObject life = new GameObject("recovery-life",
                typeof(RectTransform));
            GameObject revealed = new GameObject("recovery-revealed",
                typeof(RectTransform));
            GameObject prefab = new GameObject("recovery-card-prefab",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                front.transform.SetParent(canvas.transform, false);
                life.transform.SetParent(canvas.transform, false);
                revealed.transform.SetParent(canvas.transform, false);
                for (int index = 0; index < 4; index++)
                {
                    new GameObject("recovery-slot-" + index,
                        typeof(RectTransform)).transform.SetParent(front.transform,
                        false);
                }

                UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
                UAEffectSessionPresenter effectPresenter =
                    owner.AddComponent<UAEffectSessionPresenter>();
                var cardView = new RecordingEffectCardView();
                SetField(presenter, "cardPrefab", prefab);
                SetField(presenter, "playerFrontLine", front.transform);
                SetField(presenter, "opponentFrontLine", front.transform);
                SetField(presenter, "playerLife", life.transform);
                SetField(presenter, "playerRevealedLife", revealed.transform);
                SetField(presenter, "opponentRevealedLife", revealed.transform);
                SetField(presenter, "effectSessionPresenter", effectPresenter);
                SetField(effectPresenter, "cardSelectionView", cardView);
                presenter.ConfigureLocalPlayer(new PlayerId(1));

                CardSnapshot attacker = Card("recovery-attacker", 0,
                    CardZone.FrontLine, 0, CardOrientation.Rested);
                CardSnapshot damaged = HiddenLife("recovery-life-back", 1, 0);
                CardSnapshot revealedCard = Card("recovery-life-card", 1,
                    CardZone.RevealedLife, 0);
                var attack = new PendingAttackSnapshot(new PlayerId(0),
                    new PlayerId(1), "recovery-attacker", null, 1,
                    new[] { "recovery-life-back" }, 1);
                var trigger = new TriggerCheckSnapshot(new PlayerId(0),
                    new PlayerId(1), new[] { "recovery-life-card" },
                    Array.Empty<string>(), 0, null);
                var candidate = new EffectSessionCandidateSnapshot(
                    "recovery-life-card", "DEF/recovery-life-card", "Trigger");
                var session = new EffectSessionSnapshot("recovery-trigger-order",
                    nameof(EffectSessionKind.LifeTriggerOrder), null,
                    new PlayerId(1), 0, "legacy", EffectChoiceKind.Cards,
                    1, 1, true, null, new[] { candidate });

                presenter.ApplySnapshot(Snapshot(1,
                    Player(0, front: Zone(attacker)),
                    Player(1, life: Zone(damaged)), attack,
                    AttackStep.AwaitingBlockDecision));
                presenter.ApplySnapshot(Snapshot(2,
                    Player(0, front: Zone(attacker)),
                    Player(1, revealed: Zone(revealedCard)), attack,
                    AttackStep.TriggerCheck, trigger, session));

                UACombatAnimationController controller =
                    owner.GetComponent<UACombatAnimationController>();
                Assert.That(controller.IsPlaying, Is.True);
                Assert.That(cardView.IsOpen, Is.False);

                var recoverySession = new EffectSessionSnapshot(
                    "recovered-trigger-order",
                    nameof(EffectSessionKind.LifeTriggerOrder), null,
                    new PlayerId(1), 0, "legacy", EffectChoiceKind.Cards,
                    1, 1, true, null, new[] { candidate });
                presenter.ApplyRecoverySnapshot(Snapshot(3,
                    Player(0, front: Zone(attacker)),
                    Player(1, revealed: Zone(revealedCard)), attack,
                    AttackStep.TriggerCheck, trigger, recoverySession));

                Assert.That(controller.IsPlaying, Is.False,
                    "Direct recovery must cancel the running combat sequence.");
                Assert.That(cardView.IsOpen, Is.True,
                    "The recovered life trigger must appear immediately.");
                Assert.That(cardView.Request.SessionId,
                    Is.EqualTo("recovered-trigger-order"));
                Assert.That(cardView.OpenCount, Is.EqualTo(1));

                yield return new WaitForSecondsRealtime(1f);

                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(cardView.IsOpen, Is.True);
                Assert.That(cardView.OpenCount, Is.EqualTo(1),
                    "The cancelled callback must not reopen the recovered panel.");
                Assert.That(cardView.Request.SessionId,
                    Is.EqualTo("recovered-trigger-order"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(front);
                UnityEngine.Object.DestroyImmediate(life);
                UnityEngine.Object.DestroyImmediate(revealed);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        private sealed class RecordingEffectOptionView : IUAEffectOptionSelectionView
        {
            public UAEffectOptionSelectionRequest Request { get; private set; }
            public bool IsOpen { get; private set; }
            public int OpenCount { get; private set; }

            public void Open(UAEffectOptionSelectionRequest request,
                Action<string> selected, Action cancel)
            {
                Request = request;
                IsOpen = true;
                OpenCount++;
            }

            public void SetInteractionEnabled(bool enabled) { }
            public void Close() => IsOpen = false;
        }

        private sealed class RecordingEffectCardView : IUAEffectCardSelectionView
        {
            public UAEffectCardSelectionRequest Request { get; private set; }
            public bool IsOpen { get; private set; }
            public int OpenCount { get; private set; }
            public bool InteractionEnabled { get; private set; }

            public void Open(UAEffectCardSelectionRequest request,
                Action<IReadOnlyList<string>> confirm, Action cancel)
            {
                Request = request;
                IsOpen = true;
                OpenCount++;
            }

            public void SetInteractionEnabled(bool enabled) =>
                InteractionEnabled = enabled;

            public void Close() => IsOpen = false;
        }

        private static PlayerSnapshot ReturnSnapshot(long revision,
            PlayerStateSnapshot zero, PlayerStateSnapshot one,
            EffectSessionSnapshot effect = null,
            string matchId = "return-animation-test") =>
            new PlayerSnapshot(matchId, revision, 1, new PlayerId(0),
                UAPhase.Main, AttackStep.None, MatchOutcome.InProgress, null,
                new[] { zero, one }, null, null, null, effect,
                Array.Empty<TimedEffectSnapshot>(), null, null);

        private static PlayerStateSnapshot ReturnPlayer(int id,
            int deckCount = 0, ZoneSnapshot hand = null,
            ZoneSnapshot front = null, ZoneSnapshot energy = null,
            ZoneSnapshot outside = null, ZoneSnapshot removed = null) =>
            new PlayerStateSnapshot(new PlayerId(id), 3, 3, 0, 1,
                new ZoneSnapshot(deckCount, Array.Empty<CardSnapshot>()),
                hand ?? EmptyZone(), EmptyZone(), EmptyZone(),
                front ?? EmptyZone(), energy ?? EmptyZone(),
                outside ?? EmptyZone(), removed ?? EmptyZone());

        private static ZoneSnapshot ReturnZone(params CardSnapshot[] cards) =>
            new ZoneSnapshot(cards.Length, cards);

        private static UAReturnToDeckEventItem ReturnHint(int owner,
            UAReturnToDeckSourceKind source, int sourceIndex,
            UAReturnToDeckDestination destination, int finalOrder) =>
            new UAReturnToDeckEventItem(owner, source, sourceIndex,
                destination, finalOrder);

        private static EffectSessionSnapshot ReturnOrderSession(string id,
            int owner, int candidateCount) => new EffectSessionSnapshot(
                id, "return-rule", null, new PlayerId(owner), 0, "top",
                EffectChoiceKind.OrderCards, candidateCount, candidateCount,
                false, null, Enumerable.Range(0, candidateCount).Select(index =>
                    new EffectSessionCandidateSnapshot("candidate-" + index,
                        "DEF/C" + index, "Candidate " + index)));

        private static PlayerSnapshot EntrySnapshot(long revision,
            PlayerStateSnapshot zero, PlayerStateSnapshot one,
            string matchId = "entry-animation-test") =>
            DrawSnapshot(revision, zero, one, matchId: matchId);

        private static PlayerStateSnapshot EntryPlayer(int id,
            ZoneSnapshot hand = null, ZoneSnapshot outside = null,
            ZoneSnapshot removed = null, ZoneSnapshot front = null,
            ZoneSnapshot energy = null) =>
            new PlayerStateSnapshot(new PlayerId(id), 3, 3, 0, 1,
                EmptyZone(), hand ?? EmptyZone(), EmptyZone(), EmptyZone(),
                front ?? EmptyZone(), energy ?? EmptyZone(),
                outside ?? EmptyZone(), removed ?? EmptyZone());

        private static CardSnapshot EntryCard(string id, int owner,
            CardZone zone, int slot, CardLayerSnapshot[] layers = null,
            int? printedBP = 4000) =>
            new CardSnapshot(id, "DEF/" + id, null, new PlayerId(owner),
                new PlayerId(owner), zone, slot, CardOrientation.Active,
                layers != null, layers, null, Array.Empty<CardModifierSnapshot>(),
                printedBP, printedBP);

        private static CardLayerSnapshot EntryLayer(string id, int owner) =>
            new CardLayerSnapshot(id, "DEF/" + id, null, new PlayerId(owner),
                new PlayerId(owner));

        private static CardSnapshot HiddenEntryCard(string backToken,
            int owner, int slot) => HandCard(null, backToken, owner, slot);

        private static ZoneSnapshot EntryZone(params CardSnapshot[] cards) =>
            Zone(cards);

        private static PlayerSnapshot Snapshot(long revision,
            PlayerStateSnapshot zero, PlayerStateSnapshot one,
            PendingAttackSnapshot pending = null,
            AttackStep step = AttackStep.None,
            TriggerCheckSnapshot trigger = null,
            EffectSessionSnapshot effect = null,
            string matchId = "combat-animation-test")
        {
            return new PlayerSnapshot(matchId, revision, 1,
                new PlayerId(0), UAPhase.Attack, step,
                MatchOutcome.InProgress, null, new[] { zero, one }, null,
                pending, trigger, effect, Array.Empty<TimedEffectSnapshot>(), null,
                null);
        }

        private static PlayerStateSnapshot Player(int id,
            ZoneSnapshot life = null, ZoneSnapshot revealed = null,
            ZoneSnapshot front = null, ZoneSnapshot outside = null)
        {
            return new PlayerStateSnapshot(new PlayerId(id), 3, 3, 0, 1,
                EmptyZone(), EmptyZone(), life ?? EmptyZone(),
                revealed ?? EmptyZone(), front ?? EmptyZone(), EmptyZone(),
                outside ?? EmptyZone(), EmptyZone());
        }

        private static CardSnapshot Card(string id, int owner, CardZone zone,
            int slot, CardOrientation orientation = CardOrientation.Active)
        {
            return new CardSnapshot(id, "DEF/" + id, null,
                new PlayerId(owner), new PlayerId(owner), zone, slot,
                orientation, false, null, null,
                Array.Empty<CardModifierSnapshot>(), 4000, 4000);
        }

        private static CardSnapshot HiddenLife(string backToken, int owner,
            int slot)
        {
            return new CardSnapshot(null, null, backToken,
                new PlayerId(owner), new PlayerId(owner), CardZone.Life, slot,
                CardOrientation.Active, false, null, null,
                Array.Empty<CardModifierSnapshot>());
        }

        private static ZoneSnapshot Zone(params CardSnapshot[] cards)
        {
            return new ZoneSnapshot(cards.Length, cards);
        }

        private static ZoneSnapshot EmptyZone()
        {
            return new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
        }

        private static PlayerSnapshot DrawSnapshot(long revision,
            PlayerStateSnapshot zero, PlayerStateSnapshot one,
            PendingDecisionSnapshot pendingDecision = null,
            string matchId = "draw-animation-test")
        {
            return new PlayerSnapshot(matchId, revision, 1, new PlayerId(0),
                UAPhase.Main, AttackStep.None, MatchOutcome.InProgress, null,
                new[] { zero, one }, pendingDecision, null, null, null,
                Array.Empty<TimedEffectSnapshot>(), null, null);
        }

        private static PlayerStateSnapshot DrawPlayer(int id, int deckCount,
            params CardSnapshot[] handCards)
        {
            return DrawPlayer(id, deckCount, null, handCards);
        }

        private static PlayerStateSnapshot DrawPlayer(int id, int deckCount,
            ZoneSnapshot outside, params CardSnapshot[] handCards)
        {
            return new PlayerStateSnapshot(new PlayerId(id), 3, 3, 0, 1,
                new ZoneSnapshot(deckCount, Array.Empty<CardSnapshot>()),
                new ZoneSnapshot(handCards.Length, handCards), EmptyZone(),
                EmptyZone(), EmptyZone(), EmptyZone(), outside ?? EmptyZone(),
                EmptyZone());
        }

        private static CardSnapshot HandCard(string instanceId,
            string backToken, int owner, int slot)
        {
            return new CardSnapshot(instanceId,
                instanceId == null ? null : "DEF/" + instanceId, backToken,
                new PlayerId(owner), new PlayerId(owner), CardZone.Hand, slot,
                CardOrientation.Active, false, null, null,
                Array.Empty<CardModifierSnapshot>());
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing field {name}.");
            field.SetValue(target, value);
        }
    }
}
