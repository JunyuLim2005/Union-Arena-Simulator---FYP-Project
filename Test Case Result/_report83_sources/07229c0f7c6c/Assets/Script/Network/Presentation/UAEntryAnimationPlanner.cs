using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

internal static class UAEntryAnimationPlanner
{
    internal static IReadOnlyList<UACombatAnimationCue> Build(
        PlayerSnapshot previous, PlayerSnapshot current, PlayerId viewer,
        long characterPlayedRevision = -1,
        long raidPerformedRevision = -1)
    {
        var cues = new List<UACombatAnimationCue>();
        if (previous == null || current == null ||
            !string.Equals(previous.MatchId, current.MatchId,
                StringComparison.Ordinal) ||
            current.Revision <= previous.Revision)
        {
            return cues;
        }

        foreach (PlayerStateSnapshot next in current.Players
                     .OrderBy(player => player.Id.Value))
        {
            PlayerStateSnapshot old = previous.Players.FirstOrDefault(
                player => player.Id == next.Id);
            if (old == null)
                continue;

            var oldBoard = new HashSet<string>(old.FrontLine.Cards
                .Concat(old.EnergyLine.Cards).Select(card => card.InstanceId),
                StringComparer.Ordinal);
            CardSnapshot[] candidates = next.FrontLine.Cards
                .Concat(next.EnergyLine.Cards)
                .Where(card => card.PrintedBP.HasValue &&
                    !string.IsNullOrWhiteSpace(card.InstanceId) &&
                    !oldBoard.Contains(card.InstanceId))
                .OrderBy(card => card.Zone == CardZone.FrontLine ? 0 : 1)
                .ThenBy(card => card.Slot)
                .ThenBy(card => card.InstanceId, StringComparer.Ordinal)
                .ToArray();
            CardZone?[] sources = candidates.Select(card =>
                FindSource(old, card.InstanceId)).ToArray();
            int unresolvedCount = sources.Count(source => !source.HasValue);
            int handDecrease = old.Hand.Count - next.Hand.Count;
            bool inferHiddenHand = next.Id != viewer && handDecrease > 0 &&
                (characterPlayedRevision == current.Revision ||
                    raidPerformedRevision == current.Revision ||
                    handDecrease == unresolvedCount);

            for (int index = 0; index < candidates.Length; index++)
            {
                CardZone? source = sources[index];
                if (!source.HasValue && inferHiddenHand)
                    source = CardZone.Hand;
                if (!source.HasValue)
                    continue;

                string key = "instance:" + candidates[index].InstanceId;
                cues.Add(new UACombatAnimationCue(
                    UACombatAnimationCueType.Entry,
                    next.Id, next.Id, new[] { key },
                    destinationKey: key,
                    entrySourceZone: source));
            }
        }
        return cues;
    }

    private static CardZone? FindSource(PlayerStateSnapshot previous,
        string instanceId)
    {
        if (Contains(previous.Hand, instanceId))
            return CardZone.Hand;
        if (Contains(previous.Outside, instanceId))
            return CardZone.Outside;
        if (Contains(previous.Removed, instanceId))
            return CardZone.Removed;
        return null;
    }

    private static bool Contains(ZoneSnapshot zone, string instanceId) =>
        zone.Cards.Any(card => string.Equals(card.InstanceId, instanceId,
            StringComparison.Ordinal));
}
