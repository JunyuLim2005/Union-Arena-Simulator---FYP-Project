using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EvaRules069To085Tests
    {
        private const string Eva069 = "UA44BT/EVA-1-069C";
        private const string Eva071 = "UA44BT/EVA-1-071R";
        private const string Eva074 = "UA44BT/EVA-1-074U";
        private const string Eva075 = "UA44BT/EVA-1-075R";
        private const string Eva080 = "UA44BT/EVA-1-080SR★";
        private const string Eva084 = "UA44BT/EVA-1-084C";
        private const string Eva085 = "UA44BT/EVA-1-085R";
        private const string StarredEva085 = "UA44BT/EVA-1-085R★";

        [Test]
        public void RegistryStillMapsAllSevenExactTaskEightCardIds()
        {
            EvaRedRuleRegistry registry = EvaRedRuleRegistry.Create();

            Assert.That(registry.CardIds, Is.SupersetOf(new[]
            {
                Eva069, Eva071, Eva074, Eva075, Eva080, Eva084, Eva085
            }));
            Assert.That(registry.TryGetRule(Eva080, out EvaRedCardRule eva080),
                Is.True);
            Assert.That(registry.TryGetRule(
                "UA44BT/EVA-1-080SR", out EvaRedCardRule ordinaryEva080),
                Is.True);
            Assert.That(ordinaryEva080, Is.SameAs(eva080));
            Assert.That(registry.TryGetRule(Eva085, out EvaRedCardRule eva085),
                Is.True);
            Assert.That(registry.TryGetRule(
                StarredEva085, out EvaRedCardRule starredEva085), Is.True);
            Assert.That(starredEva085, Is.SameAs(eva085));
        }

        [Test]
        public void Eva069GeneratesOneRedEnergyOnceThenRetiresAtEndOfMain()
        {
            MatchState state = CreateMainState();
            CardState source = AddLineCard(state.Player(0), Eva069,
                CardZone.EnergyLine, CardOrientation.Active);

            CommandResult first = Process(state, 0, "069-first",
                new ActivateMainCommand(source.TopInstanceId));
            CommandResult second = Process(state, 0, "069-second",
                new ActivateMainCommand(source.TopInstanceId));

            Assert.That(first.Accepted, Is.True);
            source = EvaRuleCards.FindField(state.Player(0),
                source.TopInstanceId);
            Assert.That(source.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Total,
                Is.EqualTo(2));
            Assert.That(second.Accepted, Is.False);
            Assert.That(second.Reason, Is.EqualTo(RejectReason.OncePerTurnUsed));

            CommandResult advance = Process(state, 0, "069-end-main",
                new AdvancePhaseCommand());
            Assert.That(advance.Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.Player(0).Outside.Select(card => card.DefinitionId),
                Does.Contain(Eva069));
            Assert.That(state.Player(0).EnergyLine, Is.Empty);
        }

        [Test]
        public void Eva069CannotPayItsRestCostWhileAlreadyRested()
        {
            MatchState state = CreateMainState();
            CardState source = AddLineCard(state.Player(0), Eva069,
                CardZone.EnergyLine, CardOrientation.Rested);

            CommandResult result = Process(state, 0, "069-rested",
                new ActivateMainCommand(source.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(source.Modifiers, Is.Empty);
        }

        [Test]
        public void Eva071NullifiesImpactFromTheCharacterItBattles()
        {
            MatchState state = CreateAttackState();
            CardState attacker = AddSyntheticCharacter(
                state.Player(0), "impact-attacker", 4000,
                CardZone.FrontLine, Keyword.Impact, impactDamage: 1);
            CardState blocker = AddLineCard(state.Player(1), Eva071,
                CardZone.FrontLine, CardOrientation.Active);
            AddLife(state.Player(1), 1);

            OpenBlockerSelection(state, attacker, "071");
            CommandResult block = Process(state, 1, "071-block",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(block.Accepted, Is.True);
            Assert.That(state.Player(1).Outside.Select(card => card.DefinitionId),
                Does.Contain(Eva071));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void CharacterWithoutEva071RuleDoesNotNullifyImpact()
        {
            MatchState state = CreateAttackState();
            CardState attacker = AddSyntheticCharacter(
                state.Player(0), "impact-attacker", 4000,
                CardZone.FrontLine, Keyword.Impact, impactDamage: 1);
            CardState blocker = AddSyntheticCharacter(
                state.Player(1), "ordinary-blocker", 1000,
                CardZone.FrontLine);
            AddLife(state.Player(1), 1);

            OpenBlockerSelection(state, attacker, "071-boundary");
            CommandResult result = Process(state, 1, "071-boundary-block",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingAttack, Is.Not.Null);
            Assert.That(state.Player(1).Life, Is.Empty,
                "Impact equality reveals the existing reservation");
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(Process(state, 1, "071-boundary-choose",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.CandidateTokens.Single() })).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(confirm.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardSidelineRuleId));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(Process(state, 1, "071-boundary-confirm",
                new ChooseOptionCommand(confirm.Id,
                    confirm.CandidateTokens.Single())).Accepted, Is.True);
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.PendingAttack, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null,
                "The final life confirmation completes the Impact attack");
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
        }

        [Test]
        public void Eva071AddsRedEnergyUntilNextOwnTurnWhenTwoOutsideReiCostsDiffer()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddLineCard(player, Eva071,
                CardZone.EnergyLine, CardOrientation.Active);
            AddSyntheticOutsideRei(player, "rei-zero", 0);
            AddSyntheticOutsideRei(player, "rei-three", 3);

            CommandResult first = Process(state, 0, "071-energy",
                new ActivateMainCommand(source.TopInstanceId));
            CommandResult second = Process(state, 0, "071-energy-again",
                new ActivateMainCommand(source.TopInstanceId));

            Assert.That(first.Accepted, Is.True);
            Assert.That(UAEnergyCalculator.Calculate(player).Total,
                Is.EqualTo(2));
            source = EvaRuleCards.FindField(player, source.TopInstanceId);
            Assert.That(source.Modifiers.Single().Expiry,
                Is.EqualTo(EffectExpiry.NextTurnStart));
            Assert.That(second.Accepted, Is.False);
            Assert.That(second.Reason, Is.EqualTo(RejectReason.OncePerTurnUsed));
        }

        [Test]
        public void Eva071RequiresTwoDistinctPrintedEnergyValuesInOutside()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddLineCard(player, Eva071,
                CardZone.EnergyLine, CardOrientation.Active);
            AddSyntheticOutsideRei(player, "rei-two-a", 2);
            AddSyntheticOutsideRei(player, "rei-two-b", 2);

            CommandResult result = Process(state, 0, "071-same-cost",
                new ActivateMainCommand(source.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(source.Modifiers, Is.Empty);
        }

        [Test]
        public void Eva074CostsZeroEnergyWhenOwnFieldIsEmpty()
        {
            MatchState state = CreateMainState();
            CardState card = AddHandCard(state.Player(0), Eva074);

            CommandResult result = Process(state, 0, "074-empty",
                new PlayCharacterCommand(card.TopInstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine.Single().DefinitionId,
                Is.EqualTo(Eva074));
        }

        [Test]
        public void Eva074KeepsPrintedEnergyRequirementWhenOwnFieldIsNotEmpty()
        {
            MatchState state = CreateMainState();
            AddSyntheticCharacter(state.Player(0), "existing", 1000,
                CardZone.FrontLine);
            CardState card = AddHandCard(state.Player(0), Eva074);

            CommandResult result = Process(state, 0, "074-not-empty",
                new PlayCharacterCommand(card.TopInstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InsufficientEnergy));
            Assert.That(state.Player(0).Hand, Does.Contain(card));
        }

        [TestCase(Eva074)]
        [TestCase("UA44ST/EVA-1-102R")]
        public void EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn(
            string triggerCardId)
        {
            MatchState state = CreateTriggerState(triggerCardId);
            CardState target = AddSyntheticCharacter(state.Player(1),
                "active-target", 1000, CardZone.FrontLine);
            target.Orientation = CardOrientation.Rested;

            OpenCurrentTrigger(state);
            EffectSessionState targetSession = state.PendingEffectSession;
            Assert.That(targetSession, Is.Not.Null,
                "Confirming Active Trigger must open character selection.");
            Assert.That(targetSession.Kind,
                Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
            Assert.That(targetSession.CandidateTokens,
                Has.None.EqualTo(target.TopInstanceId));
            CommandResult resolve = Process(state, 1, "074-target",
                new ResolveTriggerTargetCommand(targetSession.Id,
                    targetSession.TokenFor(target.TopInstanceId)));

            Assert.That(resolve.Accepted, Is.True);
            target = EvaRuleCards.FindField(state.Player(1),
                target.TopInstanceId);
            Assert.That(target.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(target.Modifiers.Single().BPDelta, Is.EqualTo(3000));
            Assert.That(target.Modifiers.Single().Expiry,
                Is.EqualTo(EffectExpiry.EndOfTurn));
        }

        [Test]
        public void Eva074OnPlayCanInspectTopCardAndSendItOutsideWithOpaqueChoice()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddHandCard(player, Eva074);
            CardState top = AddDeckTop(player, Eva085);

            Assert.That(Process(state, 0, "074-play-look",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine)).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("eva.074.on-play.top"));
            Assert.That(session.CandidateTokens,
                Has.None.EqualTo(top.TopInstanceId));

            Assert.That(Process(state, 0, "074-outside-top",
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor(top.TopInstanceId) })).Accepted,
                Is.True);
            Assert.That(player.Deck, Is.Empty);
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Contain(top.TopInstanceId));
        }

        [Test]
        public void Eva074OnPlayMayLeaveInspectedCardOnTop()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddHandCard(player, Eva074);
            CardState top = AddDeckTop(player, Eva085);

            Process(state, 0, "074-play-keep",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine));
            EffectSessionState session = state.PendingEffectSession;
            CommandResult keep = Process(state, 0, "074-keep-top",
                new CancelOptionalChoiceCommand(session.Id));

            Assert.That(keep.Accepted, Is.True);
            Assert.That(player.Deck.Single().TopInstanceId,
                Is.EqualTo(top.TopInstanceId));
            Assert.That(player.Outside, Is.Empty);
        }

        [Test]
        public void Eva075OutsideActivationUsesOpaqueDiscardAndPlaysRestedForOneAp()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 4);
            CardState source = AddOutsideCard(player, Eva075);
            CardState first = AddHandCard(player, Eva084);
            CardState second = AddHandCard(player, Eva085);
            player.AvailableActionPoints = 1;
            player.MaximumActionPoints = 1;

            CommandResult activate = Process(state, 0, "075-activate",
                new ActivateMainCommand(source.TopInstanceId));
            Assert.That(activate.Accepted, Is.True);
            EffectSessionState line = state.PendingEffectSession;
            Assert.That(line.ChoiceKind, Is.EqualTo(EffectChoiceKind.Option));
            Assert.That(Process(state, 0, "075-line",
                new ChooseOptionCommand(line.Id,
                    OptionToken(line, "front"))).Accepted,
                Is.True);

            EffectSessionState discard = state.PendingEffectSession;
            Assert.That(discard.CandidateTokens,
                Has.None.EqualTo(first.TopInstanceId));
            CommandResult resolved = Process(state, 0, "075-discard",
                new ChooseCardsCommand(discard.Id,
                    discard.TokensFor(new[]
                    {
                        first.TopInstanceId, second.TopInstanceId
                    })));

            Assert.That(resolved.Accepted, Is.True);
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(player.Hand, Is.Empty);
            Assert.That(player.Outside.Select(card => card.DefinitionId),
                Is.EquivalentTo(new[] { Eva084, Eva085 }));
            Assert.That(player.FrontLine.Single().DefinitionId,
                Is.EqualTo(Eva075));
            Assert.That(player.FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
        }

        [Test]
        public void Eva075OutsideActivationRejectsBeforeMutationWithoutTwoDiscards()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 4);
            CardState source = AddOutsideCard(player, Eva075);
            AddHandCard(player, Eva084);
            int apBefore = player.AvailableActionPoints;

            CommandResult result = Process(state, 0, "075-short-hand",
                new ActivateMainCommand(source.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(player.Outside, Does.Contain(source));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(apBefore));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void Eva075ColorTriggerOnlyOffersPrintedBp2500OrLessEnemyFrontTarget()
        {
            MatchState state = CreateTriggerState(Eva075);
            CardState legal = AddSyntheticCharacter(state.Player(0),
                "legal-color-target", 2500, CardZone.FrontLine);
            CardState tooLarge = AddSyntheticCharacter(state.Player(0),
                "large-color-target", 3000, CardZone.FrontLine);

            OpenCurrentTrigger(state);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Kind,
                Is.EqualTo(EffectSessionKind.ColorTriggerTarget));
            Assert.That(session.CandidateInstanceIds,
                Is.EquivalentTo(new[] { legal.TopInstanceId }));

            CommandResult result = Process(state, 1, "075-color",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor(legal.TopInstanceId)));
            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(legal.TopInstanceId));
            Assert.That(state.Player(0).FrontLine.Select(card =>
                card.TopInstanceId), Does.Contain(tooLarge.TopInstanceId));
        }

        [Test]
        public void Eva075OnPlayMaySwapWithOwnCharacterInTheOtherLine()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 4);
            CardState otherLine = player.EnergyLine[0];
            CardState source = AddHandCard(player, Eva075);

            Assert.That(Process(state, 0, "075-play-swap",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine)).Accepted, Is.True);
            EffectSessionState swap = state.PendingEffectSession;
            Assert.That(swap.RuleId, Is.EqualTo("eva.075.on-play.swap"));
            Assert.That(swap.CandidateTokens,
                Has.None.EqualTo(otherLine.TopInstanceId));

            Assert.That(Process(state, 0, "075-swap-target",
                new ChooseCardsCommand(swap.Id,
                    new[] { swap.TokenFor(otherLine.TopInstanceId) })).Accepted,
                Is.True);
            Assert.That(player.EnergyLine.Single(card =>
                card.TopInstanceId == source.TopInstanceId).Zone,
                Is.EqualTo(CardZone.EnergyLine));
            Assert.That(player.FrontLine.Single(card =>
                card.TopInstanceId == otherLine.TopInstanceId).Zone,
                Is.EqualTo(CardZone.FrontLine));
        }

        [Test]
        public void Eva080RaidsNamedReiActiveIntoFrontLine()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 6);
            CardState baseCard = AddLineCard(player, Eva069,
                CardZone.EnergyLine, CardOrientation.Rested);
            CardState raid = AddHandCard(player, Eva080);

            CommandResult result = Process(state, 0, "080-raid",
                new RaidCommand(raid.TopInstanceId, baseCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            PlayRuleFixture.ResolveRaidPosition(state);
            Assert.That(player.FrontLine.Single().TopInstanceId,
                Is.EqualTo(raid.TopInstanceId));
            Assert.That(player.FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Active));
            Assert.That(player.FrontLine.Single().RaidAbilitiesEnabled, Is.True);
        }

        [Test]
        public void Eva080RejectsRaidAgainstCharacterWithoutPrintedReiName()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 6);
            CardState wrongBase = AddLineCard(player, Eva074,
                CardZone.FrontLine, CardOrientation.Active);
            CardState raid = AddHandCard(player, Eva080);

            CommandResult result = Process(state, 0, "080-wrong-base",
                new RaidCommand(raid.TopInstanceId,
                    wrongBase.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(player.Hand, Does.Contain(raid));
        }

        [Test]
        public void Eva080RaidTriggerOffersOpaqueHandOrEligibleRaidChoice()
        {
            MatchState state = CreateTriggerState(Eva080);
            AddRedEnergy(state.Player(1), 6);
            AddLineCard(state.Player(1), Eva069,
                CardZone.FrontLine, CardOrientation.Rested);

            OpenCurrentTrigger(state);

            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.RaidTriggerChoice));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.GreaterThan(1));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.None.EqualTo(Eva069));
        }

        [Test]
        public void Eva080FrontActivationRetiresSelfDrawsTwoAndMayRetireEnemyFront()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddRaidedEva080(player,
                CardZone.FrontLine, CardOrientation.Active);
            CardState firstDraw = AddDeckTop(player, Eva084);
            CardState secondDraw = AddDeckTop(player, Eva085);
            CardState enemy = AddSyntheticCharacter(state.Player(1),
                "080-enemy", 4000, CardZone.FrontLine);

            CommandResult activate = Process(state, 0, "080-activate",
                new ActivateMainCommand(source.TopInstanceId));
            Assert.That(activate.Accepted, Is.True);
            Assert.That(player.Outside.Select(card => card.DefinitionId),
                Does.Contain(Eva080));
            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Is.EquivalentTo(new[]
                {
                    secondDraw.TopInstanceId, firstDraw.TopInstanceId
                }));
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.RuleId, Is.EqualTo("eva.080.activate.target"));
            Assert.That(target.CandidateTokens,
                Has.None.EqualTo(enemy.TopInstanceId));

            Assert.That(Process(state, 0, "080-retire-target",
                new ChooseCardsCommand(target.Id,
                    new[] { target.TokenFor(enemy.TopInstanceId) })).Accepted,
                Is.True);
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(enemy.TopInstanceId));
            Assert.That(state.TimedEffects.Single().Expiry,
                Is.EqualTo(EffectExpiry.EndOfTurn));
        }

        [Test]
        public void Eva080DiscountWaitsForNextMatchingHandCharacterPerFaqQ1746()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 2);
            CardState source = AddRaidedEva080(player,
                CardZone.FrontLine, CardOrientation.Active);
            player.Deck.Clear();

            Assert.That(Process(state, 0, "080-discount-activate",
                new ActivateMainCommand(source.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);

            CardState nonMatching = AddSyntheticHandCharacter(player,
                "not-matching", "Other Pilot", 1, 1);
            Assert.That(Process(state, 0, "080-nonmatch-play",
                new PlayCharacterCommand(nonMatching.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            Assert.That(state.TimedEffects, Has.Count.EqualTo(1),
                "Q1746 says a nonmatching use must not consume the discount");

            player.AvailableActionPoints = 0;
            CardState matching = AddSyntheticHandCharacter(player,
                "matching-shinji", "碇 シンジ", 3, 1);
            CommandResult discounted = Process(state, 0, "080-match-play",
                new PlayCharacterCommand(matching.TopInstanceId,
                    CardZone.FrontLine));

            Assert.That(discounted.Accepted, Is.True,
                "printed red energy and AP are each reduced by one");
            Assert.That(state.TimedEffects, Is.Empty);
            Assert.That(player.FrontLine.Select(card => card.TopInstanceId),
                Does.Contain(matching.TopInstanceId));
        }

        [Test]
        public void Eva080ActivationRequiresSourceInFrontLine()
        {
            MatchState state = CreateMainState();
            CardState source = AddLineCard(state.Player(0), Eva080,
                CardZone.EnergyLine, CardOrientation.Active);

            CommandResult result = Process(state, 0, "080-energy-line",
                new ActivateMainCommand(source.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(state.Player(0).EnergyLine, Does.Contain(source));
        }

        [Test]
        public void MultipleEva080DiscountsStackOnAndExpireWithNextMatchingUse()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 1);
            CardState first = AddRaidedEva080(player,
                CardZone.FrontLine, CardOrientation.Active);
            CardState second = AddRaidedEva080(player,
                CardZone.FrontLine, CardOrientation.Active);
            player.Deck.Clear();

            Assert.That(Process(state, 0, "080-stack-first",
                new ActivateMainCommand(first.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(Process(state, 0, "080-stack-second",
                new ActivateMainCommand(second.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(state.TimedEffects, Has.Count.EqualTo(2));

            player.AvailableActionPoints = 0;
            CardState matching = AddSyntheticHandCharacter(player,
                "stacked-shinji", "碇 シンジ", 3, 2);
            CommandResult play = Process(state, 0, "080-stack-use",
                new PlayCharacterCommand(matching.TopInstanceId,
                    CardZone.FrontLine));

            Assert.That(play.Accepted, Is.True);
            Assert.That(state.TimedEffects, Is.Empty);
        }

        [Test]
        public void TimedCardRuleEffectsRequireUniqueIdsAndDefinedExpiry()
        {
            MatchState state = CreateMainState();
            state.TimedEffects.Add(new TimedEffectState(
                "duplicate-rule-effect", new PlayerId(0),
                EffectExpiry.EndOfTurn));
            state.TimedEffects.Add(new TimedEffectState(
                "duplicate-rule-effect", new PlayerId(0),
                EffectExpiry.EndOfTurn));

            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(state));
        }

        [Test]
        public void Eva084DrawsThenDiscardsThroughOpaqueSession()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddHandCard(player, Eva084);
            CardState drawn = AddDeckTop(player, Eva085);

            CommandResult play = Process(state, 0, "084-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine));
            Assert.That(play.Accepted, Is.True);
            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Does.Contain(drawn.TopInstanceId));
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("eva.084.on-play.discard"));
            Assert.That(session.CandidateTokens,
                Has.None.EqualTo(drawn.TopInstanceId));

            CommandResult discard = Process(state, 0, "084-discard",
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor(drawn.TopInstanceId) }));
            Assert.That(discard.Accepted, Is.True);
            Assert.That(player.Hand, Is.Empty);
            Assert.That(player.Outside.Single().DefinitionId,
                Is.EqualTo(Eva085));
        }

        [Test]
        public void Eva084WithNoDeckAndNoRemainingHandFinishesWithoutDeadSession()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState source = AddHandCard(player, Eva084);

            CommandResult result = Process(state, 0, "084-empty-deck",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Hand, Is.Empty);
        }

        [TestCase(Eva084)]
        [TestCase(Eva085)]
        public void EvaDrawTriggersDrawExactlyOneCard(string cardId)
        {
            MatchState state = CreateTriggerState(cardId);
            CardState top = AddDeckTop(state.Player(1), Eva069);

            OpenCurrentTrigger(state);

            Assert.That(state.Player(1).Hand.Select(card =>
                card.TopInstanceId), Does.Contain(top.TopInstanceId));
            Assert.That(state.Player(1).Deck, Is.Empty);
        }

        [Test]
        public void Eva085BuffChoiceExcludesSelfAndExpiresAtEndOfTurn()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState other = AddLineCard(player, Eva069,
                CardZone.EnergyLine, CardOrientation.Active);
            AddRedEnergy(player, 3);
            CardState source = AddHandCard(player, Eva085);

            Assert.That(Process(state, 0, "085-play-buff",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine)).Accepted, Is.True);
            ChooseOption(state, "085-option-buff", "buff");
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.CandidateInstanceIds,
                Does.Contain(other.TopInstanceId));
            Assert.That(target.CandidateInstanceIds,
                Does.Not.Contain(source.TopInstanceId));

            Assert.That(Process(state, 0, "085-buff-target",
                new ChooseCardsCommand(target.Id,
                    new[] { target.TokenFor(other.TopInstanceId) })).Accepted,
                Is.True);
            other = EvaRuleCards.FindField(player, other.TopInstanceId);
            Assert.That(other.Modifiers.Single().BPDelta, Is.EqualTo(1000));
            Assert.That(other.Modifiers.Single().Expiry,
                Is.EqualTo(EffectExpiry.EndOfTurn));
        }

        [Test]
        public void StarredEva085UsesBaseWhenPlayedRuleWithoutChangingPrintedId()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddRedEnergy(player, 3);
            CardDefinition baseDefinition =
                EvaRedFixture.CreateDeck().Catalog[Eva085];
            var starredDefinition = new CardDefinition(
                StarredEva085,
                baseDefinition.CardType,
                baseDefinition.BP,
                baseDefinition.APConsumption,
                baseDefinition.EnergyRequirement,
                baseDefinition.GeneratedEnergy,
                baseDefinition.Traits,
                baseDefinition.Body,
                baseDefinition.Trigger,
                baseDefinition.TriggerEffect,
                baseDefinition.Keywords,
                baseDefinition.Name,
                baseDefinition.RaidRequirement,
                baseDefinition.ImpactDamage,
                baseDefinition.DirectDamage);
            var source = new CardState("starred-085", starredDefinition,
                player.Id, CardZone.Hand);
            player.Hand.Add(source);

            CommandResult result = Process(state, 0, "starred-085-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.085.on-play.option"));
            Assert.That(player.FrontLine.Single().TopDefinition.CardId,
                Is.EqualTo(StarredEva085));
        }

        [Test]
        public void Eva085MoveChoiceMovesSelectedCharacterToTheOtherOpenLine()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState moving = AddLineCard(player, Eva069,
                CardZone.EnergyLine, CardOrientation.Active);
            AddRedEnergy(player, 3);
            CardState source = AddHandCard(player, Eva085);

            Assert.That(Process(state, 0, "085-play-move",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine)).Accepted, Is.True);
            ChooseOption(state, "085-option-move", "move");
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(Process(state, 0, "085-move-target",
                new ChooseCardsCommand(target.Id,
                    new[] { target.TokenFor(moving.TopInstanceId) })).Accepted,
                Is.True);

            Assert.That(player.EnergyLine.Any(card =>
                card.TopInstanceId == moving.TopInstanceId), Is.False);
            moving = player.FrontLine.Single(card =>
                card.TopInstanceId == moving.TopInstanceId);
            Assert.That(moving.Zone, Is.EqualTo(CardZone.FrontLine));
        }

        [Test]
        public void Eva085MoveIntoFullLineUsesOpaqueRemovalChoicePerFaqQ1748()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState replacement = AddSyntheticCharacter(player,
                "replace-me", 1000, CardZone.FrontLine);
            AddSyntheticCharacter(player, "front-two", 1000,
                CardZone.FrontLine);
            AddSyntheticCharacter(player, "front-three", 1000,
                CardZone.FrontLine);
            AddRedEnergy(player, 3);
            CardState moving = player.EnergyLine.Single();
            CardState source = AddHandCard(player, Eva085);

            Assert.That(Process(state, 0, "085-full-play",
                new PlayCharacterCommand(source.TopInstanceId,
                    CardZone.FrontLine)).Accepted, Is.True);
            ChooseOption(state, "085-full-option", "move");
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(Process(state, 0, "085-full-target",
                new ChooseCardsCommand(target.Id,
                    new[] { target.TokenFor(moving.TopInstanceId) })).Accepted,
                Is.True);

            EffectSessionState remove = state.PendingEffectSession;
            Assert.That(remove.RuleId, Is.EqualTo("eva.085.on-play.replace"));
            Assert.That(remove.CandidateTokens,
                Has.None.EqualTo(replacement.TopInstanceId));
            Assert.That(Process(state, 0, "085-full-remove",
                new ChooseCardsCommand(remove.Id,
                    new[] { remove.TokenFor(replacement.TopInstanceId) }))
                .Accepted, Is.True);

            Assert.That(player.Removed.Select(card => card.TopInstanceId),
                Does.Contain(replacement.TopInstanceId));
            Assert.That(player.FrontLine.Select(card => card.TopInstanceId),
                Does.Contain(moving.TopInstanceId));
            Assert.That(player.FrontLine, Has.Count.EqualTo(4));
        }

        private static MatchState CreateMainState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            ClearPlayer(state.Player(0));
            ClearPlayer(state.Player(1));
            state.ActivePlayer = new PlayerId(0);
            state.Phase = UAPhase.Main;
            state.PendingDecision = null;
            state.PendingEffectSession = null;
            state.Player(0).MaximumActionPoints = 3;
            state.Player(0).AvailableActionPoints = 3;
            return state;
        }

        private static MatchState CreateAttackState()
        {
            MatchState state = CreateMainState();
            state.Phase = UAPhase.Attack;
            return state;
        }

        private static MatchState CreateTriggerState(string triggerCardId)
        {
            MatchState state = CreateAttackState();
            CardState card = NewCard("life-trigger", triggerCardId,
                new PlayerId(1), CardZone.RevealedLife);
            state.Player(1).RevealedLife.Add(card);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), "trigger-fixture-attacker");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(
                new PlayerId(0), new PlayerId(1),
                new[] { card.TopInstanceId });
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void OpenCurrentTrigger(MatchState state)
        {
            EffectSessionState order = state.PendingEffectSession;
            string triggerId = state.Player(1).RevealedLife.Single()
                .TopInstanceId;
            CommandResult result = Process(state, 1, "trigger-order-" +
                triggerId, new ChooseCardsCommand(order.Id,
                    new[] { order.TokenFor(triggerId) }));
            Assert.That(result.Accepted, Is.True);
            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(Process(state, 1, "trigger-confirm-" + triggerId,
                new ChooseOptionCommand(activation.Id,
                    activation.CandidateTokens.Single())).Accepted, Is.True);
        }

        private static void ChooseOption(
            MatchState state,
            string actionId,
            string option)
        {
            EffectSessionState session = state.PendingEffectSession;
            CommandResult result = Process(state, 0, actionId,
                new ChooseOptionCommand(session.Id,
                    OptionToken(session, option)));
            Assert.That(result.Accepted, Is.True);
        }

        private static void OpenBlockerSelection(
            MatchState state,
            CardState attacker,
            string actionPrefix)
        {
            Assert.That(Process(
                state,
                0,
                actionPrefix + "-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState life = state.PendingEffectSession;
            Assert.That(Process(
                state,
                0,
                actionPrefix + "-life",
                new SelectLifeCardsCommand(
                    life.Id,
                    life.CandidateTokens.Take(
                        life.RequiredSelectionCount))).Accepted,
                Is.True);
            Assert.That(Process(
                state,
                1,
                actionPrefix + "-yes",
                new BeginBlockSelectionCommand()).Accepted, Is.True);
        }

        private static string OptionToken(
            EffectSessionState session,
            string option)
        {
            foreach (string token in session.CandidateTokens)
            {
                if (session.TryResolveTokens(
                        new[] { token }, out string[] values) &&
                    values.Length == 1 && values[0] == option)
                {
                    return token;
                }
            }

            throw new InvalidOperationException(
                "No opaque token maps to the requested option.");
        }

        private static CommandResult Process(
            MatchState state,
            int player,
            string actionId,
            MatchCommand command)
        {
            return new MatchCommandProcessor().Process(
                state,
                new PlayerId(player),
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }

        private static CardState AddHandCard(
            PlayerMatchState player,
            string cardId)
        {
            CardState card = NewCard("hand-" + cardId + "-" +
                player.Hand.Count, cardId, player.Id, CardZone.Hand);
            player.Hand.Add(card);
            return card;
        }

        private static CardState AddOutsideCard(
            PlayerMatchState player,
            string cardId)
        {
            CardState card = NewCard("outside-" + cardId + "-" +
                player.Outside.Count, cardId, player.Id, CardZone.Outside);
            player.Outside.Add(card);
            return card;
        }

        private static CardState AddDeckTop(
            PlayerMatchState player,
            string cardId)
        {
            CardState card = NewCard("deck-" + cardId + "-" +
                player.Deck.Count, cardId, player.Id, CardZone.Deck);
            player.Deck.Insert(0, card);
            return card;
        }

        private static CardState AddLineCard(
            PlayerMatchState player,
            string cardId,
            CardZone zone,
            CardOrientation orientation)
        {
            CardState card = NewCard("line-" + cardId + "-" +
                (player.FrontLine.Count + player.EnergyLine.Count),
                cardId, player.Id, zone);
            card.Orientation = orientation;
            List<CardState> line = zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            card.Slot = line.Count;
            line.Add(card);
            return card;
        }

        private static CardState AddRaidedEva080(
            PlayerMatchState player,
            CardZone zone,
            CardOrientation orientation)
        {
            CardState stack = AddLineCard(player, Eva069, zone, orientation);
            stack.AddRaidLayer(NewCard("raid-" + Eva080 + "-" +
                (player.FrontLine.Count + player.EnergyLine.Count),
                Eva080, player.Id, CardZone.Hand));
            return stack;
        }

        private static CardState NewCard(
            string instanceId,
            string cardId,
            PlayerId owner,
            CardZone zone)
        {
            return new CardState(
                instanceId,
                EvaRedFixture.CreateDeck().Catalog[cardId],
                owner,
                zone);
        }

        private static CardState AddSyntheticCharacter(
            PlayerMatchState player,
            string id,
            int bp,
            CardZone zone,
            Keyword? keyword = null,
            int impactDamage = 0)
        {
            var keywords = keyword.HasValue
                ? new[] { keyword.Value }
                : Array.Empty<Keyword>();
            var definition = new CardDefinition(
                "TEST/" + id,
                CardType.Character,
                bp,
                1,
                EnergyRequirement.None,
                new EnergyRequirement(1,
                    new Dictionary<UAColor, int> { [UAColor.Red] = 1 }),
                "-", "-", TriggerKind.None, string.Empty,
                keywords, id, null, impactDamage);
            var card = new CardState(id, definition, player.Id, zone)
            {
                Orientation = CardOrientation.Active
            };
            List<CardState> line = zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            card.Slot = line.Count;
            line.Add(card);
            return card;
        }

        private static CardState AddSyntheticHandCharacter(
            PlayerMatchState player,
            string id,
            string name,
            int requiredEnergy,
            int ap)
        {
            var definition = new CardDefinition(
                "TEST/" + id,
                CardType.Character,
                1000,
                ap,
                RedEnergy(requiredEnergy),
                RedEnergy(1),
                "-", "-", TriggerKind.None, string.Empty,
                Array.Empty<Keyword>(), name);
            var card = new CardState(id, definition, player.Id, CardZone.Hand);
            player.Hand.Add(card);
            return card;
        }

        private static CardState AddSyntheticOutsideRei(
            PlayerMatchState player,
            string id,
            int requiredEnergy)
        {
            var definition = new CardDefinition(
                "TEST/" + id,
                CardType.Character,
                1000,
                1,
                RedEnergy(requiredEnergy),
                RedEnergy(1),
                "-", "-", TriggerKind.None, string.Empty,
                Array.Empty<Keyword>(), "綾波 レイ");
            var card = new CardState(id, definition, player.Id,
                CardZone.Outside);
            player.Outside.Add(card);
            return card;
        }

        private static EnergyRequirement RedEnergy(int total)
        {
            return total == 0
                ? new EnergyRequirement(0,
                    new Dictionary<UAColor, int> { [UAColor.Red] = 1 })
                : new EnergyRequirement(total,
                    new Dictionary<UAColor, int> { [UAColor.Red] = 1 });
        }

        private static void AddRedEnergy(PlayerMatchState player, int amount)
        {
            var definition = new CardDefinition(
                "TEST/energy-" + amount,
                CardType.Character,
                0,
                1,
                EnergyRequirement.None,
                RedEnergy(amount),
                "-", "-", TriggerKind.None, string.Empty,
                Array.Empty<Keyword>(), "energy battery");
            var card = new CardState(
                "energy-" + amount + "-" + player.EnergyLine.Count,
                definition,
                player.Id,
                CardZone.EnergyLine)
            {
                Slot = player.EnergyLine.Count,
                Orientation = CardOrientation.Active
            };
            player.EnergyLine.Add(card);
        }

        private static void AddLife(PlayerMatchState player, int count)
        {
            for (int index = 0; index < count; index++)
            {
                CardState card = NewCard("life-" + index, Eva069,
                    player.Id, CardZone.Life);
                player.Life.Add(card);
            }
        }

        private static void ClearPlayer(PlayerMatchState player)
        {
            player.Deck.Clear();
            player.Hand.Clear();
            player.Life.Clear();
            player.RevealedLife.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
        }
    }
}
