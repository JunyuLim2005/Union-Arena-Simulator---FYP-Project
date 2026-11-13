using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using UnityEngine;

public class UADeckManager : BaseDeckManager
{
    protected override string GameType => "UA";
    public override int MaxDeckSize => 50;
    public override int MaxCopiesPerCard => 4;

    public string GetLockedSeries()
    {
        if (deckList.Count == 0) return null;

        foreach (string id in deckList)
        {
            UACardTemplate data = UACardDatabase.Instance.GetCardData(id);
            if (data != null && !string.IsNullOrEmpty(data.Series))
                return data.Series;
        }
        return null;
    }

    public override bool TryAddCard(string cardId) => TryAddCard(cardId, out _);

    public bool TryAddCard(string cardId, out string error)
    {
        error = string.Empty;
        if (UACardDatabase.Instance == null)
        {
            error = "The card database is unavailable. Reload Deck Builder and try again.";
            return false;
        }
        UACardTemplate newCard = string.IsNullOrWhiteSpace(cardId)
            ? null : UACardDatabase.Instance.GetCardData(cardId);
        if (newCard == null)
        {
            error = "This card is not available in the card database.";
            return false;
        }
        if (deckList.Count >= MaxDeckSize)
        {
            error = $"Your deck already contains {MaxDeckSize} cards. Remove a card before adding another.";
            return false;
        }

        string identity = GetCardIdentity(cardId);
        int currentCount = deckList.Count(id => GetCardIdentity(id) == identity);
        if (currentCount >= MaxCopiesPerCard)
        {
            error = $"You can include at most {MaxCopiesPerCard} copies of this card, including parallel printings.";
            return false;
        }

        // 系列锁定检查
        string lockedSeries = GetLockedSeries();

        if (lockedSeries != null && newCard.Series != lockedSeries)
        {
            error = "This deck uses a different series. Cards from different series cannot be mixed.";
            return false;
        }

        deckList.Add(cardId);
        return true;
    }

    protected override string GetCardIdentity(string cardId)
    {
        UACardTemplate cardData = UACardDatabase.Instance.GetCardData(cardId);
        string identity = cardData != null ? cardData.GetBaseCardId() : cardId;
        return identity;
    }

    public bool TryCreateDefinition(CardUsageRestrictionPolicy policy,
        out EvaRedDeckDefinition deck, out string error)
    {
        deck = null;
        error = string.Empty;
        if (policy == null)
        {
            error = "Official card restrictions are unavailable.";
            return false;
        }

        if (UACardDatabase.Instance == null)
        {
            error = "Deck cannot be validated because the card database is unavailable.";
            return false;
        }

        if (EvaRedDeckLoader.TryLoad(deckList, UACardDatabase.Instance, policy,
            out deck, out DeckValidationResult validation))
            return true;

        DeckRestrictionViolation violation = validation.RestrictionViolations
            .FirstOrDefault();
        if (violation != null)
        {
            error = "Deck violates the official card restriction list: card number " +
                violation.CardNumber + " has " + violation.ActualCopies +
                " copies; cap is " + violation.MaxCopies + ".";
            return false;
        }

        error = "Deck is invalid:\n" + string.Join("\n", validation.Errors.Select(DescribeValidationError));
        return false;
    }

    private string DescribeValidationError(DeckValidationError error) => error switch
    {
        DeckValidationError.NotFiftyCards => $"Use exactly 50 cards (currently {deckList.Count}).",
        DeckValidationError.UnknownCard => "Some cards are not available in the card database.",
        DeckValidationError.TooManyCopies => "Use at most 4 copies of a card, including parallel printings.",
        DeckValidationError.WrongWorkCode => "Use cards from one series only.",
        DeckValidationError.TooManySpecialTriggers => "Use at most 4 Special triggers.",
        DeckValidationError.TooManyColorTriggers => "Use at most 4 Color triggers.",
        DeckValidationError.TooManyFinalTriggers => "Use at most 4 Final triggers.",
        DeckValidationError.RestrictedCardLimitExceeded => "Follow the official card restriction limits.",
        _ => "Review the deck's card list and try again."
    };

    public override bool SaveDeck(string deckName, out string errorMessage)
    {
        if (!ValidateDeck(out errorMessage))
            return false;
        return base.SaveDeck(deckName, out errorMessage);
    }

    public bool SaveEditedDeck(string originalName, string deckName, string coverCardId,
        out string errorMessage)
    {
        if (!ValidateDeck(out errorMessage))
            return false;
        var data = new DeckSaveData(deckName, GameType, deckList)
        {
            CoverCardId = deckList.Contains(coverCardId) ? coverCardId : deckList.FirstOrDefault()
        };
        return UADeckFileStore.TrySaveEditedDeck(originalName, deckName, data, out errorMessage);
    }

    public override bool ValidateDeck(out string errorMessage)
    {
        try
        {
            CardUsageRestrictionPolicy policy = EvaRedDeckLoader.LoadRestrictions(
                Resources.Load<TextAsset>("UA-Rules/card_usage_restrictions_jp"));
            return TryCreateDefinition(policy, out _, out errorMessage);
        }
        catch (System.Exception exception)
        {
            errorMessage = "Deck cannot be validated because official restrictions are unavailable: " +
                exception.Message;
            return false;
        }
    }
}
