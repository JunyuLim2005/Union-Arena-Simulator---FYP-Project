using System;
using System.Collections.Generic;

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
    public string CardType;
    public List<string> NameContainsAny = new();
    public string ZoneFrom;
    public string ZoneTo;

    public int MinBP = -1;
    public int MaxBP = -1;
    public UABlockRestrictionType BlockRestrictionType = UABlockRestrictionType.None;

    public UASummonCondition SummonCondition;

    public UAEffectDuration Duration = UAEffectDuration.Instant;
    public bool Optional = false;
}

[Serializable]
public class UASummonCondition
{
    public string Zone;
    public string Color;
    public int MaxEnergyReq = -1;
    public string BaseCardName;
    public string SpawnPosition = "Rested";
}

public enum UAEffectActionType
{
    None,

    DrawCard,
    SendToOutside,

    MoveCard,
    ReturnToHand,
    RemoveFromGame,
    Retire,

    PlayCard,
    PlayCardRested,
    DiscardAndSpecialSummon,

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
    BlockRestriction,

    DealDamage,

    AttachFaceDownUnderTarget,
    RevealCard,
    ShuffleDeck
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
