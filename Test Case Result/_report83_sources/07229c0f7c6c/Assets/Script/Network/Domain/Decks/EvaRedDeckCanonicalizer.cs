using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FYP.UA.MatchCore
{
    public static class EvaRedDeckCanonicalizer
    {
        public static EvaRedDeckDefinition Create(
            IEnumerable<string> cardIds,
            IReadOnlyDictionary<string, CardDefinition> catalog)
        {
            if (cardIds == null)
            {
                throw new ArgumentNullException(nameof(cardIds));
            }

            string[] orderedCardIds = cardIds.ToArray();
            string canonical = string.Join("\n", orderedCardIds);

            return new EvaRedDeckDefinition(
                orderedCardIds,
                catalog,
                ComputeSha256(canonical));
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
    }
}
