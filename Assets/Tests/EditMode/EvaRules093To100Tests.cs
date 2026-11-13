using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EvaRules093To100Tests
    {
        private const string Eva069 = "UA44BT/EVA-1-069C";
        private const string Eva074 = "UA44BT/EVA-1-074U";
        private const string Eva093 = "UA44BT/EVA-1-093C";
        private const string Eva094 = "UA44BT/EVA-1-094C";
        private const string Eva100 = "UA44BT/EVA-1-100U";
        private const string Rei = "\u7DBE\u6CE2 \u30EC\u30A4";
        private const string Shinji = "\u7887 \u30B7\u30F3\u30B8";
        private const string Unit00 = "\u96F6\u53F7\u6A5F";
        private const string Unit01 = "\u521D\u53F7\u6A5F";

        [Test]
        public void RegistryRetainsTheThreeExactTaskNineCardIds()
        {
            EvaRedRuleRegistry registry = EvaRedRuleRegistry.Create();

            Assert.That(registry.CardIds, Does.Contain(Eva093));
            Assert.That(registry.CardIds, Does.Contain(Eva094));
            Assert.That(registry.CardIds, Does.Contain(Eva100));
            Assert.That(registry.TryGetRule(Eva093, out EvaRedCardRule eva093),
                Is.True);
            Assert.That(registry.TryGetRule(
                "UA44BT/EVA-1-093", out EvaRedCardRule eva093Variant),
                Is.True);
            Assert.That(eva093Variant, Is.SameAs(eva093));
            Assert.That(registry.TryGetRule(Eva094, out EvaRedCardRule eva094),
                Is.True);
            Assert.That(registry.TryGetRule(
                "UA44BT/EVA-1-094R", out EvaRedCardRule eva094Variant),
                Is.True);
            Assert.That(eva094Variant, Is.SameAs(eva094));
            Assert.That(registry.TryGetRule(Eva100, out EvaRedCardRule eva100),
                Is.True);
            Assert.That(registry.TryGetRule(
                "UA44BT/EVA-1-100C", out EvaRedCardRule eva100Variant),
                Is.True);
            Assert.That(eva100Variant, Is.SameAs(eva100));
        }

        [Test]
        public void Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState field = AddHandCard(player, Eva093);
            CardState unit00 = AddDeckTop(player,
                Synthetic("top-unit00", CardType.Character, Unit00));
            CardState namedEvent = AddDeckTop(player,
                Synthetic("top-named-event", CardType.Event,
                    "event " + Unit01));
            CardState unit01 = AddDeckTop(player,
                Synthetic("top-unit01", CardType.Character,
                    "Eva " + Unit01));
            CardState ordinary = AddDeckTop(player,
                Synthetic("top-ordinary", CardType.Character, "ordinary"));
            CardState sixth = AddDeckTop(player,
                Synthetic("top-sixth", CardType.Character, "sixth"));
            // Insert-at-zero means the top five are sixth, ordinary, unit01,
            // namedEvent, unit00.

            CommandResult play = Process(state, 0, "093-play",
                new PlayFieldCommand(field.TopInstanceId,
                    CardZone.EnergyLine));

            Assert.That(play.Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId, Is.EqualTo("eva.093.on-play.search"));
            Assert.That(choose.CandidateInstanceIds,
                Is.EquivalentTo(new[]
                {
                    unit00.TopInstanceId, unit01.TopInstanceId
                }));
            EffectSessionView ownerView = new EffectSessionEngine()
                .CreateView(state, new PlayerId(0));
            Assert.That(ownerView.Candidates, Has.Count.EqualTo(5),
                "the owner must see every looked card before choosing");
            Assert.That(ownerView.Candidates.Count(item =>
                !string.IsNullOrEmpty(item.Token)), Is.EqualTo(2));
            Assert.That(ownerView.Candidates.Where(item =>
                    !string.IsNullOrEmpty(item.Token))
                .Select(item => item.DefinitionId), Is.EquivalentTo(new[]
                {
                    unit00.DefinitionId, unit01.DefinitionId
                }));
            Assert.That(new EffectSessionEngine().CreateView(
                state, new PlayerId(1)), Is.Null,
                "the opponent must not see the private top-five session");
            Assert.That(choose.CandidateTokens,
                Has.None.EqualTo(unit01.TopInstanceId));

            Assert.That(Process(state, 0, "093-choose",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.TokenFor(unit01.TopInstanceId) }))
                .Accepted, Is.True);

            EffectSessionState order = state.PendingEffectSession;
            Assert.That(order.ChoiceKind,
                Is.EqualTo(EffectChoiceKind.OrderCards));
            Assert.That(order.CandidateInstanceIds, Is.EquivalentTo(new[]
            {
                sixth.TopInstanceId,
                ordinary.TopInstanceId,
                namedEvent.TopInstanceId,
                unit00.TopInstanceId
            }));
            string[] desiredBottomOrder =
            {
                unit00.TopInstanceId,
                namedEvent.TopInstanceId,
                ordinary.TopInstanceId,
                sixth.TopInstanceId
            };
            Assert.That(Process(state, 0, "093-order",
                new OrderCardsCommand(order.Id,
                    desiredBottomOrder.Select(order.TokenFor)))
                .Accepted, Is.True);

            Assert.That(player.Hand.Select(card => card.TopInstanceId),
                Does.Contain(unit01.TopInstanceId));
            CollectionAssert.AreEqual(desiredBottomOrder,
                player.Deck.Select(card => card.TopInstanceId));
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void Eva093AllowsChoosingNoneAndRequiresCompleteOrdering()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState field = AddHandCard(player, Eva093);
            var topFive = new List<CardState>();
            for (int index = 0; index < 5; index++)
            {
                topFive.Insert(0, AddDeckTop(player, Synthetic(
                    "optional-" + index,
                    CardType.Character,
                    index == 2 ? Unit00 : "ordinary-" + index)));
            }

            Assert.That(Process(state, 0, "093-none-play",
                new PlayFieldCommand(field.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(Process(state, 0, "093-none",
                new ChooseCardsCommand(choose.Id, Array.Empty<string>()))
                .Accepted, Is.True);

            EffectSessionState order = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);
            CommandResult incomplete = Process(state, 0,
                "093-incomplete-order", new OrderCardsCommand(
                    order.Id, order.CandidateTokens.Take(4)));
            Assert.That(incomplete.Accepted, Is.False);
            Assert.That(incomplete.Reason,
                Is.EqualTo(RejectReason.IncompleteOrdering));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(Process(state, 0, "093-complete-order",
                new OrderCardsCommand(order.Id,
                    order.CandidateTokens.Reverse())).Accepted, Is.True);
            Assert.That(player.Hand, Has.Count.EqualTo(0));
            Assert.That(player.Deck, Has.Count.EqualTo(5));
            Assert.That(state.PublicCardReveals, Is.Empty,
                "Declining the optional search must not reveal any looked card.");
        }

        [Test]
        public void Eva093ZeroEligibleCandidatesStillOrdersAllLookedCards()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState field = AddHandCard(player, Eva093);
            for (int index = 0; index < 5; index++)
            {
                AddDeckTop(player, Synthetic("zero-" + index,
                    CardType.Character, "ordinary-" + index));
            }

            Assert.That(Process(state, 0, "093-zero-play",
                new PlayFieldCommand(field.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.StepId,
                Is.EqualTo("bottom"));
            Assert.That(state.PendingEffectSession.ChoiceKind,
                Is.EqualTo(EffectChoiceKind.OrderCards));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.EqualTo(5));
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(Process(state, 0, "093-zero-complete",
                new OrderCardsCommand(order.Id, order.CandidateTokens)).Accepted,
                Is.True);
            Assert.That(state.PublicCardReveals, Is.Empty);
            Assert.That(PlayerSnapshotBuilder.Build(state, new PlayerId(1))
                .RevealedIdentities, Is.Empty);
        }

        [Test]
        public void Eva093CancellingOptionalAddContinuesToMandatoryBottomOrder()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState field = AddHandCard(player, Eva093);
            for (int index = 0; index < 5; index++)
            {
                AddDeckTop(player, Synthetic("cancel-" + index,
                    CardType.Character,
                    index == 2 ? Unit00 : "ordinary-" + index));
            }

            Assert.That(Process(state, 0, "093-cancel-play",
                new PlayFieldCommand(field.TopInstanceId,
                    CardZone.EnergyLine)).Accepted, Is.True);
            EffectSessionState add = state.PendingEffectSession;

            Assert.That(Process(state, 0, "093-cancel-add",
                new CancelOptionalChoiceCommand(add.Id)).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            Assert.That(state.PendingEffectSession.StepId,
                Is.EqualTo("bottom"));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.EqualTo(5));
            Assert.That(state.CompletedEffectSession, Is.Null);
        }

        [Test]
        public void Eva093ActivateMainActivesOneEnergyCardOnlyOncePerTurn()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState field = AddLineCard(player, Eva093,
                CardZone.EnergyLine, CardOrientation.Active);
            CardState rested = AddLineCard(player, Eva069,
                CardZone.EnergyLine, CardOrientation.Rested);

            Assert.That(Process(state, 0, "093-activate",
                new ActivateMainCommand(field.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.CandidateTokens,
                Has.None.EqualTo(rested.TopInstanceId));
            Assert.That(Process(state, 0, "093-activate-target",
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor(rested.TopInstanceId) }))
                .Accepted, Is.True);
            Assert.That(player.EnergyLine.Single(card =>
                card.TopInstanceId == rested.TopInstanceId).Orientation,
                Is.EqualTo(CardOrientation.Active));

            CommandResult second = Process(state, 0, "093-activate-again",
                new ActivateMainCommand(field.TopInstanceId));
            Assert.That(second.Accepted, Is.False);
            Assert.That(second.Reason,
                Is.EqualTo(RejectReason.OncePerTurnUsed));
        }

        [Test]
        public void Eva093GetTriggerMovesTheExactCardToHand()
        {
            MatchState state = CreateTriggerState(Eva093);
            CardState trigger = state.Player(1).RevealedLife.Single();

            ResolveOrderedTriggers(state, trigger);

            Assert.That(state.Player(1).Hand.Select(card =>
                card.TopInstanceId), Does.Contain(trigger.TopInstanceId));
        }

        [TestCase(Shinji)]
        [TestCase("pilot " + Unit01)]
        public void Eva094MayBeUsedWithEitherPrintedFieldCondition(
            string qualifyingName)
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6, qualifyingName);
            CardState eventCard = AddHandCard(player, Eva094);
            AddLineCard(state.Player(1), Eva069, CardZone.FrontLine,
                CardOrientation.Active);

            CommandResult result = Process(state, 0, "094-condition-" +
                qualifyingName.Length, new PlayEventCommand(
                    eventCard.TopInstanceId));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.094.retire"));
        }

        [Test]
        public void Eva094RejectsWithoutShinjiOrUnit01AndRollsBackCosts()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6, "ordinary");
            CardState eventCard = AddHandCard(player, Eva094);
            int ap = player.AvailableActionPoints;
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, 0, "094-no-condition",
                new PlayEventCommand(eventCard.TopInstanceId));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(player.AvailableActionPoints, Is.EqualTo(ap));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void Eva094RetiresBp5000ThenOptionallyAttachesOutsideReiFaceDown()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            CardState shinji = AddLineCard(player,
                Synthetic("eligible-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            CardState blockedShinji = AddLineCard(player,
                Synthetic("blocked-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            AttachFaceDownForTest(blockedShinji,
                Synthetic("existing-under", CardType.Character, "hidden"),
                player.Id);
            CardState rei = AddOutsideCard(player,
                Synthetic("outside-rei", CardType.Character, Rei));
            AddOutsideCard(player,
                Synthetic("outside-other", CardType.Character, "other"));
            CardState eventCard = AddHandCard(player, Eva094);
            CardState bp5000 = AddLineCard(state.Player(1),
                Synthetic("bp5000", CardType.Character, "enemy", 5000),
                CardZone.FrontLine, CardOrientation.Active);
            CardState bp5500 = AddLineCard(state.Player(1),
                Synthetic("bp5500", CardType.Character, "enemy", 5500),
                CardZone.FrontLine, CardOrientation.Active);
            AddLineCard(state.Player(1),
                Synthetic("full-three", CardType.Character, "enemy", 3000),
                CardZone.FrontLine, CardOrientation.Active);
            AddLineCard(state.Player(1),
                Synthetic("full-four", CardType.Character, "enemy", 3000),
                CardZone.FrontLine, CardOrientation.Active);

            Assert.That(Process(state, 0, "094-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState retire = state.PendingEffectSession;
            Assert.That(retire.CandidateInstanceIds,
                Does.Contain(bp5000.TopInstanceId));
            Assert.That(retire.CandidateInstanceIds,
                Does.Not.Contain(bp5500.TopInstanceId));
            Assert.That(Process(state, 0, "094-retire",
                new ChooseCardsCommand(retire.Id,
                    new[] { retire.TokenFor(bp5000.TopInstanceId) }))
                .Accepted, Is.True);

            EffectSessionState chooseRei = state.PendingEffectSession;
            Assert.That(chooseRei.RuleId, Is.EqualTo("eva.094.attach"));
            Assert.That(chooseRei.CandidateInstanceIds,
                Is.EqualTo(new[] { rei.TopInstanceId }));
            Assert.That(chooseRei.CandidateTokens,
                Has.None.EqualTo(rei.TopInstanceId));
            Assert.That(Process(state, 0, "094-rei",
                new ChooseCardsCommand(chooseRei.Id,
                    new[] { chooseRei.TokenFor(rei.TopInstanceId) }))
                .Accepted, Is.True);

            EffectSessionState chooseShinji = state.PendingEffectSession;
            Assert.That(chooseShinji.RuleId, Is.EqualTo("eva.094.attach"));
            Assert.That(chooseShinji.StepId, Is.EqualTo("shinji"));
            Assert.That(chooseShinji.MinimumSelections, Is.EqualTo(1));
            Assert.That(chooseShinji.MaximumSelections, Is.EqualTo(1));
            Assert.That(chooseShinji.IsOptional, Is.False);
            string beforeEmptyShinji = CanonicalStateWriter.Write(state);
            long revisionBeforeEmptyShinji = state.Revision;
            CommandResult emptyShinji = Process(state, 0,
                "094-empty-shinji", new ChooseCardsCommand(
                    chooseShinji.Id, Array.Empty<string>()));
            Assert.That(emptyShinji.Accepted, Is.False);
            Assert.That(emptyShinji.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.Revision, Is.EqualTo(revisionBeforeEmptyShinji));
            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(beforeEmptyShinji));
            Assert.That(chooseShinji.CandidateInstanceIds,
                Is.EqualTo(new[] { shinji.TopInstanceId }));
            Assert.That(Process(state, 0, "094-shinji",
                new ChooseCardsCommand(chooseShinji.Id,
                    new[] { chooseShinji.TokenFor(shinji.TopInstanceId) }))
                .Accepted, Is.True);

            shinji = EvaRuleCards.FindField(player, shinji.TopInstanceId);
            Assert.That(FaceDownIds(shinji),
                Is.EqualTo(new[] { rei.TopInstanceId }));
            Assert.That(player.Outside.Select(card => card.TopInstanceId),
                Does.Not.Contain(rei.TopInstanceId));
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(bp5000.TopInstanceId));
            Assert.That(CanonicalStateWriter.Write(state.DeepClone()),
                Is.EqualTo(CanonicalStateWriter.Write(state)));
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        public void Eva094MayChooseNoReiAndEndsWithoutShinjiChoice()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 6);
            AddLineCard(player,
                Synthetic("optional-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            AddOutsideCard(player,
                Synthetic("optional-rei", CardType.Character, Rei));
            CardState eventCard = AddHandCard(player, Eva094);
            CardState target = AddLineCard(state.Player(1), Eva069,
                CardZone.FrontLine, CardOrientation.Active);

            Process(state, 0, "094-none-play",
                new PlayEventCommand(eventCard.TopInstanceId));
            EffectSessionState retire = state.PendingEffectSession;
            Process(state, 0, "094-none-retire",
                new ChooseCardsCommand(retire.Id,
                    new[] { retire.TokenFor(target.TopInstanceId) }));
            EffectSessionState rei = state.PendingEffectSession;
            CommandResult result = Process(state, 0, "094-none-rei",
                new ChooseCardsCommand(rei.Id, Array.Empty<string>()));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(player.Outside.Select(card => card.Definition.Name),
                Does.Contain(Rei));
        }

        [Test]
        public void Eva094SpecialCanRetireAnyBpFromAFullEnemyFrontLine()
        {
            MatchState state = CreateTriggerState(Eva094);
            PlayerMatchState attacker = state.Player(0);
            CardState high = null;
            for (int index = 0; index < 4; index++)
            {
                CardState card = AddLineCard(attacker, Synthetic(
                    "special-" + index, CardType.Character, "enemy",
                    6000 + index), CardZone.FrontLine,
                    CardOrientation.Active);
                if (index == 3)
                {
                    high = card;
                }
            }
            CardState trigger = state.Player(1).RevealedLife.Single();

            ResolveOrderedTriggers(state, trigger);
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.Kind,
                Is.EqualTo(EffectSessionKind.SpecialTriggerTarget));
            Assert.That(target.CandidateInstanceIds, Has.Count.EqualTo(4));
            CommandResult result = Process(state, 1, "094-special-target",
                new ResolveTriggerTargetCommand(target.Id,
                    target.TokenFor(high.TopInstanceId)));

            Assert.That(result.Accepted, Is.True);
            Assert.That(attacker.Outside.Select(card => card.TopInstanceId),
                Does.Contain(high.TopInstanceId));
        }

        [Test]
        public void Eva094AttachedCardSurvivesCloneAndLeavesWithItsHost()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            CardState shinji = AddLineCard(player,
                Synthetic("clone-shinji", CardType.Character, Shinji),
                CardZone.FrontLine, CardOrientation.Active);
            CardState hidden = Synthetic(
                "clone-hidden", CardType.Character, Rei);
            AttachFaceDownForTest(shinji, hidden, player.Id);

            MatchState clone = state.DeepClone();
            CardState clonedShinji = clone.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == shinji.TopInstanceId);
            Assert.That(FaceDownIds(clonedShinji),
                Is.EqualTo(new[] { hidden.TopInstanceId }));

            UAAttackEngine.Sideline(clone, clonedShinji);
            Assert.That(clone.Player(0).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(hidden.TopInstanceId));
            MatchStateInvariantValidator.AssertValid(clone);
        }

        [Test]
        public void Eva100PaysOneThenImmediatelyActivatesTwoAp()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            SetActionPoints(player, maximum: 3, available: 2);
            CardState eventCard = AddHandCard(player, Eva100);

            Assert.That(Process(state, 0, "100-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(3));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(Process(state, 0, "100-next-phase",
                new AdvancePhaseCommand()).Accepted, Is.True);
        }

        [Test]
        public void Eva100AutomaticRecoveryNeverExceedsMaximumActionPoints()
        {
            MatchState state = CreateMainState();
            PlayerMatchState player = state.Player(0);
            AddEnergy(player, 3);
            SetActionPoints(player, maximum: 3, available: 3);
            CardState eventCard = AddHandCard(player, Eva100);

            Assert.That(Process(state, 0, "100-capped-play",
                new PlayEventCommand(eventCard.TopInstanceId)).Accepted,
                Is.True);
            Assert.That(player.AvailableActionPoints, Is.EqualTo(3));
            Assert.That(state.PendingEffectSession, Is.Null);
            MatchStateInvariantValidator.AssertValid(state);
        }

        [Test]
        public void Eva100FinalRestoresLifeOnlyWhenLifeIsZeroAtResolution()
        {
            MatchState zeroLife = CreateTriggerState(Eva100);
            AddDeckTop(zeroLife.Player(1), Eva069);
            CardState final = zeroLife.Player(1).RevealedLife.Single();

            ResolveOrderedTriggers(zeroLife, final);

            Assert.That(zeroLife.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(zeroLife.Player(1).Deck, Is.Empty);

            MatchState hasLife = CreateTriggerState(Eva100);
            AddLife(hasLife.Player(1), 1);
            AddDeckTop(hasLife.Player(1), Eva069);
            CardState ineligible = hasLife.Player(1).RevealedLife.Single();
            ResolveOrderedTriggers(hasLife, ineligible);
            Assert.That(hasLife.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(hasLife.Player(1).Deck, Has.Count.EqualTo(1));
        }

        [Test]
        public void MultipleEva100FinalsOnlyFirstRestoresLife()
        {
            MatchState state = CreateTriggerState(Eva100, Eva100);
            CardState top = AddDeckTop(state.Player(1), Eva069);
            CardState next = AddDeckTop(state.Player(1), Eva074);
            CardState[] finals = state.Player(1).RevealedLife.ToArray();

            ResolveOrderedTriggers(state, finals);

            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.Player(1).Life.Single().TopInstanceId,
                Is.EqualTo(next.TopInstanceId));
            Assert.That(state.Player(1).Deck.Select(card =>
                card.TopInstanceId), Does.Contain(top.TopInstanceId));
            Assert.That(state.Player(1).Outside.Count(card =>
                card.DefinitionId == Eva100), Is.EqualTo(2));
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
            SetActionPoints(state.Player(0), 3, 3);
            return state;
        }

        private static MatchState CreateTriggerState(params string[] cardIds)
        {
            MatchState state = CreateMainState();
            state.Phase = UAPhase.Attack;
            PlayerMatchState defender = state.Player(1);
            foreach (string cardId in cardIds)
            {
                CardState card = NewCard("trigger-" +
                    defender.RevealedLife.Count, cardId, defender.Id,
                    CardZone.RevealedLife);
                defender.RevealedLife.Add(card);
            }

            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), "task9-attacker");
            state.AttackStep = AttackStep.TriggerCheck;
            state.PendingTriggerCheck = new TriggerCheckState(
                new PlayerId(0), new PlayerId(1),
                defender.RevealedLife.Select(card => card.TopInstanceId));
            UATriggerEngine.BeginTriggerCheck(state);
            return state;
        }

        private static void ResolveOrderedTriggers(
            MatchState state,
            params CardState[] cards)
        {
            for (int index = 0; index < cards.Length; index++)
            {
                EffectSessionState order = state.PendingEffectSession;
                CommandResult result = Process(state, 1,
                    "trigger-order-task9-" + index,
                    new ChooseCardsCommand(order.Id,
                        new[] { order.TokenFor(cards[index].TopInstanceId) }));
                Assert.That(result.Accepted, Is.True);
                EffectSessionState activation = state.PendingEffectSession;
                Assert.That(Process(state, 1, "trigger-confirm-task9-" + index,
                    new ChooseOptionCommand(activation.Id,
                        activation.CandidateTokens.Single())).Accepted, Is.True);
            }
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
            CardState card)
        {
            card.Zone = CardZone.Outside;
            player.Outside.Add(card);
            return card;
        }

        private static CardState AddDeckTop(
            PlayerMatchState player,
            string cardId)
        {
            return AddDeckTop(player, NewCard("deck-" + cardId + "-" +
                player.Deck.Count, cardId, player.Id, CardZone.Deck));
        }

        private static CardState AddDeckTop(
            PlayerMatchState player,
            CardState card)
        {
            card.Zone = CardZone.Deck;
            player.Deck.Insert(0, card);
            return card;
        }

        private static CardState AddLineCard(
            PlayerMatchState player,
            string cardId,
            CardZone zone,
            CardOrientation orientation)
        {
            return AddLineCard(player, NewCard("line-" + cardId + "-" +
                (player.FrontLine.Count + player.EnergyLine.Count), cardId,
                player.Id, zone), zone, orientation);
        }

        private static CardState AddLineCard(
            PlayerMatchState player,
            CardState card,
            CardZone zone,
            CardOrientation orientation)
        {
            if (card.Owner != player.Id)
            {
                card = new CardState(card.TopInstanceId, card.TopDefinition,
                    player.Id, zone);
            }

            List<CardState> line = zone == CardZone.FrontLine
                ? player.FrontLine
                : player.EnergyLine;
            card.Zone = zone;
            card.Slot = line.Count;
            card.Orientation = orientation;
            line.Add(card);
            return card;
        }

        private static CardState NewCard(
            string instanceId,
            string cardId,
            PlayerId owner,
            CardZone zone)
        {
            return new CardState(instanceId,
                EvaRedFixture.CreateDeck().Catalog[cardId], owner, zone);
        }

        private static CardState Synthetic(
            string instanceId,
            CardType type,
            string name,
            int bp = 1000)
        {
            return new CardState(instanceId, new CardDefinition(
                "TEST/" + instanceId,
                type,
                bp,
                1,
                EnergyRequirement.None,
                EnergyRequirement.None,
                "-",
                "-",
                TriggerKind.None,
                string.Empty,
                Array.Empty<Keyword>(),
                name), new PlayerId(0), CardZone.Hand);
        }

        private static void AddEnergy(
            PlayerMatchState player,
            int generated,
            string name = "battery")
        {
            CardState card = new CardState("energy-" +
                player.EnergyLine.Count, new CardDefinition(
                    "TEST/energy-" + generated + "-" + name,
                    CardType.Character,
                    1000,
                    1,
                    EnergyRequirement.None,
                    new EnergyRequirement(generated,
                        new Dictionary<UAColor, int>
                        {
                            [UAColor.Red] = generated
                        }),
                    "-",
                    "-",
                    TriggerKind.None,
                    string.Empty,
                    Array.Empty<Keyword>(),
                    name), player.Id, CardZone.EnergyLine)
            {
                Slot = player.EnergyLine.Count
            };
            player.EnergyLine.Add(card);
        }

        private static void AddLife(PlayerMatchState player, int count)
        {
            for (int index = 0; index < count; index++)
            {
                CardState card = NewCard("life-task9-" + index,
                    Eva069, player.Id, CardZone.Life);
                player.Life.Add(card);
            }
        }

        private static void SetActionPoints(
            PlayerMatchState player,
            int maximum,
            int available)
        {
            typeof(PlayerMatchState).GetProperty(
                    nameof(PlayerMatchState.MaximumActionPoints))
                .SetValue(player, maximum);
            typeof(PlayerMatchState).GetProperty(
                    nameof(PlayerMatchState.AvailableActionPoints))
                .SetValue(player, available);
        }

        private static IReadOnlyList<string> FaceDownIds(CardState card)
        {
            PropertyInfo property = typeof(CardState).GetProperty(
                "FaceDownCards");
            Assert.That(property, Is.Not.Null,
                "Task 9 requires authoritative face-down attachment state");
            var layers = (IEnumerable<CardLayerState>)property.GetValue(card);
            return layers.Select(layer => layer.InstanceId).ToArray();
        }

        private static void AttachFaceDownForTest(
            CardState host,
            CardState attachment,
            PlayerId controller)
        {
            MethodInfo method = typeof(CardState).GetMethod(
                "AttachFaceDown",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null,
                "Task 9 requires a canonical face-down attachment operation");
            attachment.Controller = controller;
            method.Invoke(host, new object[] { attachment });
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
