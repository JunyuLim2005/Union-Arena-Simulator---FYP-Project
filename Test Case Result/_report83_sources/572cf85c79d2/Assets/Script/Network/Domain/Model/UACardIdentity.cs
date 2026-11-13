using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace FYP.UA.MatchCore
{
    public static class UACardIdentity
    {
        private static readonly Regex RaritySuffix = new Regex(
            @"^(?<number>\d+)(?<rarity>[A-Za-z]+)$",
            RegexOptions.CultureInvariant);

        public static string CanonicalKey(string fullCardId)
        {
            if (string.IsNullOrWhiteSpace(fullCardId) ||
                !string.Equals(fullCardId, fullCardId.Trim(),
                    StringComparison.Ordinal))
            {
                throw new FormatException(
                    "CardId must be non-empty without outer whitespace.");
            }

            if (fullCardId.Count(character => character == '/') != 1)
            {
                throw new FormatException(
                    "CardId must contain exactly one '/'.");
            }

            int separatorIndex = fullCardId.IndexOf('/');
            string source = fullCardId.Substring(0, separatorIndex);
            string printedId = fullCardId.Substring(separatorIndex + 1);
            if (source.Length == 0 || printedId.Length == 0 ||
                fullCardId.Any(char.IsWhiteSpace))
            {
                throw new FormatException(
                    "CardId source and printed id must be non-empty without whitespace.");
            }

            printedId = printedId.TrimEnd('★');
            if (printedId.Length == 0)
            {
                throw new FormatException(
                    "CardId printed id cannot contain only stars.");
            }

            int finalDash = printedId.LastIndexOf('-');
            if (finalDash < 0)
            {
                return printedId;
            }

            if (finalDash == 0 || finalDash == printedId.Length - 1)
            {
                throw new FormatException(
                    "CardId printed id must contain a final segment.");
            }

            string suffix = printedId.Substring(finalDash + 1);
            Match match = RaritySuffix.Match(suffix);
            return match.Success
                ? printedId.Substring(0, finalDash + 1) +
                  match.Groups["number"].Value
                : printedId;
        }
    }
}
