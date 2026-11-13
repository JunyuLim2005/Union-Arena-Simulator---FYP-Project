public enum UABattleCardModifierType
{
    ModifyBP,
    GainKeyword,
    LoseKeyword,
    BlockRestriction,
    PreventNextActive
}

public enum UABlockRestrictionType
{
    None,
    CannotBlockAlways,
    CannotBlockIfAttackerBPAboveOrEqual,
    CannotBlockIfAttackerBPBelowOrEqual
}

public class UABattleCardModifier
{
    public UABattleCardModifierType Type;

    public int Value;
    public string Keyword;

    public int MinBP = -1;
    public int MaxBP = -1;
    public UABlockRestrictionType BlockRestrictionType = UABlockRestrictionType.None;

    public UAEffectDuration Duration;
    public string SourceRuleId;
}