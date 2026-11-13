using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

internal static class UARetirementAnimationPlanner
{
    internal static IReadOnlyList<UACombatAnimationCue> Build(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        PlayerId viewer,
        IReadOnlyCollection<string> combatDefeatedKeys = null)
    {
        var cues = new List<UACombatAnimationCue>();
        if (previous == null || current == null ||
            !string.Equals(previous.MatchId, current.MatchId,
                StringComparison.Ordinal) ||
            current.Revision <= previous.Revision)
        {
            return cues;
        }

        var excluded = new HashSet<string>(combatDefeatedKeys ??
            Array.Empty<string>(), StringComparer.Ordinal);
        foreach (PlayerStateSnapshot oldPlayer in previous.Players
                     .OrderBy(player => player.Id == viewer ? 0 : 1)
                     .ThenBy(player => player.Id.Value))
        {
            PlayerStateSnapshot nextPlayer = current.Players.FirstOrDefault(
                player => player.Id == oldPlayer.Id);
            if (nextPlayer == null)
                continue;

            var nextOutside = new HashSet<string>(nextPlayer.Outside.Cards
                .Where(card => !string.IsNullOrWhiteSpace(card.InstanceId))
                .Select(card => card.InstanceId), StringComparer.Ordinal);
            foreach (CardSnapshot card in oldPlayer.FrontLine.Cards
                         .Concat(oldPlayer.EnergyLine.Cards)
                         .Where(card => card.PrintedBP.HasValue &&
                             !string.IsNullOrWhiteSpace(card.InstanceId) &&
                             nextOutside.Contains(card.InstanceId))
                         .OrderBy(card => card.Zone == CardZone.FrontLine ? 0 : 1)
                         .ThenBy(card => card.Slot)
                         .ThenBy(card => card.InstanceId, StringComparer.Ordinal))
            {
                string key = "instance:" + card.InstanceId;
                if (excluded.Contains(key))
                    continue;
                cues.Add(new UACombatAnimationCue(
                    UACombatAnimationCueType.Retirement,
                    oldPlayer.Id, oldPlayer.Id, new[] { key },
                    destinationKey: key,
                    retirementSourceZone: card.Zone,
                    retirementSourceSlot: card.Slot));
            }
        }
        return cues;
    }
}
