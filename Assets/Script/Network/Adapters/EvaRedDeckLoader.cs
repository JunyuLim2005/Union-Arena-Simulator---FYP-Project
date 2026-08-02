using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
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
            string sha256 = ComputeSha256(string.Join("\n", data.CardIds));

            return new EvaRedDeckDefinition(data.CardIds, catalog, sha256);
        }

        private static string ComputeSha256(string canonicalCardIds)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(canonicalCardIds);
            using (SHA256 sha256 = SHA256.Create())
            {
                var result = new StringBuilder(64);
                foreach (byte value in sha256.ComputeHash(bytes))
                {
                    result.Append(value.ToString("x2"));
                }

                return result.ToString();
            }
        }

        private sealed class DeckJsonData
        {
            public List<string> CardIds { get; set; }
        }
    }
}
