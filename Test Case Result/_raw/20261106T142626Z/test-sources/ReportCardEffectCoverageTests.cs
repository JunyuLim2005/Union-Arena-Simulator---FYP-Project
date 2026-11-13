using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class ReportCardEffectCoverageTests
    {
        private const string Eva069 = "UA44BT/EVA-1-069C";
        private const string Eva070 = "UAPR/EVA-1-070U";
        private const string Eva074 = "UA44BT/EVA-1-074U";
        private const string Eva079 = "UAPR/EVA-1-079UR";
        private const string Eva093 = "UA44BT/EVA-1-093C";
        private const string Eva102 = "UA44ST/EVA-1-102R";
        private const string Eva105 = "UA44ST/EVA-1-105SR";

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [Property("ReportCaseId", "UA_EFFECT_070_03")]
        public void Eva070ReportCase03ShortDeckAndPrivateInspection(
            int deckCount, bool sidelineOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 1);
            CardState source = AddHand(player, Eva070);
            CardState[] looked = AddDeck(player, deckCount);

            AssertAccepted(Process(state, 0, "070-play",
                new PlayCharacterCommand(source.TopInstanceId, CardZone.EnergyLine)));
            if (deckCount == 0)
            {
                Assert.That(state.PendingEffectSession, Is.Null);
            }
            else
            {
                AssertPrivateSelection(state, 0, looked.Length);
                EffectSessionState choice = state.PendingEffectSession;
                string[] selected = sidelineOne
                    ? new[] { choice.TokenFor(looked[0].TopInstanceId) }
                    : Array.Empty<string>();
                AssertAccepted(Process(state, 0, "070-sideline",
                    new ChooseCardsCommand(choice.Id, selected)));

                CardState[] remaining = looked.Skip(sidelineOne ? 1 : 0)
                    .Reverse().ToArray();
                CompleteOrderIfPending(state, 0, remaining);
                Assert.That(player.Deck.Select(card => card.TopInstanceId),
                    Is.EqualTo(remaining.Select(card => card.TopInstanceId)));
                Assert.That(player.Outside.Select(card => card.TopInstanceId),
                    Is.EqualTo(sidelineOne
                        ? new[] { looked[0].TopInstanceId }
                        : Array.Empty<string>()));
            }

            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Removed, Is.Empty,
                "The printed Japanese effect says 場外 (Sideline), not Removal Area.");
            AssertConservation(player, looked);
            AssertPrivateSnapshots(state);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_070_04")]
        public void Eva070ReportCase04DrawTriggerDrawsOneWithoutOnPlay()
        {
            MatchState state = CreateTriggerState(Eva070);
            PlayerMatchState player = state.Player(1);
            CardState[] deck = AddDeck(player, 2);

            OpenCurrentTrigger(state);

            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Is.EqualTo(new[] { deck[0].TopInstanceId }));
            Assert.That(player.Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(new[] { deck[1].TopInstanceId }));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain("report-trigger"));
            Assert.That(player.RevealedLife, Is.Empty);
            Assert.That(player.Removed, Is.Empty);
            Assert.That(state.PendingEffectSession, Is.Null,
                "A Draw Trigger must not open the card's When Played inspection.");
            Assert.That(player.FrontLine.Concat(player.EnergyLine)
                .Any(card => card.TopInstanceId == "report-trigger"), Is.False);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [Property("ReportCaseId", "UA_EFFECT_102_02")]
        public void Eva102ReportCase02ShortDeckPreservesEveryCard(
            int deckCount, bool keepOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            CardState source = AddHand(player, Eva102);
            CardState[] looked = AddDeck(player, deckCount);

            AssertAccepted(Process(state, 0, "102-play",
                new PlayCharacterCommand(source.TopInstanceId, CardZone.EnergyLine)));
            if (deckCount > 0)
            {
                EffectSessionState choice = state.PendingEffectSession;
                Assert.That(choice.MaximumSelections, Is.EqualTo(deckCount));
                AssertAccepted(Process(state, 0, "102-keep",
                    new ChooseCardsCommand(choice.Id, keepOne
                        ? new[] { choice.TokenFor(looked[0].TopInstanceId) }
                        : Array.Empty<string>())));
                CompleteOrderIfPending(state, 0, keepOne ? looked : Array.Empty<CardState>());
            }

            Assert.That(player.Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(keepOne
                    ? looked.Select(card => card.TopInstanceId)
                    : Array.Empty<string>()));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Is.EquivalentTo(keepOne
                    ? Array.Empty<string>()
                    : looked.Select(card => card.TopInstanceId)));
            Assert.That(state.PendingEffectSession, Is.Null);
            AssertConservation(player, looked);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        [Property("ReportCaseId", "UA_EFFECT_093_03")]
        public void Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(
            int deckCount, bool takeOne)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 4);
            CardState source = AddHand(player, Eva093);
            CardState[] looked = AddDeck(player, deckCount, Eva105);

            AssertAccepted(Process(state, 0, "093-play",
                new PlayFieldCommand(source.TopInstanceId, CardZone.EnergyLine)));
            if (deckCount > 0)
            {
                EffectSessionState choice = state.PendingEffectSession;
                Assert.That(choice.CandidateInstanceIds,
                    Is.EqualTo(new[] { looked[0].TopInstanceId }));
                AssertAccepted(Process(state, 0, "093-select",
                    new ChooseCardsCommand(choice.Id, takeOne
                        ? new[] { choice.TokenFor(looked[0].TopInstanceId) }
                        : Array.Empty<string>())));
                CompleteOrderIfPending(state, 0,
                    looked.Skip(takeOne ? 1 : 0).Reverse().ToArray());
            }

            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Is.EqualTo(takeOne
                    ? new[] { looked[0].TopInstanceId }
                    : Array.Empty<string>()));
            Assert.That(player.Deck.Select(card => card.TopInstanceId),
                Is.EqualTo(looked.Skip(takeOne ? 1 : 0)
                    .Reverse().Select(card => card.TopInstanceId)));
            Assert.That(state.PendingEffectSession, Is.Null);
            AssertConservation(player, looked);
        }

        [TestCase("wrong-base")]
        [TestCase("insufficient-ap")]
        [TestCase("insufficient-energy")]
        [TestCase("invalid-move-replacement")]
        [Property("ReportCaseId", "UA_EFFECT_105_02")]
        public void Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges(string variation)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            if (variation != "insufficient-energy") AddEnergy(player, 4);
            if (variation == "insufficient-ap") player.AvailableActionPoints = 0;
            CardState baseCard = PlayRuleFixture.AddEnergy(player, "report-base",
                variation == "wrong-base" ? Eva074 : Eva069);
            CardState raidCard = AddHand(player, Eva105);
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, 0, "105-invalid-raid",
                new RaidCommand(raidCard.TopInstanceId, baseCard.TopInstanceId,
                    variation == "invalid-move-replacement" ? "missing-front-card" : null));

            Assert.That(result.Accepted, Is.False, variation);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before), variation);
            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Does.Contain(raidCard.TopInstanceId));
            Assert.That(baseCard.RaidStack, Has.Count.EqualTo(1));
        }

        [TestCase("hand")]
        [TestCase("raid-stay")]
        [TestCase("raid-move")]
        [TestCase("insufficient-energy")]
        [TestCase("wrong-base")]
        [Property("ReportCaseId", "UA_EFFECT_105_06")]
        public void Eva105ReportCase06RaidTriggerBranchesAndEligibility(string variation)
        {
            AssertRaidTriggerBranch(Eva105, Eva069, 4, variation);
        }

        [TestCase("hand")]
        [TestCase("raid-stay")]
        [TestCase("raid-move")]
        [TestCase("insufficient-energy")]
        [TestCase("wrong-base")]
        [Property("ReportCaseId", "UA_EFFECT_079_07")]
        public void Eva079ReportCase07RaidTriggerBranchesAndEligibility(string variation)
        {
            AssertRaidTriggerBranch(Eva079, Eva074, 7, variation);
        }

        private static void AssertRaidTriggerBranch(
            string cardId, string legalBaseId, int energy, string variation)
        {
            MatchState state = CreateTriggerState(cardId);
            PlayerMatchState player = state.Player(1);
            player.MaximumActionPoints = 3;
            player.AvailableActionPoints = 0;
            if (variation != "insufficient-energy") AddEnergy(player, energy);
            CardState baseCard = PlayRuleFixture.AddEnergy(player, "report-trigger-base",
                variation == "wrong-base"
                    ? (legalBaseId == Eva069 ? Eva074 : Eva069)
                    : legalBaseId);
            baseCard.Orientation = CardOrientation.Rested;
            OpenCurrentTrigger(state);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Kind, Is.EqualTo(EffectSessionKind.RaidTriggerChoice));
            bool unavailable = variation == "insufficient-energy" || variation == "wrong-base";
            if (unavailable)
            {
                Assert.That(session.CandidateInstanceIds.Any(value =>
                    RaidTriggerChoiceTokenCodec.TryDecode(value, out RaidTriggerChoiceToken decoded) &&
                    (decoded.Choice == RaidTriggerChoice.PerformRaidStay ||
                     decoded.Choice == RaidTriggerChoice.PerformRaidMoveToFront)), Is.False);
                string before = CanonicalStateWriter.Write(state);
                Assert.That(Process(state, 1, "forged-raid",
                    new ResolveRaidTriggerCommand(session.Id,
                        RaidTriggerChoiceTokenCodec.Encode(RaidTriggerChoice.PerformRaidStay,
                            baseCard.TopInstanceId, null))).Accepted, Is.False);
                Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            }

            RaidTriggerChoice requested = unavailable || variation == "hand"
                ? RaidTriggerChoice.AddToHand
                : variation == "raid-move"
                    ? RaidTriggerChoice.PerformRaidMoveToFront
                    : RaidTriggerChoice.PerformRaidStay;
            string token = session.TokenMatching(value =>
                RaidTriggerChoiceTokenCodec.TryDecode(value, out RaidTriggerChoiceToken decoded) &&
                decoded.Choice == requested);
            AssertAccepted(Process(state, 1, "resolve-raid-branch",
                new ResolveRaidTriggerCommand(session.Id, token)));

            Assert.That(player.RevealedLife, Is.Empty);
            Assert.That(player.AvailableActionPoints, Is.Zero,
                "A Raid Trigger must not require or spend a normal play AP.");
            Assert.That(state.PendingEffectSession, Is.Null);
            if (requested == RaidTriggerChoice.AddToHand)
            {
                Assert.That(player.Hand.Select(card => card.TopInstanceId),
                    Is.EqualTo(new[] { "report-trigger" }));
                Assert.That(baseCard.RaidStack, Has.Count.EqualTo(1));
            }
            else
            {
                CardState raided = player.FrontLine.Concat(player.EnergyLine)
                    .Single(card => card.TopInstanceId == "report-trigger");
                Assert.That(raided.TopDefinition.CardId, Is.EqualTo(cardId));
                Assert.That(raided.RaidStack, Has.Count.EqualTo(2));
                Assert.That(raided.Orientation, Is.EqualTo(CardOrientation.Active));
                Assert.That(raided.Zone, Is.EqualTo(requested == RaidTriggerChoice.PerformRaidMoveToFront
                    ? CardZone.FrontLine : CardZone.EnergyLine));
                Assert.That(player.Hand, Is.Empty);
            }
            MatchStateInvariantValidator.AssertValid(state);
        }

        private static MatchState CreateMainState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            foreach (PlayerMatchState player in state.Players)
            {
                player.Deck.Clear();
                player.Hand.Clear();
                player.Life.Clear();
                player.RevealedLife.Clear();
                player.FrontLine.Clear();
                player.EnergyLine.Clear();
                player.Outside.Clear();
                player.Removed.Clear();
                player.MaximumActionPoints = 3;
                player.AvailableActionPoints = 3;
                player.Life.Add(NewCard("report-life-" + player.Id.Value,
                    Eva069, player.Id, CardZone.Life));
            }
            state.ActivePlayer = new PlayerId(0);
            state.Phase = UAPhase.Main;
            state.PendingDecision = null;
            state.PendingEffectSession = null;
            return state;
        }

        private static MatchState CreateTriggerState(string cardId)
        {
            MatchState state = CreateMainState();
            state.Phase = UAPhase.Attack;
            CardState trigger = NewCard("report-trigger", cardId, new PlayerId(1), CardZone.RevealedLife);
            state.Player(1).RevealedLife.Add(trigger);
            state.PendingAttack = new PendingAttackState(new PlayerId(0), new PlayerId(1), "report-attacker");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(new PlayerId(0), new PlayerId(1),
                new[] { trigger.TopInstanceId });
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void OpenCurrentTrigger(MatchState state)
        {
            EffectSessionState choice = state.PendingEffectSession;
            AssertAccepted(Process(state, 1, "select-trigger",
                new ChooseCardsCommand(choice.Id, new[] { choice.TokenFor("report-trigger") })));
            EffectSessionState activation = state.PendingEffectSession;
            AssertAccepted(Process(state, 1, "activate-trigger",
                new ChooseOptionCommand(activation.Id, activation.CandidateTokens.Single())));
        }

        private static void CompleteOrderIfPending(MatchState state, int seat, CardState[] ordered)
        {
            if (state.PendingEffectSession == null) return;
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.ChoiceKind, Is.EqualTo(EffectChoiceKind.OrderCards));
            AssertAccepted(Process(state, seat, "order-cards",
                new OrderCardsCommand(session.Id,
                    ordered.Select(card => session.TokenFor(card.TopInstanceId)).ToArray())));
        }

        private static void AssertPrivateSelection(MatchState state, int seat, int count)
        {
            Assert.That(state.PendingEffectSession.CandidateInstanceIds, Has.Count.EqualTo(count));
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(seat)), Is.Not.Null);
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(1 - seat)), Is.Null);
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(1 - seat)).PendingEffectSession, Is.Null);
            AssertPrivateSnapshots(state);
        }

        private static void AssertPrivateSnapshots(MatchState state)
        {
            foreach (int seat in new[] { 0, 1 })
            {
                var viewer = new PlayerId(seat);
                Assert.That(SnapshotPrivacyScanner.Scan(PlayerSnapshotBuilder.Build(state, viewer),
                    state, viewer), Is.Empty);
            }
        }

        private static void AssertConservation(PlayerMatchState player, CardState[] looked)
        {
            var ids = new HashSet<string>(looked.Select(card => card.TopInstanceId));
            string[] actual = player.Deck.Concat(player.Hand).Concat(player.Outside).Concat(player.Removed)
                .Where(card => ids.Contains(card.TopInstanceId)).Select(card => card.TopInstanceId).ToArray();
            Assert.That(actual, Is.EquivalentTo(ids));
            Assert.That(actual.Distinct().Count(), Is.EqualTo(actual.Length));
        }

        private static CardState[] AddDeck(PlayerMatchState player, int count, string firstId = Eva069)
        {
            var cards = Enumerable.Range(0, count).Select(index =>
                NewCard("report-secret-" + index, index == 0 ? firstId : Eva069,
                    player.Id, CardZone.Deck)).ToArray();
            player.Deck.AddRange(cards);
            return cards;
        }

        private static CardState AddHand(PlayerMatchState player, string cardId)
        {
            return PlayRuleFixture.AddHand(player, "report-source-" + cardId, cardId);
        }

        private static CardState NewCard(string id, string cardId, PlayerId owner, CardZone zone)
        {
            return new CardState(id, EvaRedFixture.CreateDeck().Catalog[cardId], owner, zone);
        }

        private static void AddEnergy(PlayerMatchState player, int count)
        {
            var definition = new CardDefinition("TEST/report-energy", CardType.Character,
                1000, 0, EnergyRequirement.None,
                new EnergyRequirement(count, new Dictionary<UAColor, int> { [UAColor.Red] = count }),
                "-", "-", TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "report energy");
            PlayRuleFixture.AddEnergy(player, "report-energy", definition);
        }

        private static CommandResult Process(MatchState state, int seat, string action, MatchCommand command)
        {
            return new MatchCommandProcessor().Process(state, new PlayerId(seat),
                new MatchCommandEnvelope(state.MatchId, action, state.Revision, command));
        }

        private static void AssertAccepted(CommandResult result)
        {
            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
        }
    }
}
