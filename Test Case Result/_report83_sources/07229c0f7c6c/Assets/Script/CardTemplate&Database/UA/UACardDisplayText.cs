using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using UnityEngine;

public readonly struct UACardTextView
{
    public UACardTextView(string name, IReadOnlyList<string> effects, string triggerEffect)
    {
        Name = name;
        Effects = effects;
        TriggerEffect = triggerEffect;
    }
    public string Name { get; }
    public IReadOnlyList<string> Effects { get; }
    public string TriggerEffect { get; }
}

public static class UACardDisplayText
{
    private static readonly HashSet<string> InvalidIds = new HashSet<string>(StringComparer.Ordinal);

    public static UACardTextView Resolve(UACardTemplate card) =>
        Resolve(card, UASettings.CardLanguage, UACardTranslationCatalog.Current);

    public static UACardTextView Resolve(UACardTemplate card, UACardLanguage language, UACardTranslationCatalog catalog)
    {
        if (card == null) throw new ArgumentNullException(nameof(card));
        if (language == UACardLanguage.English)
        {
            try
            {
                string key = UACardIdentity.CanonicalKey(card.CardId);
                if (catalog != null && catalog.TryGet(key, out UACardTranslation translation))
                    return new UACardTextView(translation.Name, translation.Effects, translation.TriggerEffect);
            }
            catch (FormatException)
            {
                if (InvalidIds.Add(card.CardId ?? ""))
                    Debug.LogWarning("English card text: invalid CardId, using Japanese: " + card.CardId);
            }
        }
        string[] effects = { card.EffectText1, card.EffectText2, card.EffectText3, card.EffectText4,
            card.EffectText5, card.EffectText6, card.EffectText7, card.EffectText8, card.EffectText9, card.EffectText10 };
        return new UACardTextView(card.Name, Array.AsReadOnly(effects.Where(HasText).ToArray()), card.TriggerEffect);
    }

    public static string FormatDetails(UACardTemplate card)
    {
        UACardTextView view = Resolve(card);
        string effects = string.Join("\n", view.Effects);
        if (HasText(view.TriggerEffect)) effects += "\n\n" + view.TriggerEffect;
        return $"<b>{view.Name}</b>\nBP: {card.BP}\nEnergy Requirement: {FormatEnergyRequirement(card)}\nAP Cost: {card.APConsumption}\n\n[Effect]\n{effects.Trim()}";
    }

    private static string FormatEnergyRequirement(UACardTemplate card)
    {
        if (UASettings.CardLanguage != UACardLanguage.English) return card.EnergyReq;
        try
        {
            EnergyRequirement energy = UACardDataParser.ParseRequiredEnergy(card.EnergyReq);
            string colors = energy.Colors.Count == 5 ? "Rainbow" :
                string.Join(" / ", energy.Colors.Keys.OrderBy(color => color));
            return energy.Total + (colors.Length == 0 ? "" : " " + colors);
        }
        catch (FormatException) { return card.EnergyReq; }
    }

    public static bool MatchesName(UACardTemplate card, string keyword) =>
        string.IsNullOrWhiteSpace(keyword) ||
        (card.Name?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
        (UASettings.CardLanguage == UACardLanguage.English &&
         (Resolve(card).Name?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0);

    private static bool HasText(string text) => !string.IsNullOrWhiteSpace(text) && text.Trim() != "-";
}
