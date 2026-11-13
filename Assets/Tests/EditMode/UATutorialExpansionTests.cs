using System;
using System.Linq;
using System.Collections.Generic;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class UATutorialExpansionTests
    {
        [Test]
        public void LessonSelectionExposesCatalogAndDeterministicScenarioFactory()
        {
            var assembly = typeof(UATutorialDirector).Assembly;
            Type lessons = assembly.GetType("FYP.UA.MatchCore.UATutorialLessons");
            Type scenario = assembly.GetType("FYP.UA.MatchCore.UATutorialScenario");
            Assert.That(lessons, Is.Not.Null, "Selectable tutorial lessons need a public catalog.");
            Assert.That(scenario, Is.Not.Null, "Each lesson needs a deterministic authoritative starting scenario.");
            Assert.That(lessons.GetProperty("All"), Is.Not.Null);
            Assert.That(scenario.GetMethod("Create"), Is.Not.Null);
            Assert.That(scenario.GetProperty("State"), Is.Not.Null);
            Assert.That(scenario.GetProperty("Director"), Is.Not.Null);
        }

        [Test]
        public void CatalogContainsTheFullCourseEightBasicsAndTwoAdvancedLessons()
        {
            Assert.That(UATutorialLessons.All.Count, Is.EqualTo(11));
            Assert.That(UATutorialLessons.All.Select(info => info.Lesson).Distinct().Count(), Is.EqualTo(11));
            foreach (var info in UATutorialLessons.All)
            {
                Assert.That(UATutorialLessons.Get(info.Lesson), Is.SameAs(info));
                Assert.That(info.Title, Is.Not.Empty);
                Assert.That(info.Description, Is.Not.Empty);
            }
        }

        [Test]
        public void EveryLessonHasAStableStartingPointAndPreservesAllCardInstances()
        {
            foreach (var info in UATutorialLessons.All)
            {
                var scenario = Create(info.Lesson);
                var repeat = Create(info.Lesson);
                Assert.That(scenario.Director.CurrentStep, Is.EqualTo(repeat.Director.CurrentStep), info.Title);
                Assert.That(scenario.State.Revision, Is.EqualTo(repeat.State.Revision), info.Title);
                Assert.That(scenario.State.Outcome, Is.EqualTo(MatchOutcome.InProgress), info.Title);
                foreach (var player in scenario.State.Players)
                {
                    var cards = AllCards(player).SelectMany(card => card.RaidStack).ToArray();
                    Assert.That(cards.Length, Is.EqualTo(50), info.Title);
                    Assert.That(cards.Select(card => card.InstanceId).Distinct().Count(), Is.EqualTo(50), info.Title);
                }
            }
        }

        [TestCase(UATutorialLesson.CardBasics, UATutorialStep.CardAnatomy)]
        [TestCase(UATutorialLesson.TurnPhases, UATutorialStep.PhaseOrder)]
        [TestCase(UATutorialLesson.ApAndEnergy, UATutorialStep.PlayFirstEnergy)]
        [TestCase(UATutorialLesson.OpponentTurn, UATutorialStep.OpponentFirstTurn)]
        [TestCase(UATutorialLesson.Movement, UATutorialStep.MoveToFront)]
        [TestCase(UATutorialLesson.MainAndAttack, UATutorialStep.PlaySecondEnergy)]
        [TestCase(UATutorialLesson.Trigger, UATutorialStep.OpponentDirectAttack)]
        [TestCase(UATutorialLesson.BlockAndBP, UATutorialStep.OpponentBlockAttack)]
        public void StandaloneLessonStartsAtItsOwnObjective(UATutorialLesson lesson, UATutorialStep step)
        {
            var scenario = Create(lesson);
            Assert.That(scenario.Director.CurrentStep, Is.EqualTo(step));
            Assert.That(scenario.Director.View.LessonCount, Is.EqualTo(1));
        }

        [Test]
        public void ApLessonCompletesOnlyAfterAnAcceptedEnergyPlay()
        {
            var scenario = Create(UATutorialLesson.ApAndEnergy);
            Assert.That(scenario.Director.TryContinue(Snapshot(scenario)), Is.False);
            Apply(scenario, 0, new AdvancePhaseCommand());
            var card = scenario.State.Player(0).Hand.First(item => item.Definition.CardId == UATutorialDeckOrder.Eva069);
            Apply(scenario, 0, new PlayCharacterCommand(card.TopInstanceId, CardZone.EnergyLine));
            Assert.That(scenario.Director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RaidCompletesOnlyAfterRealStackAndPositionChoice(bool move)
        {
            var scenario = Create(UATutorialLesson.Raid);
            Assert.That(scenario.Director.TryContinue(Snapshot(scenario)), Is.False);
            var local = scenario.State.Player(0);
            string raid = local.Hand.First(card => card.Definition.CardId == UATutorialDeckOrder.Eva080).TopInstanceId;
            string basis = local.EnergyLine.First(card => card.Definition.CardId == UATutorialDeckOrder.Eva069).TopInstanceId;
            Apply(scenario, 0, new RaidCommand(raid, basis));
            Assert.That(scenario.Director.CurrentStep, Is.EqualTo(UATutorialStep.RaidPractice));
            var session = Snapshot(scenario).PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("system.raid.position"));
            Apply(scenario, 0, new ChooseOptionCommand(session.Id, session.Candidates[move ? 1 : 0].Token));
            Assert.That(scenario.Director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
            var stack = local.FrontLine.Concat(local.EnergyLine).Single(card => card.TopInstanceId == raid);
            Assert.That(stack.RaidStack.Count, Is.EqualTo(2));
            Assert.That(stack.RaidAbilitiesEnabled, Is.True);
        }

        [Test]
        public void ChallengeAllowsAlternativesAndCompletesOnlyAfterAuthoritativeVictory()
        {
            var scenario = Create(UATutorialLesson.Challenge);
            Assert.That(scenario.Director.View.AllowFreeInteraction, Is.True);
            Assert.That(scenario.Director.EvaluatePlayerCommand(new SelectPhaseCommand(UAPhase.End), Snapshot(scenario)).Allowed, Is.True);
            Assert.That(scenario.Director.TryContinue(Snapshot(scenario)), Is.False);
            Apply(scenario, 0, new SelectPhaseCommand(UAPhase.Attack));
            var attackers = scenario.State.Player(0).FrontLine.Select(card => card.TopInstanceId).ToArray();
            var opponent = new UATutorialOpponent();
            foreach (string attacker in attackers)
            {
                Apply(scenario, 0, new DeclareAttackCommand(attacker));
                if (scenario.State.PendingEffectSession != null)
                {
                    var selection = Snapshot(scenario).PendingEffectSession;
                    Apply(scenario, 0, new SelectLifeCardsCommand(selection.Id, new[] { selection.Candidates[0].Token }));
                }
                for (int i = 0; i < 30; i++)
                {
                    var command = opponent.NextCommand(scenario.State, scenario.Director.CurrentStep);
                    if (command == null) break;
                    Apply(scenario, 1, command);
                }
                if (scenario.State.Outcome != MatchOutcome.InProgress) break;
                Assert.That(scenario.Director.CurrentStep, Is.EqualTo(UATutorialStep.FreeChallenge));
            }
            Assert.That(scenario.State.WinnerPlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(scenario.Director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
        }


        [Test]
        public void ChallengeWaitsForOpponentLifeChoicesWithoutExposingTheirPrivateSession()
        {
            var scenario = Create(UATutorialLesson.Challenge);
            Apply(scenario, 0, new SelectPhaseCommand(UAPhase.Attack));
            string attacker = scenario.State.Player(0).FrontLine[0].TopInstanceId;
            Apply(scenario, 0, new DeclareAttackCommand(attacker));
            var selection = Snapshot(scenario).PendingEffectSession;
            Apply(scenario, 0, new SelectLifeCardsCommand(selection.Id, new[] { selection.Candidates[0].Token }));
            Apply(scenario, 1, new PassBlockCommand());
            PlayerSnapshot snapshot = Snapshot(scenario);
            Assert.That(snapshot.PendingTriggerCheck.DamagedPlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(snapshot.PendingEffectSession, Is.Null, "Opponent choices remain private.");
            Assert.That(scenario.Director.View.InputBlocked, Is.True, "The host must continue the opponent's hidden Life-card choices.");
        }

        [Test]
        public void ChallengeLossOffersRetryWithoutCompletion()
        {
            var scenario = Create(UATutorialLesson.Challenge);
            var opponent = new UATutorialOpponent();
            for (int i = 0; i < 250 && scenario.State.Outcome == MatchOutcome.InProgress; i++)
            {
                var state = scenario.State;
                var command = opponent.NextCommand(state, scenario.Director.CurrentStep);
                if (command != null) { Assert.That(scenario.Director.View.InputBlocked, Is.True); Apply(scenario, 1, command); continue; }
                var session = Snapshot(scenario).PendingEffectSession;
                if (session != null)
                {
                    Assert.That(session.Owner, Is.EqualTo(new PlayerId(0)));
                    Assert.That(scenario.Director.View.InputBlocked, Is.False);
                    var tokens = session.Candidates.Select(item => item.Token);
                    if (state.PendingEffectSession.Kind == EffectSessionKind.HandLimit)
                        command = new ResolveHandLimitCommand(session.Id, tokens.Take(session.MinimumSelections));
                    else if (session.IsOptional) command = new CancelOptionalChoiceCommand(session.Id);
                    else if (session.ChoiceKind == EffectChoiceKind.Option)
                        command = new ChooseOptionCommand(session.Id, tokens.First());
                    else if (session.ChoiceKind == EffectChoiceKind.OrderCards)
                        command = new OrderCardsCommand(session.Id, tokens);
                    else command = new ChooseCardsCommand(session.Id, tokens.Take(session.MinimumSelections));
                }
                else if (state.PendingDecision != null) command = new DecideExtraDrawCommand(false);
                else if (state.AttackStep == AttackStep.AwaitingBlockDecision) command = new PassBlockCommand();
                else command = new SelectPhaseCommand(UAPhase.End);
                Apply(scenario, 0, command);
            }
            Assert.That(scenario.State.WinnerPlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(scenario.Director.View.ShowRecovery, Is.True);
            Assert.That(scenario.Director.View.ShowSummary, Is.False);
        }


        [TestCase(UATutorialLesson.Raid)]
        [TestCase(UATutorialLesson.Challenge)]
        public void InternalFailureIsFatalInsteadOfAnAuthoritativeLoss(UATutorialLesson lesson)
        {
            var scenario = Create(lesson);
            scenario.Director.NotifyRejected();
            scenario.Director.NotifyRejected();
            scenario.Director.NotifyRejected();
            scenario.Director.Fail();
            Assert.That(scenario.State.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(scenario.Director.View.Title, Is.EqualTo("Tutorial cannot continue."));
            Assert.That(scenario.Director.View.ShowRecovery, Is.False);
            Assert.That(scenario.Director.View.ShowSummary, Is.False);
        }

        [TestCase(UATutorialLesson.CardBasics, 10)]
        [TestCase(UATutorialLesson.TurnPhases, 1)]
        public void InformationalLessonStopsAtItsOwnBoundary(UATutorialLesson lesson, int clicks)
        {
            var scenario = Create(lesson);
            long revision = scenario.State.Revision;
            for (int i = 0; i < clicks; i++) Assert.That(scenario.Director.TryContinue(Snapshot(scenario)), Is.True);
            Assert.That(scenario.Director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
            Assert.That(scenario.State.Revision, Is.EqualTo(revision));
        }

        private static UATutorialScenario Create(UATutorialLesson lesson) =>
            UATutorialScenario.Create("expansion-" + lesson, EvaRedFixture.CreateDeck(), lesson);
        private static PlayerSnapshot Snapshot(UATutorialScenario scenario) =>
            PlayerSnapshotBuilder.Build(scenario.State, new PlayerId(0));
        private static IEnumerable<CardState> AllCards(PlayerMatchState player) =>
            player.Deck.Concat(player.Hand).Concat(player.Life).Concat(player.RevealedLife)
                .Concat(player.FrontLine).Concat(player.EnergyLine).Concat(player.Outside).Concat(player.Removed);
        private static void Apply(UATutorialScenario scenario, int seat, MatchCommand command)
        {
            if (seat == 0) Assert.That(scenario.Director.EvaluatePlayerCommand(command, Snapshot(scenario)).Allowed, Is.True);
            var state = scenario.State;
            var result = new MatchCommandProcessor().Process(state, new PlayerId(seat),
                new MatchCommandEnvelope(state.MatchId, "expansion-" + state.Revision, state.Revision, command));
            Assert.That(result.Accepted, Is.True, command.CommandType + ": " + result.Reason);
            scenario.Director.ObserveAcceptedSnapshot(Snapshot(scenario));
        }
    }
}

