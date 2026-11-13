using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FYP.CardContent;
using FYP.UA.MatchCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public sealed class UACardTranslation
{
    internal UACardTranslation(string name, string[] effects, string trigger)
    {
        Name = name;
        Effects = Array.AsReadOnly(effects);
        TriggerEffect = trigger;
    }
    public string Name { get; }
    public IReadOnlyList<string> Effects { get; }
    public string TriggerEffect { get; }
}

public sealed class UACardTranslationCatalog
{
    private const string Source = "https://exburst.dev/ua/series/EVA";
    private readonly Dictionary<string, UACardTranslation> translations =
        new Dictionary<string, UACardTranslation>(StringComparer.Ordinal);
    public static UACardTranslationCatalog Empty { get; } = new UACardTranslationCatalog();
    public static UACardTranslationCatalog Current { get; private set; } = Empty;

    public bool TryGet(string canonicalKey, out UACardTranslation translation) =>
        translations.TryGetValue(canonicalKey, out translation);

    public static void Activate(UACardTranslationCatalog catalog) => Current = catalog ?? Empty;

    public static void Reload(IEnumerable<UACardTemplate> officialCards)
    {
        string json = null;
        if (CardContentData.TryGetJson(out _))
            CardContentData.TryGetEnglishTextJson(out json);
        else
            json = Resources.Load<TextAsset>("UA-Cards/ua_card_text_en")?.text;
        Activate(string.IsNullOrWhiteSpace(json) ? Empty : Parse(json, officialCards));
    }

    public static UACardTranslationCatalog Parse(string json, IEnumerable<UACardTemplate> officialCards)
    {
        try
        {
            Rfc8259JsonGate.Validate(json);
            JObject root;
            using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            RequireFields(root, "SchemaVersion", "Source", "Translations");
            if (root["SchemaVersion"]?.Type != JTokenType.Integer || root["SchemaVersion"].ToString() != "1" ||
                root["Source"]?.Type != JTokenType.String || (string)root["Source"] != Source ||
                !(root["Translations"] is JArray records))
                throw new FormatException("Unsupported schema, source, or translations array.");
            var official = new HashSet<string>(StringComparer.Ordinal);
            foreach (UACardTemplate card in officialCards)
            {
                try { official.Add(UACardIdentity.CanonicalKey(card.CardId)); }
                catch (FormatException) { /* Invalid official IDs never get a translation. */ }
            }
            var result = new UACardTranslationCatalog();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JToken token in records)
            {
                string key = token is JObject obj && obj["CanonicalKey"]?.Type == JTokenType.String
                    ? (string)obj["CanonicalKey"] : null;
                if (key != null && !seen.Add(key))
                    throw new FormatException("Duplicate English canonical key: " + key);
                try
                {
                    var record = token as JObject ?? throw new FormatException("Expected record object.");
                    RequireFields(record, "CanonicalKey", "Name", "EffectText", "TriggerEffect");
                    if (key == null || !key.StartsWith("EVA-", StringComparison.Ordinal) || !official.Contains(key))
                        throw new FormatException("Unknown official EVA key.");
                    if (!(record["EffectText"] is JArray effects))
                        throw new FormatException("Expected ordered effects array.");
                    result.translations.Add(key, new UACardTranslation(Text(record["Name"]),
                        effects.Select(Text).ToArray(), Text(record["TriggerEffect"])));
                }
                catch (FormatException exception)
                {
                    Debug.LogWarning($"English card text skipped ({key ?? "unknown key"}): {exception.Message}");
                }
            }
            return result;
        }
        catch (Exception exception) when (exception is JsonException || exception is FormatException || exception is ArgumentException)
        {
            Debug.LogError("English card text catalog ignored: " + exception.Message);
            return Empty;
        }
    }

    private static string Text(JToken token)
    {
        if (token?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
            throw new FormatException("Expected nonempty English text.");
        return ((string)token).Trim();
    }

    private static void RequireFields(JObject value, params string[] expected)
    {
        if (!new HashSet<string>(value.Properties().Select(p => p.Name), StringComparer.Ordinal).SetEquals(expected))
            throw new FormatException("Unknown or missing catalog fields.");
    }
}
