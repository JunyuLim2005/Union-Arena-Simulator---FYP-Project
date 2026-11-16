using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum MatchEventType
    {
        CommandApplied,
        PhaseAdvanced,
        MulliganDecided,
        ExtraDrawDecided,
        HandLimitResolved,
        CardPlayed,
        RaidPerformed,
        CardsMoved,
        AttackDeclared,
        BlockDeclared,
        BlockPassed,
        LifeCardsSelected,
        LifeTriggersOrdered,
        TriggerChoiceResolved,
        AbilityActivated,
        EffectChoiceResolved,
        CardsRevealed,
        MatchEnded,
        CardsReturnedToDeck,
        TriggerActivated
    }

    public sealed class MatchEvent
    {
        public MatchEvent(
            long revision,
            int eventIndex,
            MatchEventType eventType,
            string payload)
        {
            if (revision < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(revision));
            }

            if (eventIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(eventIndex));
            }

            Revision = revision;
            EventIndex = eventIndex;
            EventType = eventType;
            Payload = payload ?? string.Empty;
        }

        public long Revision { get; }

        public int EventIndex { get; }

        public MatchEventType EventType { get; }

        public string Payload { get; }
    }

    public static class PublicCardPresentationPayload
    {
        public static string Encode(int ownerSeat, string definitionId)
        {
            if (ownerSeat < 0 || ownerSeat > 1 || string.IsNullOrWhiteSpace(definitionId))
                throw new ArgumentException("A card presentation requires a valid player and public card definition.");
            return "card|" + ownerSeat + "|" + Uri.EscapeDataString(definitionId);
        }

        public static bool TryDecode(string payload, out int ownerSeat, out string definitionId)
        {
            ownerSeat = -1;
            definitionId = null;
            string[] parts = (payload ?? string.Empty).Split('|');
            if (parts.Length != 3 || (parts[0] != "card" && parts[0] != "event") ||
                (parts[1] != "0" && parts[1] != "1"))
                return false;
            try { definitionId = Uri.UnescapeDataString(parts[2]); }
            catch (UriFormatException) { return false; }
            if (string.IsNullOrWhiteSpace(definitionId)) return false;
            ownerSeat = parts[1] == "0" ? 0 : 1;
            return true;
        }
    }

    public sealed class CommandResult
    {
        private CommandResult(
            bool accepted,
            RejectReason reason,
            IEnumerable<MatchEvent> events)
        {
            Accepted = accepted;
            Reason = reason;
            Events = new ReadOnlyCollection<MatchEvent>(
                (events ?? Enumerable.Empty<MatchEvent>()).ToArray());
        }

        public bool Accepted { get; }

        public RejectReason Reason { get; }

        public IReadOnlyList<MatchEvent> Events { get; }

        internal static CommandResult Accept(IEnumerable<MatchEvent> events)
        {
            return new CommandResult(true, RejectReason.None, events);
        }

        internal static CommandResult Reject(RejectReason reason)
        {
            if (reason == RejectReason.None)
            {
                throw new ArgumentOutOfRangeException(nameof(reason));
            }

            return new CommandResult(false, reason, Array.Empty<MatchEvent>());
        }
    }
}
