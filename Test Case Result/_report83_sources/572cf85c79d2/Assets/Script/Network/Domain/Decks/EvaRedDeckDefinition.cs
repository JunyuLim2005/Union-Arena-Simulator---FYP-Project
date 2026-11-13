using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class EvaRedDeckDefinition
    {
        public EvaRedDeckDefinition(
            IEnumerable<string> cardIds,
            IReadOnlyDictionary<string, CardDefinition> catalog,
            string sha256)
        {
            if (cardIds == null)
            {
                throw new ArgumentNullException(nameof(cardIds));
            }

            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            CardIds = new ReadOnlyCollection<string>(cardIds.ToArray());
            Catalog = new ReadOnlyDictionary<string, CardDefinition>(
                new Dictionary<string, CardDefinition>(catalog));
            Sha256 = sha256 ?? throw new ArgumentNullException(nameof(sha256));
        }

        public IReadOnlyList<string> CardIds { get; }

        public IReadOnlyDictionary<string, CardDefinition> Catalog { get; }

        public string Sha256 { get; }
    }
}
