using System;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EffectSessionTests
    {
        private readonly EffectSessionEngine engine =
            new EffectSessionEngine();
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();

        [Test]
        public void NewAttackStatesAppendWithoutRenumberingExistingValues()
        {
            Assert.That((int)AttackStep.None, Is.EqualTo(0));
            Assert.That((int)AttackStep.AttackEnd, Is.EqualTo(7));
            Assert.That((int)AttackStep.SelectingInitialLife, Is.EqualTo(8));
            Assert.That((int)AttackStep.AwaitingBlockDecision, Is.EqualTo(9));
            Assert.That((int)AttackStep.SelectingBlocker, Is.EqualTo(10));
            Assert.That((int)AttackStep.AdjustingImpactLife, Is.EqualTo(11));
        }

        [Test]
        public void OpenChoiceCreatesStableOpaqueOwnerOnlyCandidateView()
        {
            MatchState state = CreateReadyState();
            string[] hiddenIds = state.Player(0).Deck
                .Take(5)
                .Select(card => card.TopInstanceId)
                .ToArray();

            RuleResult opened = engine.OpenChoice(
                state,
                new EffectChoiceRequest(
                    "eva.look-five",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseCards(
                        "pick",
                        0,
                        1,
                        true,
                        EffectCandidateQuery.OwnerDeckTop(5))));

            Assert.That(opened.Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("eva.look-five"));
            Assert.That(session.SourceInstanceId, Is.EqualTo("source-card"));
            Assert.That(session.Step, Is.EqualTo(0));
            Assert.That(session.MinimumSelections, Is.EqualTo(0));
            Assert.That(session.MaximumSelections, Is.EqualTo(1));
            Assert.That(session.IsOptional, Is.True);
            Assert.That(session.CandidateTokens, Has.Count.EqualTo(5));
            Assert.That(session.CandidateTokens.Intersect(hiddenIds),
                Is.Empty);
            Assert.That(session.CandidateTokens.Any(token =>
                hiddenIds.Any(id => token.Contains(id))), Is.False);

            EffectSessionView first = engine.CreateView(
                state,
                new PlayerId(0));
            EffectSessionView second = engine.CreateView(
                state,
                new PlayerId(0));
            Assert.That(first.Candidates.Select(candidate => candidate.Token),
                Is.EqualTo(second.Candidates.Select(candidate => candidate.Token)));
            Assert.That(first.Candidates.All(candidate =>
                !string.IsNullOrWhiteSpace(candidate.DefinitionId)), Is.True);
            Assert.That(engine.CreateView(state, new PlayerId(1)), Is.Null);
        }

        [Test]
        public void ChooseCardsRejectsWrongOwnerSessionAndCardinality()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            EffectSessionState session = state.PendingEffectSession;

            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(1),
                    session.Id,
                    new[] { session.CandidateTokens[0] }).Reason,
                Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(0),
                    session.Id + "-stale",
                    new[] { session.CandidateTokens[0] }).Reason,
                Is.EqualTo(RejectReason.EffectSessionMismatch));
            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(0),
                    session.Id,
                    Array.Empty<string>()).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(engine.ChooseCards(
                    state,
                    new PlayerId(0),
                    session.Id,
                    new[]
                    {
                        session.CandidateTokens[0],
                        session.CandidateTokens[0]
                    }).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.PendingEffectSession.Id, Is.EqualTo(session.Id));
        }

        [Test]
        public void TopDeckChoiceCanSelectThenOrderTheCompleteRemainder()
        {
            MatchState state = CreateReadyState();
            var request = new EffectChoiceRequest(
                "eva.look-five",
                "source-card",
                new PlayerId(0),
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "pick",
                        0,
                        1,
                        true,
                        EffectCandidateQuery.OwnerDeckTop(5)),
                    EffectChoiceStepDefinition.OrderCards(
                        "order-rest",
                        EffectCandidateQuery.RemainingFromStep("pick"))
                });
            Assert.That(engine.OpenChoice(state, request).Accepted, Is.True);
            string firstSessionId = state.PendingEffectSession.Id;
            string pickedToken = state.PendingEffectSession.CandidateTokens[0];

            Assert.That(engine.ChooseCards(
                state,
                new PlayerId(0),
                firstSessionId,
                new[] { pickedToken }).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.Step, Is.EqualTo(1));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.Count.EqualTo(4));

            string[] ordering = state.PendingEffectSession.CandidateTokens.ToArray();
            Assert.That(engine.OrderCards(
                    state,
                    new PlayerId(0),
                    firstSessionId,
                    ordering.Take(3).ToArray()).Reason,
                Is.EqualTo(RejectReason.IncompleteOrdering));
            Assert.That(engine.OrderCards(
                    state,
                    new PlayerId(0),
                    firstSessionId,
                    ordering.Concat(new[] { ordering[0] }).ToArray()).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(engine.OrderCards(
                state,
                new PlayerId(0),
                firstSessionId,
                ordering.Reverse().ToArray()).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);

            Assert.That(engine.OpenChoice(state, request).Accepted, Is.True);
            Assert.That(state.PendingEffectSession.Id, Is.Not.EqualTo(firstSessionId));
            Assert.That(state.PendingEffectSession.CandidateTokens,
                Has.None.EqualTo(pickedToken));
        }

        [Test]
        public void OptionalChoiceCanBeCancelledButMandatoryChoiceCannot()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 0, maximum: 1, optional: true);
            string optionalId = state.PendingEffectSession.Id;

            Assert.That(engine.CancelOptionalChoice(
                state,
                new PlayerId(0),
                optionalId).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);

            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            Assert.That(engine.CancelOptionalChoice(
                    state,
                    new PlayerId(0),
                    state.PendingEffectSession.Id).Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.PendingEffectSession, Is.Not.Null);
        }

        [Test]
        public void ChooseOptionAcceptsOnlyCurrentOpaqueOptionToken()
        {
            MatchState state = CreateReadyState();
            Assert.That(engine.OpenChoice(
                state,
                new EffectChoiceRequest(
                    "eva.destination",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseOption(
                        "destination",
                        false,
                        new[] { "hand", "outside" }))).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;

            Assert.That(session.CandidateTokens,
                Has.None.EqualTo("hand").And.None.EqualTo("outside"));
            Assert.That(engine.ChooseOption(
                    state,
                    new PlayerId(0),
                    session.Id,
                    "hand").Reason,
                Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(engine.ChooseOption(
                state,
                new PlayerId(0),
                session.Id,
                session.CandidateTokens[0]).Accepted, Is.True);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [Test]
        public void CommandProcessorRevalidatesEligibilityAndLeavesNoRejectedMutation()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            EffectSessionState session = state.PendingEffectSession;
            string token = session.CandidateTokens[0];
            string mappedId = session.CandidateInstanceIds[0];
            CardState moved = state.Player(0).Hand.Single(card =>
                card.TopInstanceId == mappedId);
            state.Player(0).Hand.Remove(moved);
            moved.Zone = CardZone.Outside;
            state.Player(0).Outside.Add(moved);
            long revision = state.Revision;

            CommandResult result = Process(
                state,
                "stale-candidate",
                new ChooseCardsCommand(session.Id, new[] { token }));

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(state.ProcessedActionIds,
                Has.None.EqualTo("stale-candidate"));
            Assert.That(state.PendingEffectSession.Id, Is.EqualTo(session.Id));
        }

        [Test]
        public void SuccessfulChoiceCommandIsAtomicRevisionedAndIdempotent()
        {
            MatchState state = CreateReadyState();
            OpenHandChoice(state, minimum: 1, maximum: 1, optional: false);
            EffectSessionState session = state.PendingEffectSession;
            var command = new ChooseCardsCommand(
                session.Id,
                new[] { session.CandidateTokens[0] });
            long revision = state.Revision;

            CommandResult accepted = Process(state, "choose-once", command);
            Assert.That(accepted.Accepted, Is.True);
            Assert.That(state.Revision, Is.EqualTo(revision + 1));
            Assert.That(accepted.Events.Select(item => item.EventType),
                Does.Contain(MatchEventType.EffectChoiceResolved));

            CommandResult duplicate = processor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    "choose-once",
                    state.Revision,
                    command));
            Assert.That(duplicate.Reason, Is.EqualTo(RejectReason.DuplicateAction));
            Assert.That(state.Revision, Is.EqualTo(revision + 1));
        }

        [Test]
        public void EffectSessionMutationSurfaceIsInternalToMatchCore()
        {
            Assert.That(typeof(EffectSessionEngine).IsPublic, Is.False);
            Assert.That(typeof(EffectSessionResolutionState).IsPublic,
                Is.False);
            Assert.That(typeof(EffectSessionState).GetProperty(
                    nameof(EffectSessionState.CandidateInstanceIds),
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic)
                .GetMethod.IsAssembly, Is.True);
            Assert.That(typeof(MatchState).GetProperty(
                    "CompletedEffectSession",
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic)
                .GetMethod.IsAssembly, Is.True);
            foreach (Type commandType in new[]
            {
                typeof(ResolveHandLimitCommand),
                typeof(SelectLifeCardsCommand),
                typeof(OrderLifeTriggersCommand),
                typeof(ResolveTriggerTargetCommand),
                typeof(ResolveRaidTriggerCommand)
            })
            {
                Assert.That(commandType.GetProperties(
                        BindingFlags.Instance | BindingFlags.Public)
                    .Select(property => property.Name)
                    .Any(name => name.Contains("InstanceId")),
                    Is.False,
                    commandType.Name);
            }

            foreach (string methodName in new[]
            {
                "OpenChoice",
                "ChooseOption",
                "ChooseCards",
                "OrderCards",
                "CancelOptionalChoice",
                "CreateView"
            })
            {
                MethodInfo[] methods = typeof(EffectSessionEngine)
                    .GetMethods(BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic)
                    .Where(method => method.Name == methodName)
                    .ToArray();
                Assert.That(methods, Is.Not.Empty, methodName);
                Assert.That(methods, Has.All.Matches<MethodInfo>(method =>
                    method.IsAssembly), methodName);
            }

            Assert.That(typeof(UAPhaseEngine).GetMethod(
                    "ResolveHandLimit",
                    BindingFlags.Static | BindingFlags.NonPublic)
                .IsAssembly, Is.True);
            Assert.That(typeof(UAAttackEngine).GetMethod(
                    "SelectLifeCards",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .IsAssembly, Is.True);
            foreach (string methodName in new[]
            {
                "OrderLifeTriggers",
                "ResolveTriggerTarget",
                "ResolveRaidTrigger"
            })
            {
                Assert.That(typeof(UATriggerEngine).GetMethod(
                        methodName,
                        BindingFlags.Static | BindingFlags.NonPublic)
                    .IsAssembly, Is.True, methodName);
            }
        }

        [Test]
        public void FailedNextStepPopulationLeavesDirectStateUnchanged()
        {
            MatchState state = CreateReadyState();
            string disappearingId = state.Player(0).Deck[0].TopInstanceId;
            var request = new EffectChoiceRequest(
                "test.atomic-next-step",
                "source-card",
                new PlayerId(0),
                new[]
                {
                    EffectChoiceStepDefinition.ChooseCards(
                        "first",
                        1,
                        1,
                        false,
                        EffectCandidateQuery.OwnerZone(CardZone.Hand)),
                    EffectChoiceStepDefinition.ChooseCards(
                        "missing",
                        1,
                        1,
                        false,
                        EffectCandidateQuery.FixedInstances(
                            new[] { disappearingId }))
                });
            Assert.That(engine.OpenChoice(state, request).Accepted, Is.True);
            string firstToken = state.PendingEffectSession.CandidateTokens[0];
            CardState disappearing = state.Player(0).Deck[0];
            state.Player(0).Deck.RemoveAt(0);
            string before = CanonicalStateWriter.Write(state);

            RuleResult result = engine.ChooseCards(
                state,
                new PlayerId(0),
                state.PendingEffectSession.Id,
                new[] { firstToken });

            Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            state.Player(0).Deck.Insert(0, disappearing);
        }

        [Test]
        public void LegacyHandLimitSessionAcceptsItsOwnerOnlyOpaqueToken()
        {
            MatchState state = CreateReadyState();
            for (int index = 0; index < 2; index++)
            {
                CardState card = state.Player(0).Deck[0];
                state.Player(0).Deck.RemoveAt(0);
                card.Zone = CardZone.Hand;
                state.Player(0).Hand.Add(card);
            }

            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            Assert.That(UAPhaseEngine.Advance(
                state,
                new PlayerId(0)).Accepted, Is.True);
            EffectSessionState session = state.PendingEffectSession;
            EffectSessionView view = engine.CreateView(
                state,
                new PlayerId(0));
            string token = view.Candidates[0].Token;
            string before = CanonicalStateWriter.Write(state);

            CommandResult raw = Process(
                state,
                "discard-raw-instance",
                new ResolveHandLimitCommand(
                    session.Id,
                    new[] { session.CandidateInstanceIds[0] }));

            Assert.That(raw.Reason, Is.EqualTo(RejectReason.InvalidSelection));
            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));

            Assert.That(token, Is.Not.EqualTo(
                session.CandidateInstanceIds[0]));
            Assert.That(token, Does.Not.Contain(
                session.CandidateInstanceIds[0]));
            CommandResult result = Process(
                state,
                "discard-by-token",
                new ResolveHandLimitCommand(
                    session.Id,
                    new[] { token }));

            Assert.That(result.Accepted, Is.True);
            Assert.That(state.Player(0).Hand, Has.Count.EqualTo(8));
        }

        private MatchState CreateReadyState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            Assert.That(UAPhaseEngine.DecideExtraDraw(
                state,
                new PlayerId(0),
                false).Accepted, Is.True);
            return state;
        }

        private void OpenHandChoice(
            MatchState state,
            int minimum,
            int maximum,
            bool optional)
        {
            RuleResult result = engine.OpenChoice(
                state,
                new EffectChoiceRequest(
                    "test.hand",
                    "source-card",
                    new PlayerId(0),
                    EffectChoiceStepDefinition.ChooseCards(
                        "choose",
                        minimum,
                        maximum,
                        optional,
                        EffectCandidateQuery.OwnerZone(CardZone.Hand))));
            Assert.That(result.Accepted, Is.True);
        }

        private CommandResult Process(
            MatchState state,
            string actionId,
            MatchCommand command)
        {
            return processor.Process(
                state,
                new PlayerId(0),
                new MatchCommandEnvelope(
                    state.MatchId,
                    actionId,
                    state.Revision,
                    command));
        }
    }
}
