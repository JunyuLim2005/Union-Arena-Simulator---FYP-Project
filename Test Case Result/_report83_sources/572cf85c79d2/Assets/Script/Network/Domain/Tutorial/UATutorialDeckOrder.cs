using System;
using System.Collections.Generic;

namespace FYP.UA.MatchCore
{
    public static class UATutorialDeckOrder
    {
        public const string Eva069 = "UA44BT/EVA-1-069C";
        public const string Eva071 = "UA44BT/EVA-1-071R";
        public const string Eva074 = "UA44BT/EVA-1-074U";
        public const string Eva075 = "UA44BT/EVA-1-075R";
        public const string Eva080 = "UA44BT/EVA-1-080SR★";
        public const string Eva084 = "UA44BT/EVA-1-084C";
        public const string Eva085 = "UA44BT/EVA-1-085R";
        public const string Eva094 = "UA44BT/EVA-1-094C";
        public const string Eva100 = "UA44BT/EVA-1-100U";
        public const string Eva105 = "UA44ST/EVA-1-105SR";
        public const string Eva070Promo = "UAPR/EVA-1-070U";

        private static readonly string[] PlayerZeroPrefix =
        {
            Eva069, Eva069, Eva071, Eva074, Eva080, Eva094, Eva100,
            Eva084, Eva075, Eva071, Eva080, Eva094, Eva105, Eva070Promo,
            Eva085, Eva074
        };

        private static readonly string[] PlayerOnePrefix =
        {
            Eva074, Eva069, Eva071, Eva080, Eva094, Eva100, Eva105,
            Eva069, Eva075, Eva071, Eva080, Eva094, Eva105, Eva070Promo,
            Eva084, Eva085
        };

        public static EvaRedDeckDefinition CreatePlayerZero(EvaRedDeckDefinition source)
        {
            return Arrange(source, PlayerZeroPrefix);
        }

        public static EvaRedDeckDefinition CreatePlayerOne(EvaRedDeckDefinition source)
        {
            return Arrange(source, PlayerOnePrefix);
        }

        private static EvaRedDeckDefinition Arrange(
            EvaRedDeckDefinition source,
            IEnumerable<string> fixedPrefix)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var remaining = new List<string>(source.CardIds);
            var ordered = new List<string>(source.CardIds.Count);
            foreach (string cardId in fixedPrefix)
            {
                int index = remaining.FindIndex(candidate =>
                    string.Equals(candidate, cardId, StringComparison.Ordinal));
                if (index < 0)
                {
                    throw new ArgumentException(
                        $"Tutorial card '{cardId}' is missing from the deck.",
                        nameof(source));
                }

                ordered.Add(remaining[index]);
                remaining.RemoveAt(index);
            }

            ordered.AddRange(remaining);
            if (ordered.Count != 50)
            {
                throw new ArgumentException(
                    "Tutorial requires a 50-card deck.", nameof(source));
            }

            return EvaRedDeckCanonicalizer.Create(ordered, source.Catalog);
        }
    }
}
