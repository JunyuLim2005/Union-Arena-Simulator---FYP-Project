using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using FYP.UA.MatchCore;

internal static class UAReturnToDeckAnimationPlanner
{
    internal static IReadOnlyList<UACombatAnimationCue> Build(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        PlayerId viewer,
        long eventRevision,
        bool isRecovery,
        IReadOnlyList<UAReturnToDeckEventItem> hints,
        IReadOnlyList<UAReturnToDeckSelectionVisual> selectionVisuals)
    {
        if (previous == null || current == null || hints == null ||
            hints.Count == 0 ||
            isRecovery || eventRevision != current.Revision ||
            !string.Equals(previous.MatchId, current.MatchId,
                StringComparison.Ordinal) ||
            current.Revision <= previous.Revision)
        {
            return Array.Empty<UACombatAnimationCue>();
        }

        int ownerSeat = hints[0].OwnerSeat;
        if (hints.Any(item => item.OwnerSeat != ownerSeat ||
                !Enum.IsDefined(typeof(UAReturnToDeckSourceKind),
                    item.SourceKind) ||
                !Enum.IsDefined(typeof(UAReturnToDeckDestination),
                    item.Destination)) ||
            HasDuplicates(hints))
        {
            return Array.Empty<UACombatAnimationCue>();
        }

        PlayerStateSnapshot oldOwner = FindPlayer(previous, ownerSeat);
        PlayerStateSnapshot nextOwner = FindPlayer(current, ownerSeat);
        if (oldOwner == null || nextOwner == null)
            return Array.Empty<UACombatAnimationCue>();

        UAReturnToDeckEventItem[] orderedHints = hints
            .OrderBy(item => item.Destination)
            .ThenBy(item => item.FinalOrder)
            .ToArray();
        var items = new List<UAReturnToDeckAnimationItem>(orderedHints.Length);
        var sourceKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (UAReturnToDeckEventItem hint in orderedHints)
        {
            if (!TryBuildItem(previous, current, oldOwner, nextOwner,
                    viewer, hint, selectionVisuals, out var item) ||
                !sourceKeys.Add(item.SourceKey))
            {
                return Array.Empty<UACombatAnimationCue>();
            }
            items.Add(item);
        }

        string deckKey = "deck-back:" + ownerSeat;
        var cueKeys = items.Select(item => item.SourceKey)
            .Concat(new[] { deckKey });
        var owner = new PlayerId(ownerSeat);
        return new ReadOnlyCollection<UACombatAnimationCue>(new[]
        {
            new UACombatAnimationCue(UACombatAnimationCueType.ReturnToDeck,
                owner, owner, cueKeys, returnToDeckItems: items)
        });
    }

    private static bool TryBuildItem(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        PlayerStateSnapshot oldOwner,
        PlayerStateSnapshot nextOwner,
        PlayerId viewer,
        UAReturnToDeckEventItem hint,
        IReadOnlyList<UAReturnToDeckSelectionVisual> selectionVisuals,
        out UAReturnToDeckAnimationItem item)
    {
        item = null;
        if (hint.SourceKind == UAReturnToDeckSourceKind.EffectSelection)
        {
            return TryBuildSelectionItem(previous, current, hint,
                selectionVisuals, out item);
        }

        if (!TryResolveCard(oldOwner, hint.SourceKind, hint.SourceIndex,
                out CardSnapshot card) || card.Owner.Value != hint.OwnerSeat)
        {
            return false;
        }

        string sourceKey = CardKey(card, hint.SourceKind,
            hint.OwnerSeat, viewer);
        if (string.IsNullOrWhiteSpace(sourceKey) ||
            SourceStillPresent(nextOwner, hint.SourceKind, sourceKey,
                hint.OwnerSeat, viewer))
        {
            return false;
        }

        item = new UAReturnToDeckAnimationItem(sourceKey, hint.SourceKind,
            hint.Destination, hint.FinalOrder, card.Slot,
            card.RaidLayers.Count > 1);
        return true;
    }

