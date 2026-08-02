using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class TriggerAndVictoryTests
    {
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();

        [Test]
        public void MultipleLifeCardsRevealTogetherAndDefenderOrdersTriggers()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;

            CommandResult reveal = Process(
                state,
                new PlayerId(0),
                "reveal",
                new SelectLifeCardsCommand(
                    selection.Id,
                    selection.CandidateInstanceIds));

            Assert.That(reveal.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.LifeTriggerOrder));
            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
        }

        [Test]
        public void FinalTriggerCanRestoreLifeBeforeLossCheck()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Final);
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            Process(state, new PlayerId(0), "reveal",
                new SelectLifeCardsCommand(
                    selection.Id,
                    selection.CandidateInstanceIds));
            EffectSessionState order = state.PendingEffectSession;
            string finalId = state.Player(1).RevealedLife.Single().TopInstanceId;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "order-final",
                new OrderLifeTriggersCommand(order.Id, new[] { finalId }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(finalId));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AttackEnd));
        }

        [Test]
        public void DecliningAllLifeTriggersChecksZeroLifeOnlyAfterWholeCheck()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            Process(state, new PlayerId(0), "reveal",
                new SelectLifeCardsCommand(
                    selection.Id,
                    selection.CandidateInstanceIds));
            EffectSessionState order = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "decline",
                new OrderLifeTriggersCommand(order.Id, new string[0]));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Outside, Has.Count.EqualTo(2));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.WinnerPlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(result.Events.Select(item => item.EventType).Last(),
                Is.EqualTo(MatchEventType.MatchEnded));
            Assert.That(result.Events.Last().Payload, Is.EqualTo("winner=0"));
        }

        [Test]
        public void ActiveColorSpecialAndRaidTriggersPauseInSerializableSessions()
        {
            AssertTriggerChoiceSession(
                TriggerKind.Active,
                EffectSessionKind.ActiveTriggerTarget);
            AssertTriggerChoiceSession(
                TriggerKind.Color,
                EffectSessionKind.ColorTriggerTarget);
            AssertTriggerChoiceSession(
                TriggerKind.Special,
                EffectSessionKind.SpecialTriggerTarget);
            AssertTriggerChoiceSession(
                TriggerKind.Raid,
                EffectSessionKind.RaidTriggerChoice);
        }

        [Test]
        public void MandatoryStartDrawFailureLosesButTriggerDrawFailureDoesNot()
        {
            MatchState start = EvaRedFixture.CreateStartedMatch();
            start.Player(0).Deck.Clear();
            SetProperty(start.Player(0), nameof(PlayerMatchState.TurnsStarted), 2);

            PhaseAdvanceResult startResult = UAPhaseEngine.Advance(
                start,
                new PlayerId(0));

            Assert.That(startResult.Accepted, Is.True);
            Assert.That(start.Outcome, Is.EqualTo(MatchOutcome.PlayerOneWon));
            Assert.That(start.WinnerPlayer, Is.EqualTo(new PlayerId(1)));

            MatchState trigger = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(trigger, TriggerKind.Draw);
            trigger.Player(1).Deck.Clear();
            OpenLifeSelection(trigger);
            EffectSessionState selection = trigger.PendingEffectSession;
            Process(trigger, new PlayerId(0), "reveal",
                new SelectLifeCardsCommand(
                    selection.Id,
                    selection.CandidateInstanceIds));
            EffectSessionState order = trigger.PendingEffectSession;
            string drawId = trigger.Player(1).RevealedLife.Single().TopInstanceId;
            Process(trigger, new PlayerId(1), "draw-trigger",
                new OrderLifeTriggersCommand(order.Id, new[] { drawId }));

            Assert.That(trigger.Outcome,
                Is.EqualTo(MatchOutcome.PlayerZeroWon),
                "loss is from zero life after Trigger Check, not failed Draw");
        }

        [Test]
        public void CompletedTriggerCanPrecedeSerializableTargetTrigger()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Active);
            AddFrontCharacter(state, 1, "friendly-target", 1000);
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            Process(state, new PlayerId(0), "reveal-sequence",
                new SelectLifeCardsCommand(
                    selection.Id,
                    selection.CandidateInstanceIds));
            EffectSessionState order = state.PendingEffectSession;
            string draw = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Draw).TopInstanceId;
            string active = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "ordered-sequence",
                new OrderLifeTriggersCommand(order.Id, new[] { draw, active }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(draw));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                    card.TopInstanceId),
                Is.EqualTo(new[] { active }));
        }

        [Test]
        public void ActiveTriggerChoiceActivatesAndBuffsUntilCurrentTurnEnds()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Active);
            AddRemainingLife(state, 1);
            CardState target = AddFrontCharacter(
                state, 1, "rested-friendly", 1000);
            target.Orientation = CardOrientation.Rested;
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            string triggerId = state.Player(1).Life.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;
            Process(state, new PlayerId(0), "reveal-active",
                new SelectLifeCardsCommand(selection.Id, new[] { triggerId }));
            EffectSessionState order = state.PendingEffectSession;
            Process(state, new PlayerId(1), "order-active",
                new OrderLifeTriggersCommand(order.Id, new[] { triggerId }));
            EffectSessionState targetSession = state.PendingEffectSession;

            CommandResult resolved = Process(
                state,
                new PlayerId(1),
                "target-active",
                new ResolveTriggerTargetCommand(
                    targetSession.Id,
                    "rested-friendly"));

            Assert.That(resolved.Accepted, Is.True);
            CardState committed = state.Player(1).FrontLine.Single();
            Assert.That(committed.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(committed.Modifiers.Single().BPDelta, Is.EqualTo(3000));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));

            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted,
                Is.True);
            Assert.That(UAPhaseEngine.Advance(state, new PlayerId(0)).Accepted,
                Is.True);
            Assert.That(state.Player(1).FrontLine.Single().Modifiers, Is.Empty);
        }

        [TestCase(TriggerKind.Color)]
        [TestCase(TriggerKind.Special)]
        public void RemovalTriggerTargetCommandSidelinesEnemyCharacter(
            TriggerKind trigger)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, trigger);
            AddFrontCharacter(state, 0, "removal-target", 2000);
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            string triggerId = state.Player(1).Life.Single().TopInstanceId;
            Process(state, new PlayerId(0), "reveal-removal-" + trigger,
                new SelectLifeCardsCommand(selection.Id, new[] { triggerId }));
            EffectSessionState order = state.PendingEffectSession;
            Process(state, new PlayerId(1), "order-removal-" + trigger,
                new OrderLifeTriggersCommand(order.Id, new[] { triggerId }));
            EffectSessionState target = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "target-removal-" + trigger,
                new ResolveTriggerTargetCommand(target.Id, "removal-target"));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine.Select(card =>
                    card.TopInstanceId),
                Has.None.EqualTo("removal-target"));
            Assert.That(state.Player(0).Outside.Select(card =>
                    card.TopInstanceId),
                Does.Contain("removal-target"));
        }

        [Test]
        public void RaidTriggerChoiceCanAddRevealedCardToHand()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Raid);
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            string raidId = state.Player(1).Life.Single().TopInstanceId;
            Process(state, new PlayerId(0), "reveal-raid",
                new SelectLifeCardsCommand(selection.Id, new[] { raidId }));
            EffectSessionState order = state.PendingEffectSession;
            Process(state, new PlayerId(1), "order-raid",
                new OrderLifeTriggersCommand(order.Id, new[] { raidId }));
            EffectSessionState raid = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "choose-raid-get",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    RaidTriggerChoice.AddToHand));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Hand.Select(card => card.TopInstanceId),
                Does.Contain(raidId));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Has.None.EqualTo(raidId));
        }

        [TestCase(TriggerKind.Get)]
        [TestCase(TriggerKind.Draw)]
        public void ImmediateTriggerKindsResolveWithoutCallbacks(
            TriggerKind trigger)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, trigger);
            int deckBefore = state.Player(1).Deck.Count;
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            string id = state.Player(1).Life.Single().TopInstanceId;
            Process(state, new PlayerId(0), "reveal-immediate-" + trigger,
                new SelectLifeCardsCommand(selection.Id, new[] { id }));
            EffectSessionState order = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "order-immediate-" + trigger,
                new OrderLifeTriggersCommand(order.Id, new[] { id }));

            Assert.That(result.Accepted, Is.True);
            if (trigger == TriggerKind.Get)
            {
                Assert.That(state.Player(1).Hand.Select(card => card.TopInstanceId),
                    Does.Contain(id));
            }
            else
            {
                Assert.That(state.Player(1).Deck, Has.Count.EqualTo(deckBefore - 1));
                Assert.That(state.Player(1).Outside.Select(card =>
                        card.TopInstanceId),
                    Does.Contain(id));
            }
        }

        private void AssertTriggerChoiceSession(
            TriggerKind trigger,
            EffectSessionKind expectedKind)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, trigger);
            if (trigger == TriggerKind.Active)
            {
                AddFrontCharacter(state, 1, "friendly-target", 1000);
            }
            else if (trigger == TriggerKind.Color ||
                trigger == TriggerKind.Special)
            {
                AddFrontCharacter(state, 0, "enemy-target", 2000);
            }
            else if (trigger == TriggerKind.Raid)
            {
                AddFrontCharacter(state, 1, "raid-base", 1000);
            }

            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            Process(state, new PlayerId(0), "reveal-" + trigger,
                new SelectLifeCardsCommand(
                    selection.Id,
                    selection.CandidateInstanceIds));
            EffectSessionState order = state.PendingEffectSession;
            string triggerId = state.Player(1).RevealedLife.Single().TopInstanceId;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "order-" + trigger,
                new OrderLifeTriggersCommand(order.Id, new[] { triggerId }));

            Assert.That(result.Accepted, Is.True, trigger.ToString());
            Assert.That(state.PendingEffectSession, Is.Not.Null, trigger.ToString());
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(expectedKind), trigger.ToString());
            Assert.That(state.PendingTriggerCheck, Is.Not.Null, trigger.ToString());
        }

        private static MatchState CreateDirectDamageMatch(int damage)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            state.Player(0).Hand.Clear();
            state.Player(0).FrontLine.Clear();
            state.Player(0).EnergyLine.Clear();
            state.Player(0).Outside.Clear();
            state.Player(0).Removed.Clear();
            state.Player(1).Hand.Clear();
            state.Player(1).FrontLine.Clear();
            state.Player(1).EnergyLine.Clear();
            state.Player(1).Outside.Clear();
            state.Player(1).Removed.Clear();
            SetProperty(state, nameof(MatchState.Phase), UAPhase.Attack);
            AddFrontCharacter(state, 0, "damage-attacker", 3000, damage);
            return state;
        }

        private void OpenLifeSelection(MatchState state)
        {
            CardState attacker = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "damage-attacker");
            Assert.That(Process(state, new PlayerId(0), "attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(Process(state, new PlayerId(1), "pass",
                new PassBlockCommand()).Accepted,
                Is.True);
        }

        private static void ReplaceLifeWithTriggers(
            MatchState state,
            params TriggerKind[] triggers)
        {
            PlayerMatchState defender = state.Player(1);
            defender.Life.Clear();
            for (int index = 0; index < triggers.Length; index++)
            {
                var definition = new CardDefinition(
                    "TEST/TRIGGER/" + triggers[index] + "/" + index,
                    CardType.Event,
                    0,
                    0,
                    EnergyRequirement.None,
                    EnergyRequirement.None,
                    string.Empty,
                    string.Empty,
                    triggers[index],
                    triggers[index].ToString());
                defender.Life.Add(new CardState(
                    "life-trigger-" + index,
                    definition,
                    defender.Id,
                    CardZone.Life));
            }
        }

        private static void AddRemainingLife(MatchState state, int playerIndex)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var definition = new CardDefinition(
                "TEST/REMAINING-LIFE",
                CardType.Event,
                0,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty);
            player.Life.Add(new CardState(
                "remaining-life",
                definition,
                player.Id,
                CardZone.Life));
        }

        private static CardState AddFrontCharacter(
            MatchState state,
            int playerIndex,
            string instanceId,
            int bp,
            int directDamage = 0)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var definition = new CardDefinition(
                "TEST/" + instanceId,
                CardType.Character,
                bp,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty,
                directDamage > 0 ? new[] { Keyword.Damage } : null,
                instanceId,
                null,
                0,
                directDamage);
            var card = new CardState(
                instanceId,
                definition,
                player.Id,
                CardZone.FrontLine)
            {
                Slot = player.FrontLine.Count,
                Orientation = CardOrientation.Active
            };
            player.FrontLine.Add(card);
            return card;
        }

        private CommandResult Process(
            MatchState state,
            PlayerId actor,
            string actionId,
            MatchCommand command)
        {
            return processor.Process(
                state,
                actor,
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        private static void SetProperty<T>(object target, string name, T value)
        {
            target.GetType().GetProperty(
                    name,
                    BindingFlags.Instance | BindingFlags.Public)
                .SetValue(target, value);
        }
    }
}
