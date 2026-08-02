using System;
using System.Collections.Generic;

public static class UACardSearchFilter
{
    public static bool Matches(
        UACardTemplate card,
        string requiredCardType,
        IReadOnlyList<string> nameContainsAny)
    {
        if (card == null)
            return false;

        if (!MatchesCardType(card.CardType, requiredCardType))
            return false;

        if (nameContainsAny == null || nameContainsAny.Count == 0)
            return true;

        if (string.IsNullOrEmpty(card.Name))
            return false;

        foreach (string fragment in nameContainsAny)
        {
            if (!string.IsNullOrEmpty(fragment) &&
                card.Name.IndexOf(fragment, StringComparison.Ordinal) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesCardType(
        string actualCardType,
        string requiredCardType)
    {
        if (string.IsNullOrWhiteSpace(requiredCardType))
            return true;

        if (IsCharacterType(requiredCardType))
            return IsCharacterType(actualCardType);

        return string.Equals(
            actualCardType?.Trim(),
            requiredCardType.Trim(),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCharacterType(string cardType)
    {
        string normalized = cardType?.Trim();
        return string.Equals(
                   normalized,
                   "Character",
                   StringComparison.OrdinalIgnoreCase) ||
               string.Equals(
                   normalized,
                   "キャラクター",
                   StringComparison.Ordinal);
    }
}
