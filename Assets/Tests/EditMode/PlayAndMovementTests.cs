using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class PlayAndMovementTests
    {
        [Test]
        public void CharacterPlayUsesPersistentEnergyAndRestsOneAp()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            PlayRuleFixture.AddEnergy(player, "energy", "UA44BT/EVA-1-085R");
            CardState character = PlayRuleFixture.AddHand(
                player,
                "character",
                "UA44BT/EVA-1-071R");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "play-character",
                new PlayCharacterCommand(
                    character.InstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(1));
            Assert.That(player.EnergyLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Active));
            Assert.That(player.FrontLine.Single().TopInstanceId,
                Is.EqualTo(character.InstanceId));
            Assert.That(player.FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
        }

        [Test]
        public void ExplicitPlaySlotPlacesCardInRequestedEmptySlot()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState character = PlayRuleFixture.AddHand(player,
                "explicit-slot-character", "UA44BT/EVA-1-084C");

            CommandResult result = PlayRuleFixture.Process(state,
                "explicit-slot-play", new PlayCharacterCommand(
                    character.InstanceId, CardZone.FrontLine,
                    targetSlot: 1));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.FrontLine.Single().Slot, Is.EqualTo(1));
        }

        [Test]
        public void InvalidOrOccupiedExplicitPlaySlotRejectsAtomically()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            PlayRuleFixture.AddFront(player, "occupied",
                PlayRuleFixture.Definition("TEST/OCCUPIED", CardType.Character));
            CardState first = PlayRuleFixture.AddHand(player, "first",
                "UA44BT/EVA-1-084C");
            string before = CanonicalStateWriter.Write(state);

            CommandResult occupied = PlayRuleFixture.Process(state,
                "occupied-slot-play", new PlayCharacterCommand(
                    first.InstanceId, CardZone.FrontLine, targetSlot: 0));

            Assert.That(occupied.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult outOfRange = PlayRuleFixture.Process(state,
                "invalid-slot-play", new PlayCharacterCommand(
                    first.InstanceId, CardZone.FrontLine, targetSlot: 4));
            Assert.That(outOfRange.Accepted, Is.False);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void WrongColoredEnergyRejectsWithoutRestingApOrMovingCard()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            PlayRuleFixture.AddEnergy(
                player,
                "blue-energy",
                PlayRuleFixture.Definition(
                    "TEST/BLUE",
                    CardType.Character,
                    generatedEnergy: new EnergyRequirement(
                        2,
                        new Dictionary<UAColor, int> { [UAColor.Blue] = 2 })));
            CardState character = PlayRuleFixture.AddHand(
                player,
                "red-character",
                "UA44BT/EVA-1-071R");
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "wrong-color",
                new PlayCharacterCommand(
                    character.InstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason,
                Is.EqualTo(RejectReason.InsufficientEnergy));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void PrintedZeroTotalDoesNotRequireColoredEnergy()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState character = PlayRuleFixture.AddHand(
                player,
                "zero-total-character",
                "UA44BT/EVA-1-084C");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "play-zero-total",
                new PlayCharacterCommand(
                    character.InstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(player.FrontLine.Single().TopInstanceId,
                Is.EqualTo(character.InstanceId));
        }

        [Test]
        public void AcceptedZeroApPlaysRecordCharacterFieldEventAndRaidNames()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(0);
            PlayerMatchState player = state.Player(0);
            CardState baseCard = PlayRuleFixture.AddFront(player, "base",
                PlayRuleFixture.Definition("TEST/BASE", CardType.Character,
                    name: "Base"));
            CardDefinition characterDefinition = new CardDefinition(
                "TEST/ZERO-CHARACTER", CardType.Character, 1000, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                TriggerKind.None, string.Empty, null, "Zero Character");
            CardDefinition fieldDefinition = new CardDefinition(
                "TEST/ZERO-FIELD", CardType.Field, 0, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                TriggerKind.None, string.Empty, null, "Zero Field");
            CardDefinition eventDefinition = new CardDefinition(
                "TEST/ZERO-EVENT", CardType.Event, 0, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                TriggerKind.None, string.Empty, null, "Zero Event");
            CardDefinition raidDefinition = new CardDefinition(
                "TEST/ZERO-RAID", CardType.Character, 1000, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                TriggerKind.None, string.Empty, new[] { Keyword.Raid },
                "Zero Raid", new RaidRequirement(
                    RaidRequirementKind.Name, "Base"));
            CardState character = PlayRuleFixture.AddHand(player,
                "zero-character", characterDefinition);
            CardState field = PlayRuleFixture.AddHand(player, "zero-field",
                fieldDefinition);
            CardState gameEvent = PlayRuleFixture.AddHand(player, "zero-event",
                eventDefinition);
            CardState raid = PlayRuleFixture.AddHand(player, "zero-raid",
                raidDefinition);
            var engine = new UAPlayEngine();

            Assert.That(engine.TryPlayCharacter(state, player.Id,
                character.InstanceId, CardZone.FrontLine).Accepted, Is.True);
            Assert.That(engine.TryPlayField(state, player.Id, field.InstanceId,
                CardZone.EnergyLine).Accepted, Is.True);
            Assert.That(engine.TryPlayEvent(state, player.Id,
                gameEvent.InstanceId).Accepted, Is.True);
            Assert.That(engine.TryRaid(state, player.Id, raid.InstanceId,
                baseCard.InstanceId).Accepted, Is.True);
            Assert.That(player.FreeHandPlayNamesThisTurn,
                Is.EqualTo(new[] { "Zero Character", "Zero Field",
                    "Zero Event", "Zero Raid" }));
            state.Player(1).RecordFreeHandPlay("Incoming Turn");

            Assert.That(UAPhaseEngine.Advance(state, player.Id).Accepted,
                Is.True);
            Assert.That(UAPhaseEngine.Advance(state, player.Id).Accepted,
                Is.True);
            Assert.That(UAPhaseEngine.Advance(state, player.Id).Accepted,
                Is.True);

            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Player(1).FreeHandPlayNamesThisTurn,
                Is.Empty);
        }

        [Test]
        public void FieldCanOnlyBePlayedRestedToEnergyLine()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            PlayRuleFixture.AddEnergy(player, "energy-a", "UA44BT/EVA-1-085R");
            PlayRuleFixture.AddEnergy(player, "energy-b", "UA44BT/EVA-1-085R");
            CardState field = PlayRuleFixture.AddHand(
                player,
                "field",
                "UA44BT/EVA-1-093C");
            string before = CanonicalStateWriter.Write(state);

            CommandResult wrongLine = PlayRuleFixture.Process(
                state,
                "field-front",
                new PlayFieldCommand(
                    field.InstanceId,
                    CardZone.FrontLine));

            Assert.That(wrongLine.Reason, Is.EqualTo(RejectReason.InvalidZone));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult accepted = PlayRuleFixture.Process(
                state,
                "field-energy",
                new PlayFieldCommand(
                    field.InstanceId,
                    CardZone.EnergyLine));

            Assert.That(accepted.Accepted, Is.True);
            Assert.That(player.EnergyLine.Single(card =>
                    card.TopInstanceId == field.InstanceId).Orientation,
                Is.EqualTo(CardOrientation.Rested));
        }

        [Test]
        public void EventResolvesToOutsideInsteadOfRemovalArea()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            PlayRuleFixture.AddEnergy(player, "energy-a", "UA44BT/EVA-1-085R");
            PlayRuleFixture.AddEnergy(player, "energy-b", "UA44BT/EVA-1-069C");
            CardState card = PlayRuleFixture.AddHand(
                player,
                "event",
                "UA44BT/EVA-1-100U");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "play-event",
                new PlayEventCommand(card.InstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.Outside.Select(item => item.TopInstanceId),
                Does.Contain(card.InstanceId));
            Assert.That(player.Removed, Is.Empty);
            MatchEvent played = result.Events.Single(item => item.EventType == MatchEventType.CardPlayed);
            Assert.That(PublicCardPresentationPayload.TryDecode(played.Payload, out int ownerSeat,
                out string definitionId), Is.True);
            Assert.That(ownerSeat, Is.EqualTo(0));
            Assert.That(definitionId, Is.EqualTo(card.TopDefinition.CardId));
        }

        [Test]
        public void FullLinePlayMovesChosenOccupantToRemovalBeforeEntry()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            for (int index = 0; index < 4; index++)
            {
                PlayRuleFixture.AddEnergy(
                    player,
                    $"occupied-{index}",
                    "UA44BT/EVA-1-085R");
            }

            CardState card = PlayRuleFixture.AddHand(
                player,
                "replacement-entry",
                "UA44BT/EVA-1-071R");
            string removedId = player.EnergyLine[2].TopInstanceId;

            CommandResult result = PlayRuleFixture.Process(
                state,
                "replace-full-line",
                new PlayCharacterCommand(
                    card.InstanceId,
                    CardZone.EnergyLine,
                    removedId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.EnergyLine, Has.Count.EqualTo(4));
            Assert.That(player.EnergyLine.Select(item => item.TopInstanceId),
                Does.Contain(card.InstanceId));
            Assert.That(player.Removed.Select(item => item.TopInstanceId),
                Does.Contain(removedId));
            Assert.That(player.Outside.Select(item => item.TopInstanceId),
                Does.Not.Contain(removedId));
        }

        [Test]
        public void ReplacementReturnsEveryPhysicalCardToItsOwnOwner()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState actor = state.Player(0);
            PlayerMatchState other = state.Player(1);
            for (int index = 0; index < 3; index++)
            {
                PlayRuleFixture.AddEnergy(actor, "owner-energy-" + index,
                    "UA44BT/EVA-1-085R");
            }

            CardDefinition baseDefinition = PlayRuleFixture.Definition(
                "TEST/foreign-base", CardType.Character,
                name: "foreign base");
            var host = new CardState(
                "foreign-base", baseDefinition, other.Id,
                CardZone.FrontLine)
            {
                Controller = actor.Id,
                Slot = 0
            };
            var raidDefinition = new CardDefinition(
                "TEST/owned-raid", CardType.Character, 4000, 1,
                EnergyRequirement.None, EnergyRequirement.None,
                "-", "-", TriggerKind.None, string.Empty,
                new[] { Keyword.Raid }, "owned raid",
                new RaidRequirement(
                    RaidRequirementKind.Name, "foreign base"));
            var raidTop = new CardState(
                "owned-raid-top", raidDefinition, actor.Id, CardZone.Hand);
            host.AddRaidLayer(raidTop);
            host.Controller = actor.Id;
            var hidden = new CardState(
                "foreign-hidden",
                PlayRuleFixture.Definition(
                    "TEST/foreign-hidden", CardType.Character),
                other.Id,
                CardZone.Outside);
            host.AttachFaceDown(hidden);
            actor.FrontLine.Add(host);
            for (int index = 1; index < 4; index++)
            {
                CardState filler = PlayRuleFixture.AddFront(
                    actor,
                    "owner-filler-" + index,
                    PlayRuleFixture.Definition(
                        "TEST/owner-filler-" + index,
                        CardType.Character));
                Assert.That(filler.Slot, Is.EqualTo(index));
            }

            CardState incoming = PlayRuleFixture.AddHand(
                actor,
                "owner-replacement",
                "UA44BT/EVA-1-071R");

            CommandResult result = PlayRuleFixture.Process(
                state,
                "replacement-owner-dispatch",
                new PlayCharacterCommand(
                    incoming.TopInstanceId,
                    CardZone.FrontLine,
                    host.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(actor.Removed.Select(card => card.TopInstanceId),
                Does.Contain(raidTop.TopInstanceId));
            Assert.That(other.Outside.Select(card => card.TopInstanceId),
                Does.Contain(host.InstanceId));
            Assert.That(other.Outside.Select(card => card.TopInstanceId),
                Does.Contain(hidden.TopInstanceId));
            Assert.That(actor.Outside.Select(card => card.TopInstanceId),
                Does.Not.Contain(host.InstanceId));
            Assert.That(actor.Outside.Select(card => card.TopInstanceId),
                Does.Not.Contain(hidden.TopInstanceId));
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        public void FailedFullLinePlayDoesNotRemoveOccupantOrRestAp()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(0);
            PlayerMatchState player = state.Player(0);
            for (int index = 0; index < 4; index++)
            {
                PlayRuleFixture.AddEnergy(
                    player,
                    $"occupied-{index}",
                    "UA44BT/EVA-1-085R");
            }

            CardState card = PlayRuleFixture.AddHand(
                player,
                "unaffordable",
                "UA44BT/EVA-1-071R");
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "failed-replacement",
                new PlayCharacterCommand(
                    card.InstanceId,
                    CardZone.EnergyLine,
                    player.EnergyLine[0].TopInstanceId));

            Assert.That(result.Reason,
                Is.EqualTo(RejectReason.InsufficientActionPoints));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void OppositeDirectionMovesResolveSimultaneouslyWhenStepReturns()
        {
            MatchState state = PlayRuleFixture.CreateMovePhaseState();
            PlayerMatchState player = state.Player(0);
            CardDefinition normal = PlayRuleFixture.Definition(
                "TEST/NORMAL",
                CardType.Character);
            CardDefinition step = PlayRuleFixture.Definition(
                "TEST/STEP",
                CardType.Character,
                keywords: new[] { Keyword.Step });

            for (int index = 0; index < 4; index++)
            {
                PlayRuleFixture.AddEnergy(
                    player,
                    $"energy-{index}",
                    normal);
                PlayRuleFixture.AddFront(
                    player,
                    $"front-{index}",
                    index == 0 ? step : normal);
            }

            string movingForward = player.EnergyLine[0].TopInstanceId;
            string steppingBack = player.FrontLine[0].TopInstanceId;

            CommandResult result = PlayRuleFixture.Process(
                state,
                "simultaneous-swap",
                new MoveCardsCommand(new[]
                {
                    new MoveSelection(movingForward, CardZone.FrontLine),
                    new MoveSelection(steppingBack, CardZone.EnergyLine)
                }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.FrontLine.Select(item => item.TopInstanceId),
                Does.Contain(movingForward));
            Assert.That(player.EnergyLine.Select(item => item.TopInstanceId),
                Does.Contain(steppingBack));
            Assert.That(player.FrontLine, Has.Count.EqualTo(4));
            Assert.That(player.EnergyLine, Has.Count.EqualTo(4));
        }

        [Test]
        public void NonStepFrontToEnergyMoveRejectsAtomically()
        {
            MatchState state = PlayRuleFixture.CreateMovePhaseState();
            PlayerMatchState player = state.Player(0);
            CardState card = PlayRuleFixture.AddFront(
                player,
                "not-step",
                PlayRuleFixture.Definition("TEST/NOT-STEP", CardType.Character));
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = PlayRuleFixture.Process(
                state,
                "illegal-return",
                new MoveCardsCommand(new[]
                {
                    new MoveSelection(card.TopInstanceId, CardZone.EnergyLine)
                }));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void ExplicitMoveSlotPlacesCardInRequestedEmptySlot()
        {
            MatchState state = PlayRuleFixture.CreateMovePhaseState();
            PlayerMatchState player = state.Player(0);
            CardState moving = PlayRuleFixture.AddEnergy(player, "moving",
                PlayRuleFixture.Definition("TEST/MOVING", CardType.Character));

            CommandResult result = PlayRuleFixture.Process(state,
                "explicit-slot-move", new MoveCardsCommand(new[]
                {
                    new MoveSelection(moving.TopInstanceId,
                        CardZone.FrontLine, targetSlot: 2)
                }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(player.FrontLine.Single().Slot, Is.EqualTo(2));
        }
    }

    internal static class PlayRuleFixture
    {
        private static readonly MatchCommandProcessor Processor =
            new MatchCommandProcessor();

        public static MatchState CreateMainPhaseState(int actionPoints)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            UAPhaseEngine.Advance(state, state.ActivePlayer);
            ClearPlayer(state.Player(0));
            SetActionPoints(state.Player(0), actionPoints);
            return state;
        }

        public static MatchState CreateMovePhaseState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            ClearPlayer(state.Player(0));
            return state;
        }

        public static CommandResult Process(
            MatchState state,
            string actionId,
            MatchCommand command)
        {
            return Processor.Process(
                state,
                state.ActivePlayer,
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        public static void ResolveRaidPosition(MatchState state,
            bool moveToFront = true)
        {
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("system.raid.position"));
            Assert.That(session.TryResolveTokens(session.CandidateTokens,
                out string[] options), Is.True);
            Assert.That(Process(state, "raid-position-" + session.Id,
                new ChooseOptionCommand(session.Id,
                    session.CandidateTokens[Array.IndexOf(options,
                        moveToFront ? "move" : "stay")])).Accepted, Is.True);
        }

        public static CardState AddHand(
            PlayerMatchState player,
            string instanceId,
            string definitionId)
        {
            return AddHand(
                player,
                instanceId,
                EvaRedFixture.CreateDeck().Catalog[definitionId]);
        }

        public static CardState AddHand(
            PlayerMatchState player,
            string instanceId,
            CardDefinition definition)
        {
            var card = new CardState(
                instanceId,
                definition,
                player.Id,
                CardZone.Hand);
            player.Hand.Add(card);
            return card;
        }

        public static CardState AddEnergy(
            PlayerMatchState player,
            string instanceId,
            string definitionId)
        {
            return AddEnergy(
                player,
                instanceId,
                EvaRedFixture.CreateDeck().Catalog[definitionId]);
        }

        public static CardState AddEnergy(
            PlayerMatchState player,
            string instanceId,
            CardDefinition definition)
        {
            return AddLineCard(
                player,
                player.EnergyLine,
                instanceId,
                definition,
                CardZone.EnergyLine);
        }

        public static CardState AddFront(
            PlayerMatchState player,
            string instanceId,
            CardDefinition definition)
        {
            return AddLineCard(
                player,
                player.FrontLine,
                instanceId,
                definition,
                CardZone.FrontLine);
        }

        public static CardDefinition Definition(
            string cardId,
            CardType type,
            EnergyRequirement requiredEnergy = null,
            EnergyRequirement generatedEnergy = null,
            IEnumerable<Keyword> keywords = null,
            string name = "Test Card",
            string traits = "-")
        {
            return new CardDefinition(
                cardId,
                type,
                1000,
                1,
                requiredEnergy ?? EnergyRequirement.None,
                generatedEnergy ?? EnergyRequirement.None,
                traits,
                "-",
                TriggerKind.None,
                string.Empty,
                keywords,
                name);
        }

        public static void SetActionPoints(
            PlayerMatchState player,
            int available)
        {
            SetProperty(player, nameof(PlayerMatchState.MaximumActionPoints),
                Math.Max(available, 3));
            SetProperty(player, nameof(PlayerMatchState.AvailableActionPoints),
                available);
        }

        private static CardState AddLineCard(
            PlayerMatchState player,
            IList<CardState> line,
            string instanceId,
            CardDefinition definition,
            CardZone zone)
        {
            var card = new CardState(instanceId, definition, player.Id, zone)
            {
                Slot = line.Count,
                Orientation = CardOrientation.Active
            };
            line.Add(card);
            return card;
        }

        private static void ClearPlayer(PlayerMatchState player)
        {
            player.Deck.Clear();
            player.Hand.Clear();
            player.Life.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
        }

        private static void SetProperty(
            PlayerMatchState player,
            string name,
            int value)
        {
            typeof(PlayerMatchState).GetProperty(
                    name,
                    BindingFlags.Instance | BindingFlags.Public)
                ?.SetValue(player, value);
        }
    }
}
