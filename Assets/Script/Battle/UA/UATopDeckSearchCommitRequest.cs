using System;
using System.Collections.Generic;

public sealed class UATopDeckSearchCommitRequest
{
    public UATopDeckSearchCommitRequest(
        UATopDeckLookSession session,
        IReadOnlyList<UATopDeckCardRef> handCards,
        IReadOnlyList<UATopDeckCardRef> orderedBottomCards,
        int maxHandCount,
        string requiredCardType,
        IReadOnlyList<string> nameContainsAny)
    {
        Session = session;
        HandCards = handCards ?? Array.Empty<UATopDeckCardRef>();
        OrderedBottomCards =
            orderedBottomCards ?? Array.Empty<UATopDeckCardRef>();
        MaxHandCount = Math.Max(0, maxHandCount);
        RequiredCardType = requiredCardType;
        NameContainsAny = nameContainsAny ?? Array.Empty<string>();
    }

    public UATopDeckLookSession Session { get; }
    public IReadOnlyList<UATopDeckCardRef> HandCards { get; }
    public IReadOnlyList<UATopDeckCardRef> OrderedBottomCards { get; }
    public int MaxHandCount { get; }
    public string RequiredCardType { get; }
    public IReadOnlyList<string> NameContainsAny { get; }
}
