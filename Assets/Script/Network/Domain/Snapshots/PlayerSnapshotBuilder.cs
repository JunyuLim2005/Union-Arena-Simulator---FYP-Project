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
                .Select(player => BuildPlayer(player, viewer))
                .ToArray();
            RevealedIdentitySnapshot[] reveals = BuildReveals(
                state, viewer).ToArray();
            PlayerSnapshotEvent[] events = BuildForgetEvents(
                state, viewer).ToArray();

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
                BuildAttackEndQueue(state));
        }

        private static PlayerStateSnapshot BuildPlayer(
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
                BuildZone(player.Hand, ownsPrivateCards, false, viewer),
                BuildZone(player.Life, false, false, viewer),
                BuildZone(player.RevealedLife, true, false, viewer),
                BuildZone(player.FrontLine, true, true, viewer),
                BuildZone(player.EnergyLine, true, true, viewer),
                BuildZone(player.Outside, true, false, viewer),
                BuildZone(player.Removed, true, false, viewer));
        }

        private static ZoneSnapshot BuildZone(
            IEnumerable<CardState> source,
            bool identityVisible,
            bool includeAttachments,
            PlayerId viewer)
        {
            CardState[] cards = source.ToArray();
            return new ZoneSnapshot(
                cards.Length,
                cards.Select(card => BuildCard(
                    card, identityVisible, includeAttachments, viewer)));
        }

        private static CardSnapshot BuildCard(
            CardState card,
            bool identityVisible,
            bool includeAttachments,
            PlayerId viewer)
        {
            CardLayerState top = card.RaidStack[card.RaidStack.Count - 1];
            bool attachmentsVisible = includeAttachments &&
                card.Controller == viewer;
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
                    : Array.Empty<CardModifierSnapshot>());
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

            if (queue.RemainingSources.Count == 0)
            {
                throw new InvalidOperationException(
                    "Attack End queue cannot be empty while projected.");
            }

            PlayerId ownerId = queue.RemainingSources.Any(source =>
                source.Owner == queue.AttackingPlayer)
                ? queue.AttackingPlayer
                : queue.DefendingPlayer;
            PlayerMatchState owner = state.Player(ownerId);
            AttackEndSourceState[] sources = queue.RemainingSources
                .Where(source => source.Owner == ownerId)
                .ToArray();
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
                bool displayAuthorized = session.IsDeclarative ||
                    session.ChoiceKind == EffectChoiceKind.Option ||
                    (index < session.CandidateInstanceIds.Count &&
                     visibleIds.Contains(
                        session.CandidateInstanceIds[index]));
                yield return new EffectSessionCandidateSnapshot(
                    candidate.Token,
                    displayAuthorized ? candidate.DefinitionId : null,
                    displayAuthorized ? candidate.DisplayText : null);
            }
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
