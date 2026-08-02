using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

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
        DoubleBlock,
        Impact,
        NullifyImpact,
        OncePerTurn,
        Raid
    }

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

            Total = total;
            Colors = new ReadOnlyDictionary<UAColor, int>(
                new Dictionary<UAColor, int>(colors));
        }

        public int Total { get; }

        public IReadOnlyDictionary<UAColor, int> Colors { get; }
    }

    public static class CardNumber
    {
        public static string Normalize(string cardId)
        {
            return string.IsNullOrWhiteSpace(cardId)
                ? string.Empty
                : cardId.Trim().TrimEnd('★');
        }
    }
}
