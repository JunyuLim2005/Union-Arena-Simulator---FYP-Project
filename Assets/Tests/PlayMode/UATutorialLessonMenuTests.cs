using System;
using System.Linq;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Tests.PlayMode
{
    public sealed class UATutorialLessonMenuTests
    {
        private GameObject host;
        private UATutorialLessonMenu menu;
        private string previousPrefix;

        [SetUp]
        public void SetUp()
        {
            previousPrefix = UATutorialProgressStore.KeyPrefix;
            UATutorialProgressStore.KeyPrefix = "FYP.UA.Tutorial.Tests." + Guid.NewGuid() + ".";
            host = new GameObject("Lesson menu test host", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)host.transform).sizeDelta = new Vector2(1280, 720);
            menu = UATutorialLessonMenu.Create(host.transform);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(host);
            foreach (UATutorialLesson lesson in Enum.GetValues(typeof(UATutorialLesson)))
                PlayerPrefs.DeleteKey(UATutorialProgressStore.KeyPrefix + (int)lesson);
            UATutorialProgressStore.KeyPrefix = previousPrefix;
        }

        [Test]
        public void EveryLessonCanBeSelectedAndStartedWithoutStartingOnSelection()
        {
            int calls = 0;
            UATutorialLesson requested = UATutorialLesson.FullBasics;
            menu.LessonRequested += lesson => { calls++; requested = lesson; };
            Assert.That(menu.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Lesson ")), Is.EqualTo(11));
            foreach (var info in UATutorialLessons.All)
            {
                int beforeStart = calls;
                Button("Lesson " + info.Lesson).onClick.Invoke();
                Assert.That(Label("Selected title").text, Is.EqualTo(info.Title));
                Assert.That(Label("Description").text, Is.EqualTo(info.Description));
                Assert.That(calls, Is.EqualTo(beforeStart));
                Button("Start Lesson").onClick.Invoke();
                Assert.That(requested, Is.EqualTo(info.Lesson));
                Assert.That(calls, Is.EqualTo(beforeStart + 1));
            }
            Assert.That(calls, Is.EqualTo(11));
        }

        [Test]
        public void ReopeningRetainsSelectionRefreshesCompletionAndDoesNotDuplicateCallbacks()
        {
            int starts = 0, backs = 0;
            menu.LessonRequested += _ => starts++;
            menu.BackRequested += () => backs++;
            menu.SelectLesson(UATutorialLesson.Raid);
            Assert.That(UATutorialProgressStore.IsComplete(UATutorialLesson.Raid), Is.False);
            UATutorialProgressStore.MarkComplete(UATutorialLesson.Raid);
            Assert.That(UATutorialProgressStore.IsComplete(UATutorialLesson.Raid), Is.True);
            Assert.That(UATutorialProgressStore.IsComplete(UATutorialLesson.Challenge), Is.False);
            for (int i = 0; i < 3; i++) { menu.gameObject.SetActive(false); menu.Show(); }
            Assert.That(Label("Selected title").text, Is.EqualTo(UATutorialLessons.Get(UATutorialLesson.Raid).Title));
            Assert.That(Label("Progress").text, Does.Contain("Completed"));
            Assert.That(Button("Lesson Raid").GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Completion").text, Is.EqualTo("COMPLETE"));
            Button("Start Lesson").onClick.Invoke();
            Button("Back").onClick.Invoke();
            Assert.That(starts, Is.EqualTo(1));
            Assert.That(backs, Is.EqualTo(1));
        }

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        public void MenuTextAndActionsFitTargetResolutions(int width, int height)
        {
            ((RectTransform)host.transform).sizeDelta = new Vector2(width, height);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)menu.transform);
            foreach (var info in UATutorialLessons.All)
            {
                menu.SelectLesson(info.Lesson);
                Canvas.ForceUpdateCanvases();
                Assert.That(Label("Selected title").isTextOverflowing, Is.False, info.Title);
                Assert.That(Label("Description").isTextOverflowing, Is.False, info.Description);
            }
            foreach (Button button in menu.GetComponentsInChildren<Button>())
            {
                Rect rect = ((RectTransform)button.transform).rect;
                Assert.That(rect.height, Is.GreaterThanOrEqualTo(32), button.name);
                Assert.That(rect.width, Is.GreaterThan(80), button.name);
            }
            Assert.That(Label("Description").fontSize, Is.GreaterThanOrEqualTo(22));
        }

        private Button Button(string name) => menu.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
        private TMP_Text Label(string name) => menu.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == name);
    }
}



