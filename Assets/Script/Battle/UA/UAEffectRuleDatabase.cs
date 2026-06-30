// UAEffectRuleDatabase.cs
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

public class UAEffectRuleDatabase : MonoBehaviour
{
    public static UAEffectRuleDatabase Instance { get; private set; }

    [SerializeField] private string rulesResourcePath = "UA-Cards/ua_effect_rules";

    private Dictionary<string, List<UAEffectRule>> rulesByCardId = new();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        LoadRules();
    }

    public void LoadRules()
    {
        rulesByCardId.Clear();

        TextAsset jsonAsset = Resources.Load<TextAsset>(rulesResourcePath);
        if (jsonAsset == null)
        {
            Debug.LogError($"[UAEffectRuleDatabase] Cannot find rules file: Resources/{rulesResourcePath}.json");
            return;
        }

        List<UACardEffectRuleSet> ruleSets;

        try
        {
            ruleSets = JsonConvert.DeserializeObject<List<UACardEffectRuleSet>>(jsonAsset.text);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[UAEffectRuleDatabase] Failed to parse effect rules json: {e.Message}");
            return;
        }

        if (ruleSets == null)
        {
            Debug.LogError("[UAEffectRuleDatabase] Parsed rules are null.");
            return;
        }

        foreach (UACardEffectRuleSet ruleSet in ruleSets)
        {
            if (ruleSet == null || string.IsNullOrWhiteSpace(ruleSet.CardId))
                continue;

            if (ruleSet.Rules == null)
                ruleSet.Rules = new List<UAEffectRule>();

            foreach (UAEffectRule rule in ruleSet.Rules)
            {
                if (rule == null)
                    continue;

                if (string.IsNullOrWhiteSpace(rule.SourceCardId))
                    rule.SourceCardId = ruleSet.CardId;
            }

            rulesByCardId[ruleSet.CardId] = ruleSet.Rules;
        }

        Debug.Log($"[UAEffectRuleDatabase] Loaded rules for {rulesByCardId.Count} cards.");
    }

    public List<UAEffectRule> GetRules(string cardId)
    {
        if (string.IsNullOrWhiteSpace(cardId))
            return new List<UAEffectRule>();

        if (rulesByCardId.TryGetValue(cardId, out List<UAEffectRule> rules))
            return rules;

        return new List<UAEffectRule>();
    }

    public List<UAEffectRule> GetRulesByTrigger(string cardId, UAEffectTrigger trigger)
    {
        List<UAEffectRule> result = new();
        List<UAEffectRule> rules = GetRules(cardId);

        foreach (UAEffectRule rule in rules)
        {
            if (rule != null && rule.Trigger == trigger)
                result.Add(rule);
        }

        return result;
    }

    public bool HasRules(string cardId)
    {
        return !string.IsNullOrWhiteSpace(cardId) && rulesByCardId.ContainsKey(cardId);
    }
}