using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.Networking.Tests
{
    public sealed class UATutorialMatchHostTests
    {
        [Test]
        public void ConstructionConfiguresSeatZeroAndTheCommandSink()
        {
            var fixture = new Fixture();
            Assert.That(fixture.View.LocalPlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(fixture.Sink, Is.Not.Null);
            Assert.That(fixture.Host.LastSnapshot.Players.Single(player => player.Id == new PlayerId(0)).Hand.Cards[0].DefinitionId, Is.Not.Empty);
            Assert.That(fixture.View.InteractionEnabled, Is.False);
        }

        [Test]
        public void ConstructionExposesTheOpeningLessonWithoutACommand()
        {
            var fixture = new Fixture();
            long revision = fixture.State.Revision;
            var property = typeof(UATutorialMatchHost).GetProperty("CurrentView");
            Assert.That(property, Is.Not.Null, "The owner must be able to render the initial view after subscribing.");
            Assert.That(property.CanWrite, Is.False);
            var view = (UATutorialViewState)property.GetValue(fixture.Host);
            Assert.That(view.Title, Is.EqualTo("Read a Card"));
            Assert.That(view.LessonNumber, Is.EqualTo(1));
            Assert.That(view.ShowContinue, Is.True);
            Assert.That(view.InputBlocked, Is.True);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
        }

        [Test]
        public void ProductionConstructionDisablesSceneAuthorityAndBindsAdapters()
        {
            var root = new GameObject("tutorial-host-adapters");
            try
            {
                var input = root.AddComponent<UAInputCommandAdapter>();
                var effects = root.AddComponent<UAEffectSessionPresenter>();
                var presenter = root.AddComponent<UABattlePresenter>();
                var sceneHost = root.AddComponent<UAInMemoryMatchHost>();
                using var host = new UATutorialMatchHost(CreateStartedState(), presenter,
                    input, effects, sceneHost);
                Assert.That(sceneHost.enabled, Is.False);
                Assert.That(input.LocalPlayer, Is.EqualTo(new PlayerId(0)));
                Assert.That(input.CurrentSnapshot, Is.SameAs(host.LastSnapshot));
                host.SetPaused(true);
                Assert.That(input.InputEnabled, Is.False);
                Assert.That(effects.InteractionEnabled, Is.False);
                host.SetPaused(false);
                for (int i = 0; i < 11; i++) host.ContinueLesson();
                Assert.That(input.InputEnabled, Is.True);
                Assert.That(effects.InteractionEnabled, Is.True);
                input.RequestAdvancePhase();
                Assert.That(host.LastSnapshot.Phase, Is.EqualTo(UAPhase.Main));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void DeniedCommandRaisesFeedbackWithoutChangingRevision()
        {
            var fixture = new Fixture();
            long revision = fixture.State.Revision;
            string feedback = null;
            fixture.Host.FeedbackRequested += value => feedback = value;
            fixture.Host.SubmitPlayer(new AdvancePhaseCommand());
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            Assert.That(feedback, Is.Not.Empty);
            Assert.That(fixture.Diagnostics, Is.Empty);
        }

        [Test]
        public void AcceptedCommandPublishesEventsBeforeItsNewSnapshot()
        {
            var fixture = new Fixture();
            fixture.Begin();
            fixture.View.Calls.Clear();
            long revision = fixture.State.Revision;
            fixture.Sink(new AdvancePhaseCommand());
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
            Assert.That(fixture.View.Calls.Take(2), Is.EqualTo(new[] { "events", "snapshot" }));
            Assert.That(fixture.View.Events, Is.Not.Empty);
            Assert.That(fixture.View.Snapshot, Is.SameAs(fixture.Host.LastSnapshot));
            Assert.That(fixture.Host.LastSnapshot.Revision, Is.EqualTo(fixture.State.Revision));
        }

        [Test]
        public void OpponentWaitsForPresentationAndSubmitsOnlyOneCommandPerTick()
        {
            var fixture = new Fixture();
            fixture.EndFirstTurn();
            long revision = fixture.State.Revision;
            fixture.Host.Tick(false);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            fixture.View.AllowsInteraction = false;
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            fixture.View.AllowsInteraction = true;
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
        }

        [Test]
        public void ThirdProcessorRejectionRequestsRecoveryAndRetryNeverRewinds()
        {
            var fixture = new Fixture();
            fixture.Begin();
            fixture.Host.SubmitPlayer(new AdvancePhaseCommand());
            fixture.State.Player(0).AvailableActionPoints = 0;
            long revision = fixture.State.Revision;
            int rejections = 0;
            fixture.Host.CommandRejected += _ => rejections++;
            var command = new PlayCharacterCommand(fixture.Hand(UATutorialDeckOrder.Eva069), CardZone.EnergyLine);
            fixture.Host.SubmitPlayer(command);
            fixture.Host.SubmitPlayer(command);
            fixture.Host.SubmitPlayer(command);
            Assert.That(rejections, Is.EqualTo(3));
            Assert.That(fixture.Diagnostics, Is.Empty, "ordinary player rejections recover without fatal diagnostics");
            Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
            Assert.That(fixture.LastView.ShowRecovery, Is.True);
            Assert.That(fixture.View.Recovery, Is.True);
            Assert.That(fixture.View.InteractionEnabled, Is.False);
            fixture.Host.RetryCurrentStep();
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            Assert.That(fixture.LastView.ShowRecovery, Is.False);
            Assert.That(fixture.View.Recovery, Is.True);
            Assert.That(fixture.View.InteractionEnabled, Is.True);
        }

        [Test]
        public void SystemFailureLogsStepRevisionCommandAndReasonExactlyOnce()
        {
            var fixture = new Fixture();
            fixture.EndFirstTurn();
            fixture.RunUntil(() => fixture.State.Phase == UAPhase.Main);
            fixture.State.Player(1).AvailableActionPoints = 0;
            long revision = fixture.Host.LastSnapshot.Revision;
            fixture.Host.Tick(true);
            Assert.That(fixture.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(fixture.Diagnostics[0], Does.Contain("step=OpponentFirstTurn")
                .And.Contain("revision=" + revision).And.Contain("commandType=PlayCharacter")
                .And.Contain("reason="));
            fixture.Host.Tick(true);
            fixture.Host.RetryCurrentStep();
            fixture.Host.Tick(true);
            Assert.That(fixture.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(fixture.Host.CurrentView.Title, Is.EqualTo("Tutorial cannot continue."));
        }

        [Test]
        public void OpponentPlanningExceptionLogsBeforeFatalWithoutPlayerDetails()
        {
            var fixture = new Fixture();
            fixture.EndFirstTurn();
            fixture.RunUntil(() => fixture.State.Phase == UAPhase.Main);
            // An accepted off-script play removes 074 from Hand without editing MatchState.
            string character = fixture.State.Player(1).Hand.First(card => card.DefinitionId == UATutorialDeckOrder.Eva074).TopInstanceId;
            CommandResult result = new MatchCommandProcessor().Process(fixture.State, new PlayerId(1),
                new MatchCommandEnvelope(fixture.State.MatchId, "diagnostic-off-script", fixture.State.Revision,
                    new PlayCharacterCommand(character, CardZone.EnergyLine)));
            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            fixture.Host.RetryCurrentStep();
            fixture.RunUntil(() => fixture.State.PendingEffectSession == null);
            fixture.Host.Tick(true);
            Assert.That(fixture.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(fixture.Diagnostics[0], Does.Contain("step=OpponentFirstTurn")
                .And.Contain("revision=").And.Contain("commandType=None")
                .And.Contain("InvalidOperationException"));
            Assert.That(fixture.Host.CurrentView.Title, Is.EqualTo("Tutorial cannot continue."));
            Assert.That(fixture.Host.CurrentView.Feedback, Is.Empty);
            fixture.Host.Tick(true);
            Assert.That(fixture.Diagnostics, Has.Count.EqualTo(1));
        }

        [Test]
        public void SystemRejectionFailsTheLessonAndStopsAutomation()
        {
            var fixture = new Fixture();
            fixture.EndFirstTurn();
            fixture.RunUntil(() => fixture.State.Phase == UAPhase.Main);
            fixture.State.Player(1).AvailableActionPoints = 0;
            int rejections = 0;
            fixture.Host.CommandRejected += _ => rejections++;
            long revision = fixture.State.Revision;
            fixture.Host.Tick(true);
            Assert.That(rejections, Is.EqualTo(1));
            Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.Failed));
            Assert.That(fixture.LastView.InputBlocked, Is.True);
            Assert.That(fixture.View.Recovery, Is.True);
            fixture.Host.Tick(true);
            fixture.Host.RetryCurrentStep();
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
        }

        [Test]
        public void PausingBlocksPlayerOpponentAndContinueUntilResumed()
        {
            var fixture = new Fixture();
            fixture.Host.SetPaused(true);
            fixture.Host.ContinueLesson();
            Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.CardAnatomy));
            fixture.Host.SetPaused(false);
            fixture.Begin();
            long revision = fixture.State.Revision;
            fixture.Host.SetPaused(true);
            fixture.Host.SubmitPlayer(new AdvancePhaseCommand());
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            fixture.Host.SetPaused(false);
            fixture.Host.SubmitPlayer(new AdvancePhaseCommand());
            fixture.PlayFirstEnergyAndEnd();
            fixture.Host.SetPaused(true);
            revision = fixture.State.Revision;
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            fixture.Host.SetPaused(false);
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
        }

        [Test]
        public void TickRestoresPlayerInteractionAfterPresentationBecomesReady()
        {
            var fixture = new Fixture();
            fixture.View.AllowsInteraction = false;
            fixture.Begin();
            Assert.That(fixture.View.InteractionEnabled, Is.False);
            fixture.View.AllowsInteraction = true;
            long revision = fixture.State.Revision;
            fixture.Host.Tick(true);
            Assert.That(fixture.View.InteractionEnabled, Is.True);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
        }

        [Test]
        public void TickReassertsPauseWhenPresentationRestoresInteraction()
        {
            var fixture = new Fixture();
            fixture.Begin();
            fixture.Host.SetPaused(true);
            fixture.View.SetInteractionEnabled(true);
            fixture.Host.Tick(true);
            Assert.That(fixture.View.InteractionEnabled, Is.False);
        }

        [Test]
        public void PlayerTriggerAndOpponentCompleteTheRealSessionFlow()
        {
            var fixture = new Fixture();
            fixture.EndFirstTurn();
            fixture.RunUntil(() => fixture.Director.CurrentStep == UATutorialStep.MoveToFront);
            Assert.That(fixture.State.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
            long revision = fixture.State.Revision;
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
            Assert.That(fixture.State.PendingDecision, Is.Null);
            string first = fixture.State.Player(0).EnergyLine.Single().TopInstanceId;
            fixture.Host.SubmitPlayer(new MoveCardsCommand(new[] { new MoveSelection(first, CardZone.FrontLine) }));
            fixture.Host.SubmitPlayer(new AdvancePhaseCommand());
            fixture.Host.SubmitPlayer(new PlayCharacterCommand(fixture.Hand(UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            fixture.Host.SubmitPlayer(new AdvancePhaseCommand());
            fixture.Host.SubmitPlayer(new DeclareAttackCommand(first));
            Assert.That(fixture.State.AttackStep, Is.EqualTo(AttackStep.SelectingInitialLife));
            EffectSessionSnapshot session = fixture.Host.LastSnapshot.PendingEffectSession;
            fixture.Host.SubmitPlayer(new SelectLifeCardsCommand(session.Id, new[] { session.Candidates[0].Token }));
            fixture.RunUntil(() => fixture.State.Player(1).Life.Count == 6 &&
                fixture.State.PendingTriggerCheck == null && fixture.State.PendingEffectSession == null);
            fixture.Host.SubmitPlayer(new SelectPhaseCommand(UAPhase.End));
            fixture.RunUntil(() => fixture.State.AttackStep == AttackStep.AwaitingBlockDecision);
            fixture.Host.SubmitPlayer(new PassBlockCommand());
            Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.ObserveDrawTrigger));
            Assert.That(fixture.Host.LastSnapshot.PendingEffectSession.Owner, Is.EqualTo(new PlayerId(0)));
            fixture.Host.SetPaused(true);
            revision = fixture.State.Revision;
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            fixture.Host.SetPaused(false);
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            session = fixture.Host.LastSnapshot.PendingEffectSession;
            fixture.Host.SubmitPlayer(new ChooseCardsCommand(session.Id, new[] { session.Candidates.Single().Token }));
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
            Assert.That(fixture.State.PendingEffectSession.RuleId, Is.EqualTo("system.life-trigger.confirm-activation"));
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
            session = fixture.Host.LastSnapshot.PendingEffectSession;
            fixture.Host.SubmitPlayer(new ChooseOptionCommand(session.Id, session.Candidates.Single().Token));
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 2));
            Assert.That(fixture.State.Player(0).Hand.Count(card => card.Definition.CardId == UATutorialDeckOrder.Eva074), Is.EqualTo(2));
            Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.DrawTriggerResult));
            fixture.Host.ContinueLesson();
            fixture.RunUntil(() => fixture.State.AttackStep == AttackStep.AwaitingBlockDecision);
            fixture.Host.SubmitPlayer(new BeginBlockSelectionCommand());
            fixture.Host.SubmitPlayer(new DeclareBlockCommand(first));
            Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
            Assert.That(fixture.LastView.ShowSummary, Is.True);
            revision = fixture.State.Revision;
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
        }

        [Test]
        public void DisposedHostStopsPlayerAndSystemActions()
        {
            var fixture = new Fixture();
            fixture.Begin();
            long revision = fixture.State.Revision;
            fixture.Host.Dispose();
            fixture.Sink(new AdvancePhaseCommand());
            fixture.Host.Tick(true);
            fixture.Host.ContinueLesson();
            fixture.Host.RetryCurrentStep();
            fixture.Host.SetPaused(false);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            Assert.That(fixture.View.InteractionEnabled, Is.False);
        }

        [Test]
        public void DeniedBlockSelectionClearsAdapterIntentSoNoBlockRemainsUsable()
        {
            var root = new GameObject("tutorial-no-block-adapter");
            try
            {
                var input = root.AddComponent<UAInputCommandAdapter>();
                var fixture = new Fixture(input);
                fixture.ReachOpponentDirectAttack();
                Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.OpponentDirectAttack));
                fixture.Director.NotifyRejected();
                fixture.Director.NotifyRejected();
                var feedback = new List<string>();
                var adapterFeedback = new List<string>();
                int processorRejections = 0;
                fixture.Host.FeedbackRequested += feedback.Add;
                fixture.Host.CommandRejected += _ => processorRejections++;
                input.IntentRejected += adapterFeedback.Add;
                long revision = fixture.State.Revision;

                input.RequestBeginBlockSelection();

                Assert.That(feedback, Is.EqualTo(new[] { "Follow the highlighted step." }));
                Assert.That(adapterFeedback, Is.Empty, "Gate feedback must not also raise a generic rejection message.");
                Assert.That(processorRejections, Is.Zero);
                Assert.That(fixture.State.Revision, Is.EqualTo(revision));
                Assert.That(fixture.Director.View.ShowRecovery, Is.False, "Gate denial must not increment the rejection streak.");
                Assert.That(input.AttackIntentPending, Is.False);
                input.RequestPassBlock();
                Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
                Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.ObserveDrawTrigger));
                Assert.That(input.AttackIntentPending, Is.False);
                fixture.Host.Dispose();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void DeniedNoBlockClearsAdapterIntentSoRequiredBlockRemainsUsable()
        {
            var root = new GameObject("tutorial-required-block-adapter");
            try
            {
                var input = root.AddComponent<UAInputCommandAdapter>();
                var fixture = new Fixture(input);
                fixture.ReachOpponentDirectAttack();
                input.RequestPassBlock();
                fixture.ResolvePlayerDrawTrigger();
                fixture.RunUntil(() => fixture.Director.CurrentStep == UATutorialStep.OpponentBlockAttack &&
                    fixture.State.AttackStep == AttackStep.AwaitingBlockDecision);
                fixture.Director.NotifyRejected();
                fixture.Director.NotifyRejected();
                var feedback = new List<string>();
                var adapterFeedback = new List<string>();
                int processorRejections = 0;
                fixture.Host.FeedbackRequested += feedback.Add;
                fixture.Host.CommandRejected += _ => processorRejections++;
                input.IntentRejected += adapterFeedback.Add;
                long revision = fixture.State.Revision;

                input.RequestPassBlock();

                Assert.That(feedback, Is.EqualTo(new[] { "Follow the highlighted step." }));
                Assert.That(adapterFeedback, Is.Empty);
                Assert.That(processorRejections, Is.Zero);
                Assert.That(fixture.State.Revision, Is.EqualTo(revision));
                Assert.That(fixture.Director.View.ShowRecovery, Is.False);
                Assert.That(input.AttackIntentPending, Is.False);
                input.RequestBeginBlockSelection();
                Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
                Assert.That(fixture.State.AttackStep, Is.EqualTo(AttackStep.SelectingBlocker));
                Assert.That(input.AttackIntentPending, Is.False);
                input.RequestBlock(fixture.State.Player(0).FrontLine.Single().TopInstanceId);
                Assert.That(fixture.State.Revision, Is.EqualTo(revision + 2));
                Assert.That(fixture.Director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
                Assert.That(input.AttackIntentPending, Is.False);
                fixture.Host.Dispose();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void DrawTriggerWaitsForBothPlayerConfirmationsAndResultContinue()
        {
            var fixture = new Fixture();
            fixture.ReachOpponentDirectAttack();
            fixture.Host.SubmitPlayer(new PassBlockCommand());
            long revision = fixture.State.Revision;
            var session = fixture.Host.LastSnapshot.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("system.life-card.choose"));
            fixture.Host.Tick(true);
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision), "Host must wait for the player to choose the revealed card.");
            Assert.That(fixture.Host.CurrentView.Body, Does.Contain("EVA-1-084"));
            Assert.That(fixture.Host.CurrentView.TriggerSourceDefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva084));
            Assert.That(fixture.View.InteractionEnabled, Is.True);
            fixture.Host.SubmitPlayer(new ChooseCardsCommand(session.Id, new[] { "wrong-token" }));
            fixture.Host.SubmitPlayer(new CancelOptionalChoiceCommand(session.Id));
            fixture.Host.ContinueLesson();
            Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            fixture.Host.SubmitPlayer(new ChooseCardsCommand(session.Id, new[] { session.Candidates.Single().Token }));
            session = fixture.Host.LastSnapshot.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("system.life-trigger.confirm-activation"));
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
            fixture.Host.SubmitPlayer(new CancelOptionalChoiceCommand(session.Id));
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 1));
            fixture.Host.SubmitPlayer(new ChooseOptionCommand(session.Id, session.Candidates.Single().Token));
            fixture.Host.SubmitPlayer(new ChooseOptionCommand(session.Id, session.Candidates.Single().Token));
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 2));
            Assert.That(fixture.Host.CurrentView.ShowContinue, Is.True);
            Assert.That(fixture.Host.CurrentView.Body, Does.Contain("EVA-1-074"));
            Assert.That(fixture.Host.CurrentView.DrawnDefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva074));
            Assert.That(fixture.State.Player(0).Outside.Any(card => card.Definition.CardId == UATutorialDeckOrder.Eva084), Is.True);
            Assert.That(fixture.State.Player(0).Hand.Count(card => card.Definition.CardId == UATutorialDeckOrder.Eva074), Is.EqualTo(2));
            fixture.Host.Tick(true);
            Assert.That(fixture.State.Revision, Is.EqualTo(revision + 2));
            fixture.View.AllowsInteraction = false;
            fixture.Host.ContinueLesson();
            Assert.That(fixture.Host.CurrentView.LessonNumber, Is.EqualTo(7));
            fixture.View.AllowsInteraction = true;
            fixture.Host.ContinueLesson();
            Assert.That(fixture.Host.CurrentView.LessonNumber, Is.EqualTo(8));
            fixture.Host.Dispose();
        }

        private sealed class Fixture
        {
            internal readonly MatchState State = CreateStartedState();
            internal readonly UATutorialDirector Director = new();
            internal readonly RecordingView View = new();
            internal readonly UATutorialMatchHost Host;
            internal Action<MatchCommand> Sink;
            internal UATutorialViewState LastView;
            internal readonly List<string> Diagnostics = new();

            internal Fixture(UAInputCommandAdapter input = null)
            {
                View.Input = input;
                Host = new UATutorialMatchHost(State, Director, new UATutorialOpponent(), View, sink =>
                {
                    Sink = sink;
                    input?.Configure(sink, 0);
                }, Diagnostics.Add);
                Host.ViewChanged += view => LastView = view;
            }

            internal void Begin() { for (int i = 0; i < 11; i++) Host.ContinueLesson(); }
            internal string Hand(string cardId) => State.Player(0).Hand.First(card => card.Definition.CardId == cardId).TopInstanceId;
            internal void EndFirstTurn() { Begin(); Host.SubmitPlayer(new AdvancePhaseCommand()); PlayFirstEnergyAndEnd(); }
            internal void PlayFirstEnergyAndEnd()
            {
                Host.SubmitPlayer(new PlayCharacterCommand(Hand(UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
                Host.SubmitPlayer(new SelectPhaseCommand(UAPhase.End));
            }
            internal void ReachOpponentDirectAttack()
            {
                EndFirstTurn();
                RunUntil(() => Director.CurrentStep == UATutorialStep.MoveToFront && State.PendingDecision == null);
                string first = State.Player(0).EnergyLine.Single().TopInstanceId;
                Host.SubmitPlayer(new MoveCardsCommand(new[] { new MoveSelection(first, CardZone.FrontLine) }));
                Host.SubmitPlayer(new AdvancePhaseCommand());
                Host.SubmitPlayer(new PlayCharacterCommand(Hand(UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
                Host.SubmitPlayer(new AdvancePhaseCommand());
                Host.SubmitPlayer(new DeclareAttackCommand(first));
                EffectSessionSnapshot session = Host.LastSnapshot.PendingEffectSession;
                Host.SubmitPlayer(new SelectLifeCardsCommand(session.Id, new[] { session.Candidates[0].Token }));
                RunUntil(() => State.Player(1).Life.Count == 6 && State.PendingTriggerCheck == null && State.PendingEffectSession == null);
                Host.SubmitPlayer(new SelectPhaseCommand(UAPhase.End));
                RunUntil(() => State.AttackStep == AttackStep.AwaitingBlockDecision);
            }
            internal void ResolvePlayerDrawTrigger()
            {
                EffectSessionSnapshot session = Host.LastSnapshot.PendingEffectSession;
                Host.SubmitPlayer(new ChooseCardsCommand(session.Id, new[] { session.Candidates.Single().Token }));
                session = Host.LastSnapshot.PendingEffectSession;
                Host.SubmitPlayer(new ChooseOptionCommand(session.Id, session.Candidates.Single().Token));
                Host.ContinueLesson();
            }
            internal void RunUntil(Func<bool> done)
            {
                for (int i = 0; i < 30 && !done(); i++)
                {
                    long revision = State.Revision;
                    Host.Tick(true);
                    Assert.That(State.Revision, Is.EqualTo(revision + 1), $"Tick stalled at {Director.CurrentStep}, {State.Phase}, {State.AttackStep}");
                }
                Assert.That(done(), Is.True);
            }
        }

        private sealed class RecordingView : IUATutorialBattleView
        {
            public bool AllowsInteraction { get; set; } = true;
            internal PlayerId LocalPlayer;
            internal bool InteractionEnabled;
            internal bool Recovery;
            internal PlayerSnapshot Snapshot;
            internal IReadOnlyList<MatchEvent> Events;
            internal readonly List<string> Calls = new();
            internal UAInputCommandAdapter Input;
            public void ConfigureLocalPlayer(PlayerId player) => LocalPlayer = player;
            public void ApplyEvents(IReadOnlyList<MatchEvent> events) { Calls.Add("events"); Events = events; }
            public void ApplySnapshot(PlayerSnapshot snapshot, bool recovery)
            {
                Calls.Add("snapshot"); Snapshot = snapshot; Recovery = recovery;
                Input?.ApplySnapshot(snapshot, recovery);
            }
            public void SetInteractionEnabled(bool enabled)
            {
                InteractionEnabled = enabled;
                Input?.SetInputEnabled(enabled);
            }
        }

        private static MatchState CreateStartedState()
        {
            string[] ids = { UATutorialDeckOrder.Eva069, UATutorialDeckOrder.Eva071, UATutorialDeckOrder.Eva074,
                UATutorialDeckOrder.Eva075, UATutorialDeckOrder.Eva080, UATutorialDeckOrder.Eva084,
                UATutorialDeckOrder.Eva085, UATutorialDeckOrder.Eva094, UATutorialDeckOrder.Eva100,
                UATutorialDeckOrder.Eva105, UATutorialDeckOrder.Eva070Promo, "UA44BT/EVA-1-093C",
                "UAPR/EVA-1-079UR", "UA44ST/EVA-1-102R" };
            var catalog = ids.ToDictionary(id => id, id => new CardDefinition(id, CardType.Character,
                id == UATutorialDeckOrder.Eva074 ? 2000 : 1000, 1,
                id == UATutorialDeckOrder.Eva074 ? UACardDataParser.ParseRequiredEnergy("2赤1") : EnergyRequirement.None,
                UACardDataParser.ParseGeneratedEnergy("赤1"), "-", "-",
                id == UATutorialDeckOrder.Eva084 ? TriggerKind.Draw : TriggerKind.None, string.Empty));
            var deck = new EvaRedDeckDefinition(ids.SelectMany(id => Enumerable.Repeat(id, 4)).Take(50), catalog, "tutorial-host-test");
            MatchState state = MatchSetupEngine.CreateOrdered("tutorial-host", UATutorialDeckOrder.CreatePlayerZero(deck),
                UATutorialDeckOrder.CreatePlayerOne(deck), 12012);
            var processor = new MatchCommandProcessor();
            int action = 0;
            void Submit(int seat, MatchCommand command)
            {
                CommandResult result = processor.Process(state, new PlayerId(seat),
                    new MatchCommandEnvelope(state.MatchId, $"setup-{++action}", state.Revision, command));
                Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            }
            Submit(0, new DecideMulliganCommand(false));
            Submit(1, new DecideMulliganCommand(false));
            Submit(0, new DecideExtraDrawCommand(false));
            return state;
        }
    }
}
