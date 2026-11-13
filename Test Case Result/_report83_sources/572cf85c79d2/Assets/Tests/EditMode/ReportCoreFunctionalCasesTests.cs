using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class ReportCoreFunctionalCasesTests
    {
        private const string Rei = "UA44BT/EVA-1-069C";
        private const string DrawDiscard = "UA44BT/EVA-1-084C";

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        [Property("ReportCaseId", "UA_FUNC_006")]
        public void SetupAndOrderedMulligansPreserveAllFiftyPhysicalCards(bool redrawZero, bool redrawOne)
        {
            MatchState state = EvaRedFixture.CreateUnstartedMatch();
            string[][] original = state.Players.Select(p => p.Hand.Select(c => c.InstanceId).ToArray()).ToArray();
            foreach (PlayerMatchState player in state.Players)
            {
                Assert.That(player.Hand, Has.Count.EqualTo(7));
                Assert.That(player.Deck, Has.Count.EqualTo(43));
                Assert.That(player.Life, Is.Empty);
                Assert.That(player.FrontLine.Concat(player.EnergyLine).Concat(player.Outside).Concat(player.Removed), Is.Empty);
                AssertPhysicalCards(player);
            }
            Reject(state, 1, new DecideMulliganCommand(false), RejectReason.WrongPlayer);
            Accept(Send(state, 0, new DecideMulliganCommand(redrawZero)));
            Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.Mulligan));
            Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Player(1).Hand.Select(c => c.InstanceId), Is.EqualTo(original[1]));
            foreach (PlayerMatchState player in state.Players) { Assert.That(player.Life, Is.Empty); AssertPhysicalCards(player); }
            if (redrawZero)
            {
                Assert.That(state.Player(0).Hand.Select(c => c.InstanceId).Intersect(original[0]), Is.Empty);
                Assert.That(state.Player(0).Deck.Select(c => c.InstanceId), Is.SupersetOf(original[0]));
            }
            else Assert.That(state.Player(0).Hand.Select(c => c.InstanceId), Is.EqualTo(original[0]));

            Accept(Send(state, 1, new DecideMulliganCommand(redrawOne)));
            foreach (PlayerMatchState player in state.Players)
            {
                Assert.That(player.Hand, Has.Count.EqualTo(7));
                Assert.That(player.Life, Has.Count.EqualTo(7));
                Assert.That(player.Deck, Has.Count.EqualTo(36));
                AssertPhysicalCards(player);
            }
            if (redrawOne) Assert.That(state.Player(1).Hand.Select(c => c.InstanceId), Is.Not.EquivalentTo(original[1]));
            else Assert.That(state.Player(1).Hand.Select(c => c.InstanceId), Is.EquivalentTo(original[1]));
            if (redrawOne) Assert.That(state.Player(1).Hand.Select(c => c.InstanceId).Intersect(original[1]), Is.Empty);
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.Player(0).MaximumActionPoints, Is.EqualTo(1));
            Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(1));
            MatchStateInvariantValidator.AssertValid(state);
        }

        [TestCase(0, 1, 1)]
        [TestCase(0, 2, 2)]
        [TestCase(0, 3, 3)]
        [TestCase(0, 4, 3)]
        [TestCase(1, 1, 2)]
        [TestCase(1, 2, 2)]
        [TestCase(1, 3, 3)]
        [TestCase(1, 4, 3)]
        [Property("ReportCaseId", "UA_FUNC_006")]
        public void SetupResourceCurveCapsAtThreeAp(int player, int ownTurn, int expected)
        {
            Assert.That(MatchSetupEngine.RequiredAp(new PlayerId(player), ownTurn), Is.EqualTo(expected));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_FUNC_007")]
        public void OfficialPhaseFlowWaitsForExtraDrawDecisionAndStartsOpponentsTurn(bool extraDraw)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Reject(state, 0, new AdvancePhaseCommand());
            int hand = state.Player(0).Hand.Count;
            int ap = state.Player(0).AvailableActionPoints;
            Accept(Send(state, 0, new DecideExtraDrawCommand(extraDraw)));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(hand + (extraDraw ? 1 : 0)));
            Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(ap - (extraDraw ? 1 : 0)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
            foreach (UAPhase expected in new[] { UAPhase.Main, UAPhase.Attack, UAPhase.End })
            {
                Accept(Send(state, 0, new AdvancePhaseCommand()));
                Assert.That(state.Phase, Is.EqualTo(expected));
            }
            int opponentHand = state.Player(1).Hand.Count;
            Accept(Send(state, 0, new AdvancePhaseCommand()));
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(opponentHand + 1));
            Assert.That(state.Player(1).MaximumActionPoints, Is.EqualTo(2));
            Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
            Reject(state, 1, new AdvancePhaseCommand());
        }

        [Test]
        [Property("ReportCaseId", "UA_FUNC_007")]
        public void MandatoryHandLimitChoiceBlocksTurnPassUntilExactDiscard()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            MatchSetupEngine.DrawTop(state.Player(0)); MatchSetupEngine.DrawTop(state.Player(0));
            Accept(Send(state, 0, new DecideExtraDrawCommand(false)));
            for (int step = 0; step < 4; step++) Accept(Send(state, 0, new AdvancePhaseCommand()));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.End));
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Kind, Is.EqualTo(EffectSessionKind.HandLimit));
            Assert.That(session.RequiredSelectionCount, Is.EqualTo(1));
            Reject(state, 0, new AdvancePhaseCommand());
            Reject(state, 0, new ResolveHandLimitCommand(session.Id, Array.Empty<string>()));
            Accept(Send(state, 0, new ResolveHandLimitCommand(session.Id, session.CandidateTokens.Take(1))));
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(8));
            Assert.That(state.Player(0).Removed, Has.Count.EqualTo(1));
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
        }

        [Test]
        [Property("ReportCaseId", "UA_FUNC_007")]
        public void MandatoryCardEffectChoiceBlocksPhaseUntilResolved()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(3);
            CardState source = PlayRuleFixture.AddHand(state.Player(0), "report-core-effect", DrawDiscard);
            CardState discard = PlayRuleFixture.AddHand(state.Player(0), "report-core-discard", Rei);
            Accept(Send(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("eva.084.on-play.discard"));
            Reject(state, 0, new AdvancePhaseCommand());
            Reject(state, 0, new ChooseCardsCommand(session.Id, Array.Empty<string>()));
            Accept(Send(state, 0, new ChooseCardsCommand(session.Id, new[] { session.TokenFor(discard.TopInstanceId) })));
            Assert.That(state.PendingEffectSession, Is.Null);
            Accept(Send(state, 0, new AdvancePhaseCommand()));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
        }

        [TestCase(CardZone.FrontLine)]
        [TestCase(CardZone.EnergyLine)]
        [Property("ReportCaseId", "UA_FUNC_008")]
        public void LegalPlayPaysPrintedApAndChecksEnergyWithoutConsumingIt(CardZone line)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(3);
            CardState battery = Battery(state.Player(0), 2, UAColor.Red);
            CardState source = PlayRuleFixture.AddHand(state.Player(0), "report-core-play", Character("play", 2, 2));
            int energy = UAEnergyCalculator.Calculate(state.Player(0)).Total;
            Accept(Send(state, 0, new PlayCharacterCommand(source.TopInstanceId, line)));
            Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(1));
            Assert.That(state.Player(0).Hand, Is.Empty);
            CardState played = EvaRuleCards.FindField(state.Player(0), source.TopInstanceId);
            Assert.That(played.Zone, Is.EqualTo(line));
            Assert.That(played.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Total, Is.EqualTo(energy));
            Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Colors[UAColor.Red], Is.EqualTo(2));
            Assert.That(EvaRuleCards.FindField(state.Player(0), battery.TopInstanceId).Orientation, Is.EqualTo(CardOrientation.Active));
        }

        [TestCase("no-ap")]
        [TestCase("short-ap")]
        [TestCase("short-total-energy")]
        [TestCase("wrong-colour")]
        [Property("ReportCaseId", "UA_FUNC_008")]
        public void InsufficientResourcesRejectBeforeAnyPaymentOrCardMovement(string invalid)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(invalid == "no-ap" ? 0 : invalid == "short-ap" ? 1 : 3);
            Battery(state.Player(0), invalid == "short-total-energy" ? 1 : 2, invalid == "wrong-colour" ? UAColor.Blue : UAColor.Red);
            CardState source = PlayRuleFixture.AddHand(state.Player(0), "report-core-rejected-play", Character("expensive", 2, 2));
            Reject(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine),
                invalid == "no-ap" || invalid == "short-ap" ? RejectReason.InsufficientActionPoints : RejectReason.InsufficientEnergy);
            Assert.That(state.Player(0).Hand.Single().TopInstanceId, Is.EqualTo(source.TopInstanceId));
            Assert.That(state.Player(0).FrontLine, Is.Empty);
        }

        [TestCase("wrong-player", RejectReason.WrongPlayer)]
        [TestCase("wrong-phase", RejectReason.WrongPhase)]
        [TestCase("duplicate", RejectReason.DuplicateAction)]
        [TestCase("outdated", RejectReason.StaleRevision)]
        [TestCase("invalid-target", RejectReason.InvalidTarget)]
        [Property("ReportCaseId", "UA_FUNC_009")]
        public void InvalidGameplayCommandLeavesAuthoritativeStateByteEquivalent(string invalid, RejectReason expected)
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(3);
            CardState source = PlayRuleFixture.AddHand(state.Player(0), "report-core-command-card", Character("command", 0, 1));
            MatchCommandEnvelope envelope;
            int seat = invalid == "wrong-player" ? 1 : 0;
            if (invalid == "duplicate" || invalid == "outdated")
            {
                var accepted = Envelope(state, new AdvancePhaseCommand(), "report-core-first");
                Accept(new MatchCommandProcessor().Process(state, new PlayerId(0), accepted));
                envelope = invalid == "duplicate" ? accepted
                    : new MatchCommandEnvelope(state.MatchId, "report-core-old-revision", state.Revision - 1, new AdvancePhaseCommand());
            }
            else
            {
                if (invalid == "wrong-phase") state.Phase = UAPhase.Attack;
                envelope = Envelope(state, new PlayCharacterCommand(invalid == "invalid-target" ? "missing-character" : source.TopInstanceId, CardZone.FrontLine));
            }
            string before = CanonicalStateWriter.Write(state);
            CommandResult result = new MatchCommandProcessor().Process(state, new PlayerId(seat), envelope);
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(expected));
            Assert.That(result.Events, Is.Empty);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        [Property("ReportCaseId", "UA_FUNC_010")]
        public void VictoryWaitsForLastLifeConfirmationThenRejectsFurtherGameplay()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(3);
            state.Phase = UAPhase.Attack;
            state.Player(1).Life.Clear();
            state.Player(1).Life.Add(new CardState("report-core-final-life", EvaRedFixture.CreateDeck().Catalog[Rei], new PlayerId(1), CardZone.Life));
            CardState attacker = PlayRuleFixture.AddFront(state.Player(0), "report-core-attacker", Character("attacker", 0, 1));
            Accept(Send(state, 0, new DeclareAttackCommand(attacker.TopInstanceId)));
            Assert.That(EvaRuleCards.FindField(state.Player(0), attacker.TopInstanceId).Orientation, Is.EqualTo(CardOrientation.Rested));
            EffectSessionState life = state.PendingEffectSession;
            Accept(Send(state, 0, new SelectLifeCardsCommand(life.Id, life.CandidateTokens.Take(1))));
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId, Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Accept(Send(state, 1, new ChooseCardsCommand(choose.Id, choose.CandidateTokens.Take(1))));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(confirm.RuleId, Is.EqualTo(UATriggerEngine.LifeCardSidelineRuleId));
            Accept(Send(state, 1, new ChooseOptionCommand(confirm.Id, confirm.CandidateTokens.Single())));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.WinnerPlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Reject(state, 0, new AdvancePhaseCommand(), RejectReason.InvalidState);
            Reject(state, 0, new DeclareAttackCommand(attacker.TopInstanceId), RejectReason.InvalidState);
            Reject(state, 0, new ActivateMainCommand(attacker.TopInstanceId));
            MatchStateInvariantValidator.AssertValid(state);
        }

        private static void AssertPhysicalCards(PlayerMatchState player)
        {
            string[] ids = player.Deck.Concat(player.Hand).Concat(player.Life).Concat(player.RevealedLife)
                .Concat(player.FrontLine).Concat(player.EnergyLine).Concat(player.Outside).Concat(player.Removed)
                .SelectMany(c => c.RaidStack.Select(layer => layer.InstanceId)).ToArray();
            Assert.That(ids, Has.Length.EqualTo(50));
            Assert.That(ids.Distinct().Count(), Is.EqualTo(50));
            Assert.That(ids, Is.EquivalentTo(Enumerable.Range(0, 50).Select(index => "p" + player.Id.Value + "-c" + index)));
        }

        private static CardDefinition Character(string id, int required, int ap)
        {
            return new CardDefinition("TEST/report-core-" + id, CardType.Character, 3000, ap,
                new EnergyRequirement(required, required == 0 ? new Dictionary<UAColor, int>() : new Dictionary<UAColor, int> { [UAColor.Red] = 1 }),
                EnergyRequirement.None, "-", "-", TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "report core " + id);
        }

        private static CardState Battery(PlayerMatchState player, int amount, UAColor color)
        {
            return PlayRuleFixture.AddEnergy(player, "report-core-battery", PlayRuleFixture.Definition("TEST/report-core-battery", CardType.Character,
                generatedEnergy: new EnergyRequirement(amount, new Dictionary<UAColor, int> { [color] = amount })));
        }

        private static MatchCommandEnvelope Envelope(MatchState state, MatchCommand command, string action = null)
        {
            return new MatchCommandEnvelope(state.MatchId, action ?? "report-core-" + Guid.NewGuid().ToString("N"), state.Revision, command);
        }

        private static CommandResult Send(MatchState state, int seat, MatchCommand command)
        { return new MatchCommandProcessor().Process(state, new PlayerId(seat), Envelope(state, command)); }

        private static void Accept(CommandResult result) { Assert.That(result.Accepted, Is.True, result.Reason.ToString()); }

        private static void Reject(MatchState state, int seat, MatchCommand command, RejectReason? reason = null)
        {
            string before = CanonicalStateWriter.Write(state);
            CommandResult result = Send(state, seat, command);
            Assert.That(result.Accepted, Is.False);
            if (reason.HasValue) Assert.That(result.Reason, Is.EqualTo(reason.Value));
            Assert.That(result.Events, Is.Empty);
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }
    }
}
