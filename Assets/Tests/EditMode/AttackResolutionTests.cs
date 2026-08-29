using System;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class AttackResolutionTests
    {
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();

        [Test]
        public void PendingAttackCloneCopiesReservationWithoutSharingItsList()
        {
            MatchState state = BattleState();
            state.PendingAttack.SetReservedLife(new[] { "life-a", "life-b" });
            state.PendingAttack.DirectHitTargetCount = 2;
            state.PendingAttack.EffectiveImpactTargetCount = 1;

            MatchState clone = state.DeepClone();
            clone.PendingAttack.SetReservedLife(new[] { "life-a" });

            CollectionAssert.AreEqual(new[] { "life-a", "life-b" },
                state.PendingAttack.ReservedLifeInstanceIds);
            CollectionAssert.AreEqual(new[] { "life-a" },
                clone.PendingAttack.ReservedLifeInstanceIds);
            Assert.That(clone.PendingAttack.DirectHitTargetCount,
                Is.EqualTo(2));
            Assert.That(clone.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(1));
        }

        [Test]
        public void ReservationSnapshotContainsOnlyOpaqueLifeBackTokens()
        {
            MatchState state = BattleState();
            CardState reserved = state.Player(1).Life[0];
            state.PendingAttack.SetReservedLife(new[] { reserved.TopInstanceId });

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state,
                new PlayerId(0));

            Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
                Is.EqualTo(new[] { snapshot.Players[1].Life.Cards[0].BackToken }));
            Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
                Has.None.EqualTo(reserved.TopInstanceId));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void ReservedLifeRejectsInvalidIdsAndCanBeCleared()
        {
            MatchState state = BattleState();

            Assert.Throws<ArgumentNullException>(() =>
                state.PendingAttack.SetReservedLife(null));
            Assert.Throws<ArgumentException>(() =>
                state.PendingAttack.SetReservedLife(
                    new[] { "life-a", "life-a" }));
            Assert.Throws<ArgumentException>(() =>
                state.PendingAttack.SetReservedLife(
                    new[] { "life-a", " " }));

            state.PendingAttack.SetReservedLife(new[] { "life-a" });
            state.PendingAttack.ClearReservedLife();

            Assert.That(state.PendingAttack.ReservedLifeInstanceIds, Is.Empty);
        }

        [Test]
        public void ReservedLifeAndCountsMustRemainCanonical()
        {
            MatchState missingLife = BattleState();
            missingLife.PendingAttack.SetReservedLife(new[] { "missing-life" });
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(missingLife));

            MatchState negativeDirect = BattleState();
            negativeDirect.PendingAttack.DirectHitTargetCount = -1;
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(negativeDirect));

            MatchState negativeImpact = BattleState();
            negativeImpact.PendingAttack.EffectiveImpactTargetCount = -1;
            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(negativeImpact));
        }

        [TestCase(AttackStep.SelectingInitialLife)]
        [TestCase(AttackStep.AwaitingBlockDecision)]
        [TestCase(AttackStep.SelectingBlocker)]
        [TestCase(AttackStep.AdjustingImpactLife)]
        public void StableAttackSubstepsRequirePendingAttack(AttackStep step)
        {
            MatchState state = CreateAttackMatch();
            SetProperty(state, nameof(MatchState.AttackStep), step);

            Assert.Throws<InvalidOperationException>(() =>
                MatchStateInvariantValidator.AssertValid(state));
        }

        [Test]
        public void DeclareAttackRestsActiveFrontLineCharacterAndOpensBlockWindow()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 3000);

            CommandResult result = Process(
                state,
                new PlayerId(0),
                "declare",
                new DeclareAttackCommand(attacker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AwaitingBlock));
            Assert.That(state.PendingAttack.AttackerInstanceId,
                Is.EqualTo(attacker.TopInstanceId));
            Assert.That(state.PendingAttack.DefendingPlayer,
                Is.EqualTo(new PlayerId(1)));
        }

        [Test]
        public void EqualBpSendsBlockerOutsideAndNeverSendsAttackerOutside()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 3000);
            CardState blocker = AddFrontCharacter(state, 1, "blocker", 3000);
            Assert.That(Process(state, new PlayerId(0), "attack",
                new DeclareAttackCommand(attacker.TopInstanceId)).Accepted,
                Is.True);

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "block",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
                Does.Contain(blocker.TopInstanceId));
            Assert.That(state.Player(0).FrontLine.Select(card => card.TopInstanceId),
                Does.Contain(attacker.TopInstanceId));
            Assert.That(state.Player(0).Outside.Select(card => card.TopInstanceId),
                Has.None.EqualTo(attacker.TopInstanceId));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AttackEnd));
        }

        [Test]
        public void LowerBpAttackerDoesNotSidelineEitherCharacter()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 2500);
            CardState blocker = AddFrontCharacter(state, 1, "blocker", 3000);
            Process(state, new PlayerId(0), "attack",
                new DeclareAttackCommand(attacker.TopInstanceId));

            CommandResult result = Process(state, new PlayerId(1), "block",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).FrontLine, Has.Count.EqualTo(1));
            Assert.That(state.Player(1).FrontLine, Has.Count.EqualTo(1));
            Assert.That(state.Player(0).Outside, Is.Empty);
            Assert.That(state.Player(1).Outside, Is.Empty);
        }

        [Test]
        public void WinningImpactDealsLifeDamageButNullifyImpactSuppressesIt()
        {
            MatchState impact = CreateAttackMatch();
            CardState impactAttacker = AddFrontCharacter(
                impact, 0, "impact-attacker", 4000, impactDamage: 3);
            CardState weakBlocker = AddFrontCharacter(
                impact, 1, "weak-blocker", 3000);
            Process(impact, new PlayerId(0), "impact-attack",
                new DeclareAttackCommand(impactAttacker.TopInstanceId));
            Process(impact, new PlayerId(1), "impact-block",
                new DeclareBlockCommand(weakBlocker.TopInstanceId));

            Assert.That(impact.PendingEffectSession.Kind,
                Is.EqualTo(EffectSessionKind.LifeDamageSelection));
            Assert.That(impact.PendingEffectSession.RequiredSelectionCount,
                Is.EqualTo(3));

            MatchState nullified = CreateAttackMatch();
            CardState secondAttacker = AddFrontCharacter(
                nullified, 0, "impact-attacker", 4000, impactDamage: 3);
            CardState nullifier = AddFrontCharacter(
                nullified, 1, "nullifier", 3000, nullifyImpact: true);
            Process(nullified, new PlayerId(0), "nullified-attack",
                new DeclareAttackCommand(secondAttacker.TopInstanceId));
            Process(nullified, new PlayerId(1), "nullified-block",
                new DeclareBlockCommand(nullifier.TopInstanceId));

            Assert.That(nullified.PendingEffectSession, Is.Null);
            Assert.That(nullified.Player(1).Life, Has.Count.EqualTo(7));
            Assert.That(nullified.AttackStep, Is.EqualTo(AttackStep.AttackEnd));
        }

        [Test]
        public void DamageKeywordReplacesDirectOneDamageAndAttackerSelectsAllLifeCards()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "damage-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            CommandResult pass = Process(state, new PlayerId(1), "pass",
                new PassBlockCommand());

            Assert.That(pass.Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.Owner, Is.EqualTo(new PlayerId(0)));
            Assert.That(session.RequiredSelectionCount, Is.EqualTo(2));
            string[] selected = session.CandidateTokens.Take(2).ToArray();

            CommandResult selectedResult = Process(
                state,
                new PlayerId(0),
                "select-life",
                new SelectLifeCardsCommand(session.Id, selected));

            Assert.That(selectedResult.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Is.Empty,
                "non-trigger life cards finish their check immediately");
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AttackEnd));
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
        }

        [Test]
        public void LifeDamageOwnerViewRedactsEveryHiddenLifeIdentity()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "private-life-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "private-life-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            Process(state, new PlayerId(1), "private-life-pass",
                new PassBlockCommand());

            EffectSessionState session = state.PendingEffectSession;
            var engine = new EffectSessionEngine();
            EffectSessionView ownerView = engine.CreateView(
                state,
                new PlayerId(0));

            Assert.That(ownerView, Is.Not.Null);
            Assert.That(ownerView.Candidates, Has.Count.EqualTo(2));
            Assert.That(ownerView.Candidates.Select(item => item.DefinitionId),
                Is.All.Empty);
            Assert.That(ownerView.Candidates.Select(item => item.DisplayText),
                Is.All.Empty);
            Assert.That(session.Id, Does.Not.Contain(attacker.TopInstanceId));
            Assert.That(session.CandidateInstanceIds.All(id =>
                !session.Id.Contains(id)), Is.True);
            Assert.That(ownerView.Candidates.Select(item => item.Token),
                Has.None.EqualTo(session.CandidateInstanceIds[0]));
            Assert.That(engine.CreateView(state, new PlayerId(1)), Is.Null);
        }

        [Test]
        public void LifeDamageRejectsRawIdentityThenOpaqueTokensRevealNormally()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "opaque-life-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "opaque-life-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            Process(state, new PlayerId(1), "opaque-life-pass",
                new PassBlockCommand());
            EffectSessionState session = state.PendingEffectSession;
            EffectSessionView view = new EffectSessionEngine().CreateView(
                state,
                new PlayerId(0));
            string before = CanonicalStateWriter.Write(state);

            CommandResult raw = Process(
                state,
                new PlayerId(0),
                "raw-life-identity",
                new SelectLifeCardsCommand(
                    session.Id,
                    session.CandidateInstanceIds.Take(2)));

            Assert.That(raw.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            CommandResult opaque = Process(
                state,
                new PlayerId(0),
                "opaque-life-tokens",
                new SelectLifeCardsCommand(
                    session.Id,
                    view.Candidates.Select(item => item.Token)));

            Assert.That(opaque.Accepted, Is.True);
            Assert.That(state.Player(1).Life, Is.Empty);
            Assert.That(state.Player(1).RevealedLife, Is.Empty);
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AttackEnd));
        }

        [Test]
        public void LifeSelectionEventsDoNotEchoTokensOrHiddenMappings()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "safe-event-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 2);
            Process(state, new PlayerId(0), "safe-event-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            Process(state, new PlayerId(1), "safe-event-pass",
                new PassBlockCommand());
            EffectSessionState session = state.PendingEffectSession;
            string[] tokens = session.CandidateTokens.Take(2).ToArray();
            string[] hiddenIds = session.CandidateInstanceIds.ToArray();

            CommandResult result = Process(
                state,
                new PlayerId(0),
                "safe-event-select",
                new SelectLifeCardsCommand(session.Id, tokens));

            Assert.That(result.Accepted, Is.True);
            foreach (MatchEvent item in result.Events)
            {
                Assert.That(tokens.All(token =>
                    !item.Payload.Contains(token)), Is.True);
                Assert.That(hiddenIds.All(id =>
                    !item.Payload.Contains(id)), Is.True);
            }
        }

        [Test]
        public void DoubleBlockReactivatesOnlyAfterItsFirstBlockOfTheTurn()
        {
            MatchState state = CreateAttackMatch();
            CardState first = AddFrontCharacter(state, 0, "attacker-1", 1000);
            CardState second = AddFrontCharacter(state, 0, "attacker-2", 1000);
            CardState blocker = AddFrontCharacter(
                state, 1, "double-blocker", 4000, doubleBlock: true);

            Process(state, new PlayerId(0), "attack-1",
                new DeclareAttackCommand(first.TopInstanceId));
            Process(state, new PlayerId(1), "block-1",
                new DeclareBlockCommand(blocker.TopInstanceId));
            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Active));

            Process(state, new PlayerId(0), "attack-2",
                new DeclareAttackCommand(second.TopInstanceId));
            Process(state, new PlayerId(1), "block-2",
                new DeclareBlockCommand(blocker.TopInstanceId));

            Assert.That(state.Player(1).FrontLine.Single().Orientation,
                Is.EqualTo(CardOrientation.Rested));
            Assert.That(state.DoubleBlockUsedInstanceIds,
                Is.EqualTo(new[] { blocker.TopInstanceId }));
        }

        [Test]
        public void AttackPhaseCannotAdvanceWhileBlockDecisionIsPending()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(state, 0, "attacker", 3000);
            Process(state, new PlayerId(0), "attack",
                new DeclareAttackCommand(attacker.TopInstanceId));

            CommandResult result = Process(
                state,
                new PlayerId(1),
                "advance-during-block",
                new AdvancePhaseCommand());

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo(RejectReason.WrongPlayer),
                "the defender owns only the block/pass window, not phase control");
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.AwaitingBlock));
        }

        [Test]
        public void ReactivatedAttackerGetsFreshLifeSelectionSessionId()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "repeat-attacker", 3000, directDamage: 2);
            ReplaceLifeWithNoTriggers(state, 1, 4);
            Process(state, new PlayerId(0), "first-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            Process(state, new PlayerId(1), "first-pass",
                new PassBlockCommand());
            EffectSessionState first = state.PendingEffectSession;
            Process(state, new PlayerId(0), "first-life",
                new SelectLifeCardsCommand(
                    first.Id,
                    first.CandidateTokens.Take(2)));
            state.Player(0).FrontLine.Single().Orientation =
                CardOrientation.Active;

            Process(state, new PlayerId(0), "second-attack",
                new DeclareAttackCommand(attacker.TopInstanceId));
            Process(state, new PlayerId(1), "second-pass",
                new PassBlockCommand());

            Assert.That(state.PendingEffectSession.Id, Is.Not.EqualTo(first.Id));
        }

        private static MatchState CreateAttackMatch()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(
                state,
                state.ActivePlayer,
                false);
            ClearForCombat(state.Player(0));
            ClearForCombat(state.Player(1));
            SetProperty(state, nameof(MatchState.Phase), UAPhase.Attack);
            SetProperty(state, nameof(MatchState.AttackStep), AttackStep.None);
            return state;
        }

        private static MatchState BattleState()
        {
            MatchState state = CreateAttackMatch();
            CardState attacker = AddFrontCharacter(
                state, 0, "reservation-attacker", 3000);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            SetProperty(state, nameof(MatchState.AttackStep),
                AttackStep.AwaitingBlockDecision);
            return state;
        }

        private static CardState AddFrontCharacter(
            MatchState state,
            int playerIndex,
            string instanceId,
            int bp,
            int impactDamage = 0,
            int directDamage = 0,
            bool nullifyImpact = false,
            bool doubleBlock = false)
        {
            PlayerMatchState player = state.Player(playerIndex);
            var keywords = new System.Collections.Generic.List<Keyword>();
            if (impactDamage > 0) keywords.Add(Keyword.Impact);
            if (directDamage > 0) keywords.Add(Keyword.Damage);
            if (nullifyImpact) keywords.Add(Keyword.NullifyImpact);
            if (doubleBlock) keywords.Add(Keyword.DoubleBlock);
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

        private static void ClearForCombat(PlayerMatchState player)
        {
            player.Hand.Clear();
            player.FrontLine.Clear();
            player.EnergyLine.Clear();
            player.Outside.Clear();
            player.Removed.Clear();
            player.RevealedLife.Clear();
        }

        private static void ReplaceLifeWithNoTriggers(
            MatchState state,
            int playerIndex,
            int count)
        {
            PlayerMatchState player = state.Player(playerIndex);
            player.Life.Clear();
            for (int index = 0; index < count; index++)
            {
                var definition = new CardDefinition(
                    "TEST/NO-TRIGGER/" + index,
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
                    "no-trigger-life-" + index,
                    definition,
                    player.Id,
                    CardZone.Life));
            }
        }

        private static void SetProperty<T>(object target, string name, T value)
        {
            typeof(MatchState).GetProperty(
                    name,
                    BindingFlags.Instance | BindingFlags.Public)
                .SetValue(target, value);
        }
    }
}
