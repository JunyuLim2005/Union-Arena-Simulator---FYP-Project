using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

public sealed class UATopDeckCardRef
{
    internal UATopDeckCardRef(Guid sessionId, int token, string cardId)
    {
        SessionId = sessionId;
        Token = token;
        CardId = cardId;
    }

    public Guid SessionId { get; }
    public int Token { get; }
    public string CardId { get; }
}

public sealed class UATopDeckLookSession
{
    internal UATopDeckLookSession(
        Guid id,
        List<UATopDeckCardRef> cards,
        List<string> originalTopCardIds)
    {
        Id = id;
        Cards = new ReadOnlyCollection<UATopDeckCardRef>(cards);
        OriginalTopCardIds = new ReadOnlyCollection<string>(originalTopCardIds);
    }

    public Guid Id { get; }
    public IReadOnlyList<UATopDeckCardRef> Cards { get; }
    internal IReadOnlyList<string> OriginalTopCardIds { get; }
}

public sealed class UATopDeckCommitResult
{
    internal UATopDeckCommitResult(
        List<string> outsideCardIds,
        List<string> orderedTopCardIds)
    {
        OutsideCardIds = new ReadOnlyCollection<string>(outsideCardIds);
        OrderedTopCardIds = new ReadOnlyCollection<string>(orderedTopCardIds);
    }

    public IReadOnlyList<string> OutsideCardIds { get; }
    public IReadOnlyList<string> OrderedTopCardIds { get; }
}

public sealed class UATopDeckTransaction
{
    private readonly List<string> deck;
    private UATopDeckLookSession activeSession;

    public UATopDeckTransaction(List<string> deck)
    {
        this.deck = deck ?? throw new ArgumentNullException(nameof(deck));
    }

    public bool HasActiveSession => activeSession != null;

    public UATopDeckLookSession Begin(int amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));

        if (activeSession != null)
            throw new InvalidOperationException("A top-deck transaction is already active.");

        int count = Math.Min(amount, deck.Count);
        Guid sessionId = Guid.NewGuid();
        List<string> originalTopCardIds = deck.Take(count).ToList();
        List<UATopDeckCardRef> cards = new(count);

        for (int index = 0; index < originalTopCardIds.Count; index++)
        {
            cards.Add(new UATopDeckCardRef(
                sessionId,
                index,
                originalTopCardIds[index]));
        }

        activeSession = new UATopDeckLookSession(
            sessionId,
            cards,
            originalTopCardIds);

        return activeSession;
    }

    public bool TryCommit(
        UATopDeckLookSession session,
        IReadOnlyList<UATopDeckCardRef> outsideCards,
        IReadOnlyList<UATopDeckCardRef> orderedTopCards,
        out UATopDeckCommitResult result,
        out string error)
    {
        result = null;
        error = null;

        if (!ReferenceEquals(activeSession, session))
        {
            error = "The supplied top-deck session is not active.";
            return false;
        }

        outsideCards ??= Array.Empty<UATopDeckCardRef>();
        orderedTopCards ??= Array.Empty<UATopDeckCardRef>();

        if (!TopOfDeckMatchesSnapshot(session))
        {
            error = "The top of the deck changed while the selection was open.";
            return false;
        }

        HashSet<int> usedTokens = new();

        if (!ValidateCardRefs(session, outsideCards, usedTokens, out error))
            return false;

        if (!ValidateCardRefs(session, orderedTopCards, usedTokens, out error))
            return false;

        if (usedTokens.Count != session.Cards.Count)
        {
            error = "The submitted cards do not form a complete partition of the viewed cards.";
            return false;
        }

        List<string> outsideCardIds = outsideCards.Select(card => card.CardId).ToList();
        List<string> orderedTopCardIds = orderedTopCards.Select(card => card.CardId).ToList();

        deck.RemoveRange(0, session.Cards.Count);
        deck.InsertRange(0, orderedTopCardIds);

        activeSession = null;
        result = new UATopDeckCommitResult(outsideCardIds, orderedTopCardIds);
        return true;
    }

    public bool Cancel(UATopDeckLookSession session)
    {
        if (!ReferenceEquals(activeSession, session))
            return false;

        activeSession = null;
        return true;
    }

    private bool TopOfDeckMatchesSnapshot(UATopDeckLookSession session)
    {
        if (deck.Count < session.OriginalTopCardIds.Count)
            return false;

        for (int index = 0; index < session.OriginalTopCardIds.Count; index++)
        {
            if (!string.Equals(
                    deck[index],
                    session.OriginalTopCardIds[index],
                    StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidateCardRefs(
        UATopDeckLookSession session,
        IReadOnlyList<UATopDeckCardRef> cards,
        HashSet<int> usedTokens,
        out string error)
    {
        foreach (UATopDeckCardRef card in cards)
        {
            if (card == null ||
                card.SessionId != session.Id ||
                card.Token < 0 ||
                card.Token >= session.Cards.Count ||
                !ReferenceEquals(session.Cards[card.Token], card))
            {
                error = "The submission contains a card that does not belong to this session.";
                return false;
            }

            if (!usedTokens.Add(card.Token))
            {
                error = "The submission contains a duplicate card token.";
                return false;
            }
        }

        error = null;
        return true;
    }
}
