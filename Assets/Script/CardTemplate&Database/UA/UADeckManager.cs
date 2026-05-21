using System.Collections.Generic;
using System.Linq;

public class UADeckManager : BaseDeckManager
{
    protected override string GameType => "UA";
    public override int MaxDeckSize => 50;
    public override int MaxCopiesPerCard => 4;

    public string GetLockedSeries()
    {
        if (deckList.Count == 0) return null;

        foreach (string id in deckList)
        {
            UACardTemplate data = UACardDatabase.Instance.GetCardData(id);
            if (data != null && !string.IsNullOrEmpty(data.Series))
                return data.Series;
        }
        return null;
    }

    public override bool TryAddCard(string cardId)
    {
        if (deckList.Count >= MaxDeckSize) return false;

        string identity = GetCardIdentity(cardId);
        int currentCount = deckList.Count(id => GetCardIdentity(id) == identity);
        if (currentCount >= MaxCopiesPerCard) return false;

        // 系列锁定检查
        UACardTemplate newCard = UACardDatabase.Instance.GetCardData(cardId);
        string lockedSeries = GetLockedSeries();

        if (newCard != null && lockedSeries != null && newCard.Series != lockedSeries)
            return false;

        deckList.Add(cardId);
        return true;
    }

    protected override string GetCardIdentity(string cardId)
    {
        UACardTemplate cardData = UACardDatabase.Instance.GetCardData(cardId);
        string identity = cardData != null ? cardData.GetBaseCardId() : cardId;
        return identity;
    }


    public override bool ValidateDeck(out string errorMessage)
    {
        errorMessage = "";
        if (deckList.Count != MaxDeckSize)
        {
            errorMessage = $"UA卡组必须刚好是 50 张！当前：{deckList.Count} 张。";
            return false;
        }

        int colorCount = 0, specialCount = 0, finalCount = 0;
        foreach (string id in deckList)
        {
            UACardTemplate data = UACardDatabase.Instance.GetCardData(id);
            if (data == null || string.IsNullOrEmpty(data.TriggerEffect)) continue;

            if (data.TriggerEffect.Contains("カラー")) colorCount++;
            if (data.TriggerEffect.Contains("スペシャル")) specialCount++;
            if (data.TriggerEffect.Contains("ファイナル")) finalCount++;
        }

        if (colorCount > 4) { errorMessage = "カラー Trigger 超过 4 张！"; return false; }
        if (specialCount > 4) { errorMessage = "スペシャル Trigger 超过 4 张！"; return false; }
        if (finalCount > 4) { errorMessage = "ファイナル Trigger 超过 4 张！"; return false; }

        return true;
    }
}