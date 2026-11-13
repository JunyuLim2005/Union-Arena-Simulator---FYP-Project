using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class MainActionAvailability
    {
        public static MainActionAvailability Empty { get; } =
            new MainActionAvailability(Array.Empty<string>(),
                Array.Empty<string>());

        internal MainActionAvailability(
            IEnumerable<string> playableHandInstanceIds,
            IEnumerable<string> activatableMainInstanceIds)
        {
            PlayableHandInstanceIds = ReadOnlyDistinct(playableHandInstanceIds);
            ActivatableMainInstanceIds = ReadOnlyDistinct(
                activatableMainInstanceIds);
        }

        public IReadOnlyList<string> PlayableHandInstanceIds { get; }

        public IReadOnlyList<string> ActivatableMainInstanceIds { get; }

        private static IReadOnlyList<string> ReadOnlyDistinct(
            IEnumerable<string> instanceIds)
        {
            return new ReadOnlyCollection<string>((instanceIds ??
                    Enumerable.Empty<string>()).Distinct(
                    StringComparer.Ordinal).ToArray());
        }
    }

    public static class UAMainActionAvailability
    {
        public static MainActionAvailability Evaluate(
            MatchState state,
            PlayerId viewer)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.Outcome != MatchOutcome.InProgress ||
                state.ActivePlayer != viewer || state.Phase != UAPhase.Main ||
                state.PendingDecision != null ||
                state.PendingEffectSession != null)
            {
                return MainActionAvailability.Empty;
            }

            PlayerMatchState player = state.Player(viewer);
            var playable = new List<string>();
            foreach (CardState card in player.Hand.ToArray())
            {
                if (card.TopDefinition.CardType == CardType.Character &&
                    CanPlayCharacter(state, viewer, card.TopInstanceId))
                {
                    playable.Add(card.TopInstanceId);
                }
                else if (card.TopDefinition.CardType == CardType.Field &&
                    CanPlayField(state, viewer, card.TopInstanceId))
                {
                    playable.Add(card.TopInstanceId);
                }
                else if (card.TopDefinition.CardType == CardType.Event &&
                    new UAPlayEngine().TryPlayEvent(state.DeepClone(), viewer,
                        card.TopInstanceId).Accepted)
                {
                    playable.Add(card.TopInstanceId);
                }
            }

            var activatable = new List<string>();
            foreach (CardState source in player.FrontLine
                         .Concat(player.EnergyLine)
                         .Concat(player.Outside).ToArray())
            {
                if (EvaRedRuleRegistry.Shared.ActivateMain(
                        state.DeepClone(), viewer, source.TopInstanceId)
                    .Accepted)
                {
                    activatable.Add(source.TopInstanceId);
                }
            }

            return new MainActionAvailability(playable, activatable);
        }

        private static bool CanPlayCharacter(
            MatchState state,
            PlayerId viewer,
            string handInstanceId)
        {
            var engine = new UAPlayEngine();
            PlayerMatchState player = state.Player(viewer);
            return TryCharacter(engine, state, viewer, handInstanceId,
                       CardZone.FrontLine, player.FrontLine) ||
                TryCharacter(engine, state, viewer, handInstanceId,
                    CardZone.EnergyLine, player.EnergyLine) ||
                CanRaid(engine, state, viewer, handInstanceId, player);
        }

        private static bool TryCharacter(
            UAPlayEngine engine,
            MatchState state,
            PlayerId viewer,
            string handInstanceId,
            CardZone targetZone,
            IEnumerable<CardState> replacements)
        {
            if (engine.TryPlayCharacter(state.DeepClone(), viewer,
                    handInstanceId, targetZone).Accepted)
            {
                return true;
            }

            return replacements.ToArray().Any(replacement =>
                engine.TryPlayCharacter(state.DeepClone(), viewer,
                    handInstanceId, targetZone, replacement.TopInstanceId)
                .Accepted);
        }

        private static bool CanPlayField(
            MatchState state,
            PlayerId viewer,
            string handInstanceId)
        {
            var engine = new UAPlayEngine();
            PlayerMatchState player = state.Player(viewer);
            if (engine.TryPlayField(state.DeepClone(), viewer,
                    handInstanceId, CardZone.EnergyLine).Accepted)
            {
                return true;
            }

            return player.EnergyLine.ToArray().Any(replacement =>
                engine.TryPlayField(state.DeepClone(), viewer,
                    handInstanceId, CardZone.EnergyLine,
                    replacement.TopInstanceId).Accepted);
        }

        private static bool CanRaid(
            UAPlayEngine engine,
            MatchState state,
            PlayerId viewer,
            string handInstanceId,
            PlayerMatchState player)
        {
            CardState raidCard = player.Hand.FirstOrDefault(card =>
                string.Equals(card.TopInstanceId, handInstanceId,
                    StringComparison.Ordinal));
            if (raidCard == null)
            {
                return false;
            }

            CardState[] bases = player.FrontLine.Concat(player.EnergyLine)
                .Where(baseCard => UARaidEligibility.IsEligibleBase(
                    raidCard, baseCard)).ToArray();
            foreach (CardState baseCard in bases)
            {
                if (engine.TryRaid(state.DeepClone(), viewer, handInstanceId,
                        baseCard.TopInstanceId).Accepted ||
                    player.FrontLine.ToArray().Any(replacement =>
                        engine.TryRaid(state.DeepClone(), viewer,
                            handInstanceId, baseCard.TopInstanceId,
                            replacement.TopInstanceId).Accepted))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
