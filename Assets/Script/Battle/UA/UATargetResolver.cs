using System.Collections.Generic;
using UnityEngine;

public class UATargetResolver : MonoBehaviour
{
    public static UATargetResolver Instance { get; private set; }

    [SerializeField] private UABattleManager battleManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public List<UABattleCardUI> GetCandidates(UATargetRule rule, UABattleCardUI sourceCard)
    {
        List<UABattleCardUI> result = new();

        if (rule == null || battleManager == null)
            return result;

        if (rule.Zone != UATargetZone.Field &&
            rule.Zone != UATargetZone.FrontLine &&
            rule.Zone != UATargetZone.EnergyLine)
        {
            Debug.LogWarning($"[TargetResolver] Unsupported zone: {rule.Zone}");
            return result;
        }

        List<UABattleCardUI> fieldCards = battleManager.GetFieldCards(rule.Owner);

        foreach (UABattleCardUI card in fieldCards)
        {
            if (card == null || card.CardData == null)
                continue;

            if (rule.ExcludeSource && card == sourceCard)
                continue;

            if (!PassCardType(rule, card))
                continue;

            if (!PassBP(rule, card))
                continue;

            result.Add(card);
        }

        return result;
    }

    private bool PassCardType(UATargetRule rule, UABattleCardUI card)
    {
        if (rule.CardType == UATargetCardType.Any)
            return true;

        if (rule.CardType == UATargetCardType.Character)
            return card.CardData.CardType == "Character";

        return true;
    }

    private bool PassBP(UATargetRule rule, UABattleCardUI card)
    {
        if (rule.MinBP.HasValue && card.CurrentBP < rule.MinBP.Value)
            return false;

        if (rule.MaxBP.HasValue && card.CurrentBP > rule.MaxBP.Value)
            return false;

        return true;
    }
}