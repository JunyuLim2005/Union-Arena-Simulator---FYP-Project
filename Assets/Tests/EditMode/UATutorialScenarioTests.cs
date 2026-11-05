using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class UATutorialScenarioTests
    {
        private readonly MatchCommandProcessor processor = new();
        private readonly List<CommandResult> allResults = new();
        private MatchState state;
        private UATutorialDirector director;
        private UATutorialOpponent opponent;
        private int action;

        [Test]
        public void FixedOpponentCompletesTheProcessorDrivenTutorial()
        {
            EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
            state = MatchSetupEngine.CreateOrdered("tutorial-scenario",
                UATutorialDeckOrder.CreatePlayerZero(source),
                UATutorialDeckOrder.CreatePlayerOne(source), 12012);
            director = new UATutorialDirector();
            opponent = new UATutorialOpponent();
            allResults.Clear();
            action = 0;

            Submit(0, new DecideMulliganCommand(false));
            Submit(1, new DecideMulliganCommand(false));
            Submit(0, new DecideExtraDrawCommand(false));
            long introductionRevision = state.Revision;
            for (int i = 0; i < 11; i++)
            {
                Assert.That(director.TryContinue(Snapshot), Is.True);
                Assert.That(state.Revision, Is.EqualTo(introductionRevision));
            }
            Player(new AdvancePhaseCommand());
            Player(new PlayCharacterCommand(PlayerHand(UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            Player(new SelectPhaseCommand(UAPhase.End));

            RunOpponentUntilPlayerInput();
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.MoveToFront));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.Player(1).FrontLine.Single().Definition.CardId,
                Is.EqualTo(UATutorialDeckOrder.Eva074));
            Assert.That(state.Player(1).EnergyLine.Single().Definition.CardId,
                Is.EqualTo(UATutorialDeckOrder.Eva069));

            Player(new DecideExtraDrawCommand(false));
            Player(new MoveCardsCommand(new[]
            {
                new MoveSelection(PlayerEnergy(UATutorialDeckOrder.Eva069), CardZone.FrontLine)
            }));
            Player(new AdvancePhaseCommand());
            Player(new PlayCharacterCommand(PlayerHand(UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            Player(new AdvancePhaseCommand());
            Player(new DeclareAttackCommand(PlayerFront(UATutorialDeckOrder.Eva069)));
            // Player selection uses only the first opaque candidate, never hidden Life identities.
            EffectSessionSnapshot selection = Snapshot.PendingEffectSession;
            Assert.That(selection.Candidates[0].DefinitionId, Is.Null.Or.Empty);
            Player(new SelectLifeCardsCommand(selection.Id, new[] { selection.Candidates[0].Token }));
            RunOpponentUntilPlayerInput();
            Assert.That(state.Player(1).Outside.Any(card =>
                card.Definition.CardId == UATutorialDeckOrder.Eva069), Is.True);
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Player(new SelectPhaseCommand(UAPhase.End));

            RunOpponentUntilPlayerInput();
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.OpponentDirectAttack));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AwaitingBlockDecision));
            Assert.That(state.PendingAttack.AttackerInstanceId,
                Is.EqualTo(state.Player(1).FrontLine.Single(card =>
                    card.Definition.CardId == UATutorialDeckOrder.Eva069).TopInstanceId));
            Player(new PassBlockCommand());
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.ObserveDrawTrigger));
            Assert.That(opponent.NextCommand(state, director.CurrentStep), Is.Null,
                "The opponent must not issue commands for a local-owned session.");
            ResolveLocalDrawTrigger();
            RunOpponentUntilPlayerInput();
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.OpponentBlockAttack));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AwaitingBlockDecision));
            Assert.That(state.PendingAttack.AttackerInstanceId,
                Is.EqualTo(state.Player(1).FrontLine.Single(card =>
                    card.Definition.CardId == UATutorialDeckOrder.Eva074).TopInstanceId));
            Player(new BeginBlockSelectionCommand());
            Assert.That(opponent.NextCommand(state, director.CurrentStep), Is.Null);
            Player(new DeclareBlockCommand(PlayerFront(UATutorialDeckOrder.Eva069)));

            Assert.That(state.Player(0).Outside.Any(card =>
                card.Definition.CardId == UATutorialDeckOrder.Eva069), Is.True);
            Assert.That(state.Player(0).Hand.Count(card =>
                card.Definition.CardId == UATutorialDeckOrder.Eva074), Is.EqualTo(2),
                "The fixed Draw Trigger draw must enter the player's hand.");
            Assert.That(state.Player(0).Life.Count, Is.EqualTo(6),
                "The blocked attack must discard its reservation without damaging Life.");
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
            Assert.That(opponent.NextCommand(state, director.CurrentStep), Is.Null);
            Assert.That(allResults.All(result => result.Accepted), Is.True);
        }

        private PlayerSnapshot Snapshot => PlayerSnapshotBuilder.Build(state, new PlayerId(0));

        private void Submit(int seat, MatchCommand command)
        {
            CommandResult result = processor.Process(state, new PlayerId(seat),
                new MatchCommandEnvelope(state.MatchId, $"tutorial-{++action}", state.Revision, command));
            allResults.Add(result);
            Assert.That(result.Accepted, Is.True,
                $"Action {action}, seat {seat}, {command.CommandType}, step {director.CurrentStep}, " +
                $"phase {state.Phase}, attack {state.AttackStep}, session {state.PendingEffectSession?.RuleId}: {result.Reason}");
            director.ObserveAcceptedSnapshot(Snapshot);
        }

        private void Player(MatchCommand command)
        {
            Assert.That(director.EvaluatePlayerCommand(command, Snapshot).Allowed, Is.True,
                $"{director.CurrentStep}: {command.CommandType}");
            Submit(0, command);
        }

        private string PlayerHand(string cardId) => state.Player(0).Hand
            .First(card => card.Definition.CardId == cardId).TopInstanceId;

        private string PlayerEnergy(string cardId) => state.Player(0).EnergyLine
            .First(card => card.Definition.CardId == cardId).TopInstanceId;

        private string PlayerFront(string cardId) => state.Player(0).FrontLine
            .First(card => card.Definition.CardId == cardId).TopInstanceId;

        private void ResolveLocalDrawTrigger()
        {
            EffectSessionSnapshot session = Snapshot.PendingEffectSession;
            Assert.That(session.Owner, Is.EqualTo(new PlayerId(0)));
            Assert.That(session.RuleId, Is.EqualTo("system.life-card.choose"));
            Player(new ChooseCardsCommand(session.Id, new[] { session.Candidates.Single().Token }));
            session = Snapshot.PendingEffectSession;
            Assert.That(session.Owner, Is.EqualTo(new PlayerId(0)));
            Assert.That(session.RuleId, Is.EqualTo("system.life-trigger.confirm-activation"));
            Player(new ChooseOptionCommand(session.Id, session.Candidates.Single().Token));
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.DrawTriggerResult));
            Assert.That(director.TryContinue(Snapshot), Is.True);
            Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.OpponentBlockAttack));
        }

        private void RunOpponentUntilPlayerInput()
        {
            for (int commands = 0; commands < 30; commands++)
            {
                long revision = state.Revision;
                MatchCommand command = opponent.NextCommand(state, director.CurrentStep);
                Assert.That(state.Revision, Is.EqualTo(revision), "Planning must not mutate state.");
                if (command == null)
                    return;
                Submit(1, command);
            }
            Assert.Fail("The fixed opponent did not yield to player input.");
        }
    }
}
