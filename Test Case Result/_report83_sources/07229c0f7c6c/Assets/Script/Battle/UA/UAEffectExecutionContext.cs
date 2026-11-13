using System.Collections.Generic;

public class UAEffectExecutionContext
{
    public UABattleCardUI SourceCard;
    public Dictionary<string, List<UABattleCardUI>> Targets = new();
}