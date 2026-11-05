using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FYP.CardContent
{
    public sealed class CardContentPayload
    {
        public CardContentPayload(string cardJson, string englishTextJson = null, string englishTextError = null)
        {
            CardJson = cardJson;
            EnglishTextJson = englishTextJson;
            EnglishTextError = englishTextError;
        }
        public string CardJson { get; }
        public string EnglishTextJson { get; }
        public string EnglishTextError { get; }
    }

    public sealed class CardContentDataException : Exception
    {
        public CardContentDataException(string message, Exception inner = null)
            : base(message, inner)
        {
        }
    }

    public static class CardContentData
    {
        public const string Address = "data/ua_cards_unity";
        public const string EnglishTextAddress = "data/ua_card_text_en";
        private static string activeJson;
        private static string activeEnglishJson;

        public static bool TryGetEnglishTextJson(out string json)
        {
            json = activeEnglishJson;
            return !string.IsNullOrEmpty(json);
        }

        public static bool TryGetJson(out string json)
        {
            json = activeJson;
            return !string.IsNullOrEmpty(json);
        }

        internal static void SetValidated(string json)
        {
            SetValidated(new CardContentPayload(json));
        }

        internal static void SetValidated(CardContentPayload payload)
        {
            CardContentDataValidator.Validate(payload?.CardJson);
            activeJson = payload.CardJson;
            activeEnglishJson = payload.EnglishTextJson;
        }

        internal static void Clear()
        {
            activeJson = null;
            activeEnglishJson = null;
        }
    }

    internal static class CardContentDataValidator
    {
        internal static void Validate(string json)
        {
            try
            {
                Rfc8259JsonGate.Validate(json);
                using (var reader = new JsonTextReader(
                    new System.IO.StringReader(json))
                {
                    DateParseHandling = DateParseHandling.None
                })
                {
                    JToken root = JToken.Load(reader, new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling =
                            DuplicatePropertyNameHandling.Error
                    });
                    JArray cards = root as JArray;
                    if (cards == null || cards.Count == 0)
                        throw new CardContentDataException(
                            "Card data must be a non-empty JSON array.");

                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    foreach (JToken token in cards)
                    {
                        JObject card = token as JObject;
                        if (card == null)
                            throw new CardContentDataException(
                                "Every card data entry must be an object.");
                        JToken idToken = card["CardId"];
                        string id = idToken?.Type == JTokenType.String
                            ? idToken.Value<string>()?.Trim()
                            : null;
                        if (string.IsNullOrEmpty(id) || !ids.Add(id))
                            throw new CardContentDataException(
                                "CardId values must be nonblank and unique.");

                        JToken imageToken = card["ImageUrl"];
                        if (imageToken == null) continue;
                        string image = imageToken.Type == JTokenType.String
                            ? imageToken.Value<string>()
                            : null;
                        if (image != "-" &&
                            (string.IsNullOrWhiteSpace(image) ||
                             !image.StartsWith("images/", StringComparison.Ordinal)))
                        {
                            throw new CardContentDataException(
                                "ImageUrl must be '-' or an images/ logical address.");
                        }
                    }
                }
            }
            catch (CardContentDataException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new CardContentDataException(
                    "Card data JSON is invalid: " + exception.Message,
                    exception);
            }
        }
    }
}
