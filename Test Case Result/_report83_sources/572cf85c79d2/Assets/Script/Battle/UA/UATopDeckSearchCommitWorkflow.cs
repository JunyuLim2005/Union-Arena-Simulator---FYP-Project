using System;
using System.Collections.Generic;

public sealed class UATopDeckSearchHandObjectCreation
{
    private UATopDeckSearchHandObjectCreation(
        bool success,
        object createdObject,
        string error)
    {
        Success = success;
        CreatedObject = createdObject;
        Error = error;
    }

    public bool Success { get; }
    public object CreatedObject { get; }
    public string Error { get; }

    public static UATopDeckSearchHandObjectCreation Succeeded(
        object createdObject)
    {
        return new UATopDeckSearchHandObjectCreation(
            true,
            createdObject,
            null);
    }

    public static UATopDeckSearchHandObjectCreation Failed(
        string error,
        object createdObject = null)
    {
        return new UATopDeckSearchHandObjectCreation(
            false,
            createdObject,
            error);
    }
}

public sealed class UATopDeckSearchCommitWorkflow
{
    private readonly List<string> deck;
    private readonly UATopDeckTransaction transaction;
    private readonly Func<string, UACardTemplate> resolveCard;
    private readonly Func<string> validateHandDependencies;
    private readonly Func<UACardTemplate, UATopDeckSearchHandObjectCreation>
        createHandObject;
    private readonly Action<object> destroyHandObject;

    public UATopDeckSearchCommitWorkflow(
        List<string> deck,
        UATopDeckTransaction transaction,
        Func<string, UACardTemplate> resolveCard,
        Func<string> validateHandDependencies,
        Func<UACardTemplate, UATopDeckSearchHandObjectCreation>
            createHandObject,
        Action<object> destroyHandObject)
    {
        this.deck = deck ?? throw new ArgumentNullException(nameof(deck));
        this.transaction = transaction ??
            throw new ArgumentNullException(nameof(transaction));
        this.resolveCard = resolveCard ??
            throw new ArgumentNullException(nameof(resolveCard));
        this.validateHandDependencies = validateHandDependencies ??
            throw new ArgumentNullException(nameof(validateHandDependencies));
        this.createHandObject = createHandObject ??
            throw new ArgumentNullException(nameof(createHandObject));
        this.destroyHandObject = destroyHandObject ??
            throw new ArgumentNullException(nameof(destroyHandObject));
    }

    public bool TryCommit(
        UATopDeckSearchCommitRequest request,
        out string error)
    {
        error = null;

        if (request == null || request.Session == null)
        {
            error = "Search commit request or session is null.";
            return false;
        }

        if (request.HandCards.Count > request.MaxHandCount)
        {
            error = "Selected hand cards exceed the allowed maximum.";
            return false;
        }

        List<UACardTemplate> handCardData = new(request.HandCards.Count);

        try
        {
            foreach (UATopDeckCardRef cardRef in request.HandCards)
            {
                if (cardRef == null)
                {
                    error = "A selected hand card reference is null.";
                    return false;
                }

                UACardTemplate data = resolveCard(cardRef.CardId);
                if (!UACardSearchFilter.Matches(
                        data,
                        request.RequiredCardType,
                        request.NameContainsAny))
                {
                    error =
                        $"Card does not match the search filter: {cardRef.CardId}";
                    return false;
                }

                handCardData.Add(data);
            }

            if (handCardData.Count > 0)
            {
                string dependencyError = validateHandDependencies();
                if (!string.IsNullOrEmpty(dependencyError))
                {
                    error = dependencyError;
                    return false;
                }
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }

        List<string> deckSnapshot = new(deck);
        UATopDeckCommitPlan plan = new(
            request.HandCards,
            Array.Empty<UATopDeckCardRef>(),
            Array.Empty<UATopDeckCardRef>(),
            request.OrderedBottomCards);

        if (!transaction.TryCommit(
                request.Session,
                plan,
                out _,
                out error))
        {
            return false;
        }

        List<object> createdObjects = new(handCardData.Count);

        try
        {
            foreach (UACardTemplate data in handCardData)
            {
                UATopDeckSearchHandObjectCreation creation =
                    createHandObject(data);

                if (creation?.CreatedObject != null)
                    createdObjects.Add(creation.CreatedObject);

                if (creation == null || !creation.Success)
                {
                    error = creation?.Error ??
                        "Failed to create a card object in the player hand.";
                    RollBack(deckSnapshot, createdObjects);
                    return false;
                }
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
            RollBack(deckSnapshot, createdObjects);
            return false;
        }

        return true;
    }

    private void RollBack(
        IReadOnlyList<string> deckSnapshot,
        IReadOnlyList<object> createdObjects)
    {
        for (int index = createdObjects.Count - 1; index >= 0; index--)
        {
            try
            {
                destroyHandObject(createdObjects[index]);
            }
            catch
            {
                // Preserve the original commit failure while cleaning up best-effort.
            }
        }

        deck.Clear();
        deck.AddRange(deckSnapshot);
    }
}
