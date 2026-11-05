using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class UATutorialDirectorTests
    {
        [Test]
        public void CardIntroductionExplainsFivePartsBeforeTheBoardWithoutPlayingCards()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            var director = new UATutorialDirector();
            long revision = fixture.State.Revision;
            string[] parts = { "Required energy", "AP cost", "Card name", "Card effect", "Trigger" };
            foreach (string part in parts)
            {
                Assert.That(director.View.Title, Is.EqualTo("Read a Card"));
                Assert.That(director.View.Body, Does.StartWith(part));
                Assert.That(director.View.InputBlocked, Is.True);
                Assert.That(director.View.ShowContinue, Is.True);
                Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
                Assert.That(director.TryContinue(fixture.Snapshot), Is.True);
                Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            }
            Assert.That(director.View.Title, Is.EqualTo("Win the Battle"));
            Assert.That(director.View.TargetKind.ToString(), Is.EqualTo("FrontAndEnergyLines"));
        }

        [Test]
        public void EnergyInstructionChangesToEndAfterTheCardIsPlayed()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            fixture.Player(director, new PlayCharacterCommand(
                fixture.Hand(0, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            Assert.That(director.View.Body, Does.Contain("END"));
            Assert.That(director.View.Hint, Does.Contain("END"));
        }

        [Test]
        public void FailEntersBlockedFatalViewAndClearsRejectionRecovery()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            director.NotifyRejected();
            director.NotifyRejected();
            director.NotifyRejected();
            UATutorialViewState before = director.View;
            director.Fail();
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.Failed));
            Assert.That(director.View.InputBlocked, Is.True);
            Assert.That(director.View.Title, Is.EqualTo("Tutorial cannot continue."));
            Assert.That(director.View.Feedback, Is.Empty);
            Assert.That(director.View.ShowRecovery, Is.False);
            Assert.That(before.ShowRecovery, Is.True);
            Assert.That(director.TryContinue(fixture.Snapshot), Is.False);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
            director.RetryStep();
            director.ObserveAcceptedSnapshot(fixture.Snapshot);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.Failed));
        }

        [Test]
        public void FirstEnergyAllowsOnlyFirst069IntoEnergyLine()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            string target = fixture.Local.Hand.Cards.First(card =>
                card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;

            Assert.That(director.EvaluatePlayerCommand(new PlayCharacterCommand(
                target, CardZone.EnergyLine), fixture.Snapshot).Allowed, Is.True);
            Assert.That(director.EvaluatePlayerCommand(new PlayCharacterCommand(
                target, CardZone.FrontLine), fixture.Snapshot).Allowed, Is.False);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(),
                fixture.Snapshot).Allowed, Is.False);
            string second = fixture.Local.Hand.Cards.Last(card =>
                card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;
            Assert.That(director.EvaluatePlayerCommand(new PlayCharacterCommand(
                second, CardZone.EnergyLine), fixture.Snapshot).Allowed, Is.False);
        }

        [Test]
        public void RejectedCommandNeverAdvancesAndThirdRejectShowsRecovery()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            UATutorialViewState before = director.View;
            director.NotifyRejected();
            director.NotifyRejected();
            Assert.That(director.View.ShowRecovery, Is.False);
            director.NotifyRejected();

            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
            Assert.That(director.View.ShowRecovery, Is.True);
            Assert.That(director.View.Feedback, Is.EqualTo("Follow the highlighted step."));
            Assert.That(before.Feedback, Is.Empty, "Published views are immutable.");
            director.RetryStep();
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
            Assert.That(director.View.ShowRecovery, Is.False);
            Assert.That(director.View.Feedback, Is.Empty);
            director.NotifyRejected();
            Assert.That(director.View.ShowRecovery, Is.False);
        }

        [Test]
        public void AcceptedActionWithinStepBreaksTheRejectionStreak()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            fixture.State.Phase = UAPhase.Move;
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            director.NotifyRejected();
            director.NotifyRejected();
            fixture.Player(director, new AdvancePhaseCommand());
            director.NotifyRejected();
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
            Assert.That(director.View.ShowRecovery, Is.False);
        }

        [Test]
        public void ContinueToursAllFiveBoardAreasBeforePhaseOrderWithoutChangingRevision()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            var director = new UATutorialDirector(UATutorialStep.BoardOverview);
            Assert.That(director.View.Title, Is.EqualTo("Win the Battle"));
            Assert.That(director.View.ShowContinue, Is.True);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(),
                fixture.Snapshot).Allowed, Is.False);
            long revision = fixture.State.Revision;
            string[] targets = { "FrontAndEnergyLines", "EnergyLine", "LocalLife", "HandArea", "ActionPoints" };
            string[] copy = {
                "Reduce your opponent's Life to zero. Your Front Line attacks and blocks; your Energy Line provides energy.",
                "Your Energy Line provides energy. Energy is a requirement; it is not spent when you play a card.",
                "Your Life protects you. Reduce your opponent's Life to zero to win the battle.",
                "Your Hand holds the cards you can play during your Main Phase.",
                "AP pays for playing cards. Your first turn begins with 1 AP." };
            for (int i = 0; i < targets.Length; i++)
            {
                Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.BoardOverview));
                Assert.That(director.View.LessonNumber, Is.EqualTo(1));
                Assert.That(director.View.TargetKind.ToString(), Is.EqualTo(targets[i]));
                Assert.That(director.View.Body, Is.EqualTo(copy[i]));
                Assert.That(director.View.InputBlocked, Is.True);
                Assert.That(director.TryContinue(fixture.Snapshot), Is.True);
                Assert.That(fixture.State.Revision, Is.EqualTo(revision));
            }
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PhaseOrder));
            Assert.That(director.View.TargetKind, Is.EqualTo(UATutorialTargetKind.PhaseBar));
            Assert.That(director.TryContinue(fixture.Snapshot), Is.True);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
            Assert.That(director.View.TargetInstanceId, Is.EqualTo(fixture.Hand(0, UATutorialDeckOrder.Eva069)));
            Assert.That(director.TryContinue(fixture.Snapshot), Is.False);
        }

        [Test]
        public void CompleteHasAnEightItemLearningRecapInsteadOfTheBlockInstruction()
        {
            var director = new UATutorialDirector(UATutorialStep.Complete);
            Assert.That(director.View.Body.Split('\n'), Is.EqualTo(new[] {
                "1. Win the Battle: Reduce your opponent's Life to zero.",
                "2. Turn Phases: Start → Movement → Main → Attack → End (Start displays as Draw).",
                "3. AP and Energy: Spend AP; Energy Line energy remains a requirement.",
                "4. Opponent Turn: Wait while your opponent acts.",
                "5. Movement: Moving to the Front Line stops providing energy.",
                "6. Main and Attack: Play cards, then attack with an Active Front Line character.",
                "7. Trigger: Identify your revealed Life card and activate its Trigger.",
                "8. Block and BP: An attacker wins with greater or equal BP; the blocker retires." }));
        }

        [Test]
        public void GateAndObservationDoNotAdvanceAnUnchangedSnapshot()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            var command = new PlayCharacterCommand(fixture.Hand(0, UATutorialDeckOrder.Eva069), CardZone.EnergyLine);
            Assert.That(director.EvaluatePlayerCommand(command, fixture.Snapshot).Allowed, Is.True);
            director.ObserveAcceptedSnapshot(fixture.Snapshot);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
        }

        [Test]
        public void FirstEnergyCompletionRequiresMainAndZeroAp()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            fixture.Submit(0, new PlayCharacterCommand(fixture.Hand(0, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            fixture.State.Player(0).AvailableActionPoints = 1;
            director.ObserveAcceptedSnapshot(fixture.Snapshot);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
            fixture.State.Player(0).AvailableActionPoints = 0;
            fixture.Submit(0, new AdvancePhaseCommand());
            director.ObserveAcceptedSnapshot(fixture.Snapshot);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.PlayFirstEnergy));
        }

        [Test]
        public void FirstEnergyAllowsMovementToMainButNotSkippingIt()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            fixture.State.Phase = UAPhase.Move;
            UATutorialDirector director = fixture.DirectorAt(UATutorialStep.PlayFirstEnergy);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.True);
            Assert.That(director.EvaluatePlayerCommand(new SelectPhaseCommand(UAPhase.Main), fixture.Snapshot).Allowed, Is.True);
            Assert.That(director.EvaluatePlayerCommand(new SelectPhaseCommand(UAPhase.End), fixture.Snapshot).Allowed, Is.False);
        }

        [Test]
        public void RealCommandsDriveEveryLessonThroughStableBlockResolution()
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            var director = new UATutorialDirector();
            for (int i = 0; i < 11; i++) Assert.That(director.TryContinue(fixture.Snapshot), Is.True);
            fixture.Player(director, new PlayCharacterCommand(fixture.Hand(0, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            AssertStep(director, UATutorialStep.EndFirstTurn);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
            Assert.That(director.EvaluatePlayerCommand(new SelectPhaseCommand(UAPhase.Attack), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new SelectPhaseCommand(UAPhase.End));
            AssertStep(director, UATutorialStep.OpponentFirstTurn);
            Assert.That(director.View.InputBlocked, Is.True);
            fixture.System(director, 1, new DecideExtraDrawCommand(false));
            fixture.System(director, 1, new AdvancePhaseCommand());
            fixture.System(director, 1, new PlayCharacterCommand(fixture.Hand(1, UATutorialDeckOrder.Eva074), CardZone.FrontLine));
            fixture.System(director, 1, new CancelOptionalChoiceCommand(fixture.State.PendingEffectSession.Id));
            fixture.System(director, 1, new PlayCharacterCommand(fixture.Hand(1, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            fixture.System(director, 1, new SelectPhaseCommand(UAPhase.End));
            AssertStep(director, UATutorialStep.MoveToFront);
            Assert.That(director.EvaluatePlayerCommand(new DecideExtraDrawCommand(true), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new DecideExtraDrawCommand(false));
            string front = fixture.State.Player(0).EnergyLine.Single().TopInstanceId;
            Assert.That(director.EvaluatePlayerCommand(new MoveCardsCommand(new[]
            {
                new MoveSelection(front, CardZone.EnergyLine)
            }), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new MoveCardsCommand(new[] { new MoveSelection(front, CardZone.FrontLine) }));
            AssertStep(director, UATutorialStep.PlaySecondEnergy);
            fixture.Player(director, new AdvancePhaseCommand());
            fixture.Player(director, new PlayCharacterCommand(fixture.Hand(0, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            AssertStep(director, UATutorialStep.PlayerAttack);
            Assert.That(fixture.Local.AvailableActionPoints, Is.EqualTo(1));
            Assert.That(director.EvaluatePlayerCommand(new SelectPhaseCommand(UAPhase.End), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new AdvancePhaseCommand());
            Assert.That(fixture.DirectorAt(UATutorialStep.PlayerAttack).EvaluatePlayerCommand(
                new DeclareAttackCommand(front), fixture.Snapshot).Allowed, Is.True,
                "A director initialized at Attack targets the moved Front Line card, not the second Energy Line card.");
            fixture.Player(director, new DeclareAttackCommand(front));
            AssertStep(director, UATutorialStep.PlayerAttack);
            EffectSessionSnapshot selection = fixture.Snapshot.PendingEffectSession;
            Assert.That(director.EvaluatePlayerCommand(new SelectLifeCardsCommand(selection.Id,
                new[] { selection.Candidates[1].Token }), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new SelectLifeCardsCommand(selection.Id, new[] { selection.Candidates[0].Token }));
            Assert.That(director.EvaluatePlayerCommand(new PassBlockCommand(), fixture.Snapshot).Allowed, Is.False);
            fixture.System(director, 1, new PassBlockCommand());
            AssertStep(director, UATutorialStep.PlayerAttack);
            Assert.That(director.EvaluatePlayerCommand(new SelectPhaseCommand(UAPhase.End), fixture.Snapshot).Allowed, Is.False,
                "A trigger confirmation is still pending.");
            fixture.ResolveLife(director);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new SelectPhaseCommand(UAPhase.End));
            AssertStep(director, UATutorialStep.OpponentDirectAttack);
            fixture.System(director, 1, new DecideExtraDrawCommand(false));
            string opponentEnergy = fixture.State.Player(1).EnergyLine.Single().TopInstanceId;
            fixture.System(director, 1, new MoveCardsCommand(new[] { new MoveSelection(opponentEnergy, CardZone.FrontLine) }));
            fixture.System(director, 1, new SelectPhaseCommand(UAPhase.Attack));
            fixture.System(director, 1, new DeclareAttackCommand(opponentEnergy));
            fixture.System(director, 1, fixture.SelectLife(0, UATutorialDeckOrder.Eva084));
            Assert.That(director.EvaluatePlayerCommand(new BeginBlockSelectionCommand(), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new PassBlockCommand());
            AssertStep(director, UATutorialStep.ObserveDrawTrigger);
            Assert.That(director.View.InputBlocked, Is.False, "The revealed Life panel belongs to the player.");
            fixture.ResolveLife(director);
            AssertStep(director, UATutorialStep.DrawTriggerResult);
            Assert.That(director.TryContinue(fixture.Snapshot), Is.True);
            AssertStep(director, UATutorialStep.OpponentBlockAttack);
            Assert.That(fixture.Local.Hand.Cards.Count(card => card.DefinitionId == UATutorialDeckOrder.Eva074), Is.EqualTo(2));
            string opponentFront = fixture.State.Player(1).FrontLine.First(card => card.TopDefinition.CardId == UATutorialDeckOrder.Eva074).TopInstanceId;
            fixture.System(director, 1, new DeclareAttackCommand(opponentFront));
            fixture.System(director, 1, fixture.SelectLife(0, UATutorialDeckOrder.Eva075));
            Assert.That(director.EvaluatePlayerCommand(new PassBlockCommand(), fixture.Snapshot).Allowed, Is.False);
            Assert.That(director.EvaluatePlayerCommand(new DeclareBlockCommand(front), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new BeginBlockSelectionCommand());
            AssertStep(director, UATutorialStep.OpponentBlockAttack);
            Assert.That(director.View.TargetInstanceId, Is.EqualTo(front));
            Assert.That(director.EvaluatePlayerCommand(new DeclareBlockCommand(opponentFront), fixture.Snapshot).Allowed, Is.False);
            fixture.Player(director, new DeclareBlockCommand(front));
            AssertStep(director, UATutorialStep.Complete);
            Assert.That(fixture.Local.Outside.Cards.Any(card => card.InstanceId == front), Is.True);
            Assert.That(director.View.ShowSummary, Is.True);
            Assert.That(director.View.Title, Is.EqualTo("Tutorial Complete"));
        }

        [TestCase(UATutorialStep.BoardOverview, 1, "Win the Battle")]
        [TestCase(UATutorialStep.PhaseOrder, 2, "Turn Phases")]
        [TestCase(UATutorialStep.PlayFirstEnergy, 3, "AP and Energy")]
        [TestCase(UATutorialStep.EndFirstTurn, 3, "AP and Energy")]
        [TestCase(UATutorialStep.OpponentFirstTurn, 4, "Opponent Turn")]
        [TestCase(UATutorialStep.MoveToFront, 5, "Movement")]
        [TestCase(UATutorialStep.PlaySecondEnergy, 6, "Main and Attack")]
        [TestCase(UATutorialStep.PlayerAttack, 6, "Main and Attack")]
        [TestCase(UATutorialStep.OpponentDirectAttack, 7, "Trigger")]
        [TestCase(UATutorialStep.ObserveDrawTrigger, 7, "Trigger")]
        [TestCase(UATutorialStep.DrawTriggerResult, 7, "Trigger")]
        [TestCase(UATutorialStep.OpponentBlockAttack, 8, "Block and BP")]
        [TestCase(UATutorialStep.Complete, 8, "Tutorial Complete")]
        public void ViewMapsInternalStepsToEightLessons(UATutorialStep step, int lesson, string title)
        {
            var director = new UATutorialDirector(step);
            Assert.That(director.View.LessonNumber, Is.EqualTo(lesson));
            Assert.That(director.View.LessonCount, Is.EqualTo(8));
            Assert.That(director.View.Title, Is.EqualTo(title));
            Assert.That(director.View.Hint, Is.Not.Empty);
        }

        [TestCase(UATutorialStep.OpponentFirstTurn)]
        [TestCase(UATutorialStep.ObserveDrawTrigger)]
        [TestCase(UATutorialStep.DrawTriggerResult)]
        [TestCase(UATutorialStep.Complete)]
        [TestCase(UATutorialStep.Failed)]
        public void SystemAndTerminalStepsDenyPlayerCommands(UATutorialStep step)
        {
            TutorialFixture fixture = TutorialFixture.AtFirstMain();
            var director = new UATutorialDirector(step);
            Assert.That(director.View.InputBlocked, Is.True);
            Assert.That(director.EvaluatePlayerCommand(new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
        }

        private static void AssertStep(UATutorialDirector director, UATutorialStep step) =>
            Assert.That(director.CurrentStep, Is.EqualTo(step));

        private sealed class TutorialFixture
        {
            private readonly MatchCommandProcessor processor = new();
            private int action;

            private TutorialFixture(MatchState state) { State = state; }

            public MatchState State { get; }
            public PlayerSnapshot Snapshot => PlayerSnapshotBuilder.Build(State, new PlayerId(0));
            public PlayerStateSnapshot Local => Snapshot.Players.Single(player => player.Id == new PlayerId(0));

            public static TutorialFixture AtFirstMain()
            {
                EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
                var fixture = new TutorialFixture(MatchSetupEngine.CreateOrdered("tutorial-director",
                    UATutorialDeckOrder.CreatePlayerZero(source), UATutorialDeckOrder.CreatePlayerOne(source), 12012));
                fixture.Submit(0, new DecideMulliganCommand(false));
                fixture.Submit(1, new DecideMulliganCommand(false));
                fixture.Submit(0, new DecideExtraDrawCommand(false));
                fixture.Submit(0, new AdvancePhaseCommand());
                return fixture;
            }

            public UATutorialDirector DirectorAt(UATutorialStep step) => new UATutorialDirector(step);
            public string Hand(int seat, string definition) => State.Player(seat).Hand.First(card => card.TopDefinition.CardId == definition).TopInstanceId;

            public void Player(UATutorialDirector director, MatchCommand command)
            {
                Assert.That(director.EvaluatePlayerCommand(command, Snapshot).Allowed, Is.True, command.CommandType.ToString());
                System(director, 0, command);
            }

            public void System(UATutorialDirector director, int seat, MatchCommand command)
            {
                Submit(seat, command);
                director.ObserveAcceptedSnapshot(Snapshot);
            }

            public SelectLifeCardsCommand SelectLife(int seat, string definition)
            {
                EffectSessionState session = State.PendingEffectSession;
                string id = State.Player(seat).Life.First(card => card.TopDefinition.CardId == definition).TopInstanceId;
                int index = session.CandidateInstanceIds.ToList().IndexOf(id);
                return new SelectLifeCardsCommand(session.Id, new[] { session.CandidateTokens[index] });
            }

            public void ResolveLife(UATutorialDirector director)
            {
                EffectSessionState session = State.PendingEffectSession;
                System(director, session.Owner.Value, new ChooseCardsCommand(session.Id, session.CandidateTokens.Take(1)));
                session = State.PendingEffectSession;
                System(director, session.Owner.Value, new ChooseOptionCommand(session.Id, session.CandidateTokens.Single()));
            }

            public void Submit(int seat, MatchCommand command)
            {
                CommandResult result = processor.Process(State, new PlayerId(seat),
                    new MatchCommandEnvelope(State.MatchId, $"fixture-{++action}", State.Revision, command));
                Assert.That(result.Accepted, Is.True,
                    $"Action {action}, seat {seat}, {command.CommandType}, phase {State.Phase}, " +
                    $"attack {State.AttackStep}, session {State.PendingEffectSession?.RuleId}: {result.Reason}");
            }
        }
    }
}
