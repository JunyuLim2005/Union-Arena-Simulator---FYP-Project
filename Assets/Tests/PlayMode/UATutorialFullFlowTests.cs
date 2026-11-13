using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FYP.CardContent;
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
    public sealed class UATutorialFullFlowTests
    {
        private Component owner;
        private UATutorialMatchHost host;
        private UATutorialOverlayUI overlay;
        private UABattlePresenter presenter;
        private UAInputCommandAdapter input;
        private readonly HashSet<int> seenLessons = new();
        private bool sawAnimationLock;
        private bool sawSystemLock;
        private CardSpriteProvider triggerArtProvider;
        private readonly List<UnityEngine.Object> triggerArtObjects = new();
        private string previousProgressPrefix;
        private static readonly string[] Titles = { "Win the Battle", "Turn Phases", "AP and Energy",
            "Opponent Turn", "Movement", "Main and Attack", "Trigger", "Block and BP" };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousProgressPrefix = UATutorialProgressStore.KeyPrefix;
            UATutorialProgressStore.KeyPrefix = "FYP.Tests.Tutorial.FullFlow." + Guid.NewGuid().ToString("N") + ".";
            foreach (Component previous in UnityEngine.Object.FindObjectsByType(
                Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true),
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(previous.gameObject);
            seenLessons.Clear();
            sawAnimationLock = sawSystemLock = false;
            yield return SceneManager.LoadSceneAsync("UA Tutorial Bootstrap", LoadSceneMode.Single);
            yield return Await(() => UnityEngine.Object.FindFirstObjectByType<UATutorialLessonMenu>() != null, "lesson picker");
            UATutorialLessonMenu menu = UnityEngine.Object.FindFirstObjectByType<UATutorialLessonMenu>();
            menu.SelectLesson(UATutorialLesson.FullBasics);
            menu.GetComponentsInChildren<Button>().Single(button => button.name == "Start Lesson").onClick.Invoke();
            yield return Await(() => SceneManager.GetActiveScene().name == "UA Battle Zone" &&
                UnityEngine.Object.FindFirstObjectByType<UATutorialOverlayUI>() != null, "real Bootstrap to Battle");
            BindBattle();
            ConfigureTriggerArtFixture();
            yield return Await(() => presenter.AllowsTutorialInteraction, "opening presentation");
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(3));
            Assert.That(UnityEngine.Object.FindFirstObjectByType<UAInMemoryMatchHost>().enabled, Is.False);
            AssertCoach();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (owner != null) UnityEngine.Object.DestroyImmediate(owner.gameObject);
            yield return SceneManager.LoadSceneAsync("UA Main Menu", LoadSceneMode.Single);
            triggerArtProvider?.Dispose();
            triggerArtProvider = null;
            foreach (UnityEngine.Object art in triggerArtObjects) UnityEngine.Object.DestroyImmediate(art);
            triggerArtObjects.Clear();
            foreach (UATutorialLesson lesson in Enum.GetValues(typeof(UATutorialLesson)))
                PlayerPrefs.DeleteKey(UATutorialProgressStore.KeyPrefix + (int)lesson);
            UATutorialProgressStore.KeyPrefix = previousProgressPrefix;
        }

        [UnityTest]
        public IEnumerator BootstrapThroughEightLessonsSummaryRestartAndExitUsesRealUi()
        {
            string openingMatch = host.LastSnapshot.MatchId;
            MatchState opening = (MatchState)Field(owner, "state");
            string[] hand = opening.Player(0).Hand.Select(card => card.DefinitionId).ToArray();
            string[] life = opening.Player(0).Life.Select(card => card.DefinitionId).ToArray();
            string[] deck = opening.Player(0).Deck.Select(card => card.DefinitionId).ToArray();
            Assert.That(hand, Is.EqualTo(new[] { UATutorialDeckOrder.Eva069, UATutorialDeckOrder.Eva069,
                UATutorialDeckOrder.Eva071, UATutorialDeckOrder.Eva074, UATutorialDeckOrder.Eva080,
                UATutorialDeckOrder.Eva094, UATutorialDeckOrder.Eva100 }));
            Assert.That(life[0], Is.EqualTo(UATutorialDeckOrder.Eva084));
            Assert.That(deck.Take(2), Is.EqualTo(new[] { UATutorialDeckOrder.Eva085, UATutorialDeckOrder.Eva074 }));
            yield return BeginAndPlayFirstEnergy();
            yield return SelectPhase(UAPhase.End);
            Assert.That(input.InputEnabled, Is.False, "opponent turn must lock player input");
            AssertCoach();
            yield return Await(() => host.CurrentView.LessonNumber == 5 && input.InputEnabled && host.LastSnapshot.PendingDecision == null, "opponent turn and automatic extra draw");
            Assert.That(Local.Hand.Cards.Count(card => card.DefinitionId == UATutorialDeckOrder.Eva085), Is.EqualTo(1));
            Assert.That(host.LastSnapshot.PendingDecision, Is.Null);
            string first = Local.EnergyLine.Cards.Single().InstanceId;
            Assert.That(Local.EnergyLine.Cards.Single().CurrentBP, Is.EqualTo(1000));
            yield return Legal(() => input.ReportDropIntent("instance:" + first, CardZone.FrontLine),
                () => input.RequestSelectPhase(UAPhase.End), Card(first));
            Assert.That(Local.FrontLine.Cards.Single().InstanceId, Is.EqualTo(first));
            Assert.That(Local.EnergyLine.Cards, Is.Empty);
            yield return SelectPhase(UAPhase.Main);
            yield return PlayEnergy();
            yield return SelectPhase(UAPhase.Attack);
            yield return Wrong(() => input.RequestSelectPhase(UAPhase.End));
            ClickCard(first);
            yield return null;
            long attackRevision = host.LastSnapshot.Revision;
            Click(ActiveButton("Attack", "Field Card Action Menu"));
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(attackRevision + 1));
            Observe();
            yield return Await(() => input.InputEnabled && host.LastSnapshot.AttackStep == AttackStep.SelectingInitialLife,
                "player Life selection");
            var session = host.LastSnapshot.PendingEffectSession;
            Assert.That(session.Candidates.Count, Is.GreaterThan(0));
            yield return Wrong(() => input.RequestAdvancePhase());
            Component modal = UnityEngine.Object.FindFirstObjectByType(Type.GetType("UACardSelectionModalUI, Assembly-CSharp", true)) as Component;
            Component option = UnityEngine.Object.FindObjectsByType(Type.GetType("UACardSelectionOptionUI, Assembly-CSharp", true), FindObjectsSortMode.None)
                .Cast<Component>().Single(item => (string)item.GetType().GetProperty("AuthoritativeToken").GetValue(item) == session.Candidates[0].Token);
            Assert.That(Label("body").text, Does.Contain("leftmost Life card"));
            Assert.That(Label("body").text, Does.Contain("normal battle"));
            Assert.That(Field(overlay, "secondaryTarget"), Is.SameAs(option.transform));
            Assert.That(overlay.transform.Find("Secondary focus border").gameObject.activeInHierarchy, Is.True);
            yield return CheckPanelMinimize(modal);
            long lifeRevision = host.LastSnapshot.Revision;
            Click(option.GetComponent<Button>());
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(lifeRevision));
            yield return null;
            Click((Button)Field(modal, "confirmButton"));
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(lifeRevision + 1));
            Observe();
            yield return Await(() => input.InputEnabled && host.LastSnapshot.Players[1].Life.Count == 6,
                "opponent Life trigger resolution");
            yield return SelectPhase(UAPhase.End);
            yield return Await(() => input.InputEnabled && host.LastSnapshot.AttackStep == AttackStep.AwaitingBlockDecision,
                "first opponent attack");
            Assert.That(host.CurrentView.LessonNumber, Is.EqualTo(7));
            yield return Legal(() => Click(ActiveButton("No", "Block Confirmation")),
                () => input.RequestBeginBlockSelection());
            Assert.That(Local.RevealedLife.Cards.Single().DefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva084));
            yield return Await(() => input.InputEnabled && presenter.AllowsTutorialInteraction,
                "revealed Life selection waits for player");
            Assert.That(Label("body").text, Does.Contain("EVA-1-084"));
            Assert.That(host.CurrentView.TriggerSourceDefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva084));
            yield return Await(() => ((Image)Field(overlay, "triggerSourceImage")).sprite != null,
                "visible Trigger source card art");
            Assert.That(((Image)Field(overlay, "triggerSourceImage")).sprite.name, Is.EqualTo(UATutorialDeckOrder.Eva084));
            yield return CheckPanelMinimize(modal);
            long triggerRevision = host.LastSnapshot.Revision;
            yield return null;
            yield return null;
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(triggerRevision), "Host cannot auto-select revealed Life");
            var triggerSession = host.LastSnapshot.PendingEffectSession;
            Component triggerOption = UnityEngine.Object.FindObjectsByType(
                    Type.GetType("UACardSelectionOptionUI, Assembly-CSharp", true), FindObjectsSortMode.None)
                .Cast<Component>().Single(item => (string)item.GetType().GetProperty("AuthoritativeToken").GetValue(item) == triggerSession.Candidates.Single().Token);
            Click(triggerOption.GetComponent<Button>());
            yield return null;
            Click((Button)Field(modal, "confirmButton"));
            yield return Await(() => host.LastSnapshot.PendingEffectSession?.RuleId == "system.life-trigger.confirm-activation" && input.InputEnabled,
                "player activation confirmation");
            Component triggerPanel = UnityEngine.Object.FindFirstObjectByType(
                Type.GetType("UAOptionSelectionModalUI, Assembly-CSharp", true)) as Component;
            yield return CheckPanelMinimize(triggerPanel);
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(triggerRevision + 1));
            yield return null;
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(triggerRevision + 1), "Host cannot auto-activate Trigger");
            Click((Button)Field(triggerPanel, "okButton"));
            yield return Await(() => host.CurrentView.ShowContinue && presenter.AllowsTutorialInteraction &&
                ((Button)Field(overlay, "continueButton")).gameObject.activeInHierarchy, "Trigger result before Continue");
            Assert.That(host.CurrentView.DrawnDefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva074));
            yield return Await(() => ((Image)Field(overlay, "drawnCardImage")).sprite != null,
                "visible drawn card art");
            Assert.That(((Image)Field(overlay, "drawnCardImage")).sprite.name, Is.EqualTo(UATutorialDeckOrder.Eva074));
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(triggerRevision + 2));
            Assert.That(Label("body").text, Does.Contain("EVA-1-074"));
            Assert.That(Local.Outside.Cards.Any(card => card.DefinitionId == UATutorialDeckOrder.Eva084), Is.True);
            Click((Button)Field(overlay, "continueButton"));
            yield return Await(() => input.InputEnabled && host.CurrentView.LessonNumber == 8 &&
                host.LastSnapshot.AttackStep == AttackStep.AwaitingBlockDecision, "Draw Trigger and second opponent attack");
            Assert.That(Local.Hand.Cards.Count(card => card.DefinitionId == UATutorialDeckOrder.Eva074), Is.EqualTo(2));
            Assert.That(Local.Life.Count, Is.EqualTo(6));
            Assert.That(host.LastSnapshot.PendingAttack, Is.Not.Null);
            string attacker = host.LastSnapshot.PendingAttack.AttackerInstanceId;
            Assert.That(host.LastSnapshot.Players[1].FrontLine.Cards.Single(card =>
                card.InstanceId == attacker).CurrentBP, Is.EqualTo(2000));
            yield return Legal(() => Click(ActiveButton("Yes", "Block Confirmation")),
                () => input.RequestPassBlock());
            yield return Legal(() => ClickCard(first), () => input.RequestPassBlock(), Card(first));
            Assert.That(Local.Outside.Cards.Any(card => card.InstanceId == first), Is.True);
            Assert.That(presenter.AllowsTutorialInteraction, Is.False, "final Block/retirement presentation must still be running");
            Assert.That(host.CurrentView.ShowSummary, Is.True, "authority may complete before presentation");
            Assert.That(Label("title").text, Is.EqualTo("Block and BP"));
            Assert.That(Label("body").text, Does.StartWith("Resolving the final battle result…"));
            Assert.That(OverlayButtons(), Is.Empty, "Summary must wait for the final presentation");
            yield return Await(() => host.CurrentView.ShowSummary && presenter.AllowsTutorialInteraction &&
                overlay.IsBlockingModalVisible, "Summary after retirement presentation reaches the overlay");
            yield return Await(() => ((Button)Field(overlay, "playAgain")).targetGraphic.depth >= 0,
                "Summary control registers with the Canvas raycaster");
            AssertCoach();
            Assert.That(Label("title").text, Is.EqualTo("Tutorial Complete"));
            Assert.That(OverlayButtons(), Is.EquivalentTo(new[] { "Play Again", "Return to Main Menu", "Lessons" }));
            Assert.That(Label("body").text.Split('\n'), Has.Length.EqualTo(8));
            Assert.That(Label("body").GetPreferredValues(Label("body").text,
                Label("body").rectTransform.rect.width, float.PositiveInfinity).y,
                Is.LessThanOrEqualTo(Label("body").rectTransform.rect.height), "all eight recap items must fit");
            Assert.That(seenLessons, Is.EquivalentTo(Enumerable.Range(1, 8)));
            Assert.That(sawAnimationLock, Is.True, "real presentation must lock input during animation");
            Assert.That(sawSystemLock, Is.True);
            AssertNoMatchResult();
            Click((Button)Field(overlay, "playAgain"));
            yield return Await(() => ((UATutorialMatchHost)owner.GetType().GetProperty("Host").GetValue(owner))?.LastSnapshot.MatchId != openingMatch &&
                UnityEngine.Object.FindFirstObjectByType<UATutorialOverlayUI>() != overlay, "Restart rebuild");
            BindBattle();
            yield return Await(() => presenter.AllowsTutorialInteraction, "restart presentation");
            MatchState restarted = (MatchState)Field(owner, "state");
            Assert.That(restarted.Revision, Is.EqualTo(3));
            Assert.That(restarted.Player(0).Hand.Select(card => card.DefinitionId), Is.EqualTo(hand));
            Assert.That(restarted.Player(0).Life.Select(card => card.DefinitionId), Is.EqualTo(life));
            Assert.That(restarted.Player(0).Deck.Select(card => card.DefinitionId), Is.EqualTo(deck));
            AssertCoach();
            overlay.HandleEscape();
            yield return null;
            Assert.That(input.InputEnabled, Is.False);
            Click((Button)Field(overlay, "exit"));
            yield return Await(() => SceneManager.GetActiveScene().name == "UA Main Menu" && owner == null, "Exit destroys persistent owner");
        }

        [UnityTest]
        public IEnumerator RealProcessorRejectionsShowRecoveryThenFatalOnlyRestartAndExit()
        {
            yield return BeginAndPlayFirstEnergy();
            long revision = host.LastSnapshot.Revision;
            int rejections = 0;
            host.CommandRejected += _ => rejections++;
            // Fault injection crosses the host's real processor boundary; it never edits MatchState.
            for (int i = 0; i < 3; i++) InjectRejectedCommand(new PlayerId(0), false);
            Assert.That(rejections, Is.EqualTo(3));
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
            Assert.That(host.CurrentView.ShowRecovery, Is.True);
            Assert.That(input.InputEnabled, Is.False);
            Assert.That(OverlayButtons(), Is.EquivalentTo(new[] { "Retry Step", "Restart Tutorial", "Exit to Main Menu", "Lessons" }));
            yield return null;
            Click((Button)Field(overlay, "retry"));
            yield return Await(() => input.InputEnabled && !host.CurrentView.ShowRecovery, "Recovery Retry Step restores current snapshot");
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
            yield return SelectPhase(UAPhase.End);
            Assert.That(host.CurrentView.InputBlocked, Is.True);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("TutorialFatal step=OpponentFirstTurn revision=\\d+ commandType=PlayCharacter reason=.+"));
            InjectRejectedCommand(new PlayerId(1), true);
            revision = host.LastSnapshot.Revision;
            Assert.That(host.CurrentView.Title, Is.EqualTo("Tutorial cannot continue."));
            for (int lesson = 4; lesson <= 8; lesson++)
                Assert.That(UATutorialProgressStore.IsComplete((UATutorialLesson)lesson), Is.False,
                    "A fatal error must not complete a lesson whose objective was never reached.");
            Assert.That(Label("title").text, Is.EqualTo("Tutorial cannot continue."));
            Assert.That(OverlayButtons(), Is.EquivalentTo(new[] { "Restart Tutorial", "Exit to Main Menu", "Lessons" }));
            Assert.That(input.InputEnabled, Is.False);
            yield return null;
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
            AssertNoMatchResult();
            string match = host.LastSnapshot.MatchId;
            Click((Button)Field(overlay, "restart"));
            yield return Await(() => owner.GetType().GetProperty("Host").GetValue(owner) is UATutorialMatchHost next && next.LastSnapshot.MatchId != match,
                "fatal Restart");
            BindBattle();
            Assert.That(host.CurrentView.Title, Is.EqualTo("Read a Card"));
            overlay.HandleEscape();
            yield return null;
            Click((Button)Field(overlay, "exit"));
            yield return Await(() => SceneManager.GetActiveScene().name == "UA Main Menu" && owner == null, "fatal recovery Exit");
        }

        [UnityTest]
        public IEnumerator EntryAnimationLocksPlayerUntilPresentationCompletes()
        {
            yield return BeginAndPlayFirstEnergy();
            Assert.That(((UACombatAnimationController)Field(presenter, "combatAnimation")).IsPlaying, Is.True);
            Assert.That(presenter.AllowsTutorialInteraction, Is.False, "Entry animation readiness must reach tutorial host");
            Assert.That(input.InputEnabled, Is.False);
            long revision = host.LastSnapshot.Revision;
            yield return Await(() => presenter.AllowsTutorialInteraction && input.InputEnabled, "Entry completes and returns player control");
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
        }

        [UnityTest]
        public IEnumerator HighlightedEnergyCardCanUseRealPointerDropThroughSpotlight()
        {
            yield return BeginEnergyLesson();
            string id = Local.Hand.Cards.First(card =>
                card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;
            RectTransform card = Card(id);
            var resolver = UnityEngine.Object.FindFirstObjectByType<UATutorialTargetResolver>();
            var energyLine = (RectTransform)Field(resolver, "energyLine");
            Type slotType = Type.GetType("UAFieldSlot, Assembly-CSharp", true);
            Component slot = energyLine.GetComponentsInChildren(slotType, true)
                .Cast<Component>().First(item => item.gameObject.activeInHierarchy);
            Canvas.ForceUpdateCanvases();

            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                pointerDrag = card.gameObject,
                position = RectTransformUtility.WorldToScreenPoint(null,
                    card.TransformPoint(card.rect.center))
            };
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = RectTransformUtility.WorldToScreenPoint(null,
                ((RectTransform)slot.transform).TransformPoint(((RectTransform)slot.transform).rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);

            Assert.That(hits.Count, Is.GreaterThan(0), "Energy Line drop raycast");
            Assert.That(hits[0].gameObject.GetComponentInParent(slotType), Is.SameAs(slot),
                $"Tutorial blocker intercepted the real drop: {hits[0].gameObject.name}");
            long revision = host.LastSnapshot.Revision;
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.endDragHandler);

            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision + 1));
            Assert.That(Local.EnergyLine.Cards.Single().InstanceId, Is.EqualTo(id));
        }

        private IEnumerator BeginAndPlayFirstEnergy()
        {
            yield return BeginEnergyLesson();
            yield return PlayEnergy();
        }

        private IEnumerator BeginEnergyLesson()
        {
            for (int i = 0; i < 5; i++)
            {
                Assert.That(host.CurrentView.CardAnatomyPart, Is.EqualTo(i));
                Assert.That(Label("progress").text, Is.EqualTo($"Card basics {i + 1} / 5"));
                var anatomy = (Image)Field(overlay, "anatomyCardImage");
                Assert.That(anatomy.gameObject.activeInHierarchy, Is.True);
                yield return Await(() => anatomy.sprite != null, "card anatomy artwork");
                Assert.That(anatomy.sprite.name, Is.EqualTo(UATutorialDeckOrder.Eva084));
                Assert.That(Field(overlay, "secondaryTarget"), Is.Not.Null);
                long revision = host.LastSnapshot.Revision;
                Click((Button)Field(overlay, "continueButton"));
                Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
                yield return null;
            }
            Assert.That(((Image)Field(overlay, "anatomyCardImage")).gameObject.activeSelf, Is.False);
            string[] targets = { "FrontAndEnergyLines", "EnergyLine", "LocalLife", "HandArea", "ActionPoints", "PhaseBar" };
            for (int i = 0; i < targets.Length; i++)
            {
                Assert.That(host.CurrentView.TargetKind.ToString(), Is.EqualTo(targets[i]));
                Assert.That(host.CurrentView.LessonNumber, Is.EqualTo(i < 5 ? 1 : 2));
                var resolver = UnityEngine.Object.FindFirstObjectByType<UATutorialTargetResolver>();
                Assert.That(Field(overlay, "target"), Is.SameAs(resolver.Resolve(host.CurrentView, presenter)));
                if (i == 0)
                {
                    Assert.That(Field(overlay, "secondaryTarget"), Is.SameAs(Field(resolver, "energyLine")));
                    foreach (Image edge in overlay.transform.Find("Focus border").GetComponentsInChildren<Image>()
                        .Where(image => image.name != "Focus border"))
                        Assert.That(edge.color, Is.EqualTo((Color)new Color32(255, 115, 115, 255)));
                    foreach (Image edge in overlay.transform.Find("Secondary focus border").GetComponentsInChildren<Image>()
                        .Where(image => image.name != "Secondary focus border"))
                        Assert.That(edge.color, Is.EqualTo((Color)new Color32(88, 214, 141, 255)));
                    Assert.That(Label("body").text, Does.Contain("<color=#FF7373>Front Line</color>"));
                    Assert.That(Label("body").text, Does.Contain("<color=#58D68D>Energy Line</color>"));
                }
                long revision = host.LastSnapshot.Revision;
                Click((Button)Field(overlay, "continueButton"));
                Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
                AssertCoach();
                yield return null;
            }
            yield return Await(() => input.InputEnabled, "lesson 3 input");
            yield return SelectPhase(UAPhase.Main);
        }

        private IEnumerator PlayEnergy()
        {
            string id = Local.Hand.Cards.First(card => card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;
            yield return Legal(() => input.ReportDropIntent("instance:" + id, CardZone.EnergyLine),
                () => input.RequestPlayCharacter(id, CardZone.FrontLine), Card(id));
        }

        private IEnumerator SelectPhase(UAPhase phase)
        {
            yield return Await(() => input.InputEnabled && presenter.AllowsTutorialInteraction, "phase input " + phase);
            yield return Wrong(() => input.RequestExtraDraw(true));
            var resolver = UnityEngine.Object.FindFirstObjectByType<UATutorialTargetResolver>();
            Click(((RectTransform)Field(resolver, "nextPhaseButton")).GetComponent<Button>());
            yield return null;
            string name = phase == UAPhase.Attack ? "BATTLE" : phase.ToString().ToUpperInvariant();
            long revision = host.LastSnapshot.Revision;
            Click(ActiveButton(name + " Phase Button"));
            if (phase == UAPhase.End)
            {
                Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
                yield return null;
                Click(ActiveButton("Yes", "Phase advance confirmation"));
            }
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision + 1), "phase command " + phase);
            Observe();
            yield return null;
        }

        private IEnumerator Legal(Action action, Action wrong, RectTransform target = null)
        {
            yield return Await(() => input.InputEnabled && presenter.AllowsTutorialInteraction, "legal action presentation");
            AssertCoach();
            yield return Wrong(wrong);
            if (target != null) AssertReachable(target);
            long revision = host.LastSnapshot.Revision;
            action();
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision + 1), "exactly one legal processor command");
            Observe();
            yield return null;
        }

        private IEnumerator CheckPanelMinimize(Component modal)
        {
            var panel = (UACollapsiblePanel)Field(modal, "collapsiblePanel");
            long revision = host.LastSnapshot.Revision;
            Click((Button)Field(panel, "collapseButton"));
            yield return null;
            Assert.That(panel.IsCollapsed, Is.True);
            Click((Button)Field(panel, "expandButton"));
            yield return Await(() => !panel.IsCollapsed && input.InputEnabled,
                "selection panel expands and restores Tutorial input");
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision));
        }

        private IEnumerator Wrong(Action action)
        {
            long revision = host.LastSnapshot.Revision;
            int feedbackCount = 0;
            string feedback = null;
            void CaptureFeedback(string message) { feedbackCount++; feedback = message; }
            host.FeedbackRequested += CaptureFeedback;
            try
            {
                action();
                yield return null;
                Assert.That(feedbackCount, Is.EqualTo(1), "wrong input must publish fresh feedback exactly once");
                Assert.That(feedback, Is.EqualTo("Follow the highlighted step."));
                Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision), "wrong input must not mutate revision");
                Assert.That(Label("feedback").text, Is.EqualTo("Follow the highlighted step."));
                Assert.That(host.CurrentView.ShowRecovery, Is.False, "gate denial is not a processor rejection");
            }
            finally
            {
                host.FeedbackRequested -= CaptureFeedback;
            }
        }

        private IEnumerator Await(Func<bool> ready, string description)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!ready() && Time.realtimeSinceStartup < deadline) { Observe(); yield return null; }
            Assert.That(ready(), Is.True, description);
            Observe();
        }

        private void Observe()
        {
            if (host == null || overlay == null || presenter == null || input == null) return;
            AssertCoach();
            if (host.CurrentView.InputBlocked && !host.CurrentView.ShowContinue)
            {
                sawSystemLock = true;
                Assert.That(input.InputEnabled, Is.False, "system/terminal player input lock");
            }
            if (((UACombatAnimationController)Field(presenter, "combatAnimation"))?.IsPlaying == true)
            {
                sawAnimationLock = true;
                Assert.That(presenter.AllowsTutorialInteraction, Is.False, "running animation must block tutorial commands");
                Assert.That(input.InputEnabled, Is.False, "animation player input lock");
            }
            AssertNoMatchResult();
        }

        private void AssertCoach()
        {
            var view = host.CurrentView;
            seenLessons.Add(view.LessonNumber);
            Assert.That(Label("progress").text, Is.EqualTo(view.CardAnatomyPart >= 0
                ? $"Card basics {view.CardAnatomyPart + 1} / 5" : $"Tutorial {view.LessonNumber} / 8"));
            bool waitingForCompletion = view.ShowSummary && !(bool)Field(overlay, "presentationReady");
            Assert.That(Label("title").text, Is.EqualTo(waitingForCompletion ? "Block and BP" : view.Title));
            if (view.Title == "Tutorial cannot continue." || overlay.IsPaused) return;
            if (!view.ShowSummary) Assert.That(view.Title, Is.EqualTo(view.CardAnatomyPart >= 0
                ? "Read a Card" : Titles[view.LessonNumber - 1]));
            bool ready = (bool)Field(overlay, "presentationReady");
            string body = !ready && view.ShowSummary
                ? "Resolving the final battle result… The 2000 BP attacker wins, and your 1000 BP blocker is sidelined."
                : !ready && (!view.InputBlocked || view.ShowContinue) ? "Resolving the current action…" : view.Body;
            Label("body").ForceMeshUpdate();
            Assert.That(Label("body").GetParsedText(), Is.EqualTo(body));
        }

        private void BindBattle()
        {
            owner = UnityEngine.Object.FindFirstObjectByType(Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true)) as Component;
            Assert.That(owner, Is.Not.Null);
            host = (UATutorialMatchHost)owner.GetType().GetProperty("Host").GetValue(owner);
            Assert.That(host, Is.Not.Null);
            overlay = UnityEngine.Object.FindFirstObjectByType<UATutorialOverlayUI>();
            presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            input = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            Assert.That(input.CurrentSnapshot, Is.SameAs(host.LastSnapshot));
        }

        private void ConfigureTriggerArtFixture()
        {
            // This scene test bypasses Download Bootstrap and its catalog. Supply distinct
            // artwork through the real binder/provider pipeline to verify source/result identity.
            var sprites = new Dictionary<string, Sprite>();
            foreach (string definition in new[] { UATutorialDeckOrder.Eva084, UATutorialDeckOrder.Eva074 })
            {
                var texture = new Texture2D(2, 2);
                texture.SetPixels(Enumerable.Repeat(definition == UATutorialDeckOrder.Eva084 ? Color.yellow : Color.cyan, 4).ToArray());
                texture.Apply();
                Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
                sprite.name = definition;
                triggerArtObjects.Add(texture);
                triggerArtObjects.Add(sprite);
                sprites.Add("images/" + definition.Replace('/', '_'), sprite);
            }
            triggerArtProvider = new CardSpriteProvider(new TutorialArtLoader(sprites));
            foreach (string field in new[] { "triggerSourceImage", "drawnCardImage", "anatomyCardImage" })
            {
                CardArtBinder binder = ((Image)Field(overlay, field)).GetComponent<CardArtBinder>();
                typeof(CardArtBinder).GetField("provider", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(binder, triggerArtProvider);
            }
            typeof(UATutorialOverlayUI).GetField("boundAnatomyCard", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(overlay, null);
        }

        private sealed class TutorialArtLoader : IAddressableSpriteLoader
        {
            private readonly IReadOnlyDictionary<string, Sprite> sprites;
            public TutorialArtLoader(IReadOnlyDictionary<string, Sprite> sprites) => this.sprites = sprites;
            public Task<SpriteHandle> LoadAsync(string address) => Task.FromResult(new SpriteHandle(sprites[address]));
            public void Release(SpriteHandle handle) { }
        }

        private PlayerStateSnapshot Local => host.LastSnapshot.Players.Single(player => player.Id == new PlayerId(0));
        private TMP_Text Label(string name) => (TMP_Text)Field(overlay, name);
        private RectTransform Card(string id)
        {
            Assert.That(presenter.TryGetCardRect("instance:" + id, out RectTransform rect), Is.True);
            return rect;
        }
        private void ClickCard(string id)
        {
            RectTransform rect = Card(id);
            AssertReachable(rect);
            ExecuteEvents.Execute(rect.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }
        private void Click(Button button)
        {
            Assert.That(button.gameObject.activeInHierarchy && button.IsInteractable(), Is.True, button.name);
            AssertReachable((RectTransform)button.transform);
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                ExecuteEvents.pointerClickHandler);
        }
        private static Button ActiveButton(string name, string ancestor = null) => UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Single(button => (button.name == name || button.GetComponentInChildren<TMP_Text>()?.text == name) &&
                (ancestor == null || HasAncestor(button.transform, ancestor)));
        private static bool HasAncestor(Transform item, string name)
        {
            for (; item != null; item = item.parent) if (item.name == name) return true;
            return false;
        }
        private void AssertReachable(RectTransform rect)
        {
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), "raycast " + rect.name);
            Assert.That(hits[0].gameObject.transform == rect || hits[0].gameObject.transform.IsChildOf(rect), Is.True,
                $"{rect.name} is obstructed by {hits[0].gameObject.name}; graphic depth={rect.GetComponent<Graphic>()?.depth}; real player cannot reach intended target");
            AssertNonTargetBlocked(rect);
        }
        private void AssertNonTargetBlocked(RectTransform intended)
        {
            RectTransform focus = (RectTransform)Field(overlay, "target");
            RectTransform secondFocus = (RectTransform)Field(overlay, "secondaryTarget");
            long revision = host.LastSnapshot.Revision;
            bool sampled = false;
            var candidates = new List<RectTransform>();
            foreach (CardSnapshot card in Local.Hand.Cards.Reverse())
            {
                if (card.InstanceId == host.CurrentView.TargetInstanceId ||
                    !presenter.TryGetCardRect("instance:" + card.InstanceId, out RectTransform rect)) continue;
                candidates.Add(rect);
            }
            // The Hand tour highlights every hand card, so sample another Battle control too.
            var resolver = UnityEngine.Object.FindFirstObjectByType<UATutorialTargetResolver>();
            candidates.Add((RectTransform)Field(resolver, "nextPhaseButton"));
            foreach (string field in new[] { "localLife", "actionPoints", "frontLine", "energyLine" })
                candidates.Add((RectTransform)Field(resolver, field));
            foreach (RectTransform rect in candidates)
            {
                if (!rect.gameObject.activeInHierarchy) continue;
                Vector2 position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
                if (RectTransformUtility.RectangleContainsScreenPoint(intended, position) ||
                    (focus != null && RectTransformUtility.RectangleContainsScreenPoint(focus, position)) ||
                    (secondFocus != null && RectTransformUtility.RectangleContainsScreenPoint(secondFocus, position))) continue;
                sampled = true;
                var pointer = new PointerEventData(EventSystem.current) { position = position, button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Assert.That(hits.Count, Is.GreaterThan(0), "non-target Battle raycast");
                GameObject top = hits[0].gameObject;
                Assert.That(top.transform == rect || top.transform.IsChildOf(rect), Is.False,
                    "non-target Battle card must be covered by the tutorial or modal");
                Assert.That(top.GetComponentInParent<UAPresentedCardIntentRelay>(), Is.Null,
                    "a non-target Battle card must not receive the UI pointer");
                if (top.GetComponentInParent<UATutorialSpotlight>() != null)
                {
                    ExecuteEvents.ExecuteHierarchy(top, pointer, ExecuteEvents.pointerClickHandler);
                    Assert.That(Label("feedback").text, Is.EqualTo("Follow the highlighted step."));
                }
                break;
            }
            Assert.That(sampled, Is.True, "a visible non-target Battle control outside the entire highlight is required");
            Assert.That(host.LastSnapshot.Revision, Is.EqualTo(revision), "blocked non-target UI must not issue a legal command");
        }
        private string[] OverlayButtons() => overlay.GetComponentsInChildren<Button>()
            .Where(button => button.GetComponentInChildren<TMP_Text>() != null && button.IsInteractable())
            .Select(button => button.GetComponentInChildren<TMP_Text>().text).ToArray();
        private static object Field(object target, string name) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        private void InjectRejectedCommand(PlayerId actor, bool system) => typeof(UATutorialMatchHost)
            .GetMethod("Submit", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(host,
                new object[] { actor, new PlayCharacterCommand("missing-instance", CardZone.EnergyLine), system });
        private static void AssertNoMatchResult()
        {
            Assert.That(UnityEngine.Object.FindObjectsByType<UAMatchResultDialog>(FindObjectsSortMode.None)
                .Any(dialog => dialog.IsShowing), Is.False, "tutorial must not show Match Result popup");
        }
    }
}
