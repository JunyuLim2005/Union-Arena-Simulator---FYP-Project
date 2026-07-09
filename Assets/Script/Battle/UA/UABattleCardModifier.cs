using UnityEngine;


public enum UABattleCardModifierType
{
    ModifyBP,
    GainKeyword,
    LoseKeyword,
    BlockRestriction
}

public class UABattleCardModifier
{
    public UABattleCardModifierType Type;
    public int Value;
    public string Keyword;
    public UAEffectDuration Duration;
    public string SourceRuleId;
}