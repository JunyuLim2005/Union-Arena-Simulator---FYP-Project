// UATargetRule.cs
using System;

[Serializable]
public class UATargetRule
{
    public string Id;

    public UATargetOwner Owner = UATargetOwner.Self;
    public UATargetZone Zone = UATargetZone.Any;
    public UATargetCardType CardType = UATargetCardType.Any;

    public UATargetSelection Selection = UATargetSelection.PlayerChoice;

    public int Amount = 1;
    public bool Optional = false;

    public string RequiredTrait;
    public string RequiredName;
    public string RequiredKeyword;

    public int? MinBP;
    public int? MaxBP;

    public int? MinEnergyCost;
    public int? MaxEnergyCost;

    public bool MustBeActive = false;
    public bool MustBeRested = false;
    public bool SameLineAsSource = false;
    public bool ExcludeSource = false;
}

public enum UATargetOwner
{
    Any,
    Self,
    Opponent
}

public enum UATargetZone
{
    Any,

    Deck,
    Hand,
    Field,
    FrontLine,
    EnergyLine,
    Outside,
    RemoveArea,
    Life,
    AP,
    UnderCard
}

public enum UATargetCardType
{
    Any,
    Character,
    Event,
    Field,
    AP
}

public enum UATargetSelection
{
    None,
    Self,
    PlayerChoice,
    OpponentChoice,
    TopDeck,
    Random,
    AllMatching
}