// UAEffectRule.cs
using System;
using System.Collections.Generic;

[Serializable]
public class UACardEffectRuleSet
{
    public string CardId;
    public List<UAEffectRule> Rules = new();
}

[Serializable]
public class UAEffectRule
{
    public string RuleId;
    public string SourceCardId;
    public string DisplayText;

    public UAEffectTrigger Trigger = UAEffectTrigger.None;
    public UAEffectTiming Timing = UAEffectTiming.Auto;

    public bool Optional = false;
    public bool OncePerTurn = false;
    public int Priority = 0;

    public List<UAEffectCondition> Conditions = new();
    public List<UAEffectCost> Costs = new();
    public List<UATargetRule> Targets = new();
    public List<UAEffectAction> Actions = new();

    // 🔥 新增：用于支持多选项效果的子规则列表
    public List<UAEffectRule> ChoiceOptions = new();
}

public enum UAEffectTrigger
{
    None,

    OnPlay,
    OnAttack,
    OnBlock,
    OnRetire,
    OnRaid,

    ActivateMain,

    DuringOwnTurn,
    DuringOpponentTurn,

    LifeTrigger
}

public enum UAEffectTiming
{
    Auto,
    Activated,
    Continuous,
    Trigger
}

[Serializable]
public class UAEffectCondition
{
    public UAEffectConditionType Type = UAEffectConditionType.None;

    public UATargetOwner Owner = UATargetOwner.Self;
    public UATargetZone Zone = UATargetZone.Any;

    public string RequiredTrait;
    public string RequiredName;
    public string RequiredKeyword;

    public int Amount = 1;
    public int? MinAmount;
    public int? MaxAmount;

    public int? MinBP;
    public int? MaxBP;

    public bool InSameLine = false;
    public bool IsActive = false;
    public bool IsRested = false;
}

public enum UAEffectConditionType
{
    None,

    IsOwnTurn,
    IsOpponentTurn,
    IsInZone,
    IsInFrontLine,
    IsInEnergyLine,

    HasCharacter,
    HasCharacterWithTrait,
    HasCharacterWithName,
    HasKeyword,

    SameLineHasCharacter,
    SameLineHasCharacterWithName,
    SameLineHasCharacterWithTrait,

    TargetExists,
    SourceIsActive,
    SourceIsRested,

    CardsUnderSourceAtLeast,
    OutsideHasCard,
    HandCountAtMost,
    HandCountAtLeast
}

[Serializable]
public class UAEffectCost
{
    public UAEffectCostType Type = UAEffectCostType.None;

    public bool Optional = false;
    public int Amount = 1;

    public UATargetOwner Owner = UATargetOwner.Self;
    public UATargetZone Zone = UATargetZone.Any;

    public string RequiredTrait;
    public string RequiredName;
    public string TargetRef;
}

public enum UAEffectCostType
{
    None,

    RestSelf,
    PayAP,
    DiscardHand,
    RetireOwnCharacter,
    SendOwnCardToOutside,
    ReturnOwnCharacterToHand,
    RemoveOwnOutsideCard
}