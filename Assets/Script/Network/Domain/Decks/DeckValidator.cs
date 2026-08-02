using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum DeckValidationError
    {
        NotFiftyCards,
        UnknownCard,
        TooManyCopies,
        WrongWorkCode,
        TooManySpecialTriggers,
        TooManyColorTriggers,
        TooManyFinalTriggers
    }

    public sealed class DeckValidationResult
    {
        public DeckValidationResult(IEnumerable<DeckValidationError> errors)
        {
            Errors = new ReadOnlyCollection<DeckValidationError>(
                errors.ToArray());
        }

        public IReadOnlyList<DeckValidationError> Errors { get; }

        public bool IsValid => Errors.Count == 0;
    }

    public static class DeckValidator
    {
        private const int DeckSize = 50;
        private const int CopyCap = 4;
        private const string EvaWorkCode = "EVA";

        public static DeckValidationResult Validate(
            IReadOnlyList<string> ids,
            IReadOnlyDictionary<string, CardDefinition> catalog)
        {
            if (ids == null)
            {
                throw new ArgumentNullException(nameof(ids));
            }

            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            var errors = new HashSet<DeckValidationError>();

            if (ids.Count != DeckSize)
            {
                errors.Add(DeckValidationError.NotFiftyCards);
            }

            if (ids.Any(id => !TryGetDefinition(id, catalog, out _)))
            {
                errors.Add(DeckValidationError.UnknownCard);
            }

            if (ids.GroupBy(CardNumber.Normalize)
                .Any(group => group.Count() > CopyCap))
            {
                errors.Add(DeckValidationError.TooManyCopies);
            }

            if (ids.Any(id => GetWorkCode(id) != EvaWorkCode))
            {
                errors.Add(DeckValidationError.WrongWorkCode);
            }

            AddTriggerCapError(
                ids,
                catalog,
                TriggerKind.Special,
                DeckValidationError.TooManySpecialTriggers,
                errors);
            AddTriggerCapError(
                ids,
                catalog,
                TriggerKind.Color,
                DeckValidationError.TooManyColorTriggers,
                errors);
            AddTriggerCapError(
                ids,
                catalog,
                TriggerKind.Final,
                DeckValidationError.TooManyFinalTriggers,
                errors);
            return new DeckValidationResult(errors.OrderBy(error => error));
        }

        private static void AddTriggerCapError(
            IEnumerable<string> ids,
            IReadOnlyDictionary<string, CardDefinition> catalog,
            TriggerKind trigger,
            DeckValidationError error,
            ISet<DeckValidationError> errors)
        {
            int count = ids.Count(id =>
                TryGetDefinition(id, catalog, out CardDefinition definition) &&
                definition.Trigger == trigger);

            if (count > CopyCap)
            {
                errors.Add(error);
            }
        }

        private static bool TryGetDefinition(
            string id,
            IReadOnlyDictionary<string, CardDefinition> catalog,
            out CardDefinition definition)
        {
            return catalog.TryGetValue(id ?? string.Empty, out definition) ||
                catalog.TryGetValue(CardNumber.Normalize(id), out definition);
        }

        private static string GetWorkCode(string cardId)
        {
            if (string.IsNullOrWhiteSpace(cardId))
            {
                return string.Empty;
            }

            int slash = cardId.IndexOf('/');
            int dash = cardId.IndexOf('-', slash + 1);
            return slash >= 0 && dash > slash + 1
                ? cardId.Substring(slash + 1, dash - slash - 1)
                : string.Empty;
        }
    }
}
