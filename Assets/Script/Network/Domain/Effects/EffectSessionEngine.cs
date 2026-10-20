using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    internal sealed class EffectSessionEngine
    {
        internal RuleResult OpenChoice(
            MatchState state,
            EffectChoiceRequest request)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (state.PendingEffectSession != null)
            {
                return RuleResult.Reject(
                    RejectReason.PendingEffectSession);
            }

            if (state.PendingDecision != null)
            {
                return RuleResult.Reject(RejectReason.PendingDecision);
            }

            var session = EffectSessionState.Create(
                state.NextSessionId("effect"),
                request);
            RuleResult populated = PopulateCurrentStep(state, session);
            if (!populated.Accepted)
            {
                return populated;
            }

            while (session.CandidateTokens.Count == 0)
            {
                if (session.MinimumSelections > 0)
                {
                    state.CompletedEffectSession = null;
                    state.PendingEffectSession = null;
                    return RuleResult.Accept();
                }

                if (session.CompleteStep(Array.Empty<string>()))
                {
                    state.CompletedEffectSession =
                        session.CreateResolution(false);
                    state.PendingEffectSession = null;
                    return RuleResult.Accept();
                }

                populated = PopulateCurrentStep(state, session);
                if (!populated.Accepted)
                {
                    return populated;
                }
            }

            state.CompletedEffectSession = null;
            state.PendingEffectSession = session;
            return RuleResult.Accept();
        }

        internal RuleResult ChooseOption(
            MatchState state,
            PlayerId actor,
            string sessionId,
            string optionToken)
        {
            RuleResult validated = ValidateSubmission(
                state,
                actor,
                sessionId,
                EffectChoiceKind.Option);
            if (!validated.Accepted)
            {
                return validated;
            }

            if (string.IsNullOrWhiteSpace(optionToken) ||
                !state.PendingEffectSession.TryResolveTokens(
                    new[] { optionToken },
                    out string[] values))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            return CompleteCurrentStep(state, values);
        }

        internal RuleResult ChooseCards(
            MatchState state,
            PlayerId actor,
            string sessionId,
            IEnumerable<string> selectedTokens)
        {
            if (selectedTokens == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            RuleResult validated = ValidateSubmission(
                state,
                actor,
                sessionId,
                EffectChoiceKind.Cards);
            if (!validated.Accepted)
            {
                return validated;
            }

            EffectSessionState session = state.PendingEffectSession;
            string[] tokens = selectedTokens.ToArray();
            if (tokens.Length < session.MinimumSelections ||
                tokens.Length > session.MaximumSelections ||
                !session.TryResolveTokens(tokens, out string[] values))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            validated = UATriggerEngine.ValidateCardSelection(state, values);
            if (!validated.Accepted)
            {
                return validated;
            }

            return CompleteCurrentStep(state, values);
        }

        internal RuleResult OrderCards(
            MatchState state,
            PlayerId actor,
            string sessionId,
            IEnumerable<string> orderedTokens)
        {
            if (orderedTokens == null)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            RuleResult validated = ValidateSubmission(
                state,
                actor,
                sessionId,
                EffectChoiceKind.OrderCards);
            if (!validated.Accepted)
            {
                return validated;
            }

            EffectSessionState session = state.PendingEffectSession;
            string[] tokens = orderedTokens.ToArray();
            if (tokens.Distinct(StringComparer.Ordinal).Count() !=
                tokens.Length)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            if (tokens.Length != session.CandidateTokens.Count)
            {
                return RuleResult.Reject(RejectReason.IncompleteOrdering);
            }

            if (!session.TryResolveTokens(tokens, out string[] values))
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            return CompleteCurrentStep(state, values);
        }

        internal RuleResult CancelOptionalChoice(
            MatchState state,
            PlayerId actor,
            string sessionId)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            if (session == null ||
                !string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            {
                return RuleResult.Reject(
                    RejectReason.EffectSessionMismatch);
            }

            if (actor != session.Owner)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (!session.IsDeclarative || !session.IsOptional)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            if (session.HasNextStep)
            {
                return CompleteCurrentStep(state, Array.Empty<string>());
            }

            state.CompletedEffectSession = session.CreateResolution(true);
            state.PendingEffectSession = null;
            return RuleResult.Accept();
        }

        internal EffectSessionView CreateView(
            MatchState state,
            PlayerId viewer)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            if (session == null || session.Owner != viewer)
            {
                return null;
            }

            if (!session.IsDeclarative)
            {
                if (session.Kind == EffectSessionKind.LifeDamageSelection)
                {
                    return new EffectSessionView(
                        session,
                        session.CandidateTokens.Select(token =>
                            new EffectSessionCandidateView(
                                token,
                                string.Empty,
                                string.Empty)));
                }

                if (session.Kind == EffectSessionKind.RaidTriggerChoice)
                {
                    return new EffectSessionView(
                        session,
                        session.CreateLegacyChoiceCandidatesView());
                }

                return new EffectSessionView(
                    session,
                    session.CandidateTokens.Select((token, index) =>
                    {
                        CardState card = FindCard(
                            state,
                            session.CandidateInstanceIds[index]);
                        string definitionId =
                            card?.TopDefinition.CardId ?? string.Empty;
                        return new EffectSessionCandidateView(
                            token,
                            definitionId,
                            definitionId);
                    }));
            }

            return new EffectSessionView(
                session,
                session.CreateCandidatesView());
        }

        private static RuleResult ValidateSubmission(
            MatchState state,
            PlayerId actor,
            string sessionId,
            EffectChoiceKind expectedKind)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            EffectSessionState session = state.PendingEffectSession;
            if (session == null || !session.IsDeclarative ||
                !string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            {
                return RuleResult.Reject(
                    RejectReason.EffectSessionMismatch);
            }

            if (actor != session.Owner)
            {
                return RuleResult.Reject(RejectReason.WrongPlayer);
            }

            if (session.ChoiceKind != expectedKind)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            if (expectedKind != EffectChoiceKind.Option)
            {
                IReadOnlyList<CardState> eligible = ResolveCards(
                    state,
                    session,
                    session.CurrentStep.Query);
                if (!eligible.Select(card => card.TopInstanceId)
                    .SequenceEqual(
                        session.CandidateInstanceIds,
                        StringComparer.Ordinal))
                {
                    return RuleResult.Reject(
                        RejectReason.InvalidSelection);
                }

                EffectCandidateQuery displayQuery =
                    session.CurrentStep.DisplayQuery;
                IReadOnlyList<CardState> displayed = displayQuery == null
                    ? eligible
                    : ResolveCards(state, session, displayQuery);
                if (!displayed.Select(card => card.TopInstanceId)
                    .SequenceEqual(session.DisplayInstanceIds,
                        StringComparer.Ordinal))
                {
                    return RuleResult.Reject(
                        RejectReason.InvalidSelection);
                }
            }

            return RuleResult.Accept();
        }

        private static RuleResult CompleteCurrentStep(
            MatchState state,
            IEnumerable<string> values)
        {
            EffectSessionState session =
                state.PendingEffectSession.DeepClone();
            bool completed = session.CompleteStep(values);
            if (completed)
            {
                state.CompletedEffectSession =
                    session.CreateResolution(false);
                state.PendingEffectSession = null;
                return RuleResult.Accept();
            }

            while (true)
            {
                RuleResult populated = PopulateCurrentStep(state, session);
                if (!populated.Accepted)
                {
                    return populated;
                }

                if (session.CandidateTokens.Count != 0)
                {
                    state.PendingEffectSession = session;
                    return RuleResult.Accept();
                }

                if (session.MinimumSelections > 0)
                {
                    state.CompletedEffectSession = null;
                    state.PendingEffectSession = null;
                    return RuleResult.Accept();
                }

                if (session.CompleteStep(Array.Empty<string>()))
                {
                    state.CompletedEffectSession =
                        session.CreateResolution(false);
                    state.PendingEffectSession = null;
                    return RuleResult.Accept();
                }
            }
        }

        private static RuleResult PopulateCurrentStep(
            MatchState state,
            EffectSessionState session)
        {
            EffectChoiceStepDefinition step = session.CurrentStep;
            if (step.Kind == EffectChoiceKind.Option)
            {
                session.SetCandidates(
                    step.OptionKeys,
                    step.OptionKeys.Select(item => string.Empty));
                return RuleResult.Accept();
            }

            IReadOnlyList<CardState> cards = ResolveCards(
                state,
                session,
                step.Query);
            IReadOnlyList<CardState> displayed = step.DisplayQuery == null
                ? cards
                : ResolveCards(state, session, step.DisplayQuery);
            if (step.Kind == EffectChoiceKind.Cards &&
                cards.Count != 0 &&
                cards.Count < session.MinimumSelections)
            {
                return RuleResult.Reject(RejectReason.InvalidSelection);
            }

            session.SetCandidates(
                cards.Select(card => card.TopInstanceId),
                cards.Select(card => card.TopDefinition.CardId),
                displayed.Select(card => card.TopInstanceId),
                displayed.Select(card => card.TopDefinition.CardId));
            return RuleResult.Accept();
        }

        private static IReadOnlyList<CardState> ResolveCards(
            MatchState state,
            EffectSessionState session,
            EffectCandidateQuery query)
        {
            switch (query.Kind)
            {
                case EffectCandidateQueryKind.FixedInstances:
                    return query.InstanceIds
                        .Select(id => FindCard(state, id))
                        .Where(card => card != null)
                        .ToArray();
                case EffectCandidateQueryKind.OwnerZone:
                    return Zone(state.Player(session.Owner), query.Zone)
                        .ToArray();
                case EffectCandidateQueryKind.OwnerDeckTop:
                    return state.Player(session.Owner).Deck
                        .Take(query.Count)
                        .ToArray();
                case EffectCandidateQueryKind.RemainingFromStep:
                    IReadOnlyList<string> original =
                        session.CandidatesForStep(query.SourceStepId);
                    var selected = new HashSet<string>(
                        session.SelectionsForStep(query.SourceStepId),
                        StringComparer.Ordinal);
                    return original
                        .Where(id => !selected.Contains(id))
                        .Select(id => FindCard(state, id))
                        .Where(card => card != null)
                        .ToArray();
                case EffectCandidateQueryKind.SelectedFromStep:
                    return session.SelectionsForStep(query.SourceStepId)
                        .Select(id => FindCard(state, id))
                        .Where(card => card != null)
                        .ToArray();
                case EffectCandidateQueryKind.FixedInstancesRemainingFromStep:
                    var priorSelections = new HashSet<string>(
                        session.SelectionsForStep(query.SourceStepId),
                        StringComparer.Ordinal);
                    return query.InstanceIds
                        .Where(id => !priorSelections.Contains(id))
                        .Select(id => FindCard(state, id))
                        .Where(card => card != null)
                        .ToArray();
                case EffectCandidateQueryKind.FixedInstancesWhenStepSelected:
                    if (session.SelectionsForStep(query.SourceStepId).Count == 0)
                    {
                        return Array.Empty<CardState>();
                    }

                    return query.InstanceIds
                        .Select(id => FindCard(state, id))
                        .Where(card => card != null)
                        .ToArray();
                case EffectCandidateQueryKind.OwnerFaceDownUnderSource:
                    return ResolveFaceDownUnderSource(state, session);
                case EffectCandidateQueryKind.OwnerFaceDownRemainingFromStep:
                    var returned = new HashSet<string>(
                        session.SelectionsForStep(query.SourceStepId),
                        StringComparer.Ordinal);
                    return ResolveFaceDownUnderSource(state, session)
                        .Where(card => !returned.Contains(
                            card.TopInstanceId))
                        .ToArray();
                default:
                    throw new InvalidOperationException(
                        "Unknown effect candidate query.");
            }
        }

        private static IReadOnlyList<CardState> ResolveFaceDownUnderSource(
            MatchState state,
            EffectSessionState session)
        {
            CardState source = EvaRuleCards.FindField(
                        state.Player(session.Owner),
                        session.SourceInstanceId);
            return source == null
                ? Array.Empty<CardState>()
                : source.FaceDownCards.Select(layer =>
                    new CardState(
                        layer.InstanceId,
                        layer.Definition,
                        layer.Owner,
                        CardZone.Outside)
                    {
                        Controller = layer.Controller
                    }).ToArray();
        }

        private static IEnumerable<CardState> Zone(
            PlayerMatchState player,
            CardZone zone)
        {
            switch (zone)
            {
                case CardZone.Deck:
                    return player.Deck;
                case CardZone.Hand:
                    return player.Hand;
                case CardZone.Life:
                    return player.Life;
                case CardZone.RevealedLife:
                    return player.RevealedLife;
                case CardZone.FrontLine:
                    return player.FrontLine;
                case CardZone.EnergyLine:
                    return player.EnergyLine;
                case CardZone.Outside:
                    return player.Outside;
                case CardZone.Removed:
                    return player.Removed;
                default:
                    throw new ArgumentOutOfRangeException(nameof(zone));
            }
        }

        private static CardState FindCard(MatchState state, string instanceId)
        {
            foreach (PlayerMatchState player in state.Players)
            {
                CardState card = EnumerateCards(player).FirstOrDefault(item =>
                    item.RaidStack.Any(layer => string.Equals(
                        layer.InstanceId,
                        instanceId,
                        StringComparison.Ordinal)));
                if (card != null)
                {
                    return card;
                }
            }

            return null;
        }

        private static IEnumerable<CardState> EnumerateCards(
            PlayerMatchState player)
        {
            return player.Deck
                .Concat(player.Hand)
                .Concat(player.Life)
                .Concat(player.RevealedLife)
                .Concat(player.FrontLine)
                .Concat(player.EnergyLine)
                .Concat(player.Outside)
                .Concat(player.Removed);
        }
    }
}
