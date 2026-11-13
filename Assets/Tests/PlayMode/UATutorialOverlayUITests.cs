using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.Networking.Tests
{
    public sealed class UATutorialOverlayUITests
    {
        private GameObject root;
        private UATutorialOverlayUI overlay;
        private RectTransform target;
        private float now;
        private string previousProgressPrefix;

        [SetUp]
        public void SetUp()
        {
            previousProgressPrefix = UATutorialProgressStore.KeyPrefix;
            UATutorialProgressStore.KeyPrefix = "FYP.Tests.Tutorial.Overlay." + Guid.NewGuid().ToString("N") + ".";
            now = 0;
            overlay = CreateOverlay(null);
            root = overlay.gameObject;
            ((RectTransform)root.transform).sizeDelta = new Vector2(1920, 1080);
            overlay.ConfigureClock(() => now);
            var child = new GameObject("Target", typeof(RectTransform));
            target = (RectTransform)child.transform;
            target.SetParent(root.transform, false);
            target.sizeDelta = new Vector2(160, 220);
            target.anchoredPosition = new Vector2(300, -100);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            foreach (UATutorialLesson lesson in Enum.GetValues(typeof(UATutorialLesson)))
                PlayerPrefs.DeleteKey(UATutorialProgressStore.KeyPrefix + (int)lesson);
            UATutorialProgressStore.KeyPrefix = previousProgressPrefix;
        }

        [UnityTest]
        public IEnumerator HintAppearsAfterSixSecondsWithoutValidAction()
        {
            overlay.Render(View(), target);
            now = 5.9f;
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
            now = 6;
            overlay.Tick();
            Assert.That(Label("Hint").text, Is.EqualTo("Need a hint? Look for the highlighted card."));
            Assert.That(Label("Hint").gameObject.activeSelf, Is.True);
            yield return null;
        }

        [Test]
        public void ValidActionResetsHintButRepeatedRenderAndWrongClickDoNot()
        {
            overlay.Render(View(), target);
            now = 5;
            overlay.NotifyValidAction();
            now = 10.9f;
            overlay.Render(View(), target);
            overlay.ShowFeedback("Follow the highlighted step.");
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
            now = 11;
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.True);
            overlay.Render(View(title: "Movement"), target);
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
        }

        [Test]
        public void FourBlockersCoverShadeWithoutOverlappingTargetAndRejectClicks()
        {
            overlay.Render(View(), target);
            var blockers = root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Blocker", StringComparison.Ordinal)).ToArray();
            Assert.That(blockers.Length, Is.EqualTo(4));
            Rect focus = LocalRect(target);
            float area = 0;
            foreach (Button blocker in blockers)
            {
                Rect rect = LocalRect((RectTransform)blocker.transform);
                Assert.That(rect.Overlaps(focus), Is.False, blocker.name);
                area += rect.width * rect.height;
                blocker.onClick.Invoke();
                Assert.That(Label("Feedback").text, Is.EqualTo("Follow the highlighted step."));
            }
            Assert.That(area, Is.EqualTo(1920 * 1080 - focus.width * focus.height).Within(1));
            Assert.That(Buttons(), Is.Empty, "Shaded clicks must not expose a battle command control.");
            Rect border = LocalRect((RectTransform)root.transform.Find("Focus Border"));
            Assert.That(border.width, Is.EqualTo(focus.width + 16).Within(.1));
        }

        [Test]
        public void SystemViewCoversAllBattleInputAndShowsWaitingCopy()
        {
            overlay.Render(View(blocked: true), target);
            Assert.That(Label("Body").text, Is.EqualTo("Play this card to your <color=#58D68D>Energy Line</color>."));
            Assert.That(Buttons(), Is.Empty);
            Assert.That(root.transform.Find("Focus Border").gameObject.activeSelf, Is.False);
            Assert.That(LocalRect((RectTransform)root.transform.Find("Blocker Left")), Is.EqualTo(((RectTransform)root.transform).rect));
            now = 10;
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TwoTargetsHaveSeparateBordersAndShadeOnlyOutsideTheirUnion(bool nested)
        {
            var secondObject = new GameObject("Second target", typeof(RectTransform));
            var second = (RectTransform)secondObject.transform;
            second.SetParent(root.transform, false);
            second.sizeDelta = nested ? new Vector2(40, 60) : new Vector2(220, 120);
            second.anchoredPosition = target.anchoredPosition + (nested ? Vector2.zero : new Vector2(40, 300));
            overlay.Render(View(next: true, blocked: true), target, second);
            Rect firstRect = LocalRect(target);
            Rect secondRect = LocalRect(second);
            Rect[] shade = root.GetComponentsInChildren<Button>()
                .Where(button => button.GetComponentInChildren<TMP_Text>() == null)
                .Select(button => LocalRect((RectTransform)button.transform)).ToArray();
            for (int i = 0; i < shade.Length; i++)
            {
                if (shade[i].width == 0 || shade[i].height == 0) continue;
                Assert.That(shade[i].Overlaps(firstRect), Is.False);
                Assert.That(shade[i].Overlaps(secondRect), Is.False);
                for (int j = i + 1; j < shade.Length; j++)
                    if (shade[j].width > 0 && shade[j].height > 0)
                        Assert.That(shade[i].Overlaps(shade[j]), Is.False);
            }
            float holeArea = firstRect.width * firstRect.height + (nested ? 0 : secondRect.width * secondRect.height);
            Assert.That(shade.Sum(rect => rect.width * rect.height), Is.EqualTo(1920 * 1080 - holeArea).Within(1));
            Rect border = LocalRect((RectTransform)root.transform.Find("Secondary focus border"));
            Assert.That(border.width, Is.EqualTo(secondRect.width + 16).Within(.1));
            Assert.That(border.center.x, Is.EqualTo(secondRect.center.x).Within(.1));
            overlay.HandleEscape();
            Assert.That(root.transform.Find("Secondary focus border").gameObject.activeSelf, Is.False);
            Assert.That(LocalRect((RectTransform)root.transform.Find("Blocker Left")), Is.EqualTo(((RectTransform)root.transform).rect));
            Button("Resume").onClick.Invoke();
            Assert.That(root.transform.Find("Secondary focus border").gameObject.activeSelf, Is.True);
            overlay.Render(View(), target);
            Assert.That(root.transform.Find("Secondary focus border").gameObject.activeSelf, Is.False);
            Assert.That(root.GetComponentsInChildren<Button>().Count(button => button.GetComponentInChildren<TMP_Text>() == null), Is.EqualTo(4));
        }

        [TestCase(UATutorialTargetKind.FrontAndEnergyLines)]
        [TestCase(UATutorialTargetKind.FrontLine)]
        [TestCase(UATutorialTargetKind.EnergyLine)]
        public void LineNamesAndAreaBordersUseMatchingRedAndGreen(UATutorialTargetKind kind)
        {
            root.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            Transform border = root.transform.Find("Focus Border");
            border.GetComponent<Image>().color = Color.clear;
            foreach (string name in new[] { "Left", "Right", "Top", "Bottom" })
            {
                var edge = new GameObject(name, typeof(RectTransform), typeof(Image));
                edge.transform.SetParent(border, false);
                edge.GetComponent<Image>().color = new Color(.96f, .73f, .25f, 1);
                edge.GetComponent<Image>().raycastTarget = false;
            }
            var second = new GameObject("Energy line", typeof(RectTransform)).GetComponent<RectTransform>();
            second.SetParent(root.transform, false);
            second.sizeDelta = new Vector2(160, 100);
            second.anchoredPosition = new Vector2(300, 200);
            const string copy = "Energy Line and Front Line.";
            var view = new UATutorialViewState(1, 8, "Win the Battle", copy,
                "energy line and front line.", kind, "", true, true, false, false, false);
            overlay.Render(view, target, kind == UATutorialTargetKind.FrontAndEnergyLines ? second : null);
            var red = new Color32(255, 115, 115, 255);
            var green = new Color32(88, 214, 141, 255);
            Color expected = kind == UATutorialTargetKind.EnergyLine ? green : red;
            foreach (Image edge in border.GetComponentsInChildren<Image>().Where(image => image.transform != border))
                Assert.That(edge.color, Is.EqualTo(expected));
            Assert.That(border.GetComponent<Image>().color, Is.EqualTo(Color.clear));
            if (kind == UATutorialTargetKind.FrontAndEnergyLines)
                foreach (Image edge in root.transform.Find("Secondary focus border").GetComponentsInChildren<Image>()
                    .Where(image => image.name != "Secondary focus border"))
                    Assert.That(edge.color, Is.EqualTo((Color)green));
            TMP_Text label = Label("Body");
            label.ForceMeshUpdate();
            Assert.That(label.GetParsedText(), Is.EqualTo(copy));
            Assert.That(label.textInfo.characterInfo.First(character => character.character == 'E').color, Is.EqualTo(green));
            Assert.That(label.textInfo.characterInfo.First(character => character.character == 'F').color, Is.EqualTo(red));
            Assert.That(Label("Hint").text, Does.Contain("<color=#58D68D>energy line</color>"));
            Assert.That(Label("Hint").text, Does.Contain("<color=#FF7373>front line</color>"));
            Assert.That(view.Body, Is.EqualTo(copy));
            overlay.Render(View(), target);
            foreach (Image edge in border.GetComponentsInChildren<Image>().Where(image => image.transform != border))
                Assert.That(edge.color, Is.EqualTo(new Color(.96f, .73f, .25f, 1)));
        }

        [Test]
        public void EscapeTogglesOnlyResumeRestartAndExitAndRoutesEvents()
        {
            int resume = 0, restart = 0, exit = 0;
            overlay.ResumeRequested += () => resume++;
            overlay.RestartRequested += () => restart++;
            overlay.ExitRequested += () => exit++;
            overlay.Render(View(), target);
            overlay.HandleEscape();
            Assert.That(overlay.IsBlockingModalVisible, Is.True);
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Resume", "Restart Tutorial", "Exit to Main Menu" }));
            Button("Restart Tutorial").onClick.Invoke();
            Button("Exit to Main Menu").onClick.Invoke();
            Button("Resume").onClick.Invoke();
            Assert.That(new[] { resume, restart, exit }, Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(overlay.IsBlockingModalVisible, Is.False);
            overlay.HandleEscape();
            overlay.HandleEscape();
            Assert.That(resume, Is.EqualTo(2));
        }

        [Test]
        public void RecoveryFatalSummaryAndContinueShowOnlyApprovedButtons()
        {
            int retry = 0, again = 0, next = 0;
            overlay.RetryRequested += () => retry++;
            overlay.PlayAgainRequested += () => again++;
            overlay.ContinueRequested += () => next++;
            overlay.Render(View(recovery: true), null);
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Retry Step", "Restart Tutorial", "Exit to Main Menu" }));
            Button("Retry Step").onClick.Invoke();
            overlay.Render(View(title: "Tutorial cannot continue.", blocked: true), null);
            overlay.HandleEscape();
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Restart Tutorial", "Exit to Main Menu" }));
            overlay.Render(View(summary: true, blocked: true), null);
            overlay.HandleEscape();
            Assert.That(Label("Title").text, Is.EqualTo("Tutorial Complete"));
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Play Again", "Return to Main Menu" }));
            Button("Play Again").onClick.Invoke();
            overlay.Render(View(next: true, blocked: true), target);
            Assert.That(Buttons(), Is.EqualTo(new[] { "Continue" }));
            Button("Continue").onClick.Invoke();
            Assert.That(new[] { retry, again, next }, Is.EqualTo(new[] { 1, 1, 1 }));
        }

        [Test]
        public void RecoveryEscapeSurvivesHostRefreshAndResumeRestoresRecovery()
        {
            overlay.Render(View(recovery: true), null);
            overlay.HandleEscape();
            overlay.Render(View(recovery: true), null);
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Resume", "Restart Tutorial", "Exit to Main Menu" }));
            Button("Resume").onClick.Invoke();
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Retry Step", "Restart Tutorial", "Exit to Main Menu" }));
        }

        [Test]
        public void ComponentSetsTheExactEnglishControlCopy()
        {
            UnityEngine.Object.DestroyImmediate(root);
            overlay = CreateOverlay(null, true);
            root = overlay.gameObject;
            ((RectTransform)root.transform).sizeDelta = new Vector2(1920, 1080);
            overlay.Render(View(next: true), null);
            Assert.That(Buttons(), Is.EqualTo(new[] { "Continue" }));
            overlay.HandleEscape();
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Resume", "Restart Tutorial", "Exit to Main Menu" }));
        }

        [TestCase(1920, 1080)] [TestCase(1600, 900)] [TestCase(1280, 720)]
        public void CoachStaysInsideSafeBounds(int width, int height)
        {
            ((RectTransform)root.transform).sizeDelta = new Vector2(width, height);
            target.anchoredPosition = new Vector2(width, height);
            overlay.Render(View(), target);
            Rect coach = LocalRect((RectTransform)root.transform.Find("Coach Card"));
            Rect bounds = ((RectTransform)root.transform).rect;
            Assert.That(coach.xMin, Is.GreaterThanOrEqualTo(bounds.xMin + 24));
            Assert.That(coach.yMin, Is.GreaterThanOrEqualTo(bounds.yMin + 24));
            Assert.That(coach.xMax, Is.LessThanOrEqualTo(bounds.xMax - 24));
            Assert.That(coach.yMax, Is.LessThanOrEqualTo(bounds.yMax - 24));
        }

        [Test]
        public void ContinueTargetKeepsCoachStableAndFocusAlignedAcrossRepeatedLayout()
        {
            RectTransform button = overlay.ContinueButtonRect;
            UATutorialViewState view = View(next: true, blocked: true, kind: UATutorialTargetKind.ContinueButton);
            overlay.Render(view, button);
            Vector3 position = root.transform.Find("Coach Card").localPosition;
            for (int i = 0; i < 4; i++)
            {
                overlay.Render(view, button);
                Assert.That(root.transform.Find("Coach Card").localPosition, Is.EqualTo(position));
                Rect border = LocalRect((RectTransform)root.transform.Find("Focus Border"));
                Rect focus = LocalRect(button);
                Assert.That(border.xMin, Is.EqualTo(focus.xMin - 8).Within(.1));
                Assert.That(border.yMin, Is.EqualTo(focus.yMin - 8).Within(.1));
            }
        }

        [Test]
        public void ResolverUsesSerializedTargetsAndReadOnlyPresentationKeys()
        {
            var resolver = root.AddComponent<UATutorialTargetResolver>();
            var presenter = root.AddComponent<UABattlePresenter>();
            foreach (var pair in new[] {
                (UATutorialTargetKind.ContinueButton, "continueButton"), (UATutorialTargetKind.PhaseBar, "phaseBar"),
                (UATutorialTargetKind.EnergyLine, "energyLine"), (UATutorialTargetKind.FrontLine, "frontLine"),
                (UATutorialTargetKind.NextPhaseButton, "nextPhaseButton"), (UATutorialTargetKind.OpponentLife, "opponentLife"),
                (UATutorialTargetKind.LocalLife, "localLife"), (UATutorialTargetKind.HandArea, "handArea"),
                (UATutorialTargetKind.ActionPoints, "actionPoints"),
                (UATutorialTargetKind.PassBlockButton, "passBlockButton") })
            {
                typeof(UATutorialTargetResolver).GetField(pair.Item2, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(resolver, target);
                Assert.That(resolver.Resolve(View(kind: pair.Item1), presenter), Is.SameAs(target));
            }
            var visuals = (System.Collections.Generic.Dictionary<string, GameObject>)typeof(UABattlePresenter).GetField("visuals", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(presenter);
            visuals["instance:p0-c0"] = target.gameObject;
            Assert.That(resolver.Resolve(View(), presenter), Is.SameAs(target));
            Assert.That(resolver.Resolve(View(kind: UATutorialTargetKind.LocalFrontCard), presenter), Is.SameAs(target));
            Assert.That(presenter.TryGetCardRect("p0-c0", out _), Is.False);
            Assert.That(presenter.TryGetCardRect(null, out _), Is.False);
            Assert.That(resolver.Resolve(View(kind: UATutorialTargetKind.None), presenter), Is.Null);
            visuals.Clear();
            Assert.That(resolver.Resolve(View(), presenter), Is.Null);
        }

        [Test]
        public void CompleteWaitsForPresentationBeforeShowingSummaryOrExit()
        {
            overlay.SetPresentationReady(false);
            overlay.Render(View(title: "Tutorial Complete", summary: true, blocked: true), null);
            Assert.That(Label("Title").text, Is.Not.EqualTo("Tutorial Complete"));
            Assert.That(Label("Body").text, Does.StartWith("Resolving the final battle result…"));
            Assert.That(Buttons(), Is.Empty);
            Assert.That(root.transform.Find("Focus Border").gameObject.activeSelf, Is.False);
            Assert.That(LocalRect((RectTransform)root.transform.Find("Blocker Left")), Is.EqualTo(((RectTransform)root.transform).rect));
            overlay.SetPresentationReady(true);
            Assert.That(Label("Title").text, Is.EqualTo("Tutorial Complete"));
            Assert.That(Buttons(), Is.EquivalentTo(new[] { "Play Again", "Return to Main Menu" }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ResumeAndPresentationReadyRestartTheSixSecondHintClock(bool pause)
        {
            overlay.Render(View(), target);
            now = 6;
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.True);
            if (pause) overlay.HandleEscape(); else overlay.SetPresentationReady(false);
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
            now = 100;
            if (pause) Button("Resume").onClick.Invoke(); else overlay.SetPresentationReady(true);
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
            now = 105.9f;
            overlay.Render(View(), target);
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
            now = 106;
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.True);
        }

        [Test]
        public void AnimationLockClosesHoleAndRestoresTheCurrentTarget()
        {
            overlay.Render(View(), target);
            overlay.SetPresentationReady(false);
            Assert.That(Label("Body").text, Is.EqualTo("Resolving the current action…"));
            Assert.That(root.transform.Find("Focus Border").gameObject.activeSelf, Is.False);
            now = 7;
            overlay.Tick();
            Assert.That(Label("Hint").gameObject.activeSelf, Is.False);
            overlay.SetPresentationReady(true);
            Assert.That(Label("Body").text, Is.EqualTo("Play this card to your <color=#58D68D>Energy Line</color>."));
            Assert.That(root.transform.Find("Focus Border").gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator OwnerRoutesContinuePauseFeedbackPlayAgainAndExitThroughHost()
        {
            var resolver = root.AddComponent<UATutorialTargetResolver>();
            foreach (string name in new[] { "phaseBar", "energyLine", "frontLine", "nextPhaseButton", "opponentLife", "passBlockButton", "localLife", "handArea", "actionPoints" })
                Set(resolver, name, target);
            root.AddComponent<UAInputCommandAdapter>();
            root.AddComponent<UAEffectSessionPresenter>();
            root.AddComponent<UABattlePresenter>();
            var ownerObject = new GameObject("Tutorial owner binding test");
            Component owner = ownerObject.AddComponent(Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true));
            ownerObject.GetComponent<MonoBehaviour>().enabled = false;
            var loads = new System.Collections.Generic.List<string>();
            Func<EvaRedDeckDefinition> deck = () => (EvaRedDeckDefinition)typeof(UATutorialBootstrapRuntimeOwnerTests)
                .GetMethod("Deck", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            Call(owner, "ConfigureForTests", deck,
                (Func<CardUsageRestrictionPolicy>)(() => (CardUsageRestrictionPolicy)typeof(UATutorialBootstrapRuntimeOwnerTests)
                    .GetMethod("Restrictions", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null)),
                (Action<string>)loads.Add, (Action<MatchState>)(_ => { }));
            Scene battle = SceneManager.CreateScene("UA Battle Zone");
            AsyncOperation unload = null;
            try
            {
                Call(owner, "Start");
                Call(owner, "StartLesson", UATutorialLesson.FullBasics);
                Call(owner, "HandleSceneLoaded", battle, LoadSceneMode.Single);
                var host = (UATutorialMatchHost)owner.GetType().GetProperty("Host").GetValue(owner);
                Assert.That(host, Is.Not.Null);
                Assert.That(Label("Title").text, Is.EqualTo("Read a Card"));
                for (int i = 0; i < 11; i++) Button("Continue").onClick.Invoke();
                long revision = host.LastSnapshot.Revision;
                root.transform.Find("Blocker Left").GetComponent<Button>().onClick.Invoke();
                Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
                Assert.That(Label("Feedback").text, Is.EqualTo("Follow the highlighted step."));
                overlay.HandleEscape();
                Call(owner, "Update");
                host.SubmitPlayer(new AdvancePhaseCommand());
                Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
                Button("Resume").onClick.Invoke();
                now = 5;
                host.SubmitPlayer(new AdvancePhaseCommand());
                Assert.That(host.LastSnapshot.Revision, Is.GreaterThan(revision));
                now = 6;
                overlay.Tick();
                Assert.That(Label("Hint").gameObject.activeSelf, Is.False, "Director advance resets inactivity.");
                overlay.Render(View(summary: true, blocked: true), null);
                Button("Play Again").onClick.Invoke();
                Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone", "UA Battle Zone" }));
                Call(owner, "HandleSceneLoaded", battle, LoadSceneMode.Single);
                overlay.HandleEscape();
                Button("Exit to Main Menu").onClick.Invoke();
                Assert.That(loads.Last(), Is.EqualTo("UA Main Menu"));
            }
            finally
            {
                if (ownerObject != null) UnityEngine.Object.DestroyImmediate(ownerObject);
                unload = SceneManager.UnloadSceneAsync(battle);
            }
            yield return unload;
        }

        private static object Call(Component component, string method, params object[] args) => component.GetType()
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).Invoke(component, args);

        // The production scene builder owns this hierarchy; tests author a minimal equivalent.
        internal static UATutorialOverlayUI CreateOverlay(GameObject parent, bool emptyCaptions = false)
        {
            var ui = new GameObject("Tutorial Overlay", typeof(RectTransform));
            ui.SetActive(false);
            if (parent != null) ui.transform.SetParent(parent.transform, false);
            var spotlight = ui.AddComponent<UATutorialSpotlight>();
            var overlay = ui.AddComponent<UATutorialOverlayUI>();
            RectTransform[] blockers = new[] { "Left", "Right", "Top", "Bottom" }.Select(name =>
            {
                var item = new GameObject("Blocker " + name, typeof(RectTransform), typeof(Image), typeof(Button));
                item.transform.SetParent(ui.transform, false);
                return (RectTransform)item.transform;
            }).ToArray();
            var border = new GameObject("Focus Border", typeof(RectTransform), typeof(Image));
            border.transform.SetParent(ui.transform, false);
            border.GetComponent<Image>().raycastTarget = false;
            Set(spotlight, "blockers", blockers);
            Set(spotlight, "border", (RectTransform)border.transform);
            var coach = new GameObject("Coach Card", typeof(RectTransform), typeof(Image));
            coach.transform.SetParent(ui.transform, false);
            Set(overlay, "spotlight", spotlight);
            Set(overlay, "coach", (RectTransform)coach.transform);
            foreach (string name in new[] { "Progress", "Title", "Body", "Hint", "Feedback" })
            {
                var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(coach.transform, false);
                Set(overlay, char.ToLowerInvariant(name[0]) + name.Substring(1), label.GetComponent<TMP_Text>());
            }
            string[] fields = { "continueButton", "resume", "retry", "restart", "exit", "playAgain" };
            string[] captions = { "Continue", "Resume", "Retry Step", "Restart Tutorial", "Exit to Main Menu", "Play Again" };
            for (int i = 0; i < fields.Length; i++)
            {
                var button = new GameObject(captions[i], typeof(RectTransform), typeof(Image), typeof(Button));
                button.transform.SetParent(coach.transform, false);
                var label = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(button.transform, false);
                label.GetComponent<TMP_Text>().text = emptyCaptions ? string.Empty : captions[i];
                Set(overlay, fields[i], button.GetComponent<Button>());
            }
            ui.SetActive(true);
            return overlay;
        }

        private static void Set(object component, string name, object value) => component.GetType()
            .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(component, value);

        private TMP_Text Label(string name) => root.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == name);
        private Button Button(string caption) => root.GetComponentsInChildren<Button>(true).Single(b => b.GetComponentInChildren<TMP_Text>(true)?.text == caption && b.gameObject.activeSelf);
        private string[] Buttons() => root.GetComponentsInChildren<Button>().Where(b => !b.name.StartsWith("Blocker", StringComparison.Ordinal)).Select(b => b.GetComponentInChildren<TMP_Text>().text).ToArray();
        private Rect LocalRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 min = root.transform.InverseTransformPoint(corners[0]);
            Vector3 max = root.transform.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        private static UATutorialViewState View(string title = "AP and Energy", bool blocked = false, bool next = false, bool recovery = false, bool summary = false, UATutorialTargetKind kind = UATutorialTargetKind.HandCard) => new UATutorialViewState(3, 8, title, "Play this card to your Energy Line.", "Need a hint? Look for the highlighted card.", kind, "p0-c0", blocked, next, recovery, false, summary);
    }
}
