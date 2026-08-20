using System;
using FYP.UA.MatchCore;
using UnityEngine;

public sealed class UACardDefinitionArtResolverAdapter : MonoBehaviour,
    IUACardDefinitionArtResolver, IUALocalCardTypeResolver,
    IUACardDetailPresenter
{
    public Sprite Resolve(string definitionId)
    {
        UACardDatabase database = UACardDatabase.Instance;
        if (database == null || string.IsNullOrWhiteSpace(definitionId))
            return null;
        UACardTemplate card = database.GetCardData(definitionId);
        return card == null ? null : database.GetCardSprite(card.ImageUrl);
    }

    public CardType ResolveCardType(string definitionId)
    {
        UACardDatabase database = UACardDatabase.Instance;
        UACardTemplate card = database == null ||
            string.IsNullOrWhiteSpace(definitionId)
            ? null
            : database.GetCardData(definitionId);
        if (card == null || string.IsNullOrWhiteSpace(card.CardType))
            return CardType.Unknown;

        string type = card.CardType.Trim();
        if (type.Equals("Character", StringComparison.OrdinalIgnoreCase) ||
            type.Contains("キャラクター", StringComparison.Ordinal))
            return CardType.Character;
        if (type.Equals("Field", StringComparison.OrdinalIgnoreCase) ||
            type.Contains("フィールド", StringComparison.Ordinal))
            return CardType.Field;
        if (type.Equals("Event", StringComparison.OrdinalIgnoreCase) ||
            type.Contains("イベント", StringComparison.Ordinal))
            return CardType.Event;
        return CardType.Unknown;
    }

    public void ShowDetail(string definitionId)
    {
        UACardDatabase database = UACardDatabase.Instance;
        UACardTemplate card = database == null ||
            string.IsNullOrWhiteSpace(definitionId)
            ? null
            : database.GetCardData(definitionId);
        if (card != null && UABattleDetailPanel.Instance != null)
            UABattleDetailPanel.Instance.ShowDetail(card);
    }
}
