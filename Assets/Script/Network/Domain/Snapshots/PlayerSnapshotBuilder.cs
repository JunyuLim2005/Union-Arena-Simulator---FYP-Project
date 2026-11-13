using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public static class PlayerSnapshotBuilder
    {
        private static readonly EffectSessionEngine EffectEngine =
            new EffectSessionEngine();
        public static PlayerSnapshot Build(MatchState state, PlayerId viewer)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PlayerStateSnapshot[] players = state.Players
                .Select(player => BuildPlayer(state, player, viewer))
                .ToArray();
            RevealedIdentitySnapshot[] reveals = BuildReveals(
                state, viewer).ToArray();
            PlayerSnapshotEvent[] events = BuildForgetEvents(
                state, viewer).ToArray();
            MainActionAvailability availability =
                UAMainActionAvailability.Evaluate(state, viewer);

            return new PlayerSnapshot(
                state.MatchId,
                state.Revision,
                state.TurnNumber,
                state.ActivePlayer,
                state.Phase,
                state.AttackStep,
                state.Outcome,
                state.WinnerPlayer,
                players,
                BuildDecision(state.PendingDecision),
                BuildAttack(state, players),
                BuildTriggerCheck(state.PendingTriggerCheck),
                BuildEffectSession(state, viewer),
                state.TimedEffects.Select(effect =>
                    new TimedEffectSnapshot(
                        effect.Id, effect.Owner, effect.Expiry)),
                reveals,
                events,
                BuildAttackEndQueue(state),
                availability.PlayableHandInstanceIds,
                availability.ActivatableMainInstanceIds,
                state.FirstPlayer,
                state.OpeningDuel == null ? null : new OpeningDuelSnapshot(
                    state.OpeningDuel.Phase, state.OpeningDuel.Round,
                    state.OpeningDuel.Choice(viewer),
                    state.OpeningDuel.Choice(state.OpponentOf(viewer)).HasValue,
                    state.OpeningDuel.RevealedZero, state.OpeningDuel.RevealedOne,
                    state.OpeningDuel.Winner));
        }

        private static PlayerStateSnapshot BuildPlayer(
            MatchState state,
            PlayerMatchState player,
            PlayerId viewer)
        {
            bool ownsPrivateCards = player.Id == viewer;
            return new PlayerStateSnapshot(
                player.Id,
                player.MaximumActionPoints,
                player.AvailableActionPoints,
                UAEnergyCalculator.Calculate(player).Total,
                player.TurnsStarted,
                new ZoneSnapshot(player.Deck.Count,
                    Array.Empty<CardSnapshot>()),
                BuildZone(state, player.Hand, ownsPrivateCards, false, viewer),
                BuildZone(state, player.Life, false, false, viewer),
                BuildZone(state, player.RevealedLife, true, false, viewer),
                BuildZone(state, player.FrontLine, true, true, viewer),
                BuildZone(state, player.EnergyLine, true, true, viewer),
                BuildZone(state, player.Outside, true, false, viewer),
                BuildZone(state, player.Removed, true, false, viewer));
        }

        private static ZoneSnapshot BuildZone(
            MatchState state,
            IEnumerable<CardState> source,
            bool identityVisible,
            bool includeAttachments,
            PlayerId viewer)
        {
            CardState[] cards = source.ToArray();
            return new ZoneSnapshot(
                cards.Length,
                cards.Select(card => BuildCard(
                    state, card, identityVisible, includeAttachments, viewer)));
        }

        private static CardSnapshot BuildCard(
            MatchState state,
            CardState card,
            bool identityVisible,
            bool includeAttachments,
            PlayerId viewer)
        {
            CardLayerState top = card.RaidStack[card.RaidStack.Count - 1];
            bool attachmentsVisible = includeAttachments &&
                card.Controller == viewer;
            int? printedBP = includeAttachments &&
                top.Definition.CardType == CardType.Character
                    ? top.Definition.BP
                    : (int?)null;
            return new CardSnapshot(
                identityVisible ? top.InstanceId : null,
                identityVisible ? top.Definition.CardId : null,
                identityVisible ? null : RequireBackToken(
                    card.HiddenZoneToken),
                top.Owner,
                top.Controller,
                card.Zone,
                card.Slot,
                card.Orientation,
                card.RaidAbilitiesEnabled,
                identityVisible
                    ? card.RaidStack.Select(layer => BuildVisibleLayer(layer))
                    : Array.Empty<CardLayerSnapshot>(),
                includeAttachments
                    ? card.FaceDownCards.Select(layer =>
                        attachmentsVisible
                            ? BuildVisibleLayer(layer)
                            : BuildHiddenLayer(layer))
                    : Array.Empty<CardLayerSnapshot>(),
                identityVisible
                    ? card.Modifiers.Select(BuildModifier)
                    : Array.Empty<CardModifierSnapshot>(),
                printedBP,
                printedBP.HasValue
                    ? EvaRedRuleRegistry.Shared.CurrentBp(state, card)
                    : (int?)null);
        }

        private static CardLayerSnapshot BuildVisibleLayer(
            CardLayerState layer)
        {
            return new CardLayerSnapshot(
                layer.InstanceId,
                layer.Definition.CardId,
                null,
                layer.Owner,
                layer.Controller);
        }

        private static CardLayerSnapshot BuildHiddenLayer(
            CardLayerState layer)
        {
            return new CardLayerSnapshot(
                null,
                null,
                RequireBackToken(layer.HiddenZoneToken),
                layer.Owner,
                layer.Controller);
        }

        private static CardModifierSnapshot BuildModifier(
            CardModifierState modifier)
        {
            return new CardModifierSnapshot(
                modifier.Id,
                modifier.BPDelta,
                modifier.GeneratedEnergyBonus.Total,
                modifier.GeneratedEnergyBonus.Colors.Select(pair =>
                    new EnergyColorSnapshot(pair.Key, pair.Value)),
                modifier.GrantedKeywords,
                modifier.Expiry);
        }

        private static PendingDecisionSnapshot BuildDecision(
            PendingDecisionState decision)
        {
            return decision == null
                ? null
                : new PendingDecisionSnapshot(decision.Kind, decision.Player);
        }

        private static PendingAttackSnapshot BuildAttack(
            MatchState state,
            IReadOnlyList<PlayerStateSnapshot> players)
        {
            PendingAttackState attack = state.PendingAttack;
            if (attack == null)
            {
                return null;
            }

            PlayerMatchState defender = state.Player(attack.DefendingPlayer);
            ZoneSnapshot redactedLife = players[
                attack.DefendingPlayer.Value].Life;
            string[] reservedBackTokens = attack.ReservedLifeInstanceIds
                .Select(instanceId =>
                {
                    int index = defender.Life.FindIndex(card =>
                        string.Equals(card.TopInstanceId, instanceId,
                            StringComparison.Ordinal));
                    if (index < 0 || index >= redactedLife.Cards.Count)
                    {
                        throw new InvalidOperationException(
                            "Reserved Life must remain in the defending Life zone.");
                    }

                    return redactedLife.Cards[index].BackToken;
                })
                .ToArray();

            return new PendingAttackSnapshot(
                attack.AttackingPlayer,
                attack.DefendingPlayer,
                attack.AttackerInstanceId,
                attack.BlockerInstanceId,
                attack.DamageAmount,
                reservedBackTokens,
                attack.DirectHitTargetCount,
                attack.EffectiveImpactTargetCount);
        }

        private static TriggerCheckSnapshot BuildTriggerCheck(
            TriggerCheckState check)
        {
            return check == null
                ? null
                : new TriggerCheckSnapshot(
                    check.DamageSourcePlayer,
                    check.DamagedPlayer,
                    check.RevealedInstanceIds,
                    check.OrderedTriggerInstanceIds,
                    check.NextTriggerIndex,
                    check.CurrentTriggerInstanceId);
        }

        private static AttackEndQueueSnapshot BuildAttackEndQueue(
            MatchState state)
        {
            AttackEndQueueState queue = state.PendingAttackEndQueue;
            if (queue == null)
            {
                return null;
            }

            AttackEndSourceState[] sources = queue.CurrentOwnerSources()
                .ToArray();
            if (sources.Length == 0)
                return null;

            PlayerId ownerId = sources[0].Owner;
            PlayerMatchState owner = state.Player(ownerId);
            if (sources.Any(source => !IsPublicSource(owner,
                    source.SourceInstanceId)))
            {
                throw new InvalidOperationException(
                    "Attack End queue source must be on its owner's public line.");
            }

            return new AttackEndQueueSnapshot(ownerId,
                sources.Select(source => source.SourceInstanceId),
                queue.CurrentSourceInstanceId);
        }

        private static bool IsPublicSource(PlayerMatchState owner,
            string instanceId)
        {
            return owner.FrontLine.Concat(owner.EnergyLine).Any(card =>
                string.Equals(card.TopInstanceId, instanceId,
                    StringComparison.Ordinal));
        }

        private static EffectSessionSnapshot BuildEffectSession(
            MatchState state,
            PlayerId viewer)
        {
            EffectSessionView view = EffectEngine.CreateView(state, viewer);
            if (view == null)
            {
                return null;
            }

            string sourceId = view.SourceInstanceId;
            if (string.IsNullOrWhiteSpace(sourceId) ||
                !SnapshotVisibility.VisiblePhysicalIds(
                    state, viewer).Contains(sourceId))
            {
                sourceId = null;
            }

            return new EffectSessionSnapshot(
                view,
                sourceId,
                BuildEffectCandidates(state, viewer, view));
        }

        private static IEnumerable<EffectSessionCandidateSnapshot>
            BuildEffectCandidates(
                MatchState state,
                PlayerId viewer,
                EffectSessionView view)
        {
            EffectSessionState session = state.PendingEffectSession;
            ISet<string> visibleIds =
                SnapshotVisibility.VisiblePhysicalIds(state, viewer);
            for (int index = 0; index < view.Candidates.Count; index++)
            {
                EffectSessionCandidateView candidate = view.Candidates[index];
                bool displayAuthorized =
                    session.Kind == EffectSessionKind.RaidTriggerChoice ||
                    session.IsDeclarative ||
                    session.ChoiceKind == EffectChoiceKind.Option ||
                    (index < session.CandidateInstanceIds.Count &&
                     visibleIds.Contains(
                        session.CandidateInstanceIds[index]));
                yield return new EffectSessionCandidateSnapshot(
                    candidate.Token,
                    displayAuthorized ? candidate.DefinitionId : null,
                    displayAuthorized
                        ? BuildCandidateDisplayText(
                            state, session, candidate, index)
                        : null);
            }
        }

        internal static string BuildCandidateDisplayText(
            MatchState state,
            EffectSessionState session,
            EffectSessionCandidateView candidate,
            int index)
        {
            if (session.ChoiceKind == EffectChoiceKind.Option ||
                session.Kind == EffectSessionKind.RaidTriggerChoice)
                return candidate.DisplayText;
            if (index < 0 || index >= session.DisplayInstanceIds.Count)
                return string.Empty;

            string instanceId = session.DisplayInstanceIds[index];
            CardState card = state.Players.SelectMany(player =>
                    player.Hand.Concat(player.Deck).Concat(player.Life)
                        .Concat(player.FrontLine).Concat(player.EnergyLine)
                        .Concat(player.Outside).Concat(player.Removed))
                .FirstOrDefault(item => item.TopInstanceId == instanceId);
            if (card?.TopDefinition.CardType != CardType.Character)
                return string.Empty;
            return card.Zone == CardZone.FrontLine ? "Front line" :
                card.Zone == CardZone.EnergyLine ? "Energy line" :
                string.Empty;
        }

        private static IEnumerable<RevealedIdentitySnapshot> BuildReveals(
            MatchState state,
            PlayerId viewer)
        {
            foreach (PublicCardRevealState reveal in state.PublicCardReveals)
            {
                if (reveal.Revision != state.Revision ||
                    reveal.Lifetime != RevealLifetime.CurrentRevision ||
                    (reveal.Audience == RevealAudience.OwnerOnly &&
                     reveal.Owner != viewer))
                {
                    continue;
                }

                for (int index = 0;
                    index < reveal.InstanceIds.Count;
                    index++)
                {
                    yield return new RevealedIdentitySnapshot(
                        reveal.Owner,
                        reveal.IdentityTokens[index],
                        reveal.DefinitionIds[index],
                        reveal.Audience,
                        reveal.Lifetime,
                        reveal.Revision);
                }
            }
        }

        private static IEnumerable<PlayerSnapshotEvent> BuildForgetEvents(
            MatchState state,
            PlayerId viewer)
        {
            var eventIndices = new Dictionary<long, int>();
            foreach (PublicCardRevealState reveal in state.PublicCardReveals)
            {
                if (reveal.Lifetime != RevealLifetime.CurrentRevision ||
                    (reveal.Audience == RevealAudience.OwnerOnly &&
                     reveal.Owner != viewer))
                {
                    continue;
                }

                for (int index = 0;
                    index < reveal.IdentityTokens.Count;
                    index++)
                {
                    long? revocation = reveal.RevocationRevisions[index];
                    if (!revocation.HasValue ||
                        revocation.Value > state.Revision)
                    {
                        continue;
                    }

                    int eventIndex;
                    eventIndices.TryGetValue(
                        revocation.Value, out eventIndex);
                    eventIndices[revocation.Value] = eventIndex + 1;
                    if (!state.IsIdentityCurrentlyHidden(
                        reveal.InstanceIds[index]))
                    {
                        continue;
                    }

                    yield return new PlayerSnapshotEvent(
                        revocation.Value,
                        eventIndex,
                        PlayerSnapshotEventType.ForgetRevealedIdentity,
                        reveal.IdentityTokens[index],
                        reveal.Audience);
                }
            }
        }

        private static string RequireBackToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException(
                    "A hidden card must have an opaque back token.");
            }

            return token;
        }

    }

    internal static class SnapshotVisibility
    {
        internal static ISet<string> VisiblePhysicalIds(
            MatchState state,
            PlayerId viewer)
        {
            var ids = new HashSet<string>(
                state.Players.SelectMany(player => player.RevealedLife
                    .Concat(player.FrontLine)
                    .Concat(player.EnergyLine)
                    .Concat(player.Outside)
                    .Concat(player.Removed))
                    .SelectMany(card => card.RaidStack)
                    .Select(layer => layer.InstanceId),
                StringComparer.Ordinal);
            PlayerMatchState own = state.Player(viewer);
            ids.UnionWith(own.Hand.SelectMany(card => card.RaidStack)
                .Select(layer => layer.InstanceId));
            ids.UnionWith(own.FrontLine.Concat(own.EnergyLine)
                .SelectMany(card => card.FaceDownCards)
                .Select(layer => layer.InstanceId));
            return ids;
        }
    }
}