    private static bool TryBuildSelectionItem(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        UAReturnToDeckEventItem hint,
        IReadOnlyList<UAReturnToDeckSelectionVisual> selectionVisuals,
        out UAReturnToDeckAnimationItem item)
    {
        item = null;
        EffectSessionSnapshot session = previous.PendingEffectSession;
        if (session == null || session.Owner.Value != hint.OwnerSeat ||
            session.ChoiceKind != EffectChoiceKind.OrderCards ||
            hint.SourceIndex >= session.Candidates.Count ||
            string.Equals(current.PendingEffectSession?.Id, session.Id,
                StringComparison.Ordinal) || selectionVisuals == null)
        {
            return false;
        }

        UAReturnToDeckSelectionVisual[] matches = selectionVisuals
            .Where(visual => visual.CandidateIndex == hint.SourceIndex)
            .ToArray();
        string expectedKey = $"return-selection:{session.Id}:" +
            hint.SourceIndex;
        if (matches.Length != 1 || matches[0].Visual == null ||
            !string.Equals(matches[0].PresentationKey, expectedKey,
                StringComparison.Ordinal))
        {
            return false;
        }

        item = new UAReturnToDeckAnimationItem(expectedKey,
            hint.SourceKind, hint.Destination, hint.FinalOrder,
            hint.SourceIndex, false);
        return true;
    }

    private static bool TryResolveCard(PlayerStateSnapshot owner,
        UAReturnToDeckSourceKind sourceKind, int sourceIndex,
        out CardSnapshot card)
    {
        card = null;
        ZoneSnapshot zone;
        bool resolveBySlot;
        switch (sourceKind)
        {
            case UAReturnToDeckSourceKind.Hand:
                zone = owner.Hand;
                resolveBySlot = false;
                break;
            case UAReturnToDeckSourceKind.FrontLine:
                zone = owner.FrontLine;
                resolveBySlot = true;
                break;
            case UAReturnToDeckSourceKind.EnergyLine:
                zone = owner.EnergyLine;
                resolveBySlot = true;
                break;
            case UAReturnToDeckSourceKind.Outside:
                zone = owner.Outside;
                resolveBySlot = false;
                break;
            case UAReturnToDeckSourceKind.Removed:
                zone = owner.Removed;
                resolveBySlot = false;
                break;
            default:
                return false;
        }

        if (!resolveBySlot)
        {
            if (sourceIndex < 0 || sourceIndex >= zone.Cards.Count)
                return false;
            card = zone.Cards[sourceIndex];
            return card != null;
        }

        CardSnapshot[] matches = zone.Cards
            .Where(candidate => candidate != null &&
                candidate.Slot == sourceIndex)
            .ToArray();
        if (matches.Length != 1)
            return false;
        card = matches[0];
        return true;
    }

    private static bool SourceStillPresent(PlayerStateSnapshot owner,
        UAReturnToDeckSourceKind sourceKind, string sourceKey,
        int ownerSeat, PlayerId viewer)
    {
        ZoneSnapshot zone = sourceKind switch
        {
            UAReturnToDeckSourceKind.Hand => owner.Hand,
            UAReturnToDeckSourceKind.FrontLine => owner.FrontLine,
            UAReturnToDeckSourceKind.EnergyLine => owner.EnergyLine,
            UAReturnToDeckSourceKind.Outside => owner.Outside,
            UAReturnToDeckSourceKind.Removed => owner.Removed,
            _ => null
        };
        return zone != null && zone.Cards.Any(card => string.Equals(
            CardKey(card, sourceKind, ownerSeat, viewer), sourceKey,
            StringComparison.Ordinal));
    }

    private static string CardKey(CardSnapshot card,
        UAReturnToDeckSourceKind sourceKind, int ownerSeat, PlayerId viewer)
    {
        if (card == null)
            return null;
        bool hiddenOpponentHand = sourceKind ==
            UAReturnToDeckSourceKind.Hand && ownerSeat != viewer.Value;
        if (!hiddenOpponentHand && !string.IsNullOrWhiteSpace(card.InstanceId))
            return "instance:" + card.InstanceId;
        return string.IsNullOrWhiteSpace(card.BackToken)
            ? null
            : "back:" + card.BackToken;
    }

    private static PlayerStateSnapshot FindPlayer(PlayerSnapshot snapshot,
        int seat) => snapshot.Players.SingleOrDefault(player =>
            player.Id.Value == seat);

    private static bool HasDuplicates(
        IEnumerable<UAReturnToDeckEventItem> hints) =>
        hints.GroupBy(item => new { item.SourceKind, item.SourceIndex })
            .Any(group => group.Count() != 1) ||
        hints.GroupBy(item => new { item.Destination, item.FinalOrder })
            .Any(group => group.Count() != 1);
}
