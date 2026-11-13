using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

internal static class UADrawAnimationPlanner
{
    internal static IReadOnlyList<UACombatAnimationCue> Build(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        PlayerId viewer)
    {
        var cues = new List<UACombatAnimationCue>();
        if (previous == null || current == null ||
            !string.Equals(previous.MatchId, current.MatchId,
                StringComparison.Ordinal) ||
            current.Revision <= previous.Revision ||
            IsMulligan(previous) || IsMulligan(current))
        {
            return cues;
        }

        foreach (PlayerStateSnapshot next in current.Players
                     .OrderBy(player => player.Id.Value))
        {
            PlayerStateSnapshot old = previous.Players.FirstOrDefault(
                player => player.Id.Value == next.Id.Value);
            if (old == null)
                continue;

            int drawCount = old.Deck.Count - next.Deck.Count;
            if (drawCount <= 0)
                continue;

            var knownHand = new HashSet<string>(old.Hand.Cards
                .Select(CardKey).Where(key => key != null),
                StringComparer.Ordinal);
            var knownOtherZones = new HashSet<string>(OtherZoneCards(old)
                .Select(CardKey).Where(key => key != null),
                StringComparer.Ordinal);
            CardSnapshot[] drawn = next.Hand.Cards
                .Where(card => CardKey(card) is string key &&
                    !knownHand.Contains(key) && !knownOtherZones.Contains(key))
                .OrderBy(card => card.Slot)
                .Take(drawCount)
                .ToArray();

            foreach (CardSnapshot card in drawn)
            {
                string destinationKey = CardKey(card);
                cues.Add(new UACombatAnimationCue(
                    UACombatAnimationCueType.Draw,
                    next.Id,
                    next.Id,
                    new[] { "deck-back:" + next.Id.Value, destinationKey },
                    destinationKey: destinationKey,
                    revealDestinationFace: next.Id.Value == viewer.Value));
            }
        }
        return cues;
    }

    private static bool IsMulligan(PlayerSnapshot snapshot) =>
        snapshot.PendingDecision?.Kind == DecisionKind.Mulligan;

    private static IEnumerable<CardSnapshot> OtherZoneCards(
        PlayerStateSnapshot player) =>
        player.Life.Cards.Concat(player.RevealedLife.Cards)
            .Concat(player.FrontLine.Cards).Concat(player.EnergyLine.Cards)
            .Concat(player.Outside.Cards).Concat(player.Removed.Cards);

    private static string CardKey(CardSnapshot card)
    {
        if (card == null)
            return null;
        if (!string.IsNullOrWhiteSpace(card.InstanceId))
            return "instance:" + card.InstanceId;
        return string.IsNullOrWhiteSpace(card.BackToken)
            ? null
            : "back:" + card.BackToken;
    }
}
