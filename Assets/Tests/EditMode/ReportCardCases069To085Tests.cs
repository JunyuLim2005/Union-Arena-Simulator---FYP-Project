using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    // Report Appendix A cases. Each property is inherited by every parameterized subcase.
    public sealed class ReportCardCases069To085Tests
    {
        private const string C069 = "UA44BT/EVA-1-069C";
        private const string C071 = "UA44BT/EVA-1-071R";
        private const string C074 = "UA44BT/EVA-1-074U";
        private const string C075 = "UA44BT/EVA-1-075R";
        private const string C080 = "UA44BT/EVA-1-080SR★";
        private const string C084 = "UA44BT/EVA-1-084C";
        private const string C085 = "UA44BT/EVA-1-085R";

        [TestCase(CardZone.FrontLine)]
        [TestCase(CardZone.EnergyLine)]
        [Property("ReportCaseId", "UA_EFFECT_069_01")]
        public void AdditionalRedEnergyRestsSourceAndCountsOnlyInEnergyLine(CardZone zone)
        {
            MatchState state = Main();
            CardState source = Line(state.Player(0), C069, zone);
            int before = UAEnergyCalculator.Calculate(state.Player(0)).Total;
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            source = Field(state, 0, source.TopInstanceId);
            Assert.That(source.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(source.Modifiers.Single().GeneratedEnergyBonus.Colors[UAColor.Red], Is.EqualTo(1));
            Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Total,
                Is.EqualTo(before + (zone == CardZone.EnergyLine ? 1 : 0)));
            if (zone == CardZone.EnergyLine)
                Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Colors[UAColor.Red], Is.EqualTo(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_069_02")]
        public void OncePerTurnSurvivesReactivation(bool reactivate)
        {
            MatchState state = Main();
            CardState source = Line(state.Player(0), C069, CardZone.EnergyLine);
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            if (reactivate) UAActivationEngine.TryActivate(Field(state, 0, source.TopInstanceId));
            RejectedUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId), RejectReason.OncePerTurnUsed);
        }

        [TestCase(UAPhase.Main, CardOrientation.Rested)]
        [TestCase(UAPhase.Move, CardOrientation.Active)]
        [TestCase(UAPhase.Attack, CardOrientation.Active)]
        [TestCase(UAPhase.End, CardOrientation.Active)]
        [Property("ReportCaseId", "UA_EFFECT_069_03")]
        public void InvalidActivationIsAtomic(UAPhase phase, CardOrientation orientation)
        {
            MatchState state = Main();
            CardState source = Line(state.Player(0), C069, CardZone.EnergyLine);
            source.Orientation = orientation;
            state.Phase = phase;
            RejectedUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_069_04")]
        public void OnlyActivatedCharacterIsSidelinedExactlyWhenMainEnds()
        {
            MatchState state = Main();
            CardState used = Line(state.Player(0), C069, CardZone.EnergyLine);
            CardState unused = Line(state.Player(0), C069, CardZone.FrontLine);
            Accepted(Do(state, 0, new ActivateMainCommand(used.TopInstanceId)));
            Assert.That(state.Player(0).Outside, Is.Empty);
            Assert.That(Field(state, 0, used.TopInstanceId), Is.Not.Null);
            Accepted(Do(state, 0, new AdvancePhaseCommand()));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Is.EqualTo(new[] { used.TopInstanceId }));
            Assert.That(Field(state, 0, unused.TopInstanceId), Is.Not.Null);
            Assert.That(Field(state, 0, unused.TopInstanceId).Modifiers, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_084_01")]
        public void DrawPrecedesDiscardAndEitherNewOrOldHandCardCanBeChosen(bool discardDrawn)
        {
            MatchState state = Main();
            PlayerMatchState player = state.Player(0);
            CardState old = Hand(player, C069);
            CardState source = Hand(player, C084);
            CardState[] deck = Deck(player, 3);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            Assert.That(player.Hand.Select(c => c.TopInstanceId), Is.EquivalentTo(new[] { old.TopInstanceId, deck[0].TopInstanceId }));
            Assert.That(player.Outside, Is.Empty, "The discard must wait for the player's selection.");
            Select(state, 0, discardDrawn ? deck[0] : old);
            Assert.That(player.Outside.Select(c => c.TopInstanceId), Is.EqualTo(new[] { discardDrawn ? deck[0].TopInstanceId : old.TopInstanceId }));
            Assert.That(player.Hand.Select(c => c.TopInstanceId), Is.EqualTo(new[] { discardDrawn ? old.TopInstanceId : deck[0].TopInstanceId }));
            Assert.That(player.Deck.Select(c => c.TopInstanceId), Is.EqualTo(deck.Skip(1).Select(c => c.TopInstanceId)));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase("enemy-hand")]
        [TestCase("own-field")]
        [TestCase("own-deck")]
        [TestCase("zero")]
        [TestCase("cancel")]
        [TestCase("two")]
        [Property("ReportCaseId", "UA_EFFECT_084_02")]
        public void DiscardMustChooseExactlyOneResolvingPlayersHandCard(string invalid)
        {
            MatchState state = Main();
            CardState source = Hand(state.Player(0), C084);
            CardState old = Hand(state.Player(0), C069);
            CardState enemy = Hand(state.Player(1), C069);
            CardState[] deck = Deck(state.Player(0), 2);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            EffectSessionState choice = state.PendingEffectSession;
            Assert.That(choice.CandidateInstanceIds, Is.EquivalentTo(new[] { old.TopInstanceId, deck[0].TopInstanceId }));
            MatchCommand bad = invalid == "cancel" ? (MatchCommand)new CancelOptionalChoiceCommand(choice.Id)
                : new ChooseCardsCommand(choice.Id, invalid == "zero" ? Array.Empty<string>()
                    : invalid == "two" ? choice.TokensFor(new[] { old.TopInstanceId, deck[0].TopInstanceId })
                    : new[] { invalid == "enemy-hand" ? enemy.TopInstanceId : invalid == "own-field" ? source.TopInstanceId : deck[1].TopInstanceId });
            RejectedUnchanged(state, 0, bad);
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            RejectedUnchanged(state, 0, new AdvancePhaseCommand());
            Select(state, 0, old);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_084_03")]
        public void DrawTriggerDoesNotInvokeDiscard() { AssertDrawTrigger(C084); }

        [TestCase("empty", true)]
        [TestCase("front-character", false)]
        [TestCase("energy-character", false)]
        [TestCase("energy-field", false)]
        [Property("ReportCaseId", "UA_EFFECT_074_01")]
        public void ConditionalReductionRequiresAnEmptyField(string setup, bool legal)
        {
            MatchState state = Main();
            if (setup == "front-character") Line(state.Player(0), C069, CardZone.FrontLine);
            if (setup == "energy-character") Line(state.Player(0), C069, CardZone.EnergyLine);
            if (setup == "energy-field") Synthetic(state.Player(0), "field", CardZone.EnergyLine, type: CardType.Field);
            CardState source = Hand(state.Player(0), C074);
            Assert.That(source.TopDefinition.EnergyRequirement.Total, Is.EqualTo(2), "The printed requirement stays unchanged in hand.");
            MatchCommand play = new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine);
            if (legal) Accepted(Do(state, 0, play));
            else RejectedUnchanged(state, 0, play, RejectReason.InsufficientEnergy);
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_074_02")]
        public void InspectTopCardCanKeepOrSidelineWithoutReorderingTheRest(bool sideline)
        {
            MatchState state = Main();
            CardState source = Hand(state.Player(0), C074);
            CardState[] deck = Deck(state.Player(0), 4);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.CandidateInstanceIds, Is.EqualTo(new[] { deck[0].TopInstanceId }));
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(0)), Is.Not.Null);
            Assert.That(new EffectSessionEngine().CreateView(state, new PlayerId(1)), Is.Null);
            if (sideline) Select(state, 0, deck[0]);
            else Accepted(Do(state, 0, new CancelOptionalChoiceCommand(session.Id)));
            Assert.That(state.Player(0).Deck.Select(c => c.TopInstanceId), Is.EqualTo(deck.Skip(sideline ? 1 : 0).Select(c => c.TopInstanceId)));
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Is.EqualTo(sideline ? new[] { deck[0].TopInstanceId } : Array.Empty<string>()));
            Assert.That(state.Player(0).Removed, Is.Empty);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase(CardZone.FrontLine)]
        [TestCase(CardZone.EnergyLine)]
        [Property("ReportCaseId", "UA_EFFECT_074_03")]
        public void ActiveTriggerReadiesFriendlyCharacterAndActualBpExpiresAtTurnEnd(CardZone zone)
        {
            MatchState state = Trigger(C074);
            CardState target = Synthetic(state.Player(1), "active-target", zone);
            target.Orientation = CardOrientation.Rested;
            OpenTrigger(state);
            EffectSessionState session = state.PendingEffectSession;
            Accepted(Do(state, 1, new ResolveTriggerTargetCommand(session.Id, session.TokenFor(target.TopInstanceId))));
            target = Field(state, 1, target.TopInstanceId);
            Assert.That(target.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(EvaRuleCards.CurrentBp(state, target), Is.EqualTo(4000));
            Assert.That(target.Modifiers.Single().Expiry, Is.EqualTo(EffectExpiry.EndOfTurn));
            EndCurrentTurn(state);
            Assert.That(EvaRuleCards.CurrentBp(state, Field(state, 1, target.TopInstanceId)), Is.EqualTo(1000));
            Assert.That(Field(state, 1, target.TopInstanceId).Modifiers, Is.Empty);
        }

        [TestCase("opponent")]
        [TestCase("hand")]
        [TestCase("outside")]
        [TestCase("field-card")]
        [TestCase("no-target")]
        [Property("ReportCaseId", "UA_EFFECT_074_04")]
        public void ActiveTriggerRejectsNonFriendlyFieldCharactersAndHandlesNoTargets(string setup)
        {
            MatchState state = Trigger(C074);
            CardState illegal = setup == "opponent" ? Synthetic(state.Player(0), "illegal", CardZone.FrontLine)
                : Synthetic(state.Player(1), "illegal", setup == "hand" ? CardZone.Hand : setup == "outside" || setup == "no-target" ? CardZone.Outside : CardZone.EnergyLine,
                    type: setup == "field-card" ? CardType.Field : CardType.Character);
            CardState legal = setup == "no-target" ? null : Synthetic(state.Player(1), "legal", CardZone.FrontLine);
            OpenTrigger(state);
            if (legal == null) { Assert.That(state.PendingEffectSession, Is.Null); Assert.That(illegal.Modifiers, Is.Empty); return; }
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.CandidateInstanceIds, Is.EqualTo(new[] { legal.TopInstanceId }));
            RejectedUnchanged(state, 1, new ResolveTriggerTargetCommand(session.Id, illegal.TopInstanceId));
            Accepted(Do(state, 1, new ResolveTriggerTargetCommand(session.Id, session.TokenFor(legal.TopInstanceId))));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_071_01")]
        public void NullifyImpactAffectsOnlyTheBattleAgainstRei()
        {
            MatchState state = Main();
            state.Phase = UAPhase.Attack;
            CardState attacker = Synthetic(state.Player(0), "impact", CardZone.FrontLine, bp: 4000, impact: 1);
            CardState rei = Line(state.Player(1), C071, CardZone.FrontLine);
            CardState ordinary = Synthetic(state.Player(1), "ordinary", CardZone.FrontLine);
            OpenBlock(state, attacker);
            Accepted(Do(state, 1, new DeclareBlockCommand(rei.TopInstanceId)));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.Player(1).Outside.Select(c => c.TopInstanceId), Does.Contain(rei.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
            Field(state, 0, attacker.TopInstanceId).Orientation = CardOrientation.Active;
            OpenBlock(state, Field(state, 0, attacker.TopInstanceId));
            Accepted(Do(state, 1, new DeclareBlockCommand(ordinary.TopInstanceId)));
            Assert.That(state.Player(1).Life, Is.Empty, "The same attacker's next battle must retain Impact.");
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_071_02")]
        public void ConditionalEnergyPersistsThroughOpponentTurnAndExpiresAtOwnStart()
        {
            MatchState state = Main();
            CardState source = Line(state.Player(0), C071, CardZone.EnergyLine);
            Rei(state.Player(0), "rei-zero", 0);
            Rei(state.Player(0), "rei-three", 3);
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            AssertEnergy(state, 2);
            Assert.That(Field(state, 0, source.TopInstanceId).Modifiers.Single().Expiry, Is.EqualTo(EffectExpiry.NextTurnStart));
            EndCurrentTurn(state);
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            AssertEnergy(state, 2);
            if (state.PendingDecision != null) Assert.That(UAPhaseEngine.DecideExtraDraw(state, new PlayerId(1), false).Accepted, Is.True);
            state.Phase = UAPhase.Main;
            EndCurrentTurn(state);
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            AssertEnergy(state, 1);
            Assert.That(Field(state, 0, source.TopInstanceId).Modifiers, Is.Empty);
            if (state.PendingDecision != null) Assert.That(UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false).Accepted, Is.True);
            state.Phase = UAPhase.Main;
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            AssertEnergy(state, 2);
        }

        [TestCase("none")]
        [TestCase("one")]
        [TestCase("same-energy")]
        [TestCase("wrong-colour")]
        [TestCase("wrong-name")]
        [TestCase("wrong-zone")]
        [Property("ReportCaseId", "UA_EFFECT_071_03")]
        public void ConditionalEnergyRejectsEveryUnmetSidelineCondition(string invalid)
        {
            MatchState state = Main();
            CardState source = Line(state.Player(0), C071, CardZone.EnergyLine);
            if (invalid != "none") Rei(state.Player(0), "rei-one", 1);
            if (invalid != "none" && invalid != "one")
                Synthetic(state.Player(0), "rei-second", invalid == "wrong-zone" ? CardZone.Removed : CardZone.Outside,
                    name: invalid == "wrong-name" ? "Other Pilot" : "綾波 レイ", required: invalid == "same-energy" ? 1 : 3,
                    color: invalid == "wrong-colour" ? UAColor.Blue : UAColor.Red);
            RejectedUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId));
            AssertEnergy(state, 1);
        }

        [TestCase("repeat")]
        [TestCase("move")]
        [TestCase("attack")]
        [TestCase("opponent")]
        [Property("ReportCaseId", "UA_EFFECT_071_04")]
        public void ConditionalEnergyRequiresOwnMainAndOncePerTurn(string invalid)
        {
            MatchState state = Main();
            CardState source = Line(state.Player(0), C071, CardZone.EnergyLine);
            Rei(state.Player(0), "rei-one", 1); Rei(state.Player(0), "rei-two", 2);
            if (invalid == "repeat") Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            if (invalid == "move") state.Phase = UAPhase.Move;
            if (invalid == "attack") state.Phase = UAPhase.Attack;
            RejectedUnchanged(state, invalid == "opponent" ? 1 : 0, new ActivateMainCommand(source.TopInstanceId),
                invalid == "repeat" ? RejectReason.OncePerTurnUsed : (RejectReason?)null);
        }

        [TestCase(CardZone.FrontLine)]
        [TestCase(CardZone.EnergyLine)]
        [Property("ReportCaseId", "UA_EFFECT_075_01")]
        public void SidelineDeploymentPaysTwoHandCardsAndOneApAndEntersRested(CardZone destination)
        {
            MatchState state = Main();
            PlayerMatchState player = state.Player(0);
            Energy(player, 4);
            CardState source = Outside(player, C075), first = Hand(player, C069), second = Hand(player, C084);
            player.AvailableActionPoints = 1;
            Deploy075(state, source, destination, first, second);
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(player.Hand, Is.Empty);
            Assert.That(player.Outside.Select(c => c.TopInstanceId), Is.EquivalentTo(new[] { first.TopInstanceId, second.TopInstanceId }));
            Assert.That(Field(state, 0, source.TopInstanceId).Zone, Is.EqualTo(destination));
            Assert.That(Field(state, 0, source.TopInstanceId).Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(UAEnergyCalculator.Calculate(player).Total, Is.GreaterThanOrEqualTo(4), "Required Energy is a threshold, not a spent resource.");
        }

        [TestCase("ap")]
        [TestCase("energy")]
        [TestCase("hand")]
        [TestCase("front")]
        [TestCase("energy-line")]
        [TestCase("hand-source")]
        [TestCase("removed-source")]
        [TestCase("one-discard")]
        [TestCase("duplicate-discard")]
        [Property("ReportCaseId", "UA_EFFECT_075_02")]
        public void InvalidSidelineActivationNeverPartiallyPays(string invalid)
        {
            MatchState state = Main();
            if (invalid != "energy") Energy(state.Player(0), 4);
            if (invalid == "ap") state.Player(0).AvailableActionPoints = 0;
            CardZone zone = invalid == "front" ? CardZone.FrontLine : invalid == "energy-line" ? CardZone.EnergyLine
                : invalid == "hand-source" ? CardZone.Hand : invalid == "removed-source" ? CardZone.Removed : CardZone.Outside;
            CardState source = Add(state.Player(0), C075, zone);
            CardState discard = Hand(state.Player(0), C069);
            if (invalid != "hand") Hand(state.Player(0), C084);
            if (invalid == "one-discard" || invalid == "duplicate-discard")
            {
                Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
                Option(state, 0, "front");
                EffectSessionState choice = state.PendingEffectSession;
                string token = choice.TokenFor(discard.TopInstanceId);
                RejectedUnchanged(state, 0, new ChooseCardsCommand(choice.Id,
                    invalid == "one-discard" ? new[] { token } : new[] { token, token }));
                Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(3));
                Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Does.Contain(source.TopInstanceId));
                Assert.That(state.Player(0).Hand, Has.Count.EqualTo(2));
                return;
            }
            RejectedUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_075_03")]
        public void DeploymentOpensOptionalOtherLineSwap(bool swap)
        {
            MatchState state = Main();
            Energy(state.Player(0), 4);
            CardState other = state.Player(0).EnergyLine.Single();
            CardState source = Outside(state.Player(0), C075);
            Deploy075(state, source, CardZone.FrontLine, Hand(state.Player(0), C069), Hand(state.Player(0), C084), false);
            Assert.That(state.PendingEffectSession.RuleId, Is.EqualTo("eva.075.on-play.swap"));
            if (swap) Select(state, 0, other); else Select(state, 0);
            Assert.That(Field(state, 0, source.TopInstanceId).Zone, Is.EqualTo(swap ? CardZone.EnergyLine : CardZone.FrontLine));
            Assert.That(Field(state, 0, other.TopInstanceId).Zone, Is.EqualTo(swap ? CardZone.FrontLine : CardZone.EnergyLine));
            Assert.That(Field(state, 0, source.TopInstanceId).Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase("opponent")]
        [TestCase("same-line")]
        [TestCase("outside")]
        [TestCase("field-card")]
        [Property("ReportCaseId", "UA_EFFECT_075_04")]
        public void SwapCandidatesExcludeAllIneligibleCards(string invalid)
        {
            MatchState state = Main();
            Energy(state.Player(0), 4);
            CardState legal = state.Player(0).EnergyLine.Single();
            CardState illegal = Synthetic(state.Player(invalid == "opponent" ? 1 : 0), "bad-swap",
                invalid == "same-line" ? CardZone.FrontLine : invalid == "outside" ? CardZone.Outside : CardZone.EnergyLine,
                type: invalid == "field-card" ? CardType.Field : CardType.Character);
            CardState source = Outside(state.Player(0), C075);
            Deploy075(state, source, CardZone.FrontLine, Hand(state.Player(0), C069), Hand(state.Player(0), C084), false);
            Assert.That(state.PendingEffectSession.CandidateInstanceIds, Does.Not.Contain(illegal.TopInstanceId));
            RejectedUnchanged(state, 0, new ChooseCardsCommand(state.PendingEffectSession.Id, new[] { illegal.TopInstanceId }));
            Select(state, 0, legal);
            Assert.That(Field(state, 0, source.TopInstanceId).Zone, Is.EqualTo(CardZone.EnergyLine));
        }

        [TestCase(2500)]
        [TestCase(2000)]
        [Property("ReportCaseId", "UA_EFFECT_075_05")]
        public void ColorTriggerRetiresOnlyEligibleEnemyFrontCharacter(int bp)
        {
            MatchState state = Trigger(C075);
            CardState legal = Synthetic(state.Player(0), "color-legal", CardZone.FrontLine, bp: bp);
            CardState[] illegal = { Synthetic(state.Player(0), "color-high", CardZone.FrontLine, bp: 2501),
                Synthetic(state.Player(0), "color-energy", CardZone.EnergyLine, bp: 1000),
                Synthetic(state.Player(0), "color-hand", CardZone.Hand, bp: 1000),
                Synthetic(state.Player(1), "color-friendly", CardZone.FrontLine, bp: 1000) };
            OpenTrigger(state);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.CandidateInstanceIds, Is.EqualTo(new[] { legal.TopInstanceId }));
            foreach (CardState bad in illegal) RejectedUnchanged(state, 1, new ResolveTriggerTargetCommand(session.Id, bad.TopInstanceId));
            Accepted(Do(state, 1, new ResolveTriggerTargetCommand(session.Id, session.TokenFor(legal.TopInstanceId))));
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Does.Contain(legal.TopInstanceId));
            Assert.That(Field(state, 0, illegal[0].TopInstanceId), Is.Not.Null);
            Assert.That(Field(state, 0, illegal[1].TopInstanceId), Is.Not.Null);
        }

        [TestCase(CardZone.FrontLine)]
        [TestCase(CardZone.EnergyLine)]
        [Property("ReportCaseId", "UA_EFFECT_085_01")]
        public void BuffAddsOneThousandActualBpUntilTurnEnd(CardZone zone)
        {
            MatchState state = Main();
            Energy(state.Player(0), 3);
            CardState target = Synthetic(state.Player(0), "buff-target", zone);
            CardState source = Hand(state.Player(0), C085);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            Option(state, 0, "buff"); Select(state, 0, target);
            Assert.That(EvaRuleCards.CurrentBp(state, Field(state, 0, target.TopInstanceId)), Is.EqualTo(2000));
            Assert.That(Field(state, 0, target.TopInstanceId).Zone, Is.EqualTo(zone));
            Assert.That(Field(state, 0, source.TopInstanceId).Modifiers, Is.Empty);
            EndCurrentTurn(state);
            Assert.That(EvaRuleCards.CurrentBp(state, Field(state, 0, target.TopInstanceId)), Is.EqualTo(1000));
            Assert.That(Field(state, 0, target.TopInstanceId).Modifiers, Is.Empty);
        }

        [TestCase(CardZone.FrontLine, false)]
        [TestCase(CardZone.EnergyLine, false)]
        [TestCase(CardZone.EnergyLine, true)]
        [Property("ReportCaseId", "UA_EFFECT_085_02")]
        public void MoveUsesOtherLineAndFullDestinationRequiresLegalRemoval(CardZone origin, bool full)
        {
            MatchState state = Main();
            Energy(state.Player(0), 3);
            CardState moving = Synthetic(state.Player(0), "moving", origin);
            moving.Orientation = CardOrientation.Rested;
            if (full) for (int i = 0; i < 3; i++) Synthetic(state.Player(0), "front-" + i, CardZone.FrontLine);
            CardState source = Hand(state.Player(0), C085);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            Option(state, 0, "move"); Select(state, 0, moving);
            if (full)
            {
                EffectSessionState replace = state.PendingEffectSession;
                Assert.That(replace.RuleId, Is.EqualTo("eva.085.on-play.replace"));
                Assert.That(Field(state, 0, moving.TopInstanceId).Zone, Is.EqualTo(origin), "Movement waits for the required capacity choice.");
                Assert.That(replace.CandidateInstanceIds, Is.EquivalentTo(state.Player(0).FrontLine.Select(c => c.TopInstanceId)));
                RejectedUnchanged(state, 0, new ChooseCardsCommand(replace.Id, Array.Empty<string>()));
                RejectedUnchanged(state, 0, new ChooseCardsCommand(replace.Id, new[] { moving.TopInstanceId }));
                CardState removed = state.Player(0).FrontLine.First();
                Select(state, 0, removed);
                Assert.That(state.Player(0).Removed.Select(c => c.TopInstanceId), Does.Contain(removed.TopInstanceId));
                Assert.That(state.Player(0).Outside, Is.Empty);
                Assert.That(state.Player(0).FrontLine, Has.Count.EqualTo(4));
            }
            CardState moved = Field(state, 0, moving.TopInstanceId);
            Assert.That(moved.Zone, Is.EqualTo(origin == CardZone.FrontLine ? CardZone.EnergyLine : CardZone.FrontLine));
            Assert.That(moved.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(moved.Modifiers, Is.Empty, "The movement branch must not also apply the BP branch.");
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase("opponent")]
        [TestCase("hand")]
        [TestCase("field-card")]
        [Property("ReportCaseId", "UA_EFFECT_085_02")]
        public void MovementRejectsCharactersOutsideFriendlyFieldAndNonCharacters(string invalid)
        {
            MatchState state = Main();
            Energy(state.Player(0), 3);
            CardState illegal = Synthetic(state.Player(invalid == "opponent" ? 1 : 0), "illegal-move",
                invalid == "hand" ? CardZone.Hand : CardZone.EnergyLine,
                type: invalid == "field-card" ? CardType.Field : CardType.Character);
            CardState source = Hand(state.Player(0), C085);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            Option(state, 0, "move");
            Assert.That(state.PendingEffectSession.CandidateInstanceIds, Does.Not.Contain(illegal.TopInstanceId));
            RejectedUnchanged(state, 0, new ChooseCardsCommand(state.PendingEffectSession.Id, new[] { illegal.TopInstanceId }));
            Select(state, 0);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase("buff", false)]
        [TestCase("buff", true)]
        [TestCase("move", false)]
        [TestCase("move", true)]
        [Property("ReportCaseId", "UA_EFFECT_085_03")]
        public void OnlySelectedBranchResolvesAndOptionalZeroTargetsAreSupported(string branch, bool zero)
        {
            MatchState state = Main();
            Energy(state.Player(0), 3);
            CardState target = Synthetic(state.Player(0), "branch-target", CardZone.EnergyLine);
            CardState enemy = Synthetic(state.Player(1), "enemy", CardZone.FrontLine);
            CardState source = Hand(state.Player(0), C085);
            Accepted(Do(state, 0, new PlayCharacterCommand(source.TopInstanceId, CardZone.FrontLine)));
            EffectSessionState option = state.PendingEffectSession;
            RejectedUnchanged(state, 0, new ChooseOptionCommand(option.Id, "not-a-branch"));
            Option(state, 0, branch);
            EffectSessionState choice = state.PendingEffectSession;
            Assert.That(choice.RuleId, Is.EqualTo("eva.085.on-play." + branch));
            Assert.That(choice.CandidateInstanceIds, Does.Not.Contain(enemy.TopInstanceId));
            RejectedUnchanged(state, 0, new ChooseCardsCommand(choice.Id, new[] { enemy.TopInstanceId }));
            if (branch == "buff")
            {
                Assert.That(choice.CandidateInstanceIds, Does.Not.Contain(source.TopInstanceId));
                RejectedUnchanged(state, 0, new ChooseCardsCommand(choice.Id, new[] { source.TopInstanceId }));
            }
            Select(state, 0, zero ? Array.Empty<CardState>() : new[] { target });
            Assert.That(EvaRuleCards.CurrentBp(state, Field(state, 0, target.TopInstanceId)), Is.EqualTo(!zero && branch == "buff" ? 2000 : 1000));
            Assert.That(Field(state, 0, target.TopInstanceId).Zone, Is.EqualTo(!zero && branch == "move" ? CardZone.FrontLine : CardZone.EnergyLine));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        [Property("ReportCaseId", "UA_EFFECT_085_04")]
        public void DrawTriggerDoesNotOpenEitherOnPlayOption() { AssertDrawTrigger(C085); }

        [TestCase("move")]
        [TestCase("front-base")]
        [TestCase("wrong-base")]
        [TestCase("no-ap")]
        [TestCase("no-energy")]
        [TestCase("invalid-move")]
        [Property("ReportCaseId", "UA_EFFECT_080_01")]
        public void RaidRequiresNamedBaseAndCostsAndAllowsLegalFrontMove(string variation)
        {
            MatchState state = Main();
            if (variation != "no-energy") Energy(state.Player(0), 6);
            if (variation == "no-ap") state.Player(0).AvailableActionPoints = 0;
            CardState basis = Line(state.Player(0), variation == "wrong-base" ? C074 : C069,
                variation == "front-base" ? CardZone.FrontLine : CardZone.EnergyLine);
            basis.Orientation = CardOrientation.Rested;
            CardState source = Hand(state.Player(0), C080);
            var raid = new RaidCommand(source.TopInstanceId, basis.TopInstanceId,
                variation == "invalid-move" ? "missing-front-card" : null);
            if (variation != "move" && variation != "front-base") { RejectedUnchanged(state, 0, raid); return; }
            int ap = state.Player(0).AvailableActionPoints;
            Accepted(Do(state, 0, raid));
            if (variation == "move") PlayRuleFixture.ResolveRaidPosition(state);
            CardState result = Field(state, 0, source.TopInstanceId);
            Assert.That(result.RaidStack, Has.Count.EqualTo(2));
            Assert.That(result.RaidStack.Select(c => c.InstanceId), Does.Contain(basis.TopInstanceId));
            Assert.That(result.RaidAbilitiesEnabled, Is.True);
            Assert.That(result.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(result.Zone, Is.EqualTo(CardZone.FrontLine));
            Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(ap - 1));
            Assert.That(state.Player(0).Hand, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        [Property("ReportCaseId", "UA_EFFECT_080_02")]
        public void ActivationPaysSourceSidelineAndMayRetireOneEnemyFront(bool chooseTarget)
        {
            MatchState state = Main();
            CardState source = Raided080(state.Player(0));
            CardState enemy = Synthetic(state.Player(1), "enemy-front", CardZone.FrontLine);
            CardState spared = Synthetic(state.Player(1), "spared-front", CardZone.FrontLine);
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            Assert.That(Field(state, 0, source.TopInstanceId), Is.Null);
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Does.Contain(source.TopInstanceId));
            Assert.That(state.TimedEffects.Single().Expiry, Is.EqualTo(EffectExpiry.EndOfTurn));
            EffectSessionState choice = state.PendingEffectSession;
            RejectedUnchanged(state, 0, new ChooseCardsCommand(choice.Id, choice.TokensFor(new[] { enemy.TopInstanceId, spared.TopInstanceId })));
            Select(state, 0, chooseTarget ? new[] { enemy } : Array.Empty<CardState>());
            Assert.That(state.Player(1).Outside.Select(c => c.TopInstanceId), Is.EqualTo(chooseTarget ? new[] { enemy.TopInstanceId } : Array.Empty<string>()));
            Assert.That(Field(state, 1, spared.TopInstanceId), Is.Not.Null);
            Assert.That(state.TimedEffects, Has.Count.EqualTo(1));
        }

        [TestCase("energy-line")]
        [TestCase("move")]
        [TestCase("attack")]
        [TestCase("friendly-target")]
        [TestCase("energy-target")]
        [TestCase("outside-target")]
        [Property("ReportCaseId", "UA_EFFECT_080_03")]
        public void InvalidActivationAndEnemyTargetSelectionAreAtomic(string invalid)
        {
            MatchState state = Main();
            CardState source = Raided080(state.Player(0), invalid == "energy-line" ? CardZone.EnergyLine : CardZone.FrontLine);
            if (invalid == "move" || invalid == "attack")
                state.Phase = invalid == "move" ? UAPhase.Move : UAPhase.Attack;
            if (invalid == "energy-line" || invalid == "move" || invalid == "attack")
            { RejectedUnchanged(state, 0, new ActivateMainCommand(source.TopInstanceId)); return; }
            CardState legal = Synthetic(state.Player(1), "legal-enemy", CardZone.FrontLine);
            CardState illegal = Synthetic(state.Player(invalid == "friendly-target" ? 0 : 1), "illegal-target",
                invalid == "energy-target" ? CardZone.EnergyLine : invalid == "outside-target" ? CardZone.Outside : CardZone.FrontLine);
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            Assert.That(state.PendingEffectSession.CandidateInstanceIds, Is.EqualTo(new[] { legal.TopInstanceId }));
            RejectedUnchanged(state, 0, new ChooseCardsCommand(state.PendingEffectSession.Id, new[] { illegal.TopInstanceId }));
            Select(state, 0, legal);
        }

        [TestCase("碇 シンジ", false)]
        [TestCase("エヴァンゲリオン初号機", false)]
        [TestCase("碇 シンジ", true)]
        [Property("ReportCaseId", "UA_EFFECT_080_04")]
        public void NextEligibleHandUseDiscountsRedEnergyAndApOnceOrExpiresAtTurnEnd(string name, bool expire)
        {
            MatchState state = Main();
            Energy(state.Player(0), 2);
            CardState source = Raided080(state.Player(0));
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            CardState ineligible = Synthetic(state.Player(0), "not-matching", CardZone.Hand, name: "Other Pilot", required: 1, ap: 1);
            int before = state.Player(0).AvailableActionPoints;
            Accepted(Do(state, 0, new PlayCharacterCommand(ineligible.TopInstanceId, CardZone.EnergyLine)));
            Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(before - 1));
            Assert.That(state.TimedEffects, Has.Count.EqualTo(1));
            if (expire)
            {
                EndCurrentTurn(state);
                Assert.That(state.TimedEffects, Is.Empty);
                if (state.PendingDecision != null) Assert.That(UAPhaseEngine.DecideExtraDraw(state, new PlayerId(1), false).Accepted, Is.True);
                state.Phase = UAPhase.Main;
                EndCurrentTurn(state);
                if (state.PendingDecision != null) Assert.That(UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false).Accepted, Is.True);
                state.Phase = UAPhase.Main;
                state.Player(0).AvailableActionPoints = 0;
                Synthetic(state.Player(0), "expiry-extra-energy", CardZone.EnergyLine);
                CardState expired = Synthetic(state.Player(0), "expired-discount", CardZone.Hand, name: name, required: 4, ap: 1);
                Assert.That(UAEnergyCalculator.CanMeetEnergy(state.Player(0), expired.TopDefinition.EnergyRequirement), Is.True);
                RejectedUnchanged(state, 0, new PlayCharacterCommand(expired.TopInstanceId, CardZone.FrontLine), RejectReason.InsufficientActionPoints);
                return;
            }
            state.Player(0).AvailableActionPoints = 0;
            // This branch isolates the total-Energy and AP reductions; colour has its own boundary test below.
            CardState matching = Synthetic(state.Player(0), "discounted", CardZone.Hand, name: name, required: 4, ap: 1);
            Accepted(Do(state, 0, new PlayCharacterCommand(matching.TopInstanceId, CardZone.FrontLine)));
            Assert.That(state.Player(0).AvailableActionPoints, Is.Zero);
            Assert.That(state.TimedEffects, Is.Empty);
            CardState second = Synthetic(state.Player(0), "not-discounted-twice", CardZone.Hand, name: name, required: 4, ap: 1);
            RejectedUnchanged(state, 0, new PlayCharacterCommand(second.TopInstanceId, CardZone.FrontLine));
        }

        [TestCase(true)]
        [TestCase(false)]
        [Property("ReportCaseId", "UA_EFFECT_080_04")]
        public void DiscountPreservesRequiredRedColourWhileReducingPrintedTotal(bool hasOneRed)
        {
            MatchState state = Main();
            MixedEnergy(state.Player(0), hasOneRed ? 1 : 0, hasOneRed ? 2 : 3);
            CardState source = Raided080(state.Player(0));
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            state.Player(0).AvailableActionPoints = 1;
            CardState matching = DiscountHand(state.Player(0), "colour-boundary", 4, 1);
            Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Total, Is.EqualTo(3), "The discount reduces printed total four to three while preserving the printed red colour condition.");
            Assert.That(UAEnergyCalculator.CanMeetEnergy(state.Player(0), matching.TopDefinition.EnergyRequirement), Is.False);
            MatchCommand play = new PlayCharacterCommand(matching.TopInstanceId, CardZone.FrontLine);
            if (hasOneRed)
            {
                Accepted(Do(state, 0, play));
                Assert.That(state.TimedEffects, Is.Empty);
                Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(1), "The printed one AP is reduced to zero.");
                Assert.That(UAEnergyCalculator.Calculate(state.Player(0)).Colors[UAColor.Red], Is.EqualTo(1));
            }
            else
            {
                RejectedUnchanged(state, 0, play, RejectReason.InsufficientEnergy);
                Assert.That(state.TimedEffects, Has.Count.EqualTo(1), "All-blue Energy cannot meet the remaining red requirement or consume the discount.");
            }
        }

        [TestCase("total-energy")]
        [TestCase("ap")]
        [Property("ReportCaseId", "UA_EFFECT_080_04")]
        public void UnusedDiscountExpiryRestoresEachCostIndependently(string boundary)
        {
            MatchState state = Main();
            MixedEnergy(state.Player(0), 1, 2);
            CardState source = Raided080(state.Player(0));
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            EndCurrentTurn(state);
            Assert.That(state.TimedEffects, Is.Empty);
            if (state.PendingDecision != null) Assert.That(UAPhaseEngine.DecideExtraDraw(state, new PlayerId(1), false).Accepted, Is.True);
            state.Phase = UAPhase.Main;
            EndCurrentTurn(state);
            if (state.PendingDecision != null) Assert.That(UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false).Accepted, Is.True);
            state.Phase = UAPhase.Main;
            state.Player(0).AvailableActionPoints = boundary == "ap" ? 0 : 3;
            CardState matching = DiscountHand(state.Player(0), "expired-" + boundary, boundary == "total-energy" ? 4 : 3, 1);
            if (boundary == "ap") Assert.That(UAEnergyCalculator.CanMeetEnergy(state.Player(0), matching.TopDefinition.EnergyRequirement), Is.True);
            else Assert.That(state.Player(0).AvailableActionPoints, Is.GreaterThanOrEqualTo(matching.TopDefinition.APConsumption));
            RejectedUnchanged(state, 0, new PlayCharacterCommand(matching.TopInstanceId, CardZone.FrontLine),
                boundary == "ap" ? RejectReason.InsufficientActionPoints : RejectReason.InsufficientEnergy);
        }

        [TestCase("external-sideline")]
        [TestCase("activation-cost")]
        [TestCase("trigger-hand")]
        [TestCase("trigger-stay")]
        [TestCase("trigger-move")]
        [TestCase("trigger-no-energy")]
        [TestCase("trigger-wrong-base")]
        [Property("ReportCaseId", "UA_EFFECT_080_05")]
        public void SidelineDrawsTwoAndSeparateRaidTriggerResolvesEachBranch(string variation)
        {
            if (variation.StartsWith("trigger", StringComparison.Ordinal)) { Assert080RaidTrigger(variation); return; }
            MatchState state = Main();
            CardState source = Raided080(state.Player(0));
            CardState[] deck = Deck(state.Player(0), 3);
            if (variation == "activation-cost") Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            else UAAttackEngine.Sideline(state, source);
            Assert.That(state.Player(0).Hand.Select(c => c.TopInstanceId), Is.EqualTo(deck.Take(2).Select(c => c.TopInstanceId)));
            Assert.That(state.Player(0).Deck.Select(c => c.TopInstanceId), Is.EqualTo(deck.Skip(2).Select(c => c.TopInstanceId)));
            Assert.That(state.Player(0).Outside.Select(c => c.TopInstanceId), Does.Contain(source.TopInstanceId));
        }

        private static void Assert080RaidTrigger(string variation)
        {
            MatchState state = Trigger(C080);
            PlayerMatchState player = state.Player(1);
            player.AvailableActionPoints = 0;
            if (variation != "trigger-no-energy") Energy(player, 6);
            CardState basis = Line(player, variation == "trigger-wrong-base" ? C074 : C069, CardZone.EnergyLine);
            basis.Orientation = CardOrientation.Rested;
            OpenTrigger(state);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Kind, Is.EqualTo(EffectSessionKind.RaidTriggerChoice));
            bool unavailable = variation == "trigger-no-energy" || variation == "trigger-wrong-base";
            if (unavailable)
            {
                Assert.That(session.CandidateInstanceIds.Any(value => RaidTriggerChoiceTokenCodec.TryDecode(value, out RaidTriggerChoiceToken decoded) &&
                    (decoded.Choice == RaidTriggerChoice.PerformRaidStay || decoded.Choice == RaidTriggerChoice.PerformRaidMoveToFront)), Is.False);
                RejectedUnchanged(state, 1, new ResolveRaidTriggerCommand(session.Id,
                    RaidTriggerChoiceTokenCodec.Encode(RaidTriggerChoice.PerformRaidStay, basis.TopInstanceId, null)));
            }
            RaidTriggerChoice branch = unavailable || variation == "trigger-hand" ? RaidTriggerChoice.AddToHand
                : variation == "trigger-stay" ? RaidTriggerChoice.PerformRaidStay : RaidTriggerChoice.PerformRaidMoveToFront;
            string token = session.TokenMatching(value => RaidTriggerChoiceTokenCodec.TryDecode(value, out RaidTriggerChoiceToken decoded) && decoded.Choice == branch);
            Accepted(Do(state, 1, new ResolveRaidTriggerCommand(session.Id, token)));
            Assert.That(player.AvailableActionPoints, Is.Zero);
            Assert.That(player.RevealedLife, Is.Empty);
            if (branch == RaidTriggerChoice.AddToHand)
            {
                Assert.That(player.Hand.Select(c => c.TopInstanceId), Is.EqualTo(new[] { "report-a-trigger" }));
                Assert.That(Field(state, 1, basis.TopInstanceId).RaidStack, Has.Count.EqualTo(1));
            }
            else
            {
                CardState raided = Field(state, 1, "report-a-trigger");
                Assert.That(raided.RaidStack, Has.Count.EqualTo(2));
                Assert.That(raided.Orientation, Is.EqualTo(CardOrientation.Active));
                Assert.That(raided.Zone, Is.EqualTo(branch == RaidTriggerChoice.PerformRaidStay ? CardZone.EnergyLine : CardZone.FrontLine));
                Assert.That(raided.RaidAbilitiesEnabled, Is.True);
                Assert.That(player.Hand, Is.Empty);
            }
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        private static void AssertDrawTrigger(string cardId)
        {
            MatchState state = Trigger(cardId);
            CardState[] deck = Deck(state.Player(1), 3);
            OpenTrigger(state);
            Assert.That(state.Player(1).Hand.Select(c => c.TopInstanceId), Is.EqualTo(new[] { deck[0].TopInstanceId }));
            Assert.That(state.Player(1).Deck.Select(c => c.TopInstanceId), Is.EqualTo(deck.Skip(1).Select(c => c.TopInstanceId)));
            Assert.That(state.Player(1).Outside.Select(c => c.TopInstanceId), Is.EqualTo(new[] { "report-a-trigger" }));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.Player(1).FrontLine.Concat(state.Player(1).EnergyLine), Is.Empty);
        }

        private static MatchState Main()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            foreach (PlayerMatchState player in state.Players)
            {
                player.Deck.Clear(); player.Hand.Clear(); player.Life.Clear(); player.RevealedLife.Clear();
                player.FrontLine.Clear(); player.EnergyLine.Clear(); player.Outside.Clear(); player.Removed.Clear();
                player.MaximumActionPoints = 3; player.AvailableActionPoints = 3;
                Add(player, C069, CardZone.Life);
            }
            state.ActivePlayer = new PlayerId(0); state.Phase = UAPhase.Main;
            state.PendingDecision = null; state.PendingEffectSession = null;
            return state;
        }

        private static MatchState Trigger(string cardId)
        {
            MatchState state = Main(); state.Phase = UAPhase.Attack;
            CardState trigger = new CardState("report-a-trigger", EvaRedFixture.CreateDeck().Catalog[cardId], new PlayerId(1), CardZone.RevealedLife);
            state.Player(1).RevealedLife.Add(trigger);
            state.PendingAttack = new PendingAttackState(new PlayerId(0), new PlayerId(1), "report-a-attacker");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(new PlayerId(0), new PlayerId(1), new[] { trigger.TopInstanceId });
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void OpenTrigger(MatchState state)
        {
            Select(state, 1, state.Player(1).RevealedLife.Single());
            EffectSessionState confirm = state.PendingEffectSession;
            Accepted(Do(state, 1, new ChooseOptionCommand(confirm.Id, confirm.CandidateTokens.Single())));
        }

        private static void OpenBlock(MatchState state, CardState attacker)
        {
            Accepted(Do(state, 0, new DeclareAttackCommand(attacker.TopInstanceId)));
            EffectSessionState life = state.PendingEffectSession;
            Accepted(Do(state, 0, new SelectLifeCardsCommand(life.Id, life.CandidateTokens.Take(life.RequiredSelectionCount))));
            Accepted(Do(state, 1, new BeginBlockSelectionCommand()));
        }

        private static void EndCurrentTurn(MatchState state)
        {
            // Supply future normal draws so expiry verification cannot end in deck-out.
            foreach (PlayerMatchState player in state.Players) if (player.Deck.Count < 2) Deck(player, 3);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingAttack, Is.Null);
            PlayerId actor = state.ActivePlayer;
            if (state.Phase == UAPhase.Main) Assert.That(UAPhaseEngine.Advance(state, actor).Accepted, Is.True);
            if (state.Phase == UAPhase.Attack) Assert.That(UAPhaseEngine.Advance(state, actor).Accepted, Is.True);
            Assert.That(state.Phase, Is.EqualTo(UAPhase.End));
            Assert.That(UAPhaseEngine.Advance(state, actor).Accepted, Is.True);
        }

        private static void Deploy075(MatchState state, CardState source, CardZone line, CardState first, CardState second, bool declineSwap = true)
        {
            Accepted(Do(state, 0, new ActivateMainCommand(source.TopInstanceId)));
            Option(state, 0, line == CardZone.FrontLine ? "front" : "energy");
            Select(state, 0, first, second);
            if (declineSwap && state.PendingEffectSession != null) Select(state, 0);
        }

        private static void Select(MatchState state, int seat, params CardState[] cards)
        {
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session, Is.Not.Null);
            Accepted(Do(state, seat, new ChooseCardsCommand(session.Id, session.TokensFor(cards.Select(c => c.TopInstanceId)))));
        }

        private static void Option(MatchState state, int seat, string option)
        {
            EffectSessionState session = state.PendingEffectSession;
            // Generic option choices expose labels through the token resolver;
            // CandidateInstanceIds is the card-candidate projection, not option values.
            string token = session.CandidateTokens.Single(candidate =>
                session.TryResolveTokens(new[] { candidate }, out string[] values) &&
                values.Length == 1 && values[0] == option);
            Accepted(Do(state, seat, new ChooseOptionCommand(session.Id, token)));
        }

        private static CommandResult Do(MatchState state, int seat, MatchCommand command)
        {
            return new MatchCommandProcessor().Process(state, new PlayerId(seat),
                new MatchCommandEnvelope(state.MatchId, "report-a-" + Guid.NewGuid().ToString("N"), state.Revision, command));
        }

        private static void Accepted(CommandResult result) { Assert.That(result.Accepted, Is.True, result.Reason.ToString()); }

        private static void RejectedUnchanged(MatchState state, int seat, MatchCommand command, RejectReason? reason = null)
        {
            string before = CanonicalStateWriter.Write(state);
            CommandResult result = Do(state, seat, command);
            Assert.That(result.Accepted, Is.False);
            if (reason.HasValue) Assert.That(result.Reason, Is.EqualTo(reason.Value));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before), "Rejected commands must preserve all canonical match state.");
        }

        private static CardState Field(MatchState state, int seat, string id) { return EvaRuleCards.FindField(state.Player(seat), id); }
        private static CardState Hand(PlayerMatchState player, string id) { return Add(player, id, CardZone.Hand); }
        private static CardState Outside(PlayerMatchState player, string id) { return Add(player, id, CardZone.Outside); }
        private static CardState Line(PlayerMatchState player, string id, CardZone zone) { return Add(player, id, zone); }

        private static CardState Add(PlayerMatchState player, string id, CardZone zone)
        {
            var card = new CardState("report-a-" + player.Id.Value + "-" + zone + "-" + Guid.NewGuid().ToString("N"),
                EvaRedFixture.CreateDeck().Catalog[id], player.Id, zone) { Orientation = CardOrientation.Active };
            Zone(player, zone).Add(card);
            EvaRuleCards.NormalizeLines(player);
            return card;
        }

        private static List<CardState> Zone(PlayerMatchState player, CardZone zone)
        {
            switch (zone)
            {
                case CardZone.Deck: return player.Deck;
                case CardZone.Hand: return player.Hand;
                case CardZone.FrontLine: return player.FrontLine;
                case CardZone.EnergyLine: return player.EnergyLine;
                case CardZone.Outside: return player.Outside;
                case CardZone.Removed: return player.Removed;
                case CardZone.Life: return player.Life;
                default: throw new ArgumentOutOfRangeException(nameof(zone));
            }
        }

        private static CardState[] Deck(PlayerMatchState player, int count)
        {
            return Enumerable.Range(0, count).Select(_ => Add(player, C069, CardZone.Deck)).ToArray();
        }

        private static CardState Synthetic(PlayerMatchState player, string id, CardZone zone, int bp = 1000,
            string name = "Other Pilot", int required = 0, int ap = 1, UAColor color = UAColor.Red,
            CardType type = CardType.Character, int impact = 0)
        {
            var definition = new CardDefinition("TEST/report-a-" + id, type, bp, ap,
                new EnergyRequirement(required, new Dictionary<UAColor, int> { [color] = 1 }),
                new EnergyRequirement(1, new Dictionary<UAColor, int> { [color] = 1 }),
                "-", "-", TriggerKind.None, string.Empty, impact > 0 ? new[] { Keyword.Impact } : Array.Empty<Keyword>(), name, null, impact);
            var card = new CardState("report-a-" + id, definition, player.Id, zone) { Orientation = CardOrientation.Active };
            Zone(player, zone).Add(card); EvaRuleCards.NormalizeLines(player); return card;
        }

        private static void Rei(PlayerMatchState player, string id, int required)
        { Synthetic(player, id, CardZone.Outside, name: "綾波 レイ", required: required); }

        private static void Energy(PlayerMatchState player, int count)
        {
            var definition = new CardDefinition("TEST/report-a-energy-" + count, CardType.Character, 0, 1, EnergyRequirement.None,
                new EnergyRequirement(count, new Dictionary<UAColor, int> { [UAColor.Red] = count }),
                "-", "-", TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "battery");
            player.EnergyLine.Add(new CardState("report-a-battery-" + player.Id.Value, definition, player.Id, CardZone.EnergyLine));
            EvaRuleCards.NormalizeLines(player);
        }

        private static void MixedEnergy(PlayerMatchState player, int red, int blue)
        {
            var colors = new Dictionary<UAColor, int>();
            if (red > 0) colors[UAColor.Red] = red;
            if (blue > 0) colors[UAColor.Blue] = blue;
            var definition = new CardDefinition("TEST/report-a-mixed-energy", CardType.Character, 0, 1, EnergyRequirement.None,
                new EnergyRequirement(red + blue, colors), "-", "-", TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "mixed battery");
            player.EnergyLine.Add(new CardState("report-a-mixed-battery", definition, player.Id, CardZone.EnergyLine));
            EvaRuleCards.NormalizeLines(player);
        }

        private static CardState DiscountHand(PlayerMatchState player, string id, int total, int red)
        {
            var definition = new CardDefinition("TEST/report-a-" + id, CardType.Character, 1000, 1,
                new EnergyRequirement(total, new Dictionary<UAColor, int> { [UAColor.Red] = red }), EnergyRequirement.None,
                "-", "-", TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "碇 シンジ");
            var card = new CardState("report-a-" + id, definition, player.Id, CardZone.Hand);
            player.Hand.Add(card);
            return card;
        }

        private static CardState Raided080(PlayerMatchState player, CardZone zone = CardZone.FrontLine)
        {
            CardState basis = Line(player, C069, zone);
            basis.AddRaidLayer(new CardState("report-a-raid-" + Guid.NewGuid().ToString("N"), EvaRedFixture.CreateDeck().Catalog[C080], player.Id, CardZone.Hand));
            return basis;
        }

        private static void AssertEnergy(MatchState state, int amount)
        {
            EnergySupply supply = UAEnergyCalculator.Calculate(state.Player(0));
            Assert.That(supply.Total, Is.EqualTo(amount));
            Assert.That(supply.Colors[UAColor.Red], Is.EqualTo(amount));
        }
    }
}
