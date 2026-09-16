using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace FYP.UA.MatchCore
{
    public sealed class CardUsageRestrictionPolicy
    {
        private readonly IReadOnlyDictionary<string, int> limits;

        public CardUsageRestrictionPolicy(
            IReadOnlyDictionary<string, int> maxCopiesByCardNumber)
        {
            if (maxCopiesByCardNumber == null)
            {
                throw new ArgumentNullException(nameof(maxCopiesByCardNumber));
            }

            var normalized = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> item in maxCopiesByCardNumber)
            {
                string cardNumber = CardNumber.Normalize(item.Key);
                if (string.IsNullOrWhiteSpace(cardNumber) || item.Value < 0 ||
                    item.Value > 4 || normalized.ContainsKey(cardNumber))
                {
                    throw new ArgumentException("Invalid restriction policy.");
                }

                normalized.Add(cardNumber, item.Value);
            }

            limits = new ReadOnlyDictionary<string, int>(normalized);
        }

        public int GetMaxCopies(string cardId)
        {
            return limits.TryGetValue(CardNumber.Normalize(cardId), out int limit)
                ? limit
                : 4;
        }
    }

    public sealed class DeckRestrictionViolation
    {
        public DeckRestrictionViolation(
            string cardNumber, int actualCopies, int maxCopies)
        {
            CardNumber = cardNumber;
            ActualCopies = actualCopies;
            MaxCopies = maxCopies;
        }

        public string CardNumber { get; }

        public int ActualCopies { get; }

        public int MaxCopies { get; }
    }
}
