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

        [TestCase(TriggerKind.Draw, false)]
        [TestCase(TriggerKind.Active, false)]
        [TestCase(TriggerKind.Raid, false)]
        [TestCase(TriggerKind.Final, false)]
        [TestCase(TriggerKind.Get, false)]
        [TestCase(TriggerKind.Color, false)]
        [TestCase(TriggerKind.Special, false)]
        [TestCase(TriggerKind.Draw, true)]
        public void TriggerActivationPublishesTheChosenPublicCard(TriggerKind kind, bool cancel)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, kind);
            AddRemainingLife(state, 1);
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-trigger", state.PendingEffectSession.CandidateTokens.Take(1));
            CardState card = state.Player(1).RevealedLife.Single();
            string definitionId = card.TopDefinition.CardId;
            CommandResult result = ResolveLifeTrigger(state, "activate-trigger", card.TopInstanceId, cancel);
            MatchEvent[] activations = result.Events.Where(item => item.EventType == MatchEventType.TriggerActivated).ToArray();
            if (cancel)
            {
                Assert.That(activations, Is.Empty);
                return;
            }
            Assert.That(activations, Has.Length.EqualTo(1));
            Assert.That(PublicCardPresentationPayload.TryDecode(activations[0].Payload,
                out int owner, out string publicDefinition), Is.True);
            Assert.That(owner, Is.EqualTo(1));
            Assert.That(publicDefinition, Is.EqualTo(definitionId));
        }

        [Test]
        public void LegacyTriggerOrderAlsoPublishesTheActivatedCard()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw);
            AddRemainingLife(state, 1);
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-legacy-trigger", state.PendingEffectSession.CandidateTokens.Take(1));
            CardState card = state.Player(1).RevealedLife.Single();
            var session = new EffectSessionState(state.NextSessionId("legacy-trigger"),
                new PlayerId(1), 1, new[] { card.TopInstanceId }, EffectSessionKind.LifeTriggerOrder);
            state.PendingEffectSession = session;
            CommandResult result = Process(state, new PlayerId(1), "activate-legacy-trigger",
                new OrderLifeTriggersCommand(session.Id, session.CandidateTokens));
            Assert.That(result.Accepted, Is.True);
            MatchEvent activation = result.Events.Single(item => item.EventType == MatchEventType.TriggerActivated);
            Assert.That(PublicCardPresentationPayload.TryDecode(activation.Payload,
                out int owner, out string definition), Is.True);
            Assert.That(owner, Is.EqualTo(1));
            Assert.That(definition, Is.EqualTo(card.TopDefinition.CardId));
        }

        [Test]
        public void RaidChoiceTokenCodecPreservesExistingOpaqueFormat()
        {
            string token = RaidTriggerChoiceTokenCodec.Encode(
                RaidTriggerChoice.PerformRaidMoveToFront,
                "body|含分隔符",
                "replace:目标");

            Assert.That(token, Is.EqualTo("3|9:body|含分隔符|10:replace:目标"));
            Assert.That(RaidTriggerChoiceTokenCodec.TryDecode(
                token, out RaidTriggerChoiceToken decoded), Is.True);
            Assert.That(decoded.Choice,
                Is.EqualTo(RaidTriggerChoice.PerformRaidMoveToFront));
            Assert.That(decoded.TargetInstanceId, Is.EqualTo("body|含分隔符"));
            Assert.That(decoded.ReplacementInstanceId, Is.EqualTo("replace:目标"));
        }

        [TestCase("")]
        [TestCase("3|broken")]
        [TestCase("999|0:|0:")]
        public void RaidChoiceTokenCodecRejectsMalformedTokens(string token)
        {
            Assert.That(RaidTriggerChoiceTokenCodec.TryDecode(
                token, out _), Is.False);
        }

        [Test]
        public void MultipleLifeCardsRevealTogetherAndDefenderChoosesNextCard()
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
                    selection.CandidateTokens));

            Assert.That(reveal.Accepted, Is.True);
            Assert.That(reveal.Events.Any(item => item.EventType == MatchEventType.TriggerActivated), Is.False);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(state.PendingEffectSession.MinimumSelections,
                Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.MaximumSelections,
                Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.RequiredSelectionCount,
                Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.IsOptional, Is.False);
            Assert.That(state.PendingEffectSession.CandidateInstanceIds.All(
                id => !state.PendingEffectSession.Id.Contains(id)), Is.True);
        }

        [Test]
        public void SelectingOneImmediateTriggerReopensSelectionForTheOther()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);
            AddRemainingLife(state, 1);
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-two-triggers",
                state.PendingEffectSession.CandidateTokens.Take(2));
            EffectSessionState first = state.PendingEffectSession;
            string drawId = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Draw).TopInstanceId;
            string finalId = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Final).TopInstanceId;
            int deckBefore = state.Player(1).Deck.Count;

            CommandResult chosen = ResolveLifeTrigger(state, "choose-draw-first", drawId);

            Assert.That(chosen.Accepted, Is.True);
            Assert.That(state.Player(1).Deck, Has.Count.EqualTo(deckBefore - 1));
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(drawId));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Is.EqualTo(new[] { finalId }));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.PendingEffectSession.Id, Is.Not.EqualTo(first.Id));
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Is.EqualTo(new[] { finalId }));
        }

        [Test]
        public void MultipleTriggerTokensAreRejectedWithoutMutation()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-invalid-trigger-order",
                state.PendingEffectSession.CandidateTokens);
            EffectSessionState order = state.PendingEffectSession;
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, new PlayerId(1),
                "invalid-multi-trigger", new ChooseCardsCommand(order.Id,
                    order.CandidateTokens));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void CancelAfterOneTriggerDeclinesOnlyTheRemainingTrigger()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);
            AddRemainingLife(state, 1);
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-before-cancel",
                state.PendingEffectSession.CandidateTokens.Take(2));
            string drawId = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Draw).TopInstanceId;
            string finalId = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Final).TopInstanceId;
            int deckBefore = state.Player(1).Deck.Count;
            Assert.That(ResolveLifeTrigger(state, "draw-before-cancel", drawId).Accepted, Is.True);
            CommandResult cancelled = ResolveLifeTrigger(state,
                "cancel-remaining-trigger", finalId, cancel: true);

            Assert.That(cancelled.Accepted, Is.True);
            Assert.That(state.Player(1).Deck, Has.Count.EqualTo(deckBefore - 1));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Is.SupersetOf(new[] { drawId, finalId }));
            Assert.That(state.PendingTriggerCheck, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void TargetTriggerFinishesBeforeNextTriggerPanelOpens()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Active, TriggerKind.Draw);
            AddRemainingLife(state, 1);
            AddFrontCharacter(state, 1, "friendly-target", 1000);
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-target-and-draw",
                state.PendingEffectSession.CandidateTokens.Take(2));
            string activeId = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;
            string drawId = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Draw).TopInstanceId;

            Assert.That(ResolveLifeTrigger(state, "choose-active-first", activeId).Accepted, Is.True);
            EffectSessionState target = state.PendingEffectSession;
            Assert.That(target.Kind,
                Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Contain(drawId));

            Assert.That(Process(state, new PlayerId(1), "resolve-active-first",
                new ResolveTriggerTargetCommand(target.Id,
                    target.TokenFor("friendly-target"))).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Is.EqualTo(new[] { drawId }));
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
                    selection.CandidateTokens));
            string finalId = state.Player(1).RevealedLife.Single().TopInstanceId;

            CommandResult result = ResolveLifeTrigger(state, "order-final", finalId);

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(finalId));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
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
                    selection.CandidateTokens));
            CommandResult result = CancelAllLifeTriggers(state, "decline");

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Outside, Has.Count.EqualTo(2));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.WinnerPlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(result.Events.Select(item => item.EventType).Last(),
                Is.EqualTo(MatchEventType.MatchEnded));
            Assert.That(result.Events.Last().Payload, Is.EqualTo("winner=0"));
        }

        [Test]
        public void BlockedImpactRevealsTogetherBeforeDefenderChoosesNextCard()
        {
            MatchState state = CreateBlockedImpactMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);

            EffectSessionState order = OpenBlockedImpactTriggerOrder(
                state,
                "blocked-impact-order");

            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
            Assert.That(state.PendingTriggerCheck.RevealedInstanceIds,
                Is.EqualTo(state.Player(1).RevealedLife.Select(card =>
                    card.TopInstanceId)));
            Assert.That(order.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(order.Owner, Is.EqualTo(new PlayerId(1)));
            Assert.That(order.CandidateInstanceIds, Has.Count.EqualTo(2));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
        }

        [Test]
        public void BlockedImpactWaitsForTriggerCompletionBeforeZeroLifeVictory()
        {
            MatchState state = CreateBlockedImpactMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Final);
            OpenBlockedImpactTriggerOrder(
                state,
                "blocked-impact-victory");

            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));

            CommandResult result = CancelAllLifeTriggers(
                state, "blocked-impact-decline");

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(state.WinnerPlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.PendingAttack, Is.Null);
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
            MatchState start = EvaRedFixture.CreateUnstartedMatch();
            MatchSetupEngine.DecideMulligan(
                start,
                new PlayerId(0),
                false);
            while (start.Player(0).Deck.Count > 7)
            {
                CardState card = start.Player(0).Deck[
                    start.Player(0).Deck.Count - 1];
                start.Player(0).Deck.RemoveAt(
                    start.Player(0).Deck.Count - 1);
                card.Zone = CardZone.Removed;
                start.Player(0).Removed.Add(card);
            }
            SetProperty(start.Player(0), nameof(PlayerMatchState.TurnsStarted), 2);

            SetupResult startResult = MatchSetupEngine.DecideMulligan(
                start,
                new PlayerId(1),
                false);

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
                    selection.CandidateTokens));
            string drawId = trigger.Player(1).RevealedLife.Single().TopInstanceId;
            ResolveLifeTrigger(trigger, "draw-trigger", drawId);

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
            RevealSelectedLife(
                state, "reveal-sequence", selection.CandidateTokens);
            string draw = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Draw).TopInstanceId;
            string active = state.Player(1).RevealedLife.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;

            CommandResult result = ResolveLifeTrigger(state, "ordered-sequence", draw);

            Assert.That(result.Accepted, Is.True);
            EffectSessionState next = state.PendingEffectSession;
            Assert.That(next.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            result = ResolveLifeTrigger(state, "choose-active-next", active);
            Assert.That(result.Accepted, Is.True);
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(draw));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                    card.TopInstanceId),
                Is.EqualTo(new[] { active }));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ActiveTriggerChoiceRespectsYellowPreventionAndStillBuffs(
            bool preventActivation,
            bool useEvaRule)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Active);
            if (useEvaRule)
            {
                state.Player(1).Life[0] = new CardState(
                    "eva-active-trigger",
                    EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-074U"],
                    new PlayerId(1),
                    CardZone.Life);
            }
            AddRemainingLife(state, 1);
            CardState target = AddFrontCharacter(
                state, 1, "rested-friendly", 1000);
            target.Orientation = CardOrientation.Rested;
            if (preventActivation)
            {
                UAActivationEngine.PreventNextActivation(target, "yellow:trigger");
            }
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            string triggerId = state.Player(1).Life.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;
            Process(state, new PlayerId(0), "reveal-active",
                new SelectLifeCardsCommand(
                    selection.Id,
                    new[] { selection.TokenFor(triggerId) }));
            ResolveLifeTrigger(state, "order-active", triggerId);
            EffectSessionState targetSession = state.PendingEffectSession;

            CommandResult resolved = Process(
                state,
                new PlayerId(1),
                "target-active",
                new ResolveTriggerTargetCommand(
                    targetSession.Id,
                    targetSession.TokenFor("rested-friendly")));

            Assert.That(resolved.Accepted, Is.True);
            CardState committed = state.Player(1).FrontLine.Single();
            Assert.That(committed.Orientation, Is.EqualTo(preventActivation
                ? CardOrientation.Rested
                : CardOrientation.Active));
            Assert.That(committed.Modifiers.Single().BPDelta, Is.EqualTo(3000));
            Assert.That(committed.Modifiers.Count(modifier =>
                modifier.Expiry == EffectExpiry.NextActivation), Is.Zero);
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
                new SelectLifeCardsCommand(
                    selection.Id,
                    new[] { selection.TokenFor(triggerId) }));
            ResolveLifeTrigger(state, "order-removal-" + trigger, triggerId);
            EffectSessionState target = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "target-removal-" + trigger,
                new ResolveTriggerTargetCommand(
                    target.Id,
                    target.TokenFor("removal-target")));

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
                new SelectLifeCardsCommand(
                    selection.Id,
                    new[] { selection.TokenFor(raidId) }));
            ResolveLifeTrigger(state, "order-raid", raidId);
            EffectSessionState raid = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "choose-raid-get",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    raid.TokenMatching(value => value.StartsWith(
                        RaidChoicePrefix(RaidTriggerChoice.AddToHand)))));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Hand.Select(card => card.TopInstanceId),
                Does.Contain(raidId));
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Has.None.EqualTo(raidId));
        }

        [Test]
        public void RaidTriggerAlwaysOffersHandAndSidelineWithoutLegalRaid()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(
                state,
                UACardDataParser.ParseRequiredEnergy("3赤1"));
            AddRemainingLife(state, 1);

            EffectSessionState raid = OpenRaidTriggerSession(state, raidId);

            Assert.That(raid.Kind,
                Is.EqualTo(EffectSessionKind.RaidTriggerChoice));
            Assert.That(raid.CandidateInstanceIds, Has.Count.EqualTo(2));
            Assert.That(raid.CandidateInstanceIds, Has.Some.StartsWith(
                ((int)RaidTriggerChoice.AddToHand).ToString() + "|"));
            Assert.That(raid.CandidateInstanceIds, Has.Some.StartsWith(
                ((int)RaidTriggerChoice.SendToSideline).ToString() + "|"));
            EffectSessionSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1)).PendingEffectSession;
            Assert.That(snapshot.Candidates.All(candidate =>
                candidate.Token.StartsWith("ct_",
                    System.StringComparison.Ordinal) &&
                RaidTriggerChoiceTokenCodec.TryDecode(
                    candidate.DisplayText, out _)), Is.True);
            Assert.That(snapshot.Candidates.Select(candidate =>
            {
                RaidTriggerChoiceTokenCodec.TryDecode(
                    candidate.DisplayText, out var decoded);
                return decoded.Choice;
            }), Is.EquivalentTo(new[]
            {
                RaidTriggerChoice.AddToHand,
                RaidTriggerChoice.SendToSideline
            }));
        }

        [Test]
        public void RaidTriggerChoiceCanSendRevealedCardToSideline()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(state);
            AddRemainingLife(state, 1);
            EffectSessionState raid = OpenRaidTriggerSession(state, raidId);
            string sidelinePrefix =
                ((int)RaidTriggerChoice.SendToSideline).ToString() + "|";

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "choose-raid-sideline",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    raid.TokenMatching(value =>
                        value.StartsWith(sidelinePrefix))));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            Assert.That(state.Player(1).Outside.Select(card =>
                    card.TopInstanceId),
                Does.Contain(raidId));
            Assert.That(state.Player(1).Hand.Select(card =>
                    card.TopInstanceId),
                Has.None.EqualTo(raidId));
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingTriggerCheck, Is.Null);
        }

        [Test]
        public void RaidTriggerWaitsForWhenPlayedBeforeResumingTriggerCheck()
        {
            MatchState state = CreateDirectDamageMatch(2);
            string raidId = ReplaceLifeWithRaidTrigger(
                state,
                cardId: "UAPR/EVA-1-079UR");
            var drawDefinition = new CardDefinition(
                "TEST/SECOND-DRAW-TRIGGER", CardType.Event, 0, 0,
                EnergyRequirement.None, EnergyRequirement.None,
                string.Empty, string.Empty, TriggerKind.Draw, "Draw");
            const string drawId = "second-draw-trigger";
            state.Player(1).Life.Add(new CardState(drawId, drawDefinition,
                new PlayerId(1), CardZone.Life));
            const string targetId = "raid-when-played-base";
            AddNamedFrontCharacter(
                state, 1, "raid-when-played-base", "綾波 レイ");
            AddColorCard(
                state,
                1,
                "raid-when-played-rei",
                CardZone.Outside,
                UAColor.Red,
                1,
                1,
                name: "綾波 レイ");
            OpenLifeSelection(state);
            RevealSelectedLife(state, "reveal-raid-and-draw",
                state.PendingEffectSession.CandidateTokens);
            Assert.That(ResolveLifeTrigger(state, "choose-raid-before-draw", raidId).Accepted, Is.True);
            EffectSessionState raid = state.PendingEffectSession;

            CommandResult resolved = Process(
                state,
                new PlayerId(1),
                "raid-when-played",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    raid.TokenMatching(value =>
                        value.StartsWith(RaidChoicePrefix(
                            RaidTriggerChoice.PerformRaidStay)) &&
                        value.Contains(targetId))));

            Assert.That(resolved.Accepted, Is.True,
                resolved.Reason.ToString());
            Assert.That(state.PendingEffectSession, Is.Not.Null);
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.079.on-play.attach"));
            CardState fieldCard = state.Player(1).FrontLine.Single();
            Assert.That(fieldCard.RaidStack.Select(layer => layer.InstanceId),
                Is.EqualTo(new[] { targetId, raidId }));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Not.Contain(raidId));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Contain(drawId));
            Assert.That(state.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.EqualTo(raidId));

            MatchState mismatchedSession = state.DeepClone();
            mismatchedSession.PendingEffectSession = new EffectSessionState(
                mismatchedSession.PendingEffectSession.Id,
                new PlayerId(1),
                1,
                new[] { "raid-when-played-rei" });
            Assert.Throws<System.InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(mismatchedSession),
                "an unrelated session cannot excuse a missing Trigger source");

            EffectSessionState whenPlayed = state.PendingEffectSession;
            CommandResult completed = Process(
                state,
                new PlayerId(1),
                "raid-when-played-complete",
                new CancelOptionalChoiceCommand(whenPlayed.Id));

            Assert.That(completed.Accepted, Is.True,
                completed.Reason.ToString());
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Is.EqualTo(new[] { drawId }));
            Assert.That(state.PendingTriggerCheck, Is.Not.Null);
            fieldCard = state.Player(1).FrontLine.Single();
            Assert.That(fieldCard.RaidStack.Select(layer => layer.InstanceId),
                Is.EqualTo(new[] { targetId, raidId }));
        }

        [Test]
        public void NestedResumeRejectsMissingTriggerOutsideRaidStack()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(state);
            OpenRaidTriggerSession(state, raidId);
            PlayerMatchState player = state.Player(1);
            CardState trigger = player.RevealedLife.Single();
            player.RevealedLife.Remove(trigger);
            trigger.Zone = CardZone.Outside;
            player.Outside.Add(trigger);
            state.PendingEffectSession = null;

            RuleResult result = UATriggerEngine.ResumeAfterNestedEffect(state);

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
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
                new SelectLifeCardsCommand(
                    selection.Id,
                    new[] { selection.TokenFor(id) }));

            CommandResult result = ResolveLifeTrigger(state, "order-immediate-" + trigger, id);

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

        [Test]
        public void TriggerSessionsUseOneMonotonicSequenceAndRejectOldModal()
        {
            MatchState state = CreateDirectDamageMatch(2);
            ReplaceLifeWithTriggers(state, TriggerKind.Draw, TriggerKind.Active);
            AddRemainingLife(state, 1);
            AddFrontCharacter(state, 1, "sequence-target", 1000);
            OpenLifeSelection(state);
            EffectSessionState lifeSelection = state.PendingEffectSession;
            string draw = state.Player(1).Life.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Draw).TopInstanceId;
            string active = state.Player(1).Life.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;
            RevealSelectedLife(
                state,
                "sequence-reveal",
                lifeSelection.TokensFor(new[] { draw, active }));
            EffectSessionState order = state.PendingEffectSession;
            ResolveLifeTrigger(state, "sequence-order", draw);
            EffectSessionState next = state.PendingEffectSession;
            ResolveLifeTrigger(state, "sequence-next", active);
            EffectSessionState target = state.PendingEffectSession;

            Assert.That(lifeSelection.Id, Does.EndWith(":s1"));
            Assert.That(order.Id, Does.EndWith(":s2"));
            Assert.That(next.Id, Does.EndWith(":s4"));
            Assert.That(target.Id, Does.EndWith(":s6"));
            Assert.That(state.SessionSequence, Is.EqualTo(6));
            string before = CanonicalStateWriter.Write(state);

            CommandResult stale = Process(
                state,
                new PlayerId(1),
                "stale-modal",
                new ResolveTriggerTargetCommand(
                    order.Id,
                    target.TokenFor("sequence-target")));

            Assert.That(stale.Accepted, Is.False);
            Assert.That(stale.Reason,
                Is.EqualTo(RejectReason.EffectSessionMismatch));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void SameTriggerInstanceReopenedLaterGetsFreshSessionId()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Active);
            AddRemainingLife(state, 1);
            AddRemainingLifeCard(state, 1, "second-remaining-life");
            AddFrontCharacter(state, 1, "reused-trigger-target", 1000);
            OpenLifeSelection(state);
            EffectSessionState firstSelection = state.PendingEffectSession;
            string triggerId = state.Player(1).Life.Single(card =>
                card.TopDefinition.Trigger == TriggerKind.Active).TopInstanceId;
            RevealSelectedLife(
                state,
                "first-reused-reveal",
                new[] { firstSelection.TokenFor(triggerId) });
            ResolveLifeTrigger(state, "first-reused-order", triggerId);
            EffectSessionState firstTarget = state.PendingEffectSession;
            Process(state, new PlayerId(1), "first-reused-target",
                new ResolveTriggerTargetCommand(
                    firstTarget.Id,
                    firstTarget.TokenFor("reused-trigger-target")));

            CardState recycled = state.Player(1).Outside.Single(card =>
                card.TopInstanceId == triggerId);
            state.Player(1).Outside.Remove(recycled);
            recycled.Zone = CardZone.Life;
            state.Player(1).Life.Add(recycled);
            state.Player(0).FrontLine.Single(card =>
                    card.TopInstanceId == "damage-attacker").Orientation =
                CardOrientation.Active;
            OpenLifeSelection(state, "-reused-2");
            EffectSessionState secondSelection = state.PendingEffectSession;
            RevealSelectedLife(
                state,
                "second-reused-reveal",
                new[] { secondSelection.TokenFor(triggerId) });
            ResolveLifeTrigger(state, "second-reused-order", triggerId);
            EffectSessionState secondTarget = state.PendingEffectSession;

            Assert.That(secondTarget.Id, Is.Not.EqualTo(firstTarget.Id));
            string before = CanonicalStateWriter.Write(state);
            CommandResult stale = Process(
                state,
                new PlayerId(1),
                "old-reused-target-modal",
                new ResolveTriggerTargetCommand(
                    firstTarget.Id,
                    firstTarget.TokenFor("reused-trigger-target")));
            Assert.That(stale.Reason,
                Is.EqualTo(RejectReason.EffectSessionMismatch));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void RaidTriggerNeverOffersPrintedRaidCharacterAsBase()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidTriggerId = ReplaceLifeWithRaidTrigger(state);
            AddRemainingLife(state, 1);
            AddNamedFrontCharacter(state, 1, "legal-rei", "綾波 レイ");
            AddNamedFrontCharacter(
                state,
                1,
                "printed-raid-rei",
                "綾波 レイ",
                raidPrinted: true);
            AddNamedFrontCharacter(state, 1, "wrong-name", "碇 シンジ");
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            RevealSelectedLife(
                state,
                "reveal-raid-base-check",
                new[] { selection.TokenFor(raidTriggerId) });
            ResolveLifeTrigger(state, "order-raid-base-check", raidTriggerId);
            EffectSessionState raid = state.PendingEffectSession;

            Assert.That(raid.CandidateInstanceIds.Any(token =>
                token.Contains("legal-rei")), Is.True);
            Assert.That(raid.CandidateInstanceIds.Any(token =>
                token.Contains("printed-raid-rei")), Is.False);
            Assert.That(raid.CandidateInstanceIds.Any(token =>
                token.Contains("wrong-name")), Is.False);
            string before = CanonicalStateWriter.Write(state);

            CommandResult forged = Process(
                state,
                new PlayerId(1),
                "forged-printed-raid-base",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    "printed-raid-rei"));

            Assert.That(forged.Accepted, Is.False);
            Assert.That(forged.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void EnergyLineRaidCanStayWhenFrontLineIsFull()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(state);
            AddRemainingLife(state, 1);
            AddNamedEnergyCharacter(state, 1, "energy-rei", "綾波 レイ");
            for (int index = 0; index < 4; index++)
            {
                AddNamedFrontCharacter(
                    state, 1, "front-" + index, "front filler " + index);
            }

            EffectSessionState raid = OpenRaidTriggerSession(state, raidId);
            Assert.That(raid.CandidateInstanceIds.Any(token =>
                token.Contains("energy-rei")), Is.True);
            int apBefore = state.Player(1).AvailableActionPoints;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "raid-stay-energy",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    raid.TokenMatching(value =>
                        value.StartsWith(RaidChoicePrefix(
                            RaidTriggerChoice.PerformRaidStay)) &&
                        value.Contains("energy-rei"))));

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Events.All(item =>
                !item.Payload.Contains("energy-rei")), Is.True);
            Assert.That(state.Player(1).EnergyLine.Single().RaidStack.Count,
                Is.EqualTo(2));
            Assert.That(state.Player(1).FrontLine, Has.Count.EqualTo(4));
            Assert.That(state.Player(1).AvailableActionPoints,
                Is.EqualTo(apBefore), "Trigger Raid does not pay AP");
        }

        [Test]
        public void EnergyLineRaidCanChooseToMoveIntoOpenFrontLine()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(state);
            AddRemainingLife(state, 1);
            AddNamedEnergyCharacter(state, 1, "moving-rei", "綾波 レイ");
            EffectSessionState raid = OpenRaidTriggerSession(state, raidId);

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "raid-move-open-front",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    raid.TokenMatching(value =>
                        value.StartsWith(RaidChoicePrefix(
                            RaidTriggerChoice.PerformRaidMoveToFront)) &&
                        value.Contains("moving-rei"))));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).EnergyLine, Is.Empty);
            Assert.That(state.Player(1).FrontLine.Single().TopInstanceId,
                Is.EqualTo(raidId));
            Assert.That(state.Player(1).FrontLine.Single().RaidStack.Count,
                Is.EqualTo(2));
        }

        [Test]
        public void FullFrontRaidMoveRequiresValidReplacementAtomically()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(state);
            AddRemainingLife(state, 1);
            AddNamedEnergyCharacter(state, 1, "full-rei", "綾波 レイ");
            for (int index = 0; index < 4; index++)
            {
                AddNamedFrontCharacter(
                    state, 1, "replace-" + index, "filler " + index);
            }

            EffectSessionState raid = OpenRaidTriggerSession(state, raidId);
            string before = CanonicalStateWriter.Write(state);
            CommandResult invalid = Process(
                state,
                new PlayerId(1),
                "raid-invalid-replacement",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    "not-a-front-card"));

            Assert.That(invalid.Accepted, Is.False);
            Assert.That(invalid.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult valid = Process(
                state,
                new PlayerId(1),
                "raid-valid-replacement",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    raid.TokenMatching(value =>
                        value.StartsWith(RaidChoicePrefix(
                            RaidTriggerChoice.PerformRaidMoveToFront)) &&
                        value.Contains("full-rei") &&
                        value.Contains("replace-2"))));

            Assert.That(valid.Accepted, Is.True);
            Assert.That(state.Player(1).FrontLine, Has.Count.EqualTo(4));
            Assert.That(state.Player(1).FrontLine.Select(card =>
                    card.TopInstanceId),
                Does.Contain(raidId));
            Assert.That(state.Player(1).Removed.Select(card =>
                    card.TopInstanceId),
                Does.Contain("replace-2"));
        }

        [Test]
        public void TriggerRaidStillChecksRequiredEnergyWithoutPayingAp()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string raidId = ReplaceLifeWithRaidTrigger(
                state,
                UACardDataParser.ParseRequiredEnergy("3赤1"));
            AddRemainingLife(state, 1);
            AddNamedEnergyCharacter(state, 1, "unfunded-rei", "綾波 レイ");
            EffectSessionState raid = OpenRaidTriggerSession(state, raidId);

            Assert.That(raid.CandidateInstanceIds.Any(token =>
                token.Contains("unfunded-rei")), Is.False);
            string before = CanonicalStateWriter.Write(state);
            CommandResult result = Process(
                state,
                new PlayerId(1),
                "unfunded-trigger-raid",
                new ResolveRaidTriggerCommand(
                    raid.Id,
                    "unfunded-rei"));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [TestCase(UAColor.Red, 2500)]
        [TestCase(UAColor.Blue, 3500)]
        public void ColorRemovalUsesCurrentBpAndRejectsTargetsAboveThreshold(
            UAColor color, int threshold)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithColorTrigger(state, color);
            CardState eligible = AddFrontCharacter(
                state, 0, "eligible", threshold + 500);
            eligible.Modifiers.Add(new CardModifierState(
                "reduced-bp", -500, EnergyRequirement.None, null,
                EffectExpiry.EndOfTurn));
            CardState tooLarge = AddFrontCharacter(
                state, 0, "too-large", threshold + 1);
            EffectSessionState session = OpenRaidTriggerSession(
                state, "color-trigger");

            Assert.That(session, Is.Not.Null, "The threshold target must be selectable.");
            Assert.That(session.CandidateInstanceIds, Does.Contain("eligible"));
            Assert.That(session.CandidateInstanceIds, Does.Not.Contain("too-large"));
            string before = CanonicalStateWriter.Write(state);
            Assert.That(UATriggerEngine.ResolveTriggerTarget(
                state, new PlayerId(1), session.Id, tooLarge.TopInstanceId)
                .Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(Process(state, new PlayerId(1), "resolve-color",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor("eligible"))).Accepted, Is.True);
            PlayerMatchState opponent = state.Player(0);
            Assert.That((color == UAColor.Red ? opponent.Outside : opponent.Hand)
                .Select(card => card.TopInstanceId), Does.Contain("eligible"));
            Assert.That(opponent.FrontLine.Select(card => card.TopInstanceId),
                Does.Contain("too-large").And.Not.Contain("eligible"));
        }

        [TestCase(UAColor.Red, 2500)]
        [TestCase(UAColor.Blue, 3500)]
        public void ColorRemovalRechecksCurrentBpBeforeMutating(
            UAColor color, int threshold)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithColorTrigger(state, color);
            AddFrontCharacter(state, 0, "growing-target", threshold);
            EffectSessionState session = OpenRaidTriggerSession(
                state, "color-trigger");
            Assert.That(session, Is.Not.Null, "The threshold target must be selectable.");
            state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "growing-target").Modifiers.Add(
                new CardModifierState("growth", 1, EnergyRequirement.None,
                    null, EffectExpiry.EndOfTurn));
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, new PlayerId(1), "grown-target",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor("growing-target")));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [Test]
        public void BlueReturnsRaidTopToHandAndUnderlyingCardsOutside()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithColorTrigger(state, UAColor.Blue);
            CardState target = AddFrontCharacter(state, 0, "blue-target-base", 1000);
            var topDefinition = new CardDefinition(
                "TEST/BLUE-TOP", CardType.Character, 2500, 0,
                EnergyRequirement.None, EnergyRequirement.None, "", "",
                TriggerKind.None, "", new[] { Keyword.Raid }, "top",
                new RaidRequirement(RaidRequirementKind.Name, "blue-target-base"));
            target.AddRaidLayer(new CardState("blue-target-top", topDefinition,
                new PlayerId(0), CardZone.Hand));
            target.AttachFaceDown(new CardState("blue-attachment", topDefinition,
                new PlayerId(1), CardZone.Hand));
            EffectSessionState session = OpenRaidTriggerSession(state, "color-trigger");
            Assert.That(session, Is.Not.Null, "Blue must offer the Raid stack.");
            state.Player(0).FrontLine.RemoveAll(card =>
                card.TopInstanceId == "damage-attacker");

            Assert.That(Process(state, new PlayerId(1), "blue-stack",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor("blue-target-top"))).Accepted, Is.True);

            PlayerMatchState defender = state.Player(0);
            Assert.That(defender.Hand.Select(card => card.TopInstanceId),
                Does.Contain("blue-target-top"));
            Assert.That(defender.Outside.Select(card => card.TopInstanceId),
                Does.Contain("blue-target-base"));
            Assert.That(defender.FrontLine, Is.Empty);
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain("blue-attachment"));
            Assert.That(defender.Hand.Single().RaidStack, Has.Count.EqualTo(1));
            Assert.That(defender.Hand.Single().FaceDownCards, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void YellowRestsAnyBpTargetAndPreventsOneActivation(bool alreadyRested)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithColorTrigger(state, UAColor.Yellow);
            CardState target = AddFrontCharacter(state, 0, "yellow-target", 10000);
            if (alreadyRested) target.Orientation = CardOrientation.Rested;
            EffectSessionState session = OpenRaidTriggerSession(state, "color-trigger");
            Assert.That(session, Is.Not.Null, "Yellow has no BP limit.");

            Assert.That(Process(state, new PlayerId(1), "yellow-target",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor("yellow-target"))).Accepted, Is.True);

            CardState committed = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "yellow-target");
            Assert.That(committed.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(committed.Modifiers.Single().Id,
                Is.EqualTo(session.Id + ":prevent-active"));
            Assert.That(UAActivationEngine.TryActivate(committed), Is.False);
            Assert.That(committed.Orientation, Is.EqualTo(CardOrientation.Rested));
            Assert.That(UAActivationEngine.TryActivate(committed), Is.True);
            Assert.That(committed.Orientation, Is.EqualTo(CardOrientation.Active));
        }

        [Test]
        public void SpecialRetiresWithoutBpLimit()
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithTriggers(state, TriggerKind.Special);
            AddFrontCharacter(state, 0, "special-target", 10000);
            EffectSessionState session = OpenRaidTriggerSession(state, "life-trigger-0");

            Assert.That(Process(state, new PlayerId(1), "special-target",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor("special-target"))).Accepted, Is.True);
            Assert.That(state.Player(0).Outside.Select(card => card.TopInstanceId),
                Does.Contain("special-target"));
        }

        [TestCase(UAColor.Red)]
        [TestCase(UAColor.Blue)]
        [TestCase(UAColor.Yellow)]
        [TestCase(null)]
        public void RemovalTriggersRejectNewlyProtectedTargetsWithoutMutation(UAColor? color)
        {
            MatchState state = CreateDirectDamageMatch(1);
            if (color.HasValue) ReplaceLifeWithColorTrigger(state, color.Value);
            else ReplaceLifeWithTriggers(state, TriggerKind.Special);
            var definition = new CardDefinition("UAPR/EVA-1-079UR",
                CardType.Character, 1000, 0, EnergyRequirement.None,
                EnergyRequirement.None, "", "", TriggerKind.None, "",
                new[] { Keyword.Raid }, "Protected target",
                new RaidRequirement(RaidRequirementKind.Name,
                    "protected-target-base"));
            var baseDefinition = new CardDefinition("TEST/PROTECTED-BASE",
                CardType.Character, 1000, 0, EnergyRequirement.None,
                EnergyRequirement.None, "", "", TriggerKind.None, "");
            var target = new CardState("protected-target-base", baseDefinition,
                new PlayerId(0), CardZone.FrontLine) { Slot = 1 };
            target.AddRaidLayer(new CardState("protected-target", definition,
                new PlayerId(0), CardZone.Hand));
            state.Player(0).FrontLine.Add(target);
            target.AttachFaceDown(new CardState("attachment-0", definition,
                new PlayerId(0), CardZone.Hand));
            EffectSessionState session = OpenRaidTriggerSession(state,
                color.HasValue ? "color-trigger" : "life-trigger-0");
            target = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "protected-target");
            for (int index = 1; index < 4; index++)
                target.AttachFaceDown(new CardState("attachment-" + index,
                    definition, new PlayerId(0), CardZone.Hand));
            string before = CanonicalStateWriter.Write(state);

            CommandResult result = Process(state, new PlayerId(1), "protected-target",
                new ResolveTriggerTargetCommand(session.Id,
                    session.TokenFor("protected-target")));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        [TestCase("")]
        [TestCase("赤1青1")]
        public void AmbiguousColorDoesNotOfferRemovalTargets(string energy)
        {
            MatchState state = CreateDirectDamageMatch(1);
            ReplaceLifeWithColorTrigger(state, UAColor.Red, energy);
            AddFrontCharacter(state, 0, "small-target", 1000);

            Assert.That(OpenRaidTriggerSession(state, "color-trigger"), Is.Null);
            Assert.That(state.Player(0).FrontLine.Select(card => card.TopInstanceId),
                Does.Contain("small-target"));
        }

        [Test]
        public void PurpleOffersOnlyEligibleOutsideCharactersAndExcludesTriggerSource()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Purple);
            AddColorCard(state, 1, "purple-legal", CardZone.Outside,
                UAColor.Purple, 1, 2);
            AddColorCard(state, 1, "purple-removed", CardZone.Removed,
                UAColor.Purple, 1, 2);
            AddColorCard(state, 1, "purple-wrong-color", CardZone.Outside,
                UAColor.Green, 1, 2);
            AddColorCard(state, 1, "purple-wrong-ap", CardZone.Outside,
                UAColor.Purple, 2, 2);
            AddColorCard(state, 1, "purple-too-expensive", CardZone.Outside,
                UAColor.Purple, 1, 3);
            AddColorCard(state, 1, "purple-event", CardZone.Outside,
                UAColor.Purple, 1, 2, CardType.Event);

            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);

            Assert.That(session.RuleId,
                Is.EqualTo("system.trigger.color.purple"));
            Assert.That(session.StepId, Is.EqualTo("card"));
            Assert.That(session.CandidateInstanceIds,
                Is.EqualTo(new[] { "purple-legal" }));
            Assert.That(session.CandidateInstanceIds, Does.Not.Contain(triggerId));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Contain(triggerId),
                "the current Trigger must still be revealed while candidates are fixed");
        }

        [Test]
        public void PurpleOffersEligibleMulticolorOutsideCharacter()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Purple);
            AddColorCard(state, 1, "purple-green-legal", CardZone.Outside,
                UAColor.Purple, 1, 2, generatedEnergy: "緑1");

            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);

            Assert.That(session, Is.Not.Null);
            Assert.That(session.CandidateInstanceIds,
                Is.EqualTo(new[] { "purple-green-legal" }));
        }

        [Test]
        public void PurplePlaysActiveToFrontAndWaitsForWhenPlayed()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Purple);
            CardState candidate = AddColorCard(
                state,
                1,
                "purple-when-played",
                CardZone.Outside,
                UAColor.Purple,
                1,
                3,
                CardType.Character,
                "UA44BT/EVA-1-074U");
            EffectSessionState triggerSession = OpenRaidTriggerSession(
                state, triggerId);
            int apBefore = state.Player(1).AvailableActionPoints;

            CommandResult played = Process(
                state,
                new PlayerId(1),
                "purple-play",
                new ChooseCardsCommand(
                    triggerSession.Id,
                    new[] { triggerSession.TokenFor(candidate.TopInstanceId) }));

            Assert.That(played.Accepted, Is.True, played.Reason.ToString());
            CardState fieldCard = state.Player(1).FrontLine.Single(card =>
                card.TopInstanceId == candidate.TopInstanceId);
            Assert.That(fieldCard.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(state.Player(1).AvailableActionPoints,
                Is.EqualTo(apBefore), "color Trigger plays do not pay AP");
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.074.on-play.top"));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Contain(triggerId),
                "Trigger Check cannot resume before When Played resolves");

            EffectSessionState whenPlayed = state.PendingEffectSession;
            CommandResult completed = Process(
                state,
                new PlayerId(1),
                "purple-when-played-complete",
                new CancelOptionalChoiceCommand(whenPlayed.Id));

            Assert.That(completed.Accepted, Is.True,
                completed.Reason.ToString());
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(triggerId));
            Assert.That(state.PendingTriggerCheck, Is.Null);
        }

        [Test]
        public void GreenOffersOnlyEligibleHandCharactersAndBothLines()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Green);
            AddColorCard(state, 1, "green-legal", CardZone.Hand,
                UAColor.Green, 1, 2);
            AddColorCard(state, 1, "green-outside", CardZone.Outside,
                UAColor.Green, 1, 2);
            AddColorCard(state, 1, "green-wrong-color", CardZone.Hand,
                UAColor.Purple, 1, 2);
            AddColorCard(state, 1, "green-wrong-ap", CardZone.Hand,
                UAColor.Green, 0, 2);
            AddColorCard(state, 1, "green-too-expensive", CardZone.Hand,
                UAColor.Green, 1, 3);
            AddColorCard(state, 1, "green-event", CardZone.Hand,
                UAColor.Green, 1, 2, CardType.Event);
            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);

            Assert.That(session.RuleId,
                Is.EqualTo("system.trigger.color.green"));
            Assert.That(session.CandidateInstanceIds,
                Is.EqualTo(new[] { "green-legal" }));

            CommandResult selected = Process(
                state,
                new PlayerId(1),
                "green-select",
                new ChooseCardsCommand(
                    session.Id,
                    new[] { session.TokenFor("green-legal") }));

            Assert.That(selected.Accepted, Is.True,
                selected.Reason.ToString());
            Assert.That(state.PendingEffectSession.StepId, Is.EqualTo("line"));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.EqualTo(2));
        }

        [Test]
        public void GreenOffersEligibleMulticolorHandCharacter()
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Green);
            AddColorCard(state, 1, "green-purple-legal", CardZone.Hand,
                UAColor.Green, 1, 2, generatedEnergy: "紫1");

            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);

            Assert.That(session, Is.Not.Null);
            Assert.That(session.CandidateInstanceIds,
                Is.EqualTo(new[] { "green-purple-legal" }));
        }

        [TestCase("left-hand")]
        [TestCase("energy-increased")]
        public void GreenRejectsStaleCardChoiceWithoutAdvancingSession(
            string staleKind)
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Green);
            AddColorCard(state, 1, "green-stale-choice", CardZone.Hand,
                UAColor.Green, 1, 3, CardType.Character,
                "UA44BT/EVA-1-074U");
            AddColorCard(state, 1, "green-valid-choice", CardZone.Hand,
                UAColor.Green, 1, 2);
            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);
            string staleToken = session.TokenFor("green-stale-choice");
            if (staleKind == "left-hand")
            {
                CardState moved = state.Player(1).Hand.Single(card =>
                    card.TopInstanceId == "green-stale-choice");
                state.Player(1).Hand.Remove(moved);
                moved.Zone = CardZone.Outside;
                state.Player(1).Outside.Add(moved);
            }
            else
            {
                AddColorCard(state, 1, "green-discount-ended",
                    CardZone.FrontLine, UAColor.Green, 1, 0);
            }
            MatchStateInvariantValidator.AssertValid(state);
            string before = CanonicalStateWriter.Write(state);

            CommandResult rejected = Process(
                state,
                new PlayerId(1),
                "green-stale-choice-" + staleKind,
                new ChooseCardsCommand(session.Id, new[] { staleToken }));

            Assert.That(rejected.Accepted, Is.False);
            Assert.That(rejected.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            Assert.That(state.PendingEffectSession.StepId, Is.EqualTo("card"));
            Assert.That(state.PendingEffectSession.SelectionsForStep("card"),
                Is.Empty);
            Assert.That(state.CompletedEffectSession, Is.Null);

            CommandResult selected = Process(
                state,
                new PlayerId(1),
                "green-reselect-" + staleKind,
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor("green-valid-choice") }));

            Assert.That(selected.Accepted, Is.True, selected.Reason.ToString());
            Assert.That(state.PendingEffectSession.StepId, Is.EqualTo("line"));
        }

        [TestCase("front", CardZone.FrontLine)]
        [TestCase("energy", CardZone.EnergyLine)]
        public void GreenPlaysActiveToSelectedLine(
            string lineOption,
            CardZone expectedZone)
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Green);
            AddColorCard(state, 1, "green-play", CardZone.Hand,
                UAColor.Green, 1, 3, CardType.Character,
                "UA44BT/EVA-1-074U");
            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);
            Assert.That(Process(
                state,
                new PlayerId(1),
                "green-card-" + lineOption,
                new ChooseCardsCommand(
                    session.Id,
                    new[] { session.TokenFor("green-play") })).Accepted,
                Is.True);
            session = state.PendingEffectSession;

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "green-line-" + lineOption,
                new ChooseOptionCommand(
                    session.Id,
                    session.CandidateTokens[
                        lineOption == "front" ? 0 : 1]));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            CardState played = (expectedZone == CardZone.FrontLine
                    ? state.Player(1).FrontLine
                    : state.Player(1).EnergyLine)
                .Single(card => card.TopInstanceId == "green-play");
            Assert.That(played.Orientation, Is.EqualTo(CardOrientation.Active));
            Assert.That(state.PendingEffectSession.RuleId,
                Is.EqualTo("eva.074.on-play.top"));
            Assert.That(state.Player(1).RevealedLife.Select(card =>
                card.TopInstanceId), Does.Contain(triggerId));

            EffectSessionState whenPlayed = state.PendingEffectSession;
            Assert.That(Process(
                state,
                new PlayerId(1),
                "green-when-played-" + lineOption,
                new CancelOptionalChoiceCommand(whenPlayed.Id)).Accepted,
                Is.True);
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(triggerId));
        }

        [TestCase("front", CardZone.FrontLine)]
        [TestCase("energy", CardZone.EnergyLine)]
        public void FullColorPlayLineChoosesOneStackAndRemovesItAtomically(
            string lineOption,
            CardZone targetZone)
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Green);
            AddColorCard(state, 1, "green-full-line", CardZone.Hand,
                UAColor.Green, 1, 2);
            for (int index = 0; index < 4; index++)
            {
                AddColorCard(state, 1, lineOption + "-occupant-" + index,
                    targetZone, UAColor.Green, 1, 0);
            }
            CardState replacement = (targetZone == CardZone.FrontLine
                    ? state.Player(1).FrontLine
                    : state.Player(1).EnergyLine)[0];
            CardState attachment = AddColorCard(
                state, 1, "replacement-attachment", CardZone.Hand,
                UAColor.Green, 1, 0);
            state.Player(1).Hand.Remove(attachment);
            replacement.AttachFaceDown(attachment);

            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);
            Process(state, new PlayerId(1), "full-card-" + lineOption,
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor("green-full-line") }));
            session = state.PendingEffectSession;
            Process(state, new PlayerId(1), "full-line-" + lineOption,
                new ChooseOptionCommand(session.Id,
                    session.CandidateTokens[
                        lineOption == "front" ? 0 : 1]));
            EffectSessionState replacementSession = state.PendingEffectSession;

            Assert.That(replacementSession.RuleId,
                Is.EqualTo("system.trigger.color.replace." + lineOption));
            Assert.That(replacementSession.SourceInstanceId,
                Is.EqualTo("green-full-line"));
            Assert.That(replacementSession.CandidateInstanceIds,
                Is.EqualTo((targetZone == CardZone.FrontLine
                        ? state.Player(1).FrontLine
                        : state.Player(1).EnergyLine)
                    .Select(card => card.TopInstanceId)));

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "full-replace-" + lineOption,
                new ChooseCardsCommand(
                    replacementSession.Id,
                    new[]
                    {
                        replacementSession.TokenFor(
                            replacement.TopInstanceId)
                    }));

            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            Assert.That(state.Player(1).Removed.Select(card =>
                card.TopInstanceId), Does.Contain(replacement.TopInstanceId));
            Assert.That(state.Player(1).Outside.Select(card =>
                card.TopInstanceId), Does.Contain(attachment.TopInstanceId));
            Assert.That((targetZone == CardZone.FrontLine
                    ? state.Player(1).FrontLine
                    : state.Player(1).EnergyLine).Select(card =>
                        card.TopInstanceId), Does.Contain("green-full-line"));
        }

        [TestCase("missing")]
        [TestCase("wrong-line")]
        [TestCase("line-shrunk")]
        public void ColorReplacementRejectsStaleOrWrongLineTokenWithoutMutation(
            string staleKind)
        {
            MatchState state = CreateDirectDamageMatch(1);
            string triggerId = ReplaceLifeWithPlayColorTrigger(
                state, UAColor.Green);
            AddColorCard(state, 1, "green-stale", CardZone.Hand,
                UAColor.Green, 1, 2);
            for (int index = 0; index < 4; index++)
            {
                AddColorCard(state, 1, "stale-front-" + index,
                    CardZone.FrontLine, UAColor.Green, 1, 0);
            }
            EffectSessionState session = OpenRaidTriggerSession(
                state, triggerId);
            Process(state, new PlayerId(1), "stale-card",
                new ChooseCardsCommand(session.Id,
                    new[] { session.TokenFor("green-stale") }));
            session = state.PendingEffectSession;
            Process(state, new PlayerId(1), "stale-line",
                new ChooseOptionCommand(session.Id,
                    session.CandidateTokens[0]));
            EffectSessionState replacementSession = state.PendingEffectSession;
            CardState replacement = state.Player(1).FrontLine[0];
            string beforeForgery = CanonicalStateWriter.Write(state);
            CommandResult forged = Process(
                state,
                new PlayerId(1),
                "forged-replacement-" + staleKind,
                new ChooseCardsCommand(
                    replacementSession.Id,
                    new[] { "forged-token" }));
            Assert.That(forged.Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(beforeForgery));

            CardState moved = staleKind == "line-shrunk"
                ? state.Player(1).FrontLine[1]
                : replacement;
            state.Player(1).FrontLine.Remove(moved);
            moved.Zone = staleKind == "wrong-line"
                ? CardZone.EnergyLine
                : CardZone.Outside;
            if (staleKind == "wrong-line")
            {
                moved.Slot = 0;
                state.Player(1).EnergyLine.Add(moved);
            }
            else
            {
                moved.Slot = -1;
                state.Player(1).Outside.Add(moved);
            }
            string replacementToken = replacementSession.TokenFor(
                replacement.TopInstanceId);
            Assert.That(new EffectSessionEngine().ChooseCards(
                state,
                new PlayerId(1),
                replacementSession.Id,
                new[] { replacementToken }).Accepted, Is.True);
            string before = CanonicalStateWriter.Write(state);

            Assert.That(UATriggerEngine.TryResolveCompletedSession(
                state, out RuleResult result), Is.True);

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidTarget));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
        }

        private static void ReplaceLifeWithColorTrigger(
            MatchState state, UAColor color, string energy = null)
        {
            string required = energy ?? (color == UAColor.Red ? "赤1" :
                color == UAColor.Blue ? "青1" : "黄1");
            var definition = new CardDefinition("TEST/COLOR", CardType.Event,
                0, 0, string.IsNullOrEmpty(required) ? EnergyRequirement.None :
                    UACardDataParser.ParseRequiredEnergy(required),
                EnergyRequirement.None, "", "", TriggerKind.Color, "");
            state.Player(1).Life.Clear();
            state.Player(1).Life.Add(new CardState("color-trigger", definition,
                new PlayerId(1), CardZone.Life));
            AddRemainingLife(state, 1);
        }

        private static string ReplaceLifeWithPlayColorTrigger(
            MatchState state,
            UAColor color)
        {
            PlayerMatchState player = state.Player(1);
            string energy = color == UAColor.Purple ? "紫1" : "緑1";
            var definition = new CardDefinition(
                "TEST/PLAY-COLOR-TRIGGER/" + color,
                CardType.Character,
                1000,
                1,
                UACardDataParser.ParseRequiredEnergy(energy),
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.Color,
                string.Empty);
            const string instanceId = "play-color-trigger";
            player.Life.Clear();
            player.Life.Add(new CardState(
                instanceId,
                definition,
                player.Id,
                CardZone.Life));
            AddRemainingLife(state, 1);
            return instanceId;
        }

        private static CardState AddColorCard(
            MatchState state,
            int playerIndex,
            string instanceId,
            CardZone zone,
            UAColor color,
            int ap,
            int energy,
            CardType cardType = CardType.Character,
            string cardId = null,
            string generatedEnergy = null,
            string name = "")
        {
            string symbol = color == UAColor.Purple ? "紫" :
                color == UAColor.Green ? "緑" : "赤";
            EnergyRequirement required = energy == 0
                ? EnergyRequirement.None
                : UACardDataParser.ParseRequiredEnergy(symbol + energy);
            var definition = new CardDefinition(
                cardId ?? "TEST/COLOR-CARD/" + instanceId,
                cardType,
                1000,
                ap,
                required,
                string.IsNullOrEmpty(generatedEnergy)
                    ? EnergyRequirement.None
                    : UACardDataParser.ParseGeneratedEnergy(generatedEnergy),
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty,
                name: name);
            PlayerMatchState player = state.Player(playerIndex);
            var card = new CardState(instanceId, definition, player.Id, zone)
            {
                Slot = zone == CardZone.FrontLine
                    ? player.FrontLine.Count
                    : zone == CardZone.EnergyLine
                        ? player.EnergyLine.Count
                        : -1,
                Orientation = CardOrientation.Active
            };
            if (zone == CardZone.Hand) player.Hand.Add(card);
            else if (zone == CardZone.Outside) player.Outside.Add(card);
            else if (zone == CardZone.Removed) player.Removed.Add(card);
            else if (zone == CardZone.FrontLine) player.FrontLine.Add(card);
            else if (zone == CardZone.EnergyLine) player.EnergyLine.Add(card);
            else throw new System.ArgumentOutOfRangeException(nameof(zone));
            return card;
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
            RevealSelectedLife(
                state, "reveal-" + trigger, selection.CandidateTokens);
            string triggerId = state.Player(1).RevealedLife.Single().TopInstanceId;

            CommandResult result = ResolveLifeTrigger(state, "order-" + trigger, triggerId);

            Assert.That(result.Accepted, Is.True, trigger.ToString());
            Assert.That(state.PendingEffectSession, Is.Not.Null, trigger.ToString());
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(expectedKind), trigger.ToString());
            Assert.That(state.PendingEffectSession.Id,
                Does.Not.Contain(triggerId), trigger.ToString());
            Assert.That(state.PendingTriggerCheck, Is.Not.Null, trigger.ToString());
        }

        private static MatchState CreateDirectDamageMatch(int damage)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(
                state,
                state.ActivePlayer,
                false);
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

        private static string RaidChoicePrefix(RaidTriggerChoice choice)
        {
            return ((int)choice).ToString() + "|";
        }

        private static MatchState CreateBlockedImpactMatch(int impact)
        {
            MatchState state = CreateDirectDamageMatch(0);
            state.Player(0).FrontLine.Clear();
            AddFrontCharacter(
                state,
                0,
                "impact-attacker",
                4000,
                impactDamage: impact);
            AddFrontCharacter(state, 1, "impact-blocker", 3000);
            return state;
        }

        private EffectSessionState OpenBlockedImpactTriggerOrder(
            MatchState state,
            string actionPrefix)
        {
            CardState attacker = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "impact-attacker");
            CardState blocker = state.Player(1).FrontLine.Single(card =>
                card.TopInstanceId == "impact-blocker");
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState initial = state.PendingEffectSession;
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-reserve",
                new SelectLifeCardsCommand(
                    initial.Id,
                    new[] { initial.CandidateTokens[0] })).Accepted,
                Is.True);
            Assert.That(Process(
                state,
                new PlayerId(1),
                actionPrefix + "-yes",
                new BeginBlockSelectionCommand()).Accepted,
                Is.True);
            Assert.That(Process(
                state,
                new PlayerId(1),
                actionPrefix + "-block",
                new DeclareBlockCommand(blocker.TopInstanceId)).Accepted,
                Is.True);
            EffectSessionState adjustment = state.PendingEffectSession;
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AdjustingImpactLife));
            Assert.That(Process(
                state,
                new PlayerId(0),
                actionPrefix + "-adjust",
                new SelectLifeCardsCommand(
                    adjustment.Id,
                    adjustment.CandidateTokens)).Accepted,
                Is.True);
            return state.PendingEffectSession;
        }

        private void OpenLifeSelection(MatchState state, string actionSuffix = "")
        {
            CardState attacker = state.Player(0).FrontLine.Single(card =>
                card.TopInstanceId == "damage-attacker");
            CommandResult attack = Process(
                state,
                new PlayerId(0),
                "attack" + actionSuffix,
                new DeclareAttackCommand(attacker.TopInstanceId));
            Assert.That(attack.Accepted, Is.True, attack.Reason.ToString());
            Assert.That(state.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.LifeDamageSelection));
        }

        private void RevealSelectedLife(
            MatchState state,
            string actionId,
            System.Collections.Generic.IEnumerable<string> tokens)
        {
            EffectSessionState selection = state.PendingEffectSession;
            CommandResult selected = Process(
                state,
                new PlayerId(0),
                actionId,
                new SelectLifeCardsCommand(selection.Id, tokens));
            Assert.That(selected.Accepted, Is.True,
                selected.Reason.ToString());
            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
            {
                CommandResult pass = Process(
                    state,
                    new PlayerId(1),
                    actionId + "-pass",
                    new PassBlockCommand());
                Assert.That(pass.Accepted, Is.True, pass.Reason.ToString());
            }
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
                    triggers[index] == TriggerKind.Color
                        ? UACardDataParser.ParseRequiredEnergy("赤1")
                        : EnergyRequirement.None,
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
            AddRemainingLifeCard(state, playerIndex, "remaining-life");
        }

        private static void AddRemainingLifeCard(
            MatchState state,
            int playerIndex,
            string instanceId)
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
                instanceId,
                definition,
                player.Id,
                CardZone.Life));
        }

        private static string ReplaceLifeWithRaidTrigger(
            MatchState state,
            EnergyRequirement requiredEnergy = null,
            string cardId = "TEST/RAID-TRIGGER")
        {
            PlayerMatchState player = state.Player(1);
            player.Life.Clear();
            var definition = new CardDefinition(
                cardId,
                CardType.Character,
                4000,
                1,
                requiredEnergy ?? EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.Raid,
                "[レイド]",
                new[] { Keyword.Raid },
                "テスト零号機",
                new RaidRequirement(
                    RaidRequirementKind.Name,
                    "綾波 レイ"));
            const string instanceId = "raid-life-trigger";
            player.Life.Add(new CardState(
                instanceId,
                definition,
                player.Id,
                CardZone.Life));
            return instanceId;
        }

        private EffectSessionState OpenRaidTriggerSession(
            MatchState state,
            string raidTriggerId)
        {
            OpenLifeSelection(state);
            EffectSessionState selection = state.PendingEffectSession;
            RevealSelectedLife(
                state,
                "reveal-" + raidTriggerId,
                new[] { selection.TokenFor(raidTriggerId) });
            ResolveLifeTrigger(state, "order-" + raidTriggerId, raidTriggerId);
            return state.PendingEffectSession;
        }

        private static CardState AddNamedFrontCharacter(
            MatchState state,
            int playerIndex,
            string instanceId,
            string name,
            bool raidPrinted = false)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var definition = new CardDefinition(
                "TEST/NAMED/" + instanceId,
                CardType.Character,
                1000,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty,
                raidPrinted ? new[] { Keyword.Raid } : null,
                name,
                raidPrinted
                    ? new RaidRequirement(RaidRequirementKind.Name, name)
                    : null);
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

        private static CardState AddNamedEnergyCharacter(
            MatchState state,
            int playerIndex,
            string instanceId,
            string name)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var definition = new CardDefinition(
                "TEST/NAMED/" + instanceId,
                CardType.Character,
                1000,
                0,
                EnergyRequirement.None,
                EnergyRequirement.None,
                string.Empty,
                string.Empty,
                TriggerKind.None,
                string.Empty,
                null,
                name);
            var card = new CardState(
                instanceId,
                definition,
                player.Id,
                CardZone.EnergyLine)
            {
                Slot = player.EnergyLine.Count,
                Orientation = CardOrientation.Active
            };
            player.EnergyLine.Add(card);
            return card;
        }

        private static CardState AddFrontCharacter(
            MatchState state,
            int playerIndex,
            string instanceId,
            int bp,
            int directDamage = 0,
            int impactDamage = 0)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var keywords = new System.Collections.Generic.List<Keyword>();
            if (directDamage > 0) keywords.Add(Keyword.Damage);
            if (impactDamage > 0) keywords.Add(Keyword.Impact);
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
                keywords,
                instanceId,
                null,
                impactDamage,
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

        private CommandResult ResolveLifeTrigger(
            MatchState state,
            string actionId,
            string cardId,
            bool cancel = false)
        {
            EffectSessionState choose = state.PendingEffectSession;
            Assert.That(choose.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(Process(state, choose.Owner, actionId + "-choose",
                new ChooseCardsCommand(choose.Id,
                    new[] { choose.TokenFor(cardId) })).Accepted, Is.True);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(confirm.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            CommandResult result = Process(state, confirm.Owner, actionId, cancel
                ? (MatchCommand)new CancelOptionalChoiceCommand(confirm.Id)
                : new ChooseOptionCommand(confirm.Id,
                    confirm.CandidateTokens.Single()));
            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
            return result;
        }

        private CommandResult CancelAllLifeTriggers(MatchState state, string actionId)
        {
            CommandResult result = null;
            int index = 0;
            while (state.Player(1).RevealedLife.Count > 0)
            {
                result = ResolveLifeTrigger(state, actionId + "-" + index++,
                    state.Player(1).RevealedLife[0].TopInstanceId, cancel: true);
                Assert.That(result.Accepted, Is.True);
                if (state.Player(1).RevealedLife.Count > 0)
                    Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            }
            return result;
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
