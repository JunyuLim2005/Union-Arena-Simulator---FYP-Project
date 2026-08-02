using System;
using System.Collections.Generic;
using FYP.UA.MatchCore;
using Newtonsoft.Json;
using UnityEngine;

namespace FYP.UA.Network.Adapters
{
    public static class EvaRedDeckLoader
    {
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

        private sealed class DeckJsonData
        {
            public List<string> CardIds { get; set; }
        }
    }
}
