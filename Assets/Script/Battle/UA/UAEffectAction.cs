// UAEffectAction.cs
using System;

[Serializable]
public class UAEffectAction
{
    public UAEffectActionType Type = UAEffectActionType.None;

    public string TargetRef;
    public UATargetOwner Owner = UATargetOwner.Self;

    public int Amount = 1;
    public int Value = 0;

    public string Keyword;
    public string Trait;
    public string CardName;
    public string ZoneFrom;
    public string ZoneTo;

    public UAEffectDuration Duration = UAEffectDuration.Instant;
    public bool Optional = false;
}

public enum UAEffectActionType
{
    None,

    DrawCard,

    MoveCard,
    ReturnToHand,
    SendToOutside,
    RemoveFromGame,
    Retire,
    PlayCard,
    PlayCardRested,

    Rest,
    Active,
    PreventNextActive,

    AddToHand,
    LookTopDeck,
    SearchFromTopDeck,
    PutBottomDeck,

    ModifyBP,
    GainKeyword,
    LoseKeyword,

    DealDamage,

    AttachFaceDownUnderTarget,
    RevealCard,
    ShuffleDeck,
    DiscardAndSpecialSummon
}

public enum UAEffectDuration
{
    Instant,
    UntilEndOfTurn,
    UntilEndOfBattle,
    UntilNextOwnTurn,
    UntilNextOpponentTurn,
    NextActiveTiming,
    Permanent
}