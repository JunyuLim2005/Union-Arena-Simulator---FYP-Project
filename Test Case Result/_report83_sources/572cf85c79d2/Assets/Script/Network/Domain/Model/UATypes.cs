using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace FYP.UA.MatchCore
{
    public enum CardType
    {
        Unknown,
        Character,
        Field,
        Event,
        ActionPoint
    }

    public enum UAColor
    {
        Red,
        Blue,
        Green,
        Purple,
        Yellow
    }

    public enum TriggerKind
    {
        None,
        Active,
        Color,
        Draw,
        Final,
        Get,
        Raid,
        Special
    }

    public enum Keyword
    {
        ActivateMain,
        Blocker,
        Damage,
        DoubleBlock,
        Impact,
        NullifyImpact,
        OncePerTurn,
        Raid,
        Step
    }

    public enum RaidRequirementKind
    {
        Name,
        Trait
    }

    public sealed class RaidRequirement
    {
        public RaidRequirement(RaidRequirementKind kind, string value)
        {
            if (!Enum.IsDefined(typeof(RaidRequirementKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "A Raid requirement value is required.",
                    nameof(value));
            }

            Kind = kind;
            Value = value.Trim();
        }

        public RaidRequirementKind Kind { get; }

        public string Value { get; }
    }

    /// <summary>
    /// A printed energy value. Total is the authoritative printed total when
    /// present. Colors are positive color metadata and are not additive
    /// minimums; a zero-total card may therefore carry color metadata.
    /// </summary>
    public sealed class EnergyRequirement
    {
        private static readonly IReadOnlyDictionary<UAColor, int> NoColors =
            new ReadOnlyDictionary<UAColor, int>(
                new Dictionary<UAColor, int>());

        public static readonly EnergyRequirement None =
            new EnergyRequirement(0, NoColors);

        public EnergyRequirement(
            int total,
            IReadOnlyDictionary<UAColor, int> colors)
        {
            if (total < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(total));
            }

            if (colors == null)
            {
                throw new ArgumentNullException(nameof(colors));
            }

            var copy = new Dictionary<UAColor, int>();
            int colorMetadataTotal = 0;
            foreach (KeyValuePair<UAColor, int> pair in colors)
            {
                if (!Enum.IsDefined(typeof(UAColor), pair.Key))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(colors),
                        $"Undefined energy color: {pair.Key}.");
                }

                if (pair.Value <= 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(colors),
                        "Color metadata counts must be positive.");
                }

                try
                {
                    colorMetadataTotal = checked(
                        colorMetadataTotal + pair.Value);
                }
                catch (OverflowException exception)
                {
                    throw new ArgumentException(
                        "Color metadata exceeds the supported range.",
                        nameof(colors),
                        exception);
                }

                copy[pair.Key] = pair.Value;
            }

            Total = total;
            Colors = new ReadOnlyDictionary<UAColor, int>(copy);
        }

        public int Total { get; }

        public IReadOnlyDictionary<UAColor, int> Colors { get; }
    }

    public static class CardNumber
    {
        private static readonly Regex CatalogRaritySuffix = new Regex(
            @"^((?:UA|EX)[0-9A-Z]+/[A-Z]+-[0-9]+-[0-9]{3})(?:OBC|PcC|SR|SP|UR|PR|C|U|R)$");

        public static string Normalize(string cardId)
        {
            string normalized = string.IsNullOrWhiteSpace(cardId)
                ? string.Empty
                : cardId.Trim().TrimEnd('★');
            Match suffix = CatalogRaritySuffix.Match(normalized);
            return suffix.Success ? suffix.Groups[1].Value : normalized;
        }
    }
}
