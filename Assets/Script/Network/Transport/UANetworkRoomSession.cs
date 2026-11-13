using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FYP.UA.MatchCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FYP.UA.Networking
{
    public readonly struct UADeckIdentity : IEquatable<UADeckIdentity>
    {
        public UADeckIdentity(int version, string sha256)
        {
            Version = version;
            Sha256 = sha256 ?? throw new ArgumentNullException(nameof(sha256));
        }

        public int Version { get; }
        public string Sha256 { get; }

        public static UADeckIdentity FromDeck(EvaRedDeckDefinition deck)
        {
            if (deck == null)
                throw new ArgumentNullException(nameof(deck));
            return new UADeckIdentity(1, deck.Sha256);
        }

        public bool Equals(UADeckIdentity other) =>
            Version == other.Version && string.Equals(Sha256, other.Sha256,
                StringComparison.Ordinal);

        public override bool Equals(object obj) =>
            obj is UADeckIdentity other && Equals(other);

        public override int GetHashCode() =>
            (Version * 397) ^ StringComparer.Ordinal.GetHashCode(Sha256);
    }

    public enum UARoomPhase
    {
        NotConnected, WaitingForPlayer, ValidatingDecks,
        WaitingForReady, InMatch, Closed, Connecting
    }

    public interface IUANetworkBootstrapSession : IDisposable
    {
        bool IsConnected { get; }
        bool CanReady { get; }
        string Status { get; }
        UARoomPhase Phase { get; }
        event Action<UARoomPhase> PhaseChanged;
        event Action<string> StatusChanged;
        event Action MatchStarting;
        bool StartHost(ushort port);
        bool StartClient(string address, ushort port);
        bool AttachHost();
        bool AttachClient();
        bool SetReady();
    }

    internal interface IUARoomTransport : IUANetworkTransport
    {
        event Action<ulong, UARoomMessage> RoomMessageReceived;
        bool SendRoomMessageToServer(UARoomMessage message);
        bool SendRoomMessage(ulong clientId, UARoomMessage message);
        bool TryLoadScene(string sceneName);
    }

    internal enum UARoomMessageKind
    {
        Deck = 1,
        Ready = 2,
        Validation = 3,
        Start = 4,
        Error = 5
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class UARoomMessage
    {
        [JsonProperty("version", Order = 0)]
        public int Version { get; private set; } = UANetworkRoomSession.RoomProtocolVersion;

        [JsonProperty("kind", Order = 1)]
        public UARoomMessageKind Kind { get; private set; }

        [JsonProperty("seat", Order = 2)]
        public int Seat { get; private set; }

        [JsonProperty("deckVersion", Order = 3,
            NullValueHandling = NullValueHandling.Ignore)]
        public int? DeckVersion { get; private set; }

        [JsonProperty("sha256", Order = 4,
            NullValueHandling = NullValueHandling.Ignore)]
        public string Sha256 { get; private set; }

        [JsonProperty("accepted", Order = 5,
            NullValueHandling = NullValueHandling.Ignore)]
        public bool? Accepted { get; private set; }

        [JsonProperty("cardIds", Order = 6,
            NullValueHandling = NullValueHandling.Ignore)]
        public IReadOnlyList<string> CardIds { get; private set; }

        [JsonProperty("status", Order = 7,
            NullValueHandling = NullValueHandling.Ignore)]
        public string Status { get; private set; }

        public static UARoomMessage Deck(int seat, UADeckIdentity identity,
            IReadOnlyList<string> cardIds) =>
            new UARoomMessage
            {
                Kind = UARoomMessageKind.Deck,
                Seat = seat,
                DeckVersion = identity.Version,
                Sha256 = identity.Sha256,
                CardIds = cardIds?.ToArray()
            };

        public static UARoomMessage Ready(int seat) => new UARoomMessage
        {
            Kind = UARoomMessageKind.Ready,
            Seat = seat
        };

        public static UARoomMessage Validation(int seat, bool accepted) =>
            new UARoomMessage
            {
                Kind = UARoomMessageKind.Validation,
                Seat = seat,
                Accepted = accepted
            };

        public static UARoomMessage Start(int hostSeat) => new UARoomMessage
        {
            Kind = UARoomMessageKind.Start,
            Seat = hostSeat
        };

        public static UARoomMessage Error(int seat, string status) =>
            new UARoomMessage
            {
                Kind = UARoomMessageKind.Error,
                Seat = seat,
                Status = status
            };
    }

    internal static class UARoomMessageCodec
    {
        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);
        private static readonly JsonSerializerSettings Settings =
            new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error
            };

        public static byte[] Serialize(UARoomMessage message)
        {
            if (!Valid(message))
                throw new ArgumentException("Invalid room message.",
                    nameof(message));
            byte[] bytes = StrictUtf8.GetBytes(JsonConvert.SerializeObject(
                message, Formatting.None, Settings));
            if (bytes.Length > NetworkDtoMapper.MaximumPayloadBytes)
                throw new InvalidOperationException("Room message is too large.");
            return bytes;
        }

        public static bool TryDeserialize(byte[] payload,
            out UARoomMessage message)
        {
            message = null;
            if (payload == null || payload.Length == 0 ||
                payload.Length > NetworkDtoMapper.MaximumPayloadBytes)
                return false;
            try
            {
                string json = StrictUtf8.GetString(payload);
                if (!HasStandardJsonLexicalForm(json))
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
                if (reader.Read())
                    return false;
                if (!ValidWireShape(wireObject))
                    return false;
                message = wireObject.ToObject<UARoomMessage>(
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
                exception is OverflowException)
            {
                message = null;
                return false;
            }
        }

        private static bool ValidWireShape(JObject wireObject)
        {
            if (!MemberHasType(wireObject, "version", JTokenType.Integer) ||
                !MemberHasType(wireObject, "kind", JTokenType.Integer) ||
                !MemberHasType(wireObject, "seat", JTokenType.Integer))
                return false;
            int kind = wireObject["kind"].Value<int>();
            switch ((UARoomMessageKind)kind)
            {
                case UARoomMessageKind.Deck:
                    return HasExactMembers(wireObject, "version", "kind",
                            "seat", "deckVersion", "sha256", "cardIds") &&
                        MemberHasType(wireObject, "deckVersion",
                            JTokenType.Integer) &&
                        MemberHasType(wireObject, "sha256",
                            JTokenType.String) &&
                        MemberHasType(wireObject, "cardIds", JTokenType.Array) &&
                        wireObject["cardIds"].Count() == 50 &&
                        wireObject["cardIds"].All(id => id.Type == JTokenType.String);
                case UARoomMessageKind.Ready:
                case UARoomMessageKind.Start:
                    return HasExactMembers(wireObject, "version", "kind",
                        "seat");
                case UARoomMessageKind.Validation:
                    return HasExactMembers(wireObject, "version", "kind",
                            "seat", "accepted") &&
                        MemberHasType(wireObject, "accepted",
                            JTokenType.Boolean);
                case UARoomMessageKind.Error:
                    return HasExactMembers(wireObject, "version", "kind",
                            "seat", "status") &&
                        MemberHasType(wireObject, "status",
                            JTokenType.String);
                default:
                    return false;
            }
        }

        private static bool HasExactMembers(JObject wireObject,
            params string[] names)
        {
            return wireObject.Properties().Count() == names.Length &&
                names.All(name => wireObject.TryGetValue(name,
                    StringComparison.Ordinal, out _));
        }

        private static bool MemberHasType(JObject wireObject, string name,
            JTokenType type)
        {
            return wireObject.TryGetValue(name, StringComparison.Ordinal,
                    out JToken token) && token.Type == type;
        }

        internal static bool HasStandardJsonLexicalForm(string json)
        {
            return new FlatJsonObjectReader(json).Read();
        }

        private sealed class FlatJsonObjectReader
        {
            private readonly string source;
            private int index;

            internal FlatJsonObjectReader(string source)
            {
                this.source = source;
            }

            internal bool Read()
            {
                SkipWhitespace();
                if (!Take('{'))
                    return false;
                SkipWhitespace();
                if (Take('}'))
                    return AtEnd();
                while (true)
                {
                    if (!ReadString())
                        return false;
                    SkipWhitespace();
                    if (!Take(':'))
                        return false;
                    SkipWhitespace();
                    if (!ReadValue())
                        return false;
                    SkipWhitespace();
                    if (Take('}'))
                        return AtEnd();
                    if (!Take(','))
                        return false;
                    SkipWhitespace();
                }
            }

            private bool ReadValue()
            {
                if (index >= source.Length)
                    return false;
                char current = source[index];
                if (current == '"')
                    return ReadString();
                if (current == '[')
                    return ReadStringArray();
                if (current == '-' || IsDigit(current))
                    return ReadInteger();
                return ReadLiteral("true") || ReadLiteral("false") ||
                    ReadLiteral("null");
            }

            private bool ReadStringArray()
            {
                if (!Take('['))
                    return false;
                SkipWhitespace();
                if (Take(']'))
                    return true;
                while (true)
                {
                    if (!ReadString())
                        return false;
                    SkipWhitespace();
                    if (Take(']'))
                        return true;
                    if (!Take(','))
                        return false;
                    SkipWhitespace();
                }
            }

            private bool ReadInteger()
            {
                if (Take('-') && index >= source.Length)
                    return false;
                if (Take('0'))
                    return index >= source.Length ||
                        !IsDigit(source[index]);
                if (index >= source.Length ||
                    source[index] < '1' || source[index] > '9')
                    return false;
                do
                {
                    index++;
                }
                while (index < source.Length && IsDigit(source[index]));
                return true;
            }

            private bool ReadString()
            {
                if (!Take('"'))
                    return false;
                while (index < source.Length)
                {
                    char current = source[index++];
                    if (current == '"')
                        return true;
                    if (current < 0x20)
                        return false;
                    if (current == '\\')
                    {
                        if (!ReadEscape())
                            return false;
                        continue;
                    }
                    if (char.IsHighSurrogate(current))
                    {
                        if (index >= source.Length ||
                            !char.IsLowSurrogate(source[index++]))
                            return false;
                    }
                    else if (char.IsLowSurrogate(current))
                    {
                        return false;
                    }
                }
                return false;
            }

            private bool ReadEscape()
            {
                if (index >= source.Length)
                    return false;
                char escape = source[index++];
                if (escape == '"' || escape == '\\' || escape == '/' ||
                    escape == 'b' || escape == 'f' || escape == 'n' ||
                    escape == 'r' || escape == 't')
                    return true;
                if (escape != 'u' || !ReadHexCodeUnit(out int codeUnit))
                    return false;
                if (codeUnit >= 0xdc00 && codeUnit <= 0xdfff)
                    return false;
                if (codeUnit < 0xd800 || codeUnit > 0xdbff)
                    return true;
                return Take('\\') && Take('u') &&
                    ReadHexCodeUnit(out int lowSurrogate) &&
                    lowSurrogate >= 0xdc00 && lowSurrogate <= 0xdfff;
            }

            private bool ReadHexCodeUnit(out int value)
            {
                value = 0;
                if (source.Length - index < 4)
                    return false;
                for (int offset = 0; offset < 4; offset++)
                {
                    int digit = HexValue(source[index++]);
                    if (digit < 0)
                        return false;
                    value = value * 16 + digit;
                }
                return true;
            }

            private bool ReadLiteral(string literal)
            {
                if (source.Length - index < literal.Length)
                    return false;
                for (int offset = 0; offset < literal.Length; offset++)
                {
                    if (source[index + offset] != literal[offset])
                        return false;
                }
                index += literal.Length;
                return true;
            }

            private bool AtEnd()
            {
                SkipWhitespace();
                return index == source.Length;
            }

            private void SkipWhitespace()
            {
                while (index < source.Length &&
                    (source[index] == ' ' || source[index] == '\t' ||
                     source[index] == '\r' || source[index] == '\n'))
                    index++;
            }

            private bool Take(char expected)
            {
                if (index >= source.Length || source[index] != expected)
                    return false;
                index++;
                return true;
            }

            private static bool IsDigit(char value) =>
                value >= '0' && value <= '9';

            private static int HexValue(char value)
            {
                if (value >= '0' && value <= '9')
                    return value - '0';
                if (value >= 'a' && value <= 'f')
                    return value - 'a' + 10;
                if (value >= 'A' && value <= 'F')
                    return value - 'A' + 10;
                return -1;
            }
        }

        internal static bool Valid(UARoomMessage message)
        {
            if (message == null || message.Version != 1 ||
                !Enum.IsDefined(typeof(UARoomMessageKind), message.Kind) ||
                message.Seat < 0 || message.Seat > 1)
                return false;
            if (message.Kind != UARoomMessageKind.Deck && message.CardIds != null)
                return false;
            switch (message.Kind)
            {
                case UARoomMessageKind.Deck:
                    return message.Seat == 1 && message.DeckVersion == 1 &&
                        ValidHash(message.Sha256) &&
                        message.CardIds != null && message.CardIds.Count == 50 &&
                        message.CardIds.All(id => !string.IsNullOrWhiteSpace(id) &&
                            id.Length <= 128) &&
                        message.Accepted == null && message.Status == null;
                case UARoomMessageKind.Ready:
                case UARoomMessageKind.Start:
                    return message.DeckVersion == null &&
                        message.Sha256 == null && message.Accepted == null &&
                        message.Status == null;
                case UARoomMessageKind.Validation:
                    return message.Accepted.HasValue &&
                        message.DeckVersion == null && message.Sha256 == null &&
                        message.Status == null;
                case UARoomMessageKind.Error:
                    return !string.IsNullOrWhiteSpace(message.Status) &&
                        message.Status.Length <= 256 &&
                        message.DeckVersion == null && message.Sha256 == null &&
                        message.Accepted == null;
                default:
                    return false;
            }
        }

        private static bool ValidHash(string value) =>
            value != null && value.Length == 64 && value.All(character =>
                character >= '0' && character <= '9' ||
                character >= 'a' && character <= 'f');
    }

    public sealed class UANetworkRoomSession : IUANetworkBootstrapSession
    {
        public const string BattleSceneName = "UA Battle Zone";
        public const int RoomProtocolVersion = 1;
        private const string AwaitingSceneStatus =
            "Host authorized match — waiting for scene synchronization";
        private const string SceneLoadFailureStatus =
            "Host scene failed to start — both players remain in room";

        private readonly IUARoomTransport transport;
        private readonly EvaRedDeckDefinition localDeck;
        private readonly Func<IReadOnlyList<string>, EvaRedDeckDefinition> remoteDeckFactory;
        private readonly Func<EvaRedDeckDefinition, EvaRedDeckDefinition, MatchState> hostStateFactory;
        private readonly Func<UAReconnectService> reconnectServiceFactory;
        private readonly bool[] deckAccepted = new bool[2];
        private readonly bool[] ready = new bool[2];
        private UANetworkCoordinator coordinator;
        private EvaRedDeckDefinition remoteDeck;
        private bool hostStateInitialized;
        private bool reconnectGrantRefreshed;
        private ulong? remoteConnectionId;
        private bool disposed;
        private bool started;
        private RoomRole role;

        public UANetworkRoomSession(UALanConnectionService connectionService,
            EvaRedDeckDefinition deck)
            : this(connectionService, deck, ids => null)
        {
        }

        public UANetworkRoomSession(UALanConnectionService connectionService,
            EvaRedDeckDefinition deck,
            Func<IReadOnlyList<string>, EvaRedDeckDefinition> remoteDeckFactory)
            : this((IUARoomTransport)connectionService, deck, remoteDeckFactory,
                (host, client) => MatchSetupEngine.CreateForNetwork(
                    "ua-lan-" + Guid.NewGuid().ToString("N"), host, client,
                    CreateHostSeed()),
                () => new UAReconnectService())
        {
        }

        internal UANetworkRoomSession(IUARoomTransport transport,
            EvaRedDeckDefinition localDeck,
            Func<IReadOnlyList<string>, EvaRedDeckDefinition> remoteDeckFactory,
            Func<EvaRedDeckDefinition, EvaRedDeckDefinition, MatchState> hostStateFactory,
            Func<UAReconnectService> reconnectServiceFactory)
        {
            this.transport = transport ??
                throw new ArgumentNullException(nameof(transport));
            this.localDeck = localDeck ??
                throw new ArgumentNullException(nameof(localDeck));
            this.remoteDeckFactory = remoteDeckFactory ??
                throw new ArgumentNullException(nameof(remoteDeckFactory));
            this.hostStateFactory = hostStateFactory ??
                throw new ArgumentNullException(nameof(hostStateFactory));
            this.reconnectServiceFactory = reconnectServiceFactory ??
                throw new ArgumentNullException(
                    nameof(reconnectServiceFactory));
            Status = "Not connected";
            transport.ClientConnected += HandleConnected;
            transport.ClientDisconnected += HandleDisconnected;
            transport.RoomMessageReceived += HandleRoomMessage;
        }

        public bool IsConnected { get; private set; }
        public bool CanReady => IsConnected && !started &&
            (role == RoomRole.Host && deckAccepted[0] ||
             role == RoomRole.Client && deckAccepted[1]);
        public string Status { get; private set; }
        public UARoomPhase Phase { get; private set; }
        public UADeckIdentity LocalDeckIdentity => UADeckIdentity.FromDeck(localDeck);
        public UANetworkCoordinator Coordinator => coordinator;
        public PlayerId? LocalPlayer => role == RoomRole.Host
            ? new PlayerId(0)
            : role == RoomRole.Client ? new PlayerId(1) : (PlayerId?)null;

        public event Action<string> StatusChanged;
        public event Action<UARoomPhase> PhaseChanged;
        public event Action MatchStarting;

        public bool StartHost(ushort port)
        {
            ResetDisconnectedClient();
            if (disposed || role != RoomRole.None || port == 0)
                return Fail("Cannot start host — check the port", false);
            coordinator = new UANetworkCoordinator(transport, null,
                reconnectServiceFactory());
            coordinator.ConnectionStatusChanged += HandleCoordinatorStatus;
            if (!coordinator.StartHost(port))
            {
                coordinator.ConnectionStatusChanged -= HandleCoordinatorStatus;
                coordinator.Dispose();
                coordinator = null;
                return Fail("Host failed to start", false);
            }
            role = RoomRole.Host;
            IsConnected = true;
            deckAccepted[0] = true;
            SetPhase(UARoomPhase.WaitingForPlayer);
            SetStatus("Host connected — waiting for opponent", true);
            return true;
        }

        public bool StartClient(string address, ushort port)
        {
            ResetDisconnectedClient();
            if (disposed || role != RoomRole.None || port == 0 ||
                !ValidAddress(address))
                return Fail("Cannot connect — check the host address and port", false);
            coordinator = new UANetworkCoordinator(transport, null,
                reconnectServiceFactory());
            coordinator.ConnectionStatusChanged += HandleCoordinatorStatus;
            if (!coordinator.StartClient(address, port))
            {
                coordinator.ConnectionStatusChanged -= HandleCoordinatorStatus;
                coordinator.Dispose();
                coordinator = null;
                return Fail("Client failed to connect", false);
            }
            role = RoomRole.Client;
            SetPhase(UARoomPhase.Connecting);
            SetStatus("Connecting to host", true);
            return true;
        }

        public bool AttachHost() => Attach(RoomRole.Host);

        public bool AttachClient() => Attach(RoomRole.Client);

        private void ResetDisconnectedClient()
        {
            if (!disposed && role == RoomRole.Client && Phase == UARoomPhase.NotConnected)
            {
                coordinator.ConnectionStatusChanged -= HandleCoordinatorStatus;
                coordinator.Dispose();
                coordinator = null;
                role = RoomRole.None;
            }
        }

        private bool Attach(RoomRole attachedRole)
        {
            if (disposed)
                return false;
            if (role != RoomRole.None)
                return role == attachedRole;
            role = attachedRole;
            if (role == RoomRole.Host)
            {
                IsConnected = true;
                deckAccepted[0] = true;
                SetPhase(UARoomPhase.WaitingForPlayer);
                SetStatus("Host connected — waiting for opponent", true);
            }
            else
                SetPhase(UARoomPhase.Connecting);
            coordinator = new UANetworkCoordinator(transport, null,
                reconnectServiceFactory());
            coordinator.ConnectionStatusChanged += HandleCoordinatorStatus;
            bool attached = role == RoomRole.Host
                ? coordinator.AttachHost() : coordinator.AttachClient();
            if (attached)
                return true;
            coordinator.ConnectionStatusChanged -= HandleCoordinatorStatus;
            coordinator.Dispose();
            coordinator = null;
            role = RoomRole.None;
            IsConnected = false;
            deckAccepted[0] = false;
            SetPhase(UARoomPhase.NotConnected);
            return Fail("Cannot attach to existing network session", false);
        }

        public bool SetReady()
        {
            if (!CanReady)
                return Fail("Deck has not been accepted — cannot ready", false);
            if (role == RoomRole.Host)
            {
                ready[0] = true;
                SetStatus("Host ready — waiting for opponent", true);
                TryStartMatch();
                return true;
            }
            if (!transport.SendRoomMessageToServer(UARoomMessage.Ready(1)))
                return Fail("Failed to send ready status", false);
            ready[1] = true;
            SetStatus("Ready — waiting for host", true);
            return true;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            SetPhase(UARoomPhase.Closed);
            transport.ClientConnected -= HandleConnected;
            transport.ClientDisconnected -= HandleDisconnected;
            transport.RoomMessageReceived -= HandleRoomMessage;
            if (coordinator != null)
            {
                if (role == RoomRole.Host && started)
                    coordinator.EndMatch("Host ended the match");
                coordinator.ConnectionStatusChanged -= HandleCoordinatorStatus;
            }
            coordinator?.Dispose();
            coordinator = null;
            transport.Dispose();
        }

        public void Tick()
        {
            coordinator?.Tick();
        }

        private void HandleCoordinatorStatus(string status)
        {
            SetStatus(status, true);
        }

        private void HandleConnected(ulong connectionId)
        {
            if (disposed)
                return;
            if (started)
                return;
            if (role == RoomRole.Host)
            {
                if (connectionId == transport.ServerClientId)
                    return;
                if (remoteConnectionId.HasValue &&
                    remoteConnectionId.Value != connectionId)
                {
                    transport.DisconnectClient(connectionId);
                    return;
                }
                if (!remoteConnectionId.HasValue)
                    reconnectGrantRefreshed = false;
                remoteConnectionId = connectionId;
                SetPhase(UARoomPhase.ValidatingDecks);
                SetStatus("Opponent connected — validating deck", true);
                return;
            }
            if (role != RoomRole.Client || IsConnected)
                return;
            IsConnected = true;
            SetPhase(UARoomPhase.ValidatingDecks);
            if (!transport.SendRoomMessageToServer(UARoomMessage.Deck(
                    1, LocalDeckIdentity, localDeck.CardIds)))
            {
                Fail("Failed to submit deck", false);
                return;
            }
            SetStatus("Connected — waiting for host to validate deck", true);
        }

        private void HandleDisconnected(ulong connectionId)
        {
            if (disposed)
                return;
            if (started)
                return;
            if (role == RoomRole.Host && remoteConnectionId == connectionId)
            {
                remoteConnectionId = null;
                reconnectGrantRefreshed = false;
                deckAccepted[1] = false;
                ready[1] = false;
                SetPhase(UARoomPhase.WaitingForPlayer);
                SetStatus("Client disconnected", true);
            }
            else if (role == RoomRole.Client)
            {
                IsConnected = false;
                deckAccepted[1] = false;
                ready[1] = false;
                SetPhase(UARoomPhase.NotConnected);
                SetStatus("Host disconnected", true);
            }
        }

        private void HandleRoomMessage(ulong sender, UARoomMessage message)
        {
            if (disposed || started &&
                !(role == RoomRole.Client &&
                  sender == transport.ServerClientId &&
                  message?.Kind == UARoomMessageKind.Error &&
                  message.Seat == 1 &&
                  message.Status == SceneLoadFailureStatus &&
                  Status == AwaitingSceneStatus &&
                  Phase == UARoomPhase.InMatch))
                return;
            if (!UARoomMessageCodec.Valid(message))
            {
                Fail("Invalid room message", false);
                return;
            }
            if (role == RoomRole.Host)
                HandleHostMessage(sender, message);
            else if (role == RoomRole.Client)
                HandleClientMessage(sender, message);
        }

        private void HandleHostMessage(ulong sender, UARoomMessage message)
        {
            if (!remoteConnectionId.HasValue ||
                sender != remoteConnectionId.Value || message == null ||
                message.Seat != 1)
            {
                RejectRoomInput(sender, "Invalid room message", false);
                return;
            }
            switch (message.Kind)
            {
                case UARoomMessageKind.Deck:
                    if (hostStateInitialized)
                    {
                        RejectRoomInput(sender, "Match decks are already locked", true);
                        return;
                    }
                    ready[1] = false;
                    deckAccepted[1] = false;
                    remoteDeck = null;
                    try
                    {
                        remoteDeck = remoteDeckFactory(message.CardIds);
                    }
                    catch (Exception)
                    {
                        // Validation failures leave the room available for another deck.
                    }
                    if (remoteDeck == null ||
                        !UADeckIdentity.FromDeck(remoteDeck).Equals(new UADeckIdentity(
                            message.DeckVersion.Value, message.Sha256)) ||
                        !remoteDeck.CardIds.SequenceEqual(message.CardIds))
                    {
                        remoteDeck = null;
                        transport.SendRoomMessage(sender, UARoomMessage.Validation(1, false));
                        RejectRoomInput(sender, "Opponent deck rejected", true);
                        return;
                    }
                    deckAccepted[1] = true;
                    if (!reconnectGrantRefreshed)
                    {
                        reconnectGrantRefreshed = true;
                        coordinator.RefreshReconnectGrant(sender);
                    }
                    SetPhase(UARoomPhase.WaitingForReady);
                    transport.SendRoomMessage(sender,
                        UARoomMessage.Validation(1, true));
                    SetStatus("Opponent deck accepted", true);
                    break;
                case UARoomMessageKind.Ready:
                    if (!deckAccepted[1])
                    {
                        RejectRoomInput(sender, "Deck has not been accepted — cannot ready", true);
                        return;
                    }
                    ready[1] = true;
                    SetStatus("Client ready", true);
                    TryStartMatch();
                    break;
                default:
                    RejectRoomInput(sender, "Invalid client message direction", true);
                    break;
            }
        }

        private void HandleClientMessage(ulong sender, UARoomMessage message)
        {
            if (sender != transport.ServerClientId || message == null)
            {
                Fail("Ignored invalid host message", false);
                return;
            }
            switch (message.Kind)
            {
                case UARoomMessageKind.Validation:
                    if (message.Seat != 1 || message.Accepted != true)
                    {
                        deckAccepted[1] = false;
                        ready[1] = false;
                        Fail("Deck rejected", false);
                        return;
                    }
                    deckAccepted[1] = true;
                    SetPhase(UARoomPhase.WaitingForReady);
                    SetStatus("Deck accepted — ready available", true);
                    break;
                case UARoomMessageKind.Error:
                    if (message.Seat == 1)
                    {
                        if (started)
                        {
                            started = false;
                            SetPhase(UARoomPhase.WaitingForReady);
                        }
                        Fail(message.Status, false);
                    }
                    break;
                case UARoomMessageKind.Start:
                    if (message.Seat != 0 || !deckAccepted[1] || !ready[1])
                    {
                        Fail("Ignored unauthorized start signal", false);
                        return;
                    }
                    started = true;
                    SetPhase(UARoomPhase.InMatch);
                    SetStatus(AwaitingSceneStatus, true);
                    break;
                default:
                    Fail("Invalid host message direction", false);
                    break;
            }
        }

        private void TryStartMatch()
        {
            if (started || role != RoomRole.Host ||
                !deckAccepted[0] || !deckAccepted[1] ||
                !ready[0] || !ready[1] || !remoteConnectionId.HasValue)
                return;
            SetPhase(UARoomPhase.InMatch);
            if (!hostStateInitialized)
            {
                try
                {
                    hostStateInitialized = coordinator.InitializeHostState(
                        hostStateFactory(localDeck, remoteDeck));
                }
                catch (Exception)
                {
                    hostStateInitialized = false;
                }
                if (!hostStateInitialized)
                {
                    SetPhase(UARoomPhase.WaitingForReady);
                    Fail("Cannot create the host match", false);
                    return;
                }
            }
            if (!transport.SendRoomMessage(remoteConnectionId.Value,
                    UARoomMessage.Start(0)))
            {
                SetPhase(UARoomPhase.WaitingForReady);
                Fail("Failed to send start signal — both players remain in room", false);
                return;
            }
            if (!transport.TryLoadScene(BattleSceneName))
            {
                transport.SendRoomMessage(remoteConnectionId.Value,
                    UARoomMessage.Error(1,
                        SceneLoadFailureStatus));
                SetPhase(UARoomPhase.WaitingForReady);
                Fail(SceneLoadFailureStatus, false);
                return;
            }
            started = true;
            SetStatus("Both players ready — starting match", true);
            MatchStarting?.Invoke();
        }

        private void RejectRoomInput(ulong sender, string status,
            bool reply)
        {
            if (reply && remoteConnectionId == sender)
                transport.SendRoomMessage(sender,
                    UARoomMessage.Error(1, status));
            Fail(status, false);
        }

        private bool Fail(string status, bool result)
        {
            SetStatus(status, true);
            return result;
        }

        private void SetStatus(string status, bool notify)
        {
            Status = status;
            if (notify)
                StatusChanged?.Invoke(status);
        }

        private void SetPhase(UARoomPhase phase)
        {
            if (Phase == phase)
                return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        private static bool ValidAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address) ||
                address.Trim() != address || address.Length > 255)
                return false;
            return Uri.CheckHostName(address) != UriHostNameType.Unknown;
        }

        private static int CreateHostSeed()
        {
            byte[] bytes = new byte[4];
            using (RandomNumberGenerator random =
                RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            int seed = BitConverter.ToInt32(bytes, 0) & int.MaxValue;
            return seed == 0 ? 1 : seed;
        }

        private enum RoomRole
        {
            None,
            Host,
            Client
        }
    }
}
