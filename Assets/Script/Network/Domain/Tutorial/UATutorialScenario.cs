using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class UATutorialScenario
    {
        private readonly MatchCommandProcessor processor = new MatchCommandProcessor();
        private readonly UATutorialOpponent opponent = new UATutorialOpponent();
        private int action;
        private UATutorialScenario(MatchState state) { State = state; Director = new UATutorialDirector(); }
        public MatchState State { get; }
        public UATutorialDirector Director { get; private set; }
        private PlayerSnapshot Snapshot => PlayerSnapshotBuilder.Build(State, new PlayerId(0));

        public static UATutorialScenario Create(string matchId, EvaRedDeckDefinition deck,
            UATutorialLesson lesson, int seed = 12012)
        {
            UATutorialLessons.Get(lesson);
            var scenario = new UATutorialScenario(MatchSetupEngine.CreateOrdered(matchId,
                UATutorialDeckOrder.CreatePlayerZero(deck), UATutorialDeckOrder.CreatePlayerOne(deck), seed));
            scenario.Prepare(lesson);
            scenario.Director.SelectLesson(lesson);
            scenario.Director.ObserveAcceptedSnapshot(scenario.Snapshot);
            return scenario;
        }

        private void Prepare(UATutorialLesson lesson)
        {
            Submit(0, new DecideMulliganCommand(false));
            Submit(1, new DecideMulliganCommand(false));
            Submit(0, new DecideExtraDrawCommand(false));
            if (lesson == UATutorialLesson.Raid || lesson == UATutorialLesson.Challenge)
            {
                PrepareAdvanced(lesson);
                return;
            }
            if (lesson <= UATutorialLesson.CardBasics) return;
            for (int i = 0; i < 10; i++) Director.TryContinue(Snapshot);
            if (lesson == UATutorialLesson.TurnPhases) return;
            Director.TryContinue(Snapshot);
            if (lesson == UATutorialLesson.ApAndEnergy) return;
            Submit(0, new AdvancePhaseCommand());
            Submit(0, new PlayCharacterCommand(Find(State.Player(0).Hand, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            Submit(0, new SelectPhaseCommand(UAPhase.End));
            if (lesson == UATutorialLesson.OpponentTurn) return;
            RunOpponent();
            if (lesson == UATutorialLesson.Movement) return;
            Submit(0, new DecideExtraDrawCommand(false));
            Submit(0, new MoveCardsCommand(new[] { new MoveSelection(Find(State.Player(0).EnergyLine,
                UATutorialDeckOrder.Eva069), CardZone.FrontLine) }));
            if (lesson == UATutorialLesson.MainAndAttack) return;
            Submit(0, new AdvancePhaseCommand());
            Submit(0, new PlayCharacterCommand(Find(State.Player(0).Hand, UATutorialDeckOrder.Eva069), CardZone.EnergyLine));
            Submit(0, new AdvancePhaseCommand());
            Submit(0, new DeclareAttackCommand(Find(State.Player(0).FrontLine, UATutorialDeckOrder.Eva069)));
            var selection = Snapshot.PendingEffectSession;
            Submit(0, new SelectLifeCardsCommand(selection.Id, new[] { selection.Candidates[0].Token }));
            RunOpponent();
            Submit(0, new SelectPhaseCommand(UAPhase.End));
            RunOpponent();
            if (lesson == UATutorialLesson.Trigger) return;
            Submit(0, new PassBlockCommand());
            selection = Snapshot.PendingEffectSession;
            Submit(0, new ChooseCardsCommand(selection.Id, new[] { selection.Candidates.Single().Token }));
            selection = Snapshot.PendingEffectSession;
            Submit(0, new ChooseOptionCommand(selection.Id, selection.Candidates.Single().Token));
            Director.TryContinue(Snapshot);
            RunOpponent();
        }

        private void PrepareAdvanced(UATutorialLesson lesson)
        {
            var local = State.Player(0);
            State.Phase = UAPhase.Main;
            State.TurnNumber = 5;
            local.TurnsStarted = 3;
            local.MaximumActionPoints = local.AvailableActionPoints = 3;
            if (lesson == UATutorialLesson.Raid)
            {
                Place(local, UATutorialDeckOrder.Eva069, CardZone.EnergyLine);
                Place(local, UATutorialDeckOrder.Eva075, CardZone.EnergyLine);
                Place(local, UATutorialDeckOrder.Eva075, CardZone.EnergyLine);
                Place(local, UATutorialDeckOrder.Eva071, CardZone.EnergyLine);
                Place(local, UATutorialDeckOrder.Eva080, CardZone.Hand);
                Director =ForStep(UATutorialStep.RaidPractice);
            }
            else
            {
                Place(local, UATutorialDeckOrder.Eva071, CardZone.FrontLine);
                Place(local, UATutorialDeckOrder.Eva069, CardZone.FrontLine);
                Place(local, UATutorialDeckOrder.Eva075, CardZone.EnergyLine);
                Place(local, UATutorialDeckOrder.Eva075, CardZone.EnergyLine);
                var enemy = State.Player(1);
                while (enemy.Life.Count > 1) Transfer(enemy.Life[enemy.Life.Count - 1], enemy.Life, enemy.Deck, CardZone.Deck);
                // A real non-trigger Life card makes this a short, readable tactical puzzle.
                var life = enemy.Life[0];
                var vanilla = enemy.Deck.First(card => card.Definition.CardId == UATutorialDeckOrder.Eva069);
                Transfer(life, enemy.Life, enemy.Deck, CardZone.Deck);
                Transfer(vanilla, enemy.Deck, enemy.Life, CardZone.Life);
                Place(enemy, UATutorialDeckOrder.Eva074, CardZone.FrontLine);
                enemy.TurnsStarted = 2;
                Director =ForStep(UATutorialStep.FreeChallenge);
            }
        }
        private static UATutorialDirector ForStep(UATutorialStep step) => new UATutorialDirector(step);

        private static void Place(PlayerMatchState player, string definition, CardZone destination)
        {
            var zones = new[] { player.Hand, player.Deck, player.Life };
            var source = zones.First(zone => zone.Any(card => card.Definition.CardId == definition));
            var card = source.First(item => item.Definition.CardId == definition);
            var target = destination == CardZone.Hand ? player.Hand : destination == CardZone.FrontLine ? player.FrontLine : player.EnergyLine;
            Transfer(card, source, target, destination);
            card.Slot = destination == CardZone.Hand ? -1 : target.Count - 1;
        }
        private static void Transfer(CardState card, List<CardState> source, List<CardState> target, CardZone zone)
        { source.Remove(card); card.Zone = zone; target.Add(card); }
        private static string Find(IEnumerable<CardState> cards, string definition) => cards.First(card => card.Definition.CardId == definition).TopInstanceId;
        private void Submit(int seat, MatchCommand command)
        {
            var result = processor.Process(State, new PlayerId(seat), new MatchCommandEnvelope(State.MatchId,
                "prepare-" + ++action, State.Revision, command));
            if (!result.Accepted) throw new InvalidOperationException("Tutorial setup rejected " + command.CommandType + ": " + result.Reason);
            Director.ObserveAcceptedSnapshot(Snapshot);
        }
        private void RunOpponent()
        {
            for (int i = 0; i < 40; i++)
            {
                var command = opponent.NextCommand(State, Director.CurrentStep);
                if (command == null) return;
                Submit(1, command);
            }
            throw new InvalidOperationException("Tutorial setup opponent did not yield.");
        }
    }
}

