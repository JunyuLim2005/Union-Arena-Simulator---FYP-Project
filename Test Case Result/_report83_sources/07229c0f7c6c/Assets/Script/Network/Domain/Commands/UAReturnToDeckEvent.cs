using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum UAReturnToDeckSourceKind
    {
        Hand,
        FrontLine,
        EnergyLine,
        Outside,
        Removed,
        EffectSelection
    }

    public enum UAReturnToDeckDestination
    {
        Top,
        Bottom
    }

    public readonly struct UAReturnToDeckEventItem
    {
        public UAReturnToDeckEventItem(
            int ownerSeat,
            UAReturnToDeckSourceKind sourceKind,
            int sourceIndex,
            UAReturnToDeckDestination destination,
            int finalOrder)
        {
            if (ownerSeat < 0 || ownerSeat > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ownerSeat));
            }
            if (!Enum.IsDefined(typeof(UAReturnToDeckSourceKind), sourceKind))
            {
                throw new ArgumentOutOfRangeException(nameof(sourceKind));
            }
            if (sourceIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sourceIndex));
            }
            if (!Enum.IsDefined(typeof(UAReturnToDeckDestination), destination))
            {
                throw new ArgumentOutOfRangeException(nameof(destination));
            }
            if (finalOrder < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(finalOrder));
            }

            OwnerSeat = ownerSeat;
            SourceKind = sourceKind;
            SourceIndex = sourceIndex;
            Destination = destination;
            FinalOrder = finalOrder;
        }

        public int OwnerSeat { get; }

        public UAReturnToDeckSourceKind SourceKind { get; }

        public int SourceIndex { get; }

        public UAReturnToDeckDestination Destination { get; }

        public int FinalOrder { get; }
    }

    public static class UAReturnToDeckEventCodec
    {
        public static string Encode(IEnumerable<UAReturnToDeckEventItem> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            UAReturnToDeckEventItem[] ordered = items
                .OrderBy(item => item.Destination)
                .ThenBy(item => item.FinalOrder)
                .ToArray();
            if (ordered.Length == 0 ||
                ordered.Any(item => item.OwnerSeat != ordered[0].OwnerSeat) ||
                HasDuplicateSources(ordered) || HasDuplicateOrders(ordered))
            {
                throw new ArgumentException(
                    "Return-to-deck items must form one valid owner event.",
                    nameof(items));
            }

            return "owner=" + ordered[0].OwnerSeat.ToString(
                    CultureInfo.InvariantCulture) + ";items=" +
                string.Join(",", ordered.Select(item =>
                    item.SourceKind + ":" +
                    item.SourceIndex.ToString(CultureInfo.InvariantCulture) + ":" +
                    item.Destination + ":" +
                    item.FinalOrder.ToString(CultureInfo.InvariantCulture)));
        }

        public static bool TryDecode(
            string payload,
            out IReadOnlyList<UAReturnToDeckEventItem> items)
        {
            items = Array.Empty<UAReturnToDeckEventItem>();
            if (string.IsNullOrEmpty(payload) ||
                !payload.StartsWith("owner=", StringComparison.Ordinal))
            {
                return false;
            }

            int separator = payload.IndexOf(";items=", StringComparison.Ordinal);
            if (separator < 6 || payload.IndexOf(';', separator + 1) >= 0 ||
                !TryParseOrdinal(payload.Substring(6, separator - 6),
                    out int ownerSeat) || ownerSeat > 1)
            {
                return false;
            }

            string encodedItems = payload.Substring(separator + 7);
            if (encodedItems.Length == 0)
            {
                return false;
            }

            var decoded = new List<UAReturnToDeckEventItem>();
            foreach (string encodedItem in encodedItems.Split(','))
            {
                string[] parts = encodedItem.Split(':');
                if (parts.Length != 4 ||
                    !TryParseNamedEnum(parts[0], out UAReturnToDeckSourceKind source) ||
                    !TryParseOrdinal(parts[1], out int sourceIndex) ||
                    !TryParseNamedEnum(parts[2], out UAReturnToDeckDestination destination) ||
                    !TryParseOrdinal(parts[3], out int finalOrder))
                {
                    return false;
                }

                decoded.Add(new UAReturnToDeckEventItem(
                    ownerSeat, source, sourceIndex, destination, finalOrder));
            }

            if (HasDuplicateSources(decoded) || HasDuplicateOrders(decoded))
            {
                return false;
            }

            items = new ReadOnlyCollection<UAReturnToDeckEventItem>(decoded);
            return true;
        }

        private static bool TryParseOrdinal(string value, out int ordinal)
        {
            ordinal = 0;
            return !string.IsNullOrEmpty(value) &&
                value.All(character => character >= '0' && character <= '9') &&
                int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture,
                    out ordinal);
        }

        private static bool TryParseNamedEnum<T>(string value, out T parsed)
            where T : struct
        {
            return Enum.TryParse(value, false, out parsed) &&
                Enum.IsDefined(typeof(T), parsed) &&
                string.Equals(value, parsed.ToString(), StringComparison.Ordinal);
        }

        private static bool HasDuplicateSources(
            IEnumerable<UAReturnToDeckEventItem> items)
        {
            return items.GroupBy(item => new
                {
                    item.SourceKind,
                    item.SourceIndex
                })
                .Any(group => group.Count() != 1);
        }

        private static bool HasDuplicateOrders(
            IEnumerable<UAReturnToDeckEventItem> items)
        {
            return items.GroupBy(item => new
                {
                    item.Destination,
                    item.FinalOrder
                })
                .Any(group => group.Count() != 1);
        }
    }
}
