using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FYP.UA.Networking.Tests
{
    public sealed class UAMatchResultDialogTests
    {
        private readonly List<GameObject> cleanup = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in cleanup)
                if (item != null)
                    Object.DestroyImmediate(item);
            cleanup.Clear();
        }

        [TestCase(UAMatchResultKind.Victory, "VICTORY",
            "You won the match.")]
        [TestCase(UAMatchResultKind.Defeat, "DEFEAT",
            "Your opponent won the match.")]
        public void ShowUsesExactLocalResultCopy(UAMatchResultKind result,
            string title, string description)
        {
            UAMatchResultDialog dialog = CreateDialog();

            dialog.Show("m1", result, () => Task.CompletedTask);

            Assert.That(Field<TMP_Text>(dialog, "titleText").text,
                Is.EqualTo(title));
            Assert.That(Field<TMP_Text>(dialog, "descriptionText").text,
                Is.EqualTo(description));
            Assert.That(dialog.CollapsiblePanel.OperationId,
                Is.EqualTo($"match-result:m1:" +
                    result.ToString().ToLowerInvariant()));
        }

        [UnityTest]
        public IEnumerator SameResultPreservesCollapsedState()
        {
            UAMatchResultDialog dialog = CreateDialog();
            dialog.Show("m1", UAMatchResultKind.Victory,
                () => Task.CompletedTask);
            Field<Button>(dialog, "viewBattlefieldButton").onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.25f);

            dialog.Show("m1", UAMatchResultKind.Victory,
                () => Task.CompletedTask);

            Assert.That(dialog.CollapsiblePanel.IsCollapsed, Is.True);
            Assert.That(dialog.transform.Find("Collapsed Status Bar/Status")
                .GetComponent<TMP_Text>().text,
                Is.EqualTo("Match result · Victory"));
        }

        [UnityTest]
        public IEnumerator ReturnRunsOnceAndFailureRestoresSafeRetry()
        {
            UAMatchResultDialog dialog = CreateDialog();
            int calls = 0;
            var leaveGate = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Show("m1", UAMatchResultKind.Victory, () =>
            {
                calls++;
                return leaveGate.Task;
            });
            Button button = Field<Button>(dialog, "returnToLobbyButton");

            button.onClick.Invoke();
            button.onClick.Invoke();
            Assert.That(calls, Is.EqualTo(1));
            leaveGate.SetException(new InvalidOperationException(
                "secret path"));
            yield return null;
            yield return null;

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(button.interactable, Is.True);
            Assert.That(Field<TMP_Text>(dialog, "feedbackText").text,
                Is.EqualTo("Unable to leave the match. Please try again."));
            Assert.That(Field<TMP_Text>(dialog, "feedbackText").text,
                Does.Not.Contain("secret path"));
        }

        [Test]
        public void HideClearsOperationAndCallbackState()
        {
            UAMatchResultDialog dialog = CreateDialog();
            dialog.Show("m1", UAMatchResultKind.Defeat,
                () => Task.CompletedTask);

            dialog.HideForLifecycle();

            Assert.That(dialog.IsShowing, Is.False);
            Assert.That(dialog.CollapsiblePanel.OperationId, Is.Null);
            Assert.That(dialog.gameObject.activeSelf, Is.False);
        }

        private UAMatchResultDialog CreateDialog()
        {
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            cleanup.Add(dialog.gameObject);
            return dialog;
        }

        private static T Field<T>(object target, string name) where T : class =>
            (T)target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    internal static class UAMatchResultDialogFixtureFactory
    {
        internal static UAMatchResultDialog Create(Transform parent = null)
        {
            var root = new GameObject("Match Result Modal",
                typeof(RectTransform));
            root.SetActive(false);
            if (parent != null)
                root.transform.SetParent(parent, false);

            Image backdrop = Child<Image>(root.transform,
                "BackgroundBlocker", typeof(CanvasGroup));
            GameObject frame = Child<Image>(root.transform, "MainFrame",
                typeof(CanvasGroup)).gameObject;
            Image accent = Child<Image>(frame.transform, "Accent");
            TMP_Text title = Child<TextMeshProUGUI>(frame.transform, "Title");
            TMP_Text description = Child<TextMeshProUGUI>(frame.transform,
                "Description");
            TMP_Text feedback = Child<TextMeshProUGUI>(frame.transform,
                "Feedback");
            Button returnButton = Button(frame.transform, "Return to Lobby",
                "Return to Lobby");
            Button viewButton = Button(frame.transform, "Collapse Button",
                "View Battlefield");
            UACollapsiblePanel collapsible = UACollapsiblePanel.Attach(root,
                frame, backdrop);
            UAMatchResultDialog dialog =
                root.AddComponent<UAMatchResultDialog>();
            Set(dialog, "fullContent", frame);
            Set(dialog, "backdrop", backdrop);
            Set(dialog, "accent", accent);
            Set(dialog, "titleText", title);
            Set(dialog, "descriptionText", description);
            Set(dialog, "feedbackText", feedback);
            Set(dialog, "returnToLobbyButton", returnButton);
            Set(dialog, "viewBattlefieldButton", viewButton);
            Set(dialog, "collapsiblePanel", collapsible);
            root.SetActive(true);
            return dialog;
        }

        private static T Child<T>(Transform parent, string name,
            params Type[] extra) where T : Component
        {
            var types = new List<Type>
            {
                typeof(RectTransform), typeof(CanvasRenderer), typeof(T)
            };
            types.AddRange(extra);
            var child = new GameObject(name, types.ToArray());
            child.transform.SetParent(parent, false);
            return child.GetComponent<T>();
        }

        private static Button Button(Transform parent, string name,
            string caption)
        {
            Button button = Child<Button>(parent, name, typeof(Image));
            TMP_Text label = Child<TextMeshProUGUI>(button.transform, "Label");
            label.text = caption;
            return button;
        }

        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);
    }
}
