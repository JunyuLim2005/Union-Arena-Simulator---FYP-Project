using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FYP.UA.Networking.Tests
{
    public sealed class UACollapsiblePanelTests
    {
        private GameObject canvas;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (canvas != null)
                Object.DestroyImmediate(canvas);
        }

        [UnityTest]
        public IEnumerator IdleAuthoredAndClonedPanelsLeaveViewerContentToCaller()
        {
            UACollapsiblePanel authored = CreatePanel(out GameObject content,
                out Image backdrop);
            GameObject clone = Object.Instantiate(authored.gameObject, canvas.transform);
            UACollapsiblePanel panel = clone.GetComponent<UACollapsiblePanel>();
            GameObject clonedContent = clone.transform.Find("Content").gameObject;
            Image clonedBackdrop = clone.transform.Find("Backdrop").GetComponent<Image>();

            Assert.That(content.activeSelf, Is.True, "Attach must not hide idle viewer content.");
            Assert.That(clonedContent.activeSelf, Is.True,
                "Awake must not hide serialized idle viewer content.");
            Assert.That(backdrop.raycastTarget, Is.True);
            Assert.That(clonedBackdrop.raycastTarget, Is.True);
            Assert.That(clonedContent.transform.Find("Collapse Button")
                .gameObject.activeSelf, Is.False);
            Assert.That(clone.transform.Find("Collapsed Status Bar")
                .gameObject.activeSelf, Is.False);

            panel.BeginOperation("choice", "Choose");
            Assert.That(clonedContent.transform.Find("Collapse Button")
                .gameObject.activeSelf, Is.True);
            panel.Collapse();
            yield return WaitForTransition();
            panel.EndOperation();
            Assert.That(clonedContent.activeSelf, Is.True);
            Assert.That(clonedBackdrop.raycastTarget, Is.True);
            Assert.That(clonedBackdrop.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(clonedContent.transform.Find("Collapse Button")
                .gameObject.activeSelf, Is.False);
            Assert.That(clone.transform.Find("Collapsed Status Bar")
                .gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator ClonedAuthoredPanelRestoresBindingsWithoutDuplicateVisuals()
        {
            UACollapsiblePanel original = CreatePanel(out GameObject originalContent,
                out Image originalBackdrop);
            original.BeginOperation("original", "Original");
            GameObject clone = Object.Instantiate(original.gameObject, canvas.transform);
            UACollapsiblePanel panel = clone.GetComponent<UACollapsiblePanel>();
            GameObject content = clone.transform.Find("Content").gameObject;
            Image backdrop = clone.transform.Find("Backdrop").GetComponent<Image>();

            panel.BeginOperation("clone", "Cloned operation");
            Assert.That(content.activeSelf, Is.True);
            panel.Collapse();
            yield return WaitForTransition();
            Assert.That(content.activeSelf, Is.False,
                "A reloaded panel must retain its cloned full-content binding.");
            Assert.That(backdrop.raycastTarget, Is.False);
            Assert.That(backdrop.GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(originalContent.activeSelf, Is.True);
            Assert.That(originalBackdrop.raycastTarget, Is.True);

            clone.transform.Find("Collapsed Status Bar/Expand Button")
                .GetComponent<Button>().onClick.Invoke();
            yield return WaitForTransition();
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(content.activeSelf, Is.True);
            Assert.That(backdrop.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            content.transform.Find("Collapse Button").GetComponent<Button>().onClick.Invoke();
            yield return WaitForTransition();
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(content.activeSelf, Is.False);
            Assert.That(clone.GetComponentsInChildren<Transform>(true)
                .Count(item => item.name == "Collapsed Status Bar"), Is.EqualTo(1));
            Assert.That(clone.GetComponentsInChildren<Transform>(true)
                .Count(item => item.name == "Collapse Button"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SameOperationKeepsCollapseAndNewOperationExpands()
        {
            UACollapsiblePanel panel = CreatePanel(out GameObject content, out Image backdrop);
            panel.BeginOperation("effect:s1:0:top", "Arrange cards", "1/2");
            panel.Collapse();
            yield return WaitForTransition();
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(content.activeSelf, Is.False);
            Assert.That(backdrop.raycastTarget, Is.False);
            panel.BeginOperation("effect:s1:0:top", "Arrange cards", "2/2");
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(Status(panel).text, Is.EqualTo("Arrange cards · 2/2"));
            panel.BeginOperation("effect:s1:1:bottom", "Arrange bottom", "0/1");
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(content.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator EndAndLifecycleResetClearOperationAndStatusBar()
        {
            UACollapsiblePanel panel = CreatePanel(out _, out _);
            panel.BeginOperation("block:m1:attacker", "Block");
            panel.Collapse();
            panel.EndOperation();
            yield return null;
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.OperationId, Is.Null);
            Assert.That(panel.transform.Find("Collapsed Status Bar").gameObject.activeSelf, Is.False);
            panel.BeginOperation("block:m1:attacker", "Block");
            panel.Collapse();
            panel.ResetForLifecycle();
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.OperationId, Is.Null);
        }

        [UnityTest]
        public IEnumerator RepeatedRequestsAreIdempotentAndRaiseEventsOnce()
        {
            UACollapsiblePanel panel = CreatePanel(out _, out _);
            int changes = 0, expands = 0, operations = 0;
            Action<UACollapsiblePanel, bool> changed = (sender, _) => { if (sender == panel) changes++; };
            Action<UACollapsiblePanel> expanded = sender => { if (sender == panel) expands++; };
            Action<UACollapsiblePanel> began = sender => { if (sender == panel) operations++; };
            UACollapsiblePanel.GlobalCollapseStateChanged += changed;
            UACollapsiblePanel.GlobalExpandRequested += expanded;
            UACollapsiblePanel.GlobalOperationBegan += began;
            try
            {
                panel.Collapse();
                panel.Expand();
                panel.BeginOperation("one", "One");
                panel.BeginOperation("one", "Updated");
                panel.Collapse();
                panel.Collapse();
                panel.Expand();
                panel.Expand();
                yield return WaitForTransition();
                Assert.That(changes, Is.EqualTo(2));
                Assert.That(expands, Is.EqualTo(1));
                Assert.That(operations, Is.EqualTo(1));
            }
            finally
            {
                UACollapsiblePanel.GlobalCollapseStateChanged -= changed;
                UACollapsiblePanel.GlobalExpandRequested -= expanded;
                UACollapsiblePanel.GlobalOperationBegan -= began;
            }
        }

        [Test]
        public void EmptyTitleAndOperationIdHaveStableFallbacks()
        {
            UACollapsiblePanel panel = CreatePanel(out _, out _);
            panel.BeginOperation(null, " ");
            Assert.That(Status(panel).text, Is.EqualTo("Action pending"));
            Assert.That(panel.OperationId, Is.Not.Null.And.Not.Empty);
            string id = panel.OperationId;
            panel.Collapse();
            panel.BeginOperation(" ", " ");
            Assert.That(panel.OperationId, Is.EqualTo(id));
            Assert.That(panel.IsCollapsed, Is.True);
        }

        [UnityTest]
        public IEnumerator StatusBarIsCenteredAndCappedWhenCanvasResizes()
        {
            UACollapsiblePanel panel = CreatePanel(out GameObject content, out Image backdrop);
            panel.BeginOperation("one", new string('W', 200), "1/2");
            panel.Collapse();
            yield return WaitForTransition();
            RectTransform bar = (RectTransform)panel.transform.Find("Collapsed Status Bar");
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Assert.That(bar.anchorMin, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(bar.anchorMax, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(bar.pivot, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(bar.GetComponent<ContentSizeFitter>(), Is.Not.Null);
            Assert.That(bar.sizeDelta.x, Is.LessThanOrEqualTo(canvasRect.rect.width * 0.7f + 0.1f));
            canvasRect.sizeDelta = new Vector2(400f, 600f);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(bar.sizeDelta.x, Is.LessThanOrEqualTo(canvasRect.rect.width * 0.7f + 0.1f));
            Assert.That(UACollapsiblePanel.Attach(panel.gameObject, content, backdrop), Is.SameAs(panel));
            Assert.That(content.transform.Find("Collapse Button").GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Minimize"));
            Assert.That(bar.GetComponentInChildren<Button>().GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Restore"));
        }

        [Test]
        public void AttachPreservesAuthoredCollapseButtonCaptionAndGeometry()
        {
            canvas = new GameObject("Canvas", typeof(RectTransform),
                typeof(Canvas));
            var root = new GameObject("Operation", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var backdropObject = new GameObject("Backdrop",
                typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            backdropObject.transform.SetParent(root.transform, false);
            var content = new GameObject("Content", typeof(RectTransform),
                typeof(CanvasGroup));
            content.transform.SetParent(root.transform, false);
            var authored = new GameObject("Collapse Button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            authored.transform.SetParent(content.transform, false);
            RectTransform rect = (RectTransform)authored.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(170f, 32f);
            rect.sizeDelta = new Vector2(240f, 64f);
            TMP_Text label = new GameObject("Label", typeof(RectTransform),
                typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(authored.transform, false);
            label.text = "View Battlefield";

            UACollapsiblePanel panel = UACollapsiblePanel.Attach(root, content,
                backdropObject.GetComponent<Image>());

            Assert.That(rect.anchorMin,
                Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(rect.pivot,
                Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(rect.anchoredPosition,
                Is.EqualTo(new Vector2(170f, 32f)));
            Assert.That(rect.sizeDelta,
                Is.EqualTo(new Vector2(240f, 64f)));
            Assert.That(label.text, Is.EqualTo("View Battlefield"));
            panel.BeginOperation("match-result:m1:victory", "Match result",
                "Victory");
            authored.GetComponent<Button>().onClick.Invoke();
            Assert.That(panel.IsCollapsed, Is.True);
        }

        [Test]
        public void MissingCanvasGroupsSwitchImmediately()
        {
            UACollapsiblePanel panel = CreatePanel(out GameObject content, out Image backdrop, false);
            panel.BeginOperation("one", "One");
            Assert.DoesNotThrow(panel.Collapse);
            Assert.That(content.activeSelf, Is.False);
            Assert.That(backdrop.raycastTarget, Is.False);
            Assert.That(backdrop.enabled, Is.False);
            Assert.DoesNotThrow(panel.Expand);
            Assert.That(content.activeSelf, Is.True);
            Assert.That(backdrop.raycastTarget, Is.True);
            Assert.That(backdrop.enabled, Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ExpandRestoresCallerInteractionFlags(bool disabledBeforeBegin)
        {
            UACollapsiblePanel panel = CreatePanel(out GameObject content, out Image backdrop);
            CanvasGroup contentGroup = content.GetComponent<CanvasGroup>();
            CanvasGroup backdropGroup = backdrop.GetComponent<CanvasGroup>();
            if (!disabledBeforeBegin)
                panel.BeginOperation("one", "One");
            contentGroup.interactable = false;
            contentGroup.blocksRaycasts = false;
            backdropGroup.interactable = false;
            backdropGroup.blocksRaycasts = false;
            if (disabledBeforeBegin)
                panel.BeginOperation("one", "One");
            Assert.That(contentGroup.interactable, Is.False);
            Assert.That(contentGroup.blocksRaycasts, Is.False);
            Assert.That(backdropGroup.interactable, Is.False);
            Assert.That(backdropGroup.blocksRaycasts, Is.False);
            panel.Collapse();
            panel.Expand();
            Assert.That(contentGroup.interactable, Is.False);
            Assert.That(contentGroup.blocksRaycasts, Is.False);
            Assert.That(backdropGroup.interactable, Is.False);
            Assert.That(backdropGroup.blocksRaycasts, Is.False);

            contentGroup.interactable = true;
            backdropGroup.blocksRaycasts = true;
            panel.Collapse();
            panel.Expand();
            Assert.That(contentGroup.interactable, Is.True);
            Assert.That(contentGroup.blocksRaycasts, Is.False);
            Assert.That(backdropGroup.interactable, Is.False);
            Assert.That(backdropGroup.blocksRaycasts, Is.True);
        }

        [UnityTest]
        public IEnumerator TransitionUsesUnscaledTimeAndDisablesRaycastsImmediately()
        {
            UACollapsiblePanel panel = CreatePanel(out GameObject content, out Image backdrop);
            panel.BeginOperation("one", "One");
            Time.timeScale = 0f;
            panel.Collapse();
            Assert.That(content.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(backdrop.raycastTarget, Is.False);
            Assert.That(backdrop.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            yield return WaitForTransition();
            Assert.That(content.activeSelf, Is.False);
            Assert.That(content.GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(backdrop.GetComponent<CanvasGroup>().alpha, Is.Zero);
            panel.Expand();
            yield return WaitForTransition();
            Assert.That(content.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(content.GetComponent<CanvasGroup>().interactable, Is.True);
            Assert.That(backdrop.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
        }

        [UnityTest]
        public IEnumerator DisablingDuringTransitionAppliesDeterministicState()
        {
            UACollapsiblePanel panel = CreatePanel(out GameObject content, out Image backdrop);
            panel.BeginOperation("one", "One");
            panel.Collapse();
            panel.gameObject.SetActive(false);
            Assert.That(content.activeSelf, Is.False);
            Assert.That(content.GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(backdrop.GetComponent<CanvasGroup>().alpha, Is.Zero);
            panel.gameObject.SetActive(true);
            panel.Expand();
            panel.enabled = false;
            yield return WaitForTransition();
            Assert.That(content.activeSelf, Is.True);
            Assert.That(content.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
        }

        private UACollapsiblePanel CreatePanel(out GameObject content, out Image backdrop, bool groups = true)
        {
            canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1000f, 600f);
            var root = new GameObject("Operation", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            RectTransform rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            var background = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(root.transform, false);
            backdrop = background.GetComponent<Image>();
            content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(root.transform, false);
            if (groups)
            {
                content.AddComponent<CanvasGroup>();
                background.AddComponent<CanvasGroup>();
            }
            return UACollapsiblePanel.Attach(root, content, backdrop);
        }

        private static TMP_Text Status(UACollapsiblePanel panel) =>
            panel.transform.Find("Collapsed Status Bar/Status").GetComponent<TMP_Text>();

        private static IEnumerator WaitForTransition() => new WaitForSecondsRealtime(0.25f);
    }
}
