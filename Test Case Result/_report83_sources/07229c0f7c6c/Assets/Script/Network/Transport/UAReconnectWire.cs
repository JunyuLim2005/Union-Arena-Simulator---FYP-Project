using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FYP.UA.Networking
{
    internal enum UAReconnectMessageKind
    {
        Grant = 1,
        Request = 2,
        Result = 3,
        Recovery = 4,
        End = 5
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class UAReconnectMessage
    {
        [JsonProperty("version", Order = 0)]
        public int Version { get; private set; } = 1;

        [JsonProperty("kind", Order = 1)]
        public UAReconnectMessageKind Kind { get; private set; }

        [JsonProperty("token", Order = 2,
            NullValueHandling = NullValueHandling.Ignore)]
        public string Token { get; private set; }

        [JsonProperty("lastKnownRevision", Order = 3,
            NullValueHandling = NullValueHandling.Ignore)]
        public long? LastKnownRevision { get; private set; }

        [JsonProperty("accepted", Order = 4,
            NullValueHandling = NullValueHandling.Ignore)]
        public bool? Accepted { get; private set; }

        [JsonProperty("status", Order = 5,
            NullValueHandling = NullValueHandling.Ignore)]
        public string Status { get; private set; }

        [JsonProperty("snapshot", Order = 6,
            NullValueHandling = NullValueHandling.Ignore)]
        public byte[] SnapshotPayload { get; private set; }

        public static UAReconnectMessage Grant(string token) =>
            new UAReconnectMessage
            {
                Kind = UAReconnectMessageKind.Grant,
                Token = token
            };

        public static UAReconnectMessage Request(string token,
            long lastKnownRevision) => new UAReconnectMessage
            {
                Kind = UAReconnectMessageKind.Request,
                Token = token,
                LastKnownRevision = lastKnownRevision
            };

        public static UAReconnectMessage Result(bool accepted, string status,
            string nextToken = null) => new UAReconnectMessage
            {
                Kind = UAReconnectMessageKind.Result,
                Accepted = accepted,
                Status = status,
                Token = nextToken
            };

        public static UAReconnectMessage Recovery(byte[] snapshotPayload) =>
            new UAReconnectMessage
            {
                Kind = UAReconnectMessageKind.Recovery,
                SnapshotPayload = snapshotPayload
            };

        public static UAReconnectMessage End(string status) =>
            new UAReconnectMessage
            {
                Kind = UAReconnectMessageKind.End,
                Status = status
            };
    }

    internal static class UAReconnectMessageCodec
    {
        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);
        private static readonly JsonSerializerSettings Settings =
            new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
                DateParseHandling = DateParseHandling.None
            };

        public static byte[] Serialize(UAReconnectMessage message)
        {
            if (!Valid(message))
                throw new ArgumentException("Invalid reconnect message.",
                    nameof(message));
            byte[] bytes = StrictUtf8.GetBytes(JsonConvert.SerializeObject(
                message, Formatting.None, Settings));
            if (bytes.Length > NetworkDtoMapper.MaximumPayloadBytes)
                throw new InvalidOperationException(
                    "Reconnect message is too large.");
            return bytes;
        }

        public static bool TryDeserialize(byte[] payload,
            out UAReconnectMessage message)
        {
            message = null;
            if (payload == null || payload.Length == 0 ||
                payload.Length > NetworkDtoMapper.MaximumPayloadBytes)
                return false;
            try
            {
                string json = StrictUtf8.GetString(payload);
                if (!UARoomMessageCodec.HasStandardJsonLexicalForm(json))
                    return false;
                using var text = new StringReader(json);
                using var reader = new JsonTextReader(text)
                {
                    DateParseHandling = DateParseHandling.None
                };
                JObject wireObject = JObject.Load(reader,
                    new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling =
                            DuplicatePropertyNameHandling.Error,
                        CommentHandling = CommentHandling.Ignore
                    });
                if (reader.Read() || !ValidWireShape(wireObject))
                    return false;
                message = wireObject.ToObject<UAReconnectMessage>(
                    JsonSerializer.Create(Settings));
                if (!Valid(message))
                {
                    message = null;
                    return false;
                }
                return true;
            }
            catch (Exception exception) when (exception is JsonException ||
                exception is DecoderFallbackException ||
                exception is ArgumentException ||
                exception is OverflowException ||
                exception is FormatException)
            {
                message = null;
                return false;
            }
        }

        private static bool ValidWireShape(JObject wireObject)
        {
            if (!MemberHasType(wireObject, "version", JTokenType.Integer) ||
                !MemberHasType(wireObject, "kind", JTokenType.Integer))
                return false;
            int kind = wireObject["kind"].Value<int>();
            switch ((UAReconnectMessageKind)kind)
            {
                case UAReconnectMessageKind.Grant:
                    return Exact(wireObject, "version", "kind", "token") &&
                        MemberHasType(wireObject, "token", JTokenType.String);
                case UAReconnectMessageKind.Request:
                    return Exact(wireObject, "version", "kind", "token",
                            "lastKnownRevision") &&
                        MemberHasType(wireObject, "token", JTokenType.String) &&
                        MemberHasType(wireObject, "lastKnownRevision",
                            JTokenType.Integer);
                case UAReconnectMessageKind.Result:
                    if (!MemberHasType(wireObject, "accepted",
                            JTokenType.Boolean) ||
                        !MemberHasType(wireObject, "status", JTokenType.String))
                        return false;
                    bool accepted = wireObject["accepted"].Value<bool>();
                    return accepted
                        ? Exact(wireObject, "version", "kind", "token",
                              "accepted", "status") &&
                          MemberHasType(wireObject, "token", JTokenType.String)
                        : Exact(wireObject, "version", "kind", "accepted",
                            "status");
                case UAReconnectMessageKind.Recovery:
                    return Exact(wireObject, "version", "kind", "snapshot") &&
                        MemberHasType(wireObject, "snapshot", JTokenType.String) &&
                        IsCanonicalBase64(wireObject["snapshot"].Value<string>());
                case UAReconnectMessageKind.End:
                    return Exact(wireObject, "version", "kind", "status") &&
                        MemberHasType(wireObject, "status", JTokenType.String);
                default:
                    return false;
            }
        }

        private static bool Valid(UAReconnectMessage message)
        {
            if (message == null || message.Version != 1 ||
                !Enum.IsDefined(typeof(UAReconnectMessageKind), message.Kind))
                return false;
            switch (message.Kind)
            {
                case UAReconnectMessageKind.Grant:
                    return ValidToken(message.Token) &&
                        message.LastKnownRevision == null &&
                        message.Accepted == null && message.Status == null &&
                        message.SnapshotPayload == null;
                case UAReconnectMessageKind.Request:
                    return ValidToken(message.Token) &&
                        message.LastKnownRevision >= 0 &&
                        message.Accepted == null && message.Status == null &&
                        message.SnapshotPayload == null;
                case UAReconnectMessageKind.Result:
                    return message.Accepted.HasValue &&
                        !string.IsNullOrWhiteSpace(message.Status) &&
                        message.Status.Length <= 128 &&
                        (message.Accepted.Value
                            ? ValidToken(message.Token)
                            : message.Token == null) &&
                        message.LastKnownRevision == null &&
                        message.SnapshotPayload == null;
                case UAReconnectMessageKind.Recovery:
                    return message.SnapshotPayload != null &&
                        message.SnapshotPayload.Length > 0 &&
                        message.SnapshotPayload.Length <=
                            NetworkDtoMapper.MaximumPayloadBytes &&
                        message.Token == null &&
                        message.LastKnownRevision == null &&
                        message.Accepted == null && message.Status == null;
                case UAReconnectMessageKind.End:
                    return !string.IsNullOrWhiteSpace(message.Status) &&
                        message.Status.Length <= 128 &&
                        message.Token == null &&
                        message.LastKnownRevision == null &&
                        message.Accepted == null &&
                        message.SnapshotPayload == null;
                default:
                    return false;
            }
        }

        private static bool ValidToken(string token) => token != null &&
            token.Length == 32 && token.All(character =>
                character >= '0' && character <= '9' ||
                character >= 'a' && character <= 'f');

        private static bool IsCanonicalBase64(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            byte[] bytes = Convert.FromBase64String(value);
            return Convert.ToBase64String(bytes) == value;
        }

        private static bool Exact(JObject wireObject, params string[] names) =>
            wireObject.Properties().Count() == names.Length &&
            names.All(name => wireObject.TryGetValue(name,
                StringComparison.Ordinal, out _));

        private static bool MemberHasType(JObject wireObject, string name,
            JTokenType type) => wireObject.TryGetValue(name,
                StringComparison.Ordinal, out JToken token) &&
            token.Type == type;
    }
}
