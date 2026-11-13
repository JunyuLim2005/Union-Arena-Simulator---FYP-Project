using System;
using System.Collections.Generic;
using System.Globalization;
using FYP.UA.MatchCore;
using Newtonsoft.Json;
using UnityEngine;

namespace FYP.UA.Network.Adapters
{
    public static class EvaRedDeckLoader
    {
        private const string OfficialRestrictionSourceUrl =
            "https://www.unionarena-tcg.com/jp/rules/limited.php";

        public static EvaRedDeckDefinition Load(
            TextAsset deckJson,
            UACardDatabase database)
        {
            if (deckJson == null)
            {
                throw new ArgumentNullException(nameof(deckJson));
            }

            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            var data = JsonConvert.DeserializeObject<DeckJsonData>(
                deckJson.text);
            if (data?.CardIds == null)
            {
                throw new FormatException("Deck JSON does not contain CardIds.");
            }

            IReadOnlyDictionary<string, CardDefinition> catalog =
                UACardCatalogAdapter.Adapt(database, data.CardIds);
            return EvaRedDeckCanonicalizer.Create(data.CardIds, catalog);
        }

        public static CardUsageRestrictionPolicy LoadRestrictions(
            TextAsset json)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            try
            {
                var snapshot = JsonConvert.DeserializeObject<
                    RestrictionSnapshotData>(json.text);
                ValidateSnapshot(snapshot);

                var limits = new Dictionary<string, int>(
                    StringComparer.Ordinal);
                foreach (RestrictionEntryData entry in snapshot.Entries)
                {
                    if (entry == null)
                    {
                        throw new FormatException(
                            "Restriction snapshot entry is invalid.");
                    }

                    string cardNumber = CardNumber.Normalize(
                        entry.CardNumber);
                    if (string.IsNullOrWhiteSpace(cardNumber) ||
                        string.IsNullOrWhiteSpace(entry.CardName) ||
                        !entry.MaxCopies.HasValue ||
                        entry.MaxCopies.Value < 0 ||
                        entry.MaxCopies.Value > 4 ||
                        limits.ContainsKey(cardNumber) ||
                        !IsIsoDateOrNull(entry.EffectiveFrom))
                    {
                        throw new FormatException(
                            "Restriction snapshot entry is invalid.");
                    }
                    limits.Add(cardNumber, entry.MaxCopies.Value);
                }

                return new CardUsageRestrictionPolicy(limits);
            }
            catch (JsonException exception)
            {
                throw new FormatException(
                    "Restriction snapshot JSON is invalid.", exception);
            }
        }

        public static bool TryLoad(IReadOnlyList<string> cardIds,
            UACardDatabase database, CardUsageRestrictionPolicy restrictions,
            out EvaRedDeckDefinition deck, out DeckValidationResult validation)
        {
            IReadOnlyDictionary<string, CardDefinition> catalog =
                UACardCatalogAdapter.Adapt(database, cardIds);
            validation = DeckValidator.Validate(cardIds, catalog, restrictions);
            deck = validation.IsValid
                ? EvaRedDeckCanonicalizer.Create(cardIds, catalog)
                : null;
            return validation.IsValid;
        }

        private static void ValidateSnapshot(RestrictionSnapshotData snapshot)
        {
            if (snapshot == null ||
                string.IsNullOrWhiteSpace(snapshot.RulesetId) ||
                snapshot.Entries == null || !IsOfficialSourceUrl(
                    snapshot.SourceUrl) || !IsIsoDate(snapshot.VerifiedAt))
            {
                throw new FormatException(
                    "Restriction snapshot metadata is invalid.");
            }
        }

        private static bool IsOfficialSourceUrl(string value)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out Uri url) &&
                url.Scheme == Uri.UriSchemeHttps &&
                string.Equals(url.AbsoluteUri, OfficialRestrictionSourceUrl,
                    StringComparison.Ordinal);
        }

        private static bool IsIsoDateOrNull(string value)
        {
            return value == null || IsIsoDate(value);
        }

        private static bool IsIsoDate(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                DateTime.TryParseExact(value, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out _);
        }

        private sealed class DeckJsonData
        {
            public List<string> CardIds { get; set; }
        }

        private sealed class RestrictionSnapshotData
        {
            public string RulesetId { get; set; }

            public string SourceUrl { get; set; }

            public string VerifiedAt { get; set; }

            public List<RestrictionEntryData> Entries { get; set; }
        }

        private sealed class RestrictionEntryData
        {
            public string CardNumber { get; set; }

            public string CardName { get; set; }

            public int? MaxCopies { get; set; }

            public string EffectiveFrom { get; set; }
        }
    }
}
