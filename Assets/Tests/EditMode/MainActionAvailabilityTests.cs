using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class MainActionAvailabilityTests
    {
        [Test]
        public void FindsNormalReplacementAndRaidRoutesWithoutUnaffordableEvents()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(0);
            PlayerMatchState player = state.Player(0);
            AddWindBreakerFields(player);
            CardState baseCard = AddBase(player, "raid-base");
            FillLine(player, CardZone.EnergyLine, 2);
            CardState normal = PlayRuleFixture.AddHand(player, "normal",
                CharacterDefinition("TEST/NORMAL", 0));
            CardState raid = PlayRuleFixture.AddHand(player, "wbk-024",
                RaidDefinition("UA38BT/WBK-1-024R", "Base", 1));
            CardState gameEvent = PlayRuleFixture.AddHand(player, "event",
                PlayRuleFixture.Definition("TEST/EVENT", CardType.Event));
            var engine = new UAPlayEngine();
            RuleResult normalWithoutReplacement = engine.TryPlayCharacter(
                state.DeepClone(), player.Id, normal.TopInstanceId,
                CardZone.FrontLine);
            RuleResult normalWithReplacement = engine.TryPlayCharacter(
                state.DeepClone(), player.Id, normal.TopInstanceId,
                CardZone.FrontLine, player.FrontLine[0].TopInstanceId);
            RuleResult wbkNormal = engine.TryPlayCharacter(
                state.DeepClone(), player.Id, raid.TopInstanceId,
                CardZone.FrontLine, player.FrontLine[0].TopInstanceId);
            RuleResult wbkRaid = engine.TryRaid(state.DeepClone(), player.Id,
                raid.TopInstanceId, baseCard.TopInstanceId,
                player.FrontLine[0].TopInstanceId);

            Assert.That(normalWithoutReplacement.Accepted, Is.False);
            Assert.That(normalWithReplacement.Accepted, Is.True);
            Assert.That(wbkNormal.Reason,
                Is.EqualTo(RejectReason.InsufficientActionPoints));
            Assert.That(wbkRaid.Accepted, Is.True);

            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, player.Id);

            Assert.That(availability.PlayableHandInstanceIds,
                Does.Contain(normal.TopInstanceId));
            Assert.That(availability.PlayableHandInstanceIds,
                Does.Contain(raid.TopInstanceId));
            Assert.That(availability.PlayableHandInstanceIds,
                Does.Not.Contain(gameEvent.TopInstanceId));
        }

        [TestCase(1, 3, true, true)]
        [TestCase(0, 3, true, false)]
        [TestCase(1, 2, true, false)]
        [TestCase(1, 3, false, false)]
        public void EventAvailabilityUsesActualCostsAndPrintedConditions(
            int actionPoints, int energyCards, bool hasShinji, bool expected)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(actionPoints);
            PlayerMatchState player = state.Player(0);
            for (int index = 0; index < energyCards; index++)
                PlayRuleFixture.AddEnergy(player, "energy-" + index,
                    "UA44BT/EVA-1-093C");
            if (hasShinji)
                PlayRuleFixture.AddFront(player, "shinji",
                    EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-074U"]);
            CardState card = PlayRuleFixture.AddHand(player, "event-094",
                "UA44BT/EVA-1-094C");
            string before = CanonicalStateWriter.Write(state);

            Assert.That(new UAPlayEngine().TryPlayEvent(state.DeepClone(),
                player.Id, card.TopInstanceId).Accepted, Is.EqualTo(expected));
            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, player.Id);

            Assert.That(availability.PlayableHandInstanceIds.Contains(
                card.TopInstanceId), Is.EqualTo(expected));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, player.Id);
            Assert.That(snapshot.PlayableHandInstanceIds.Contains(
                card.TopInstanceId), Is.EqualTo(expected));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, player.Id),
                Is.Empty);
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(1))
                .PlayableHandInstanceIds, Is.Empty);
        }

        [Test]
        public void UsesEva031AndWbk024EffectiveCosts()
        {
            MatchState evaState = PlayRuleFixture.CreateMainPhaseState(1);
            CardState eva031 = PlayRuleFixture.AddHand(evaState.Player(0),
                "eva-031", new CardDefinition("UA44BT/EVA-1-031R",
                    CardType.Character, 1000, 1,
                    new EnergyRequirement(2,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Purple] = 2
                        }),
                    EnergyRequirement.None, "-", "-", TriggerKind.None,
                    string.Empty, null, "Eva 031"));

            Assert.That(UAMainActionAvailability.Evaluate(
                    evaState, new PlayerId(0)).PlayableHandInstanceIds,
                Does.Contain(eva031.TopInstanceId));

            MatchState wbkState = PlayRuleFixture.CreateMainPhaseState(0);
            PlayerMatchState player = wbkState.Player(0);
            AddWindBreakerFields(player);
            AddBase(player, "wbk-base");
            CardState wbk024 = PlayRuleFixture.AddHand(player, "wbk-024",
                RaidDefinition("UA38BT/WBK-1-024R", "Base", 1));

            Assert.That(UAMainActionAvailability.Evaluate(
                    wbkState, player.Id).PlayableHandInstanceIds,
                Does.Contain(wbk024.TopInstanceId));
        }

        [Test]
        public void FindsFieldNormalAndReplacementRoutes()
        {
            MatchState normalState = PlayRuleFixture.CreateMainPhaseState(1);
            CardState normalField = PlayRuleFixture.AddHand(
                normalState.Player(0), "normal-field",
                PlayRuleFixture.Definition("TEST/NORMAL-FIELD",
                    CardType.Field));
            var engine = new UAPlayEngine();

            Assert.That(engine.TryPlayField(normalState.DeepClone(),
                    new PlayerId(0), normalField.TopInstanceId,
                    CardZone.EnergyLine).Accepted, Is.True);
            Assert.That(UAMainActionAvailability.Evaluate(
                    normalState, new PlayerId(0)).PlayableHandInstanceIds,
                Does.Contain(normalField.TopInstanceId));

            MatchState replacementState = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = replacementState.Player(0);
            FillLine(player, CardZone.EnergyLine, 4);
            CardState replacementField = PlayRuleFixture.AddHand(player,
                "replacement-field", PlayRuleFixture.Definition(
                    "TEST/REPLACEMENT-FIELD", CardType.Field));

            Assert.That(engine.TryPlayField(replacementState.DeepClone(),
                    player.Id, replacementField.TopInstanceId,
                    CardZone.EnergyLine).Accepted, Is.False);
            Assert.That(engine.TryPlayField(replacementState.DeepClone(),
                    player.Id, replacementField.TopInstanceId,
                    CardZone.EnergyLine,
                    player.EnergyLine[0].TopInstanceId).Accepted, Is.True);
            Assert.That(UAMainActionAvailability.Evaluate(replacementState,
                    player.Id).PlayableHandInstanceIds,
                Does.Contain(replacementField.TopInstanceId));
        }

        [Test]
        public void FindsEva071AndEva080OnlyWhenTheirActivateMainEntryAccepts()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            CardState eva071 = PlayRuleFixture.AddEnergy(player, "eva-071",
                "UA44BT/EVA-1-071R");
            CardState inactiveEva080 = PlayRuleFixture.AddEnergy(player,
                "eva-080-energy", "UA44BT/EVA-1-080SR★");

            Assert.That(UAMainActionAvailability.Evaluate(state, player.Id)
                    .ActivatableMainInstanceIds,
                Is.Empty);

            AddOutsideRei(player, "rei-zero", 0);
            AddOutsideRei(player, "rei-two", 2);
            CardState eva080 = PlayRuleFixture.AddFront(player,
                "eva-080-front-base", PlayRuleFixture.Definition(
                    "TEST/EVA-080-BASE", CardType.Character));
            eva080.AddRaidLayer(new CardState("eva-080-front",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-080SR★"],
                player.Id, CardZone.Hand));
            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, player.Id);

            Assert.That(availability.ActivatableMainInstanceIds,
                Does.Contain(eva071.TopInstanceId));
            Assert.That(availability.ActivatableMainInstanceIds,
                Does.Contain(eva080.TopInstanceId));
            Assert.That(availability.ActivatableMainInstanceIds,
                Does.Not.Contain(inactiveEva080.TopInstanceId));
        }

        [Test]
        public void FindsEva075InOutsideOnlyWhileItsRealActivationAccepts()
        {
            (MatchState valid, CardState validSource) = Eva075State();
            Assert.That(UAMainActionAvailability.Evaluate(valid,
                    new PlayerId(0)).ActivatableMainInstanceIds,
                Does.Contain(validSource.TopInstanceId));

            (MatchState shortHand, CardState shortHandSource) = Eva075State();
            shortHand.Player(0).Hand.RemoveAt(0);
            Assert.That(UAMainActionAvailability.Evaluate(shortHand,
                    new PlayerId(0)).ActivatableMainInstanceIds,
                Does.Not.Contain(shortHandSource.TopInstanceId));

            (MatchState noAp, CardState noApSource) = Eva075State();
            noAp.Player(0).AvailableActionPoints = 0;
            Assert.That(UAMainActionAvailability.Evaluate(noAp,
                    new PlayerId(0)).ActivatableMainInstanceIds,
                Does.Not.Contain(noApSource.TopInstanceId));

            (MatchState lowEnergy, CardState lowEnergySource) = Eva075State();
            lowEnergy.Player(0).EnergyLine.RemoveAt(0);
            Assert.That(UAMainActionAvailability.Evaluate(lowEnergy,
                    new PlayerId(0)).ActivatableMainInstanceIds,
                Does.Not.Contain(lowEnergySource.TopInstanceId));

            (MatchState fullLines, CardState fullLinesSource) = Eva075State();
            FillLine(fullLines.Player(0), CardZone.FrontLine, 4);
            Assert.That(UAMainActionAvailability.Evaluate(fullLines,
                    new PlayerId(0)).ActivatableMainInstanceIds,
                Does.Not.Contain(fullLinesSource.TopInstanceId));

            (MatchState wrongPhase, CardState wrongPhaseSource) = Eva075State();
            wrongPhase.Phase = UAPhase.Attack;
            Assert.That(UAMainActionAvailability.Evaluate(wrongPhase,
                    new PlayerId(0)).ActivatableMainInstanceIds,
                Does.Not.Contain(wrongPhaseSource.TopInstanceId));
            Assert.That(UAMainActionAvailability.Evaluate(valid,
                    new PlayerId(1)).ActivatableMainInstanceIds,
                Does.Not.Contain(validSource.TopInstanceId));
        }

        [Test]
        public void ReturnsEmptyOutsideAvailableMainActionState()
        {
            MatchState wrongPhase = StateWithPlayableHand();
            wrongPhase.Phase = UAPhase.Attack;
            AssertEmpty(wrongPhase);

            MatchState completed = StateWithPlayableHand();
            completed.Outcome = MatchOutcome.PlayerZeroWon;
            AssertEmpty(completed);

            MatchState pendingDecision = StateWithPlayableHand();
            pendingDecision.PendingDecision = new PendingDecisionState(
                DecisionKind.ExtraDraw, new PlayerId(0));
            AssertEmpty(pendingDecision);

            MatchState pendingSession = StateWithPlayableHand();
            pendingSession.PendingEffectSession = new EffectSessionState(
                "pending", new PlayerId(0), 0, Array.Empty<string>());
            AssertEmpty(pendingSession);
        }

        [Test]
        public void OpponentViewerGetsNoIds()
        {
            MatchState state = StateWithPlayableHand();

            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, new PlayerId(1));

            Assert.That(availability.PlayableHandInstanceIds, Is.Empty);
            Assert.That(availability.ActivatableMainInstanceIds, Is.Empty);
        }

        [Test]
        public void EvaluationDoesNotMutateCanonicalState()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            PlayRuleFixture.AddHand(player, "normal",
                PlayRuleFixture.Definition("TEST/NORMAL", CardType.Character));
            PlayRuleFixture.AddHand(player, "field",
                PlayRuleFixture.Definition("TEST/FIELD", CardType.Field));
            PlayRuleFixture.AddEnergy(player, "raid-base",
                PlayRuleFixture.Definition("TEST/BASE", CardType.Character,
                    name: "Base"));
            PlayRuleFixture.AddHand(player, "raid",
                RaidDefinition("TEST/RAID", "Base", 1));
            CardState eva080 = PlayRuleFixture.AddFront(player,
                "eva-080-base", PlayRuleFixture.Definition(
                    "TEST/EVA-080-BASE", CardType.Character));
            eva080.AddRaidLayer(new CardState("eva-080",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-080SR★"],
                player.Id, CardZone.Hand));
            CardState zeroAp = PlayRuleFixture.AddHand(player, "free-play",
                new CardDefinition("TEST/FREE-PLAY", CardType.Character, 1000,
                    0, EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                    TriggerKind.None, string.Empty, null, "Free Play"));
            player.RecordFreeHandPlay("Already Recorded");
            string[] freeHandBefore = player.FreeHandPlayNamesThisTurn.ToArray();
            string before = CanonicalStateWriter.Write(state);

            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, player.Id);

            Assert.That(availability.ActivatableMainInstanceIds,
                Does.Contain(eva080.TopInstanceId));
            Assert.That(availability.PlayableHandInstanceIds,
                Does.Contain(zeroAp.TopInstanceId));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            Assert.That(player.FreeHandPlayNamesThisTurn,
                Is.EqualTo(freeHandBefore));
        }

        private static void AssertEmpty(MatchState state)
        {
            string before = CanonicalStateWriter.Write(state);
            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, new PlayerId(0));
            Assert.That(availability.PlayableHandInstanceIds, Is.Empty);
            Assert.That(availability.ActivatableMainInstanceIds, Is.Empty);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        private static (MatchState state, CardState source) Eva075State()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            for (int index = 0; index < 4; index++)
            {
                PlayRuleFixture.AddEnergy(player, "eva075-energy-" + index,
                    "UA44BT/EVA-1-069C");
            }
            PlayRuleFixture.AddHand(player, "eva075-hand-a",
                "UA44BT/EVA-1-084C");
            PlayRuleFixture.AddHand(player, "eva075-hand-b",
                "UA44BT/EVA-1-085R");
            var source = new CardState("eva075-outside",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-075R"],
                player.Id, CardZone.Outside);
            player.Outside.Add(source);
            return (state, source);
        }

        private static MatchState StateWithPlayableHand()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayRuleFixture.AddHand(state.Player(0), "playable",
                PlayRuleFixture.Definition("TEST/PLAYABLE", CardType.Character));
            return state;
        }

        private static void FillLine(
            PlayerMatchState player,
            CardZone zone,
            int count)
        {
            for (int index = 0; index < count; index++)
            {
                CardDefinition definition = PlayRuleFixture.Definition(
                    "TEST/FILL-" + zone + "-" + index,
                    CardType.Character, name: "Fill " + index);
                if (zone == CardZone.FrontLine)
                {
                    PlayRuleFixture.AddFront(player,
                        "front-fill-" + index, definition);
                }
                else
                {
                    PlayRuleFixture.AddEnergy(player,
                        "energy-fill-" + index, definition);
                }
            }
        }

        private static CardState AddBase(PlayerMatchState player, string id)
        {
            return PlayRuleFixture.AddEnergy(player, id,
                PlayRuleFixture.Definition("TEST/BASE-" + id,
                    CardType.Character, name: "Base"));
        }

        private static void AddWindBreakerFields(PlayerMatchState player)
        {
            for (int index = 0; index < 5; index++)
            {
                CardDefinition field = PlayRuleFixture.Definition(
                    "TEST/WBK-" + index, CardType.Field,
                    name: "Field " + index, traits: "防風鈴");
                if (index < 4)
                {
                    PlayRuleFixture.AddFront(player, "wbk-front-" + index,
                        field);
                }
                else
                {
                    PlayRuleFixture.AddEnergy(player, "wbk-energy-" + index,
                        field);
                }
            }
        }

        private static CardState AddOutsideRei(
            PlayerMatchState player,
            string id,
            int energy)
        {
            var card = new CardState(id, PlayRuleFixture.Definition(
                "TEST/REI-" + id, CardType.Character,
                RedEnergy(energy),
                name: "綾波 レイ"), player.Id, CardZone.Outside);
            player.Outside.Add(card);
            return card;
        }

        private static EnergyRequirement RedEnergy(int total)
        {
            return new EnergyRequirement(total,
                new Dictionary<UAColor, int> { [UAColor.Red] = 1 });
        }

        private static CardDefinition CharacterDefinition(
            string cardId,
            int actionPoints)
        {
            return new CardDefinition(cardId, CardType.Character, 1000,
                actionPoints, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.None,
                string.Empty, null, "Character");
        }

        private static CardDefinition RaidDefinition(
            string cardId,
            string baseName,
            int actionPoints)
        {
            return new CardDefinition(cardId, CardType.Character, 1000,
                actionPoints, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.None,
                string.Empty, new[] { Keyword.Raid }, "Raider",
                new RaidRequirement(RaidRequirementKind.Name, baseName));
        }
    }
}
