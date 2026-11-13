using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

namespace FYP.UA.Networking
{
    public sealed class UANetworkCoordinator : IDisposable
    {
        private readonly IUANetworkTransport transport;
        private MatchState hostState;
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();
        private readonly Dictionary<ulong, PlayerId> seatsByConnection =
            new Dictionary<ulong, PlayerId>();
        private readonly HashSet<int> reservedSeats = new HashSet<int>();
        private readonly HashSet<ulong> unboundConnections =
            new HashSet<ulong>();
        private readonly UAReconnectService reconnectService;
        private string clientReconnectToken;
        private PlayerSnapshot latestSnapshot;
        private IReadOnlyList<MatchEvent> latestEvents =
            Array.Empty<MatchEvent>();
        private bool latestSnapshotIsRecovery;
        private bool awaitingClientRecovery;
        private DateTimeOffset? clientRecoveryDeadline;
        private DateTimeOffset? nextClientReconnectAttempt;
        private bool disposed;

        public UANetworkCoordinator(
            UALanConnectionService connectionService,
            MatchState hostState)
            : this((IUANetworkTransport)connectionService, hostState)
        {
        }

        internal UANetworkCoordinator(
            IUANetworkTransport transport,
            MatchState hostState)
            : this(transport, hostState, new UAReconnectService())
        {
        }

        internal UANetworkCoordinator(IUANetworkTransport transport,
            MatchState hostState, UAReconnectService reconnectService)
        {
            this.transport = transport ??
                throw new ArgumentNullException(nameof(transport));
            this.hostState = hostState;
            this.reconnectService = reconnectService ??
                throw new ArgumentNullException(nameof(reconnectService));
            transport.ClientConnected += HandleConnected;
            transport.ClientDisconnected += HandleDisconnected;
            transport.CommandReceived += HandleCommand;
            transport.SnapshotReceived += HandleSnapshot;
            transport.RejectionReceived += HandleRejection;
            transport.ReconnectMessageReceived += HandleReconnectMessage;
            ConnectionStatus = "Not connected";
        }

        public event Action<PlayerSnapshot, IReadOnlyList<MatchEvent>>
            SnapshotReceived;

        public event Action<RejectReason> CommandRejected;

        public event Action<PlayerSnapshot> RecoverySnapshotReceived;

        public event Action<string> ConnectionStatusChanged;

        public bool IsMatchPaused { get; private set; }

        public bool IsMatchEndedSafely { get; private set; }

        public string ConnectionStatus { get; private set; }

        public bool StartHost(ushort port)
        {
            if (disposed || !transport.StartHost(port))
                return false;
            AssignHostSeat();
            SetConnectionStatus("Host connected");
            return true;
        }

        internal bool InitializeHostState(MatchState state)
        {
            if (disposed || !transport.IsHost || state == null || hostState != null)
                return false;
            hostState = state;
            return true;
        }

        public bool AttachHost()
        {
            if (disposed || !transport.AttachHost())
                return false;
            AssignHostSeat();
            SetConnectionStatus("Host connected");
            return true;
        }

        public bool AttachClient()
        {
            if (disposed)
                return false;
            SetConnectionStatus("Connecting to host");
            return transport.AttachClient();
        }

        internal bool RefreshReconnectGrant(ulong connectionId)
        {
            if (disposed || !transport.IsHost ||
                !seatsByConnection.TryGetValue(connectionId, out PlayerId player) ||
                player.Value != 1)
                return false;
            ReconnectGrant grant = reconnectService.Issue(
                player, TimeSpan.FromSeconds(30));
            return transport.SendReconnect(connectionId,
                UAReconnectMessage.Grant(grant.Token));
        }

        public bool StartClient(string address, ushort port)
        {
            bool started = !disposed && transport.StartClient(address, port);
            if (started)
                SetConnectionStatus("Connecting to host");
            return started;
        }

        public bool Submit(MatchCommandEnvelope command)
        {
            if (disposed || command == null || IsMatchPaused ||
                IsMatchEndedSafely || transport.IsHost && hostState == null)
                return false;
            try
            {
                byte[] payload = NetworkDtoMapper.SerializeCommand(command);
                if (transport.IsHost && seatsByConnection.TryGetValue(
                        transport.ServerClientId, out _))
                {
                    HandleCommand(transport.ServerClientId, payload);
                    return true;
                }
                return transport.IsClient &&
                    transport.SendCommandToServer(payload);
            }
            catch (Exception exception) when (exception is ArgumentException ||
                exception is InvalidOperationException ||
                exception is OverflowException)
            {
                return false;
            }
        }

        public bool Submit(MatchCommand command)
        {
            if (command == null)
                return false;
            string matchId = hostState?.MatchId ?? latestSnapshot?.MatchId;
            long revision = hostState?.Revision ??
                latestSnapshot?.Revision ?? -1;
            if (string.IsNullOrWhiteSpace(matchId) || revision < 0)
                return false;
            return Submit(new MatchCommandEnvelope(matchId,
                "net-" + Guid.NewGuid().ToString("N"), revision, command));
        }

        internal bool TryGetSeat(ulong connectionId, out PlayerId seat)
        {
            return seatsByConnection.TryGetValue(connectionId, out seat);
        }

        public bool TryGetLatestSnapshot(out PlayerSnapshot snapshot,
            out IReadOnlyList<MatchEvent> events, out bool isRecovery)
        {
            snapshot = latestSnapshot;
            events = latestEvents;
            isRecovery = latestSnapshotIsRecovery;
            return snapshot != null;
        }

        public bool RequestSnapshot(long lastKnownRevision)
        {
            if (disposed || IsMatchEndedSafely || !transport.IsClient ||
                transport.IsHost || lastKnownRevision < 0 ||
                string.IsNullOrEmpty(clientReconnectToken))
                return false;
            IsMatchPaused = true;
            SetConnectionStatus("Connection interrupted — reconnecting");
            return transport.SendReconnectToServer(
                UAReconnectMessage.Request(clientReconnectToken,
                    lastKnownRevision));
        }

        public void Tick()
        {
            if (!disposed && !IsMatchEndedSafely && !transport.IsHost &&
                IsMatchPaused && clientRecoveryDeadline.HasValue &&
                reconnectService.UtcNow > clientRecoveryDeadline.Value)
            {
                awaitingClientRecovery = false;
                clientRecoveryDeadline = null;
                nextClientReconnectAttempt = null;
                IsMatchEndedSafely = true;
                SetConnectionStatus("Host disconnected — match ended");
                return;
            }
            if (!disposed && !IsMatchEndedSafely && !transport.IsHost &&
                awaitingClientRecovery && nextClientReconnectAttempt.HasValue &&
                reconnectService.UtcNow >= nextClientReconnectAttempt.Value)
            {
                nextClientReconnectAttempt = null;
                if (!transport.RestartClient())
                    ScheduleClientReconnect();
            }
            if (disposed || IsMatchEndedSafely || !transport.IsHost ||
                !IsMatchPaused || !reconnectService.IsExpired(new PlayerId(1)))
                return;
            IsMatchEndedSafely = true;
            SetConnectionStatus("Reconnect timed out — match ended safely");
            foreach (ulong connection in unboundConnections.ToArray())
            {
                transport.SendReconnect(connection, UAReconnectMessage.End(
                    "Reconnect timed out — match ended safely"));
                transport.DisconnectClient(connection);
            }
            unboundConnections.Clear();
        }

        private void ScheduleClientReconnect()
        {
            if (awaitingClientRecovery && !IsMatchEndedSafely &&
                !nextClientReconnectAttempt.HasValue)
                nextClientReconnectAttempt = reconnectService.UtcNow +
                    TimeSpan.FromSeconds(1);
        }

        public void PublishCurrentSnapshots()
        {
            if (disposed || !transport.IsHost || hostState == null ||
                IsMatchPaused || IsMatchEndedSafely)
                return;
            foreach (KeyValuePair<ulong, PlayerId> recipient in
                seatsByConnection.OrderBy(pair => pair.Value.Value))
            {
                SendSnapshot(recipient.Key, recipient.Value,
                    Array.Empty<MatchEvent>());
            }
        }

        public void EndMatch(string status)
        {
            if (disposed || IsMatchEndedSafely || !transport.IsHost ||
                string.IsNullOrWhiteSpace(status))
                return;
            IsMatchPaused = true;
            IsMatchEndedSafely = true;
            SetConnectionStatus(status);
            IEnumerable<ulong> recipients = seatsByConnection
                .Where(pair => pair.Value.Value == 1)
                .Select(pair => pair.Key)
                .Concat(unboundConnections)
                .Distinct();
            foreach (ulong recipient in recipients)
            {
                transport.SendReconnect(recipient, UAReconnectMessage.End(
                    status));
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            transport.ClientConnected -= HandleConnected;
            transport.ClientDisconnected -= HandleDisconnected;
            transport.CommandReceived -= HandleCommand;
            transport.SnapshotReceived -= HandleSnapshot;
            transport.RejectionReceived -= HandleRejection;
            transport.ReconnectMessageReceived -= HandleReconnectMessage;
        }

        private void AssignHostSeat()
        {
            ulong hostId = transport.ServerClientId;
            if (seatsByConnection.ContainsKey(hostId))
                return;
            var seat = new PlayerId(0);
            seatsByConnection[hostId] = seat;
            reservedSeats.Add(seat.Value);
        }

        private void HandleConnected(ulong connectionId)
        {
            if (disposed)
                return;
            if (!transport.IsHost)
            {
                if (transport.IsClient && awaitingClientRecovery &&
                    connectionId == transport.ServerClientId)
                {
                    nextClientReconnectAttempt = null;
                    if (!RequestSnapshot(latestSnapshot?.Revision ?? 0))
                        ScheduleClientReconnect();
                }
                return;
            }
            if (seatsByConnection.ContainsKey(connectionId))
                return;
            if (connectionId == transport.ServerClientId)
            {
                AssignHostSeat();
                return;
            }
            if (!reservedSeats.Contains(1))
            {
                var seat = new PlayerId(1);
                seatsByConnection[connectionId] = seat;
                reservedSeats.Add(seat.Value);
                ReconnectGrant grant = reconnectService.Issue(seat,
                    TimeSpan.FromSeconds(30));
                transport.SendReconnect(connectionId,
                    UAReconnectMessage.Grant(grant.Token));
                return;
            }
            if (IsMatchPaused && !IsMatchEndedSafely &&
                unboundConnections.Count == 0)
            {
                unboundConnections.Add(connectionId);
                return;
            }
            Reject(connectionId, RejectReason.InvalidCommand);
            transport.DisconnectClient(connectionId);
        }

        private void HandleDisconnected(ulong connectionId)
        {
            if (disposed)
                return;
            unboundConnections.Remove(connectionId);
            if (transport.IsHost && seatsByConnection.TryGetValue(connectionId,
                    out PlayerId player) && player.Value == 1)
            {
                seatsByConnection.Remove(connectionId);
                if (hostState == null)
                {
                    reservedSeats.Remove(player.Value);
                    SetConnectionStatus("Client disconnected");
                    return;
                }
                reconnectService.Activate(player);
                IsMatchPaused = true;
                SetConnectionStatus("Client disconnected — waiting for reconnect");
                return;
            }
            seatsByConnection.Remove(connectionId);
            if (!transport.IsHost && connectionId == transport.ServerClientId)
            {
                IsMatchPaused = true;
                if (IsMatchEndedSafely)
                    return;
                if (string.IsNullOrEmpty(clientReconnectToken))
                {
                    IsMatchEndedSafely = true;
                    SetConnectionStatus("Host disconnected");
                    return;
                }
                if (awaitingClientRecovery)
                {
                    // NGO/Relay shutdown can repeat this callback while reconnecting.
                    ScheduleClientReconnect();
                    return;
                }
                awaitingClientRecovery = true;
                clientRecoveryDeadline = reconnectService.UtcNow +
                    TimeSpan.FromSeconds(30);
                SetConnectionStatus("Connection interrupted — reconnecting");
                if (!transport.RestartClient())
                    ScheduleClientReconnect();
            }
        }

        private void HandleCommand(ulong senderConnectionId, byte[] payload)
        {
            if (disposed || !transport.IsHost)
                return;
            if (hostState == null || IsMatchPaused || IsMatchEndedSafely)
            {
                Reject(senderConnectionId, RejectReason.InvalidState);
                return;
            }
            if (!seatsByConnection.TryGetValue(senderConnectionId,
                    out PlayerId authenticatedPlayer))
            {
                Reject(senderConnectionId, RejectReason.InvalidCommand);
                return;
            }
            if (!NetworkDtoMapper.TryDeserializeCommand(payload,
                    out MatchCommandEnvelope command))
            {
                Reject(senderConnectionId, RejectReason.InvalidCommand);
                return;
            }

            CommandResult result = processor.Process(hostState,
                authenticatedPlayer, command);
            if (!result.Accepted)
            {
                Reject(senderConnectionId, result.Reason);
                if (RequiresRefresh(result.Reason))
                    SendSnapshot(senderConnectionId, authenticatedPlayer,
                        Array.Empty<MatchEvent>());
                return;
            }

            foreach (KeyValuePair<ulong, PlayerId> recipient in
                seatsByConnection.OrderBy(pair => pair.Value.Value))
            {
                IReadOnlyList<MatchEvent> safeEvents =
                    BuildSafeEvents(result.Events);
                SendSnapshot(recipient.Key, recipient.Value, safeEvents);
            }
        }

        private void SendSnapshot(ulong connectionId, PlayerId viewer,
            IReadOnlyList<MatchEvent> safeEvents)
        {
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                hostState, viewer);
            if (SnapshotPrivacyScanner.Scan(snapshot, hostState, viewer)
                .Count != 0)
            {
                Reject(connectionId, RejectReason.InvalidState);
                return;
            }
            transport.SendSnapshot(connectionId,
                NetworkDtoMapper.SerializeSnapshot(snapshot, viewer,
                    safeEvents));
        }

        private void Reject(ulong connectionId, RejectReason reason)
        {
            transport.SendRejection(connectionId,
                NetworkDtoMapper.SerializeRejection(reason));
        }

        private void HandleSnapshot(ulong senderConnectionId, byte[] payload)
        {
            if (disposed || senderConnectionId != transport.ServerClientId ||
                !NetworkDtoMapper.TryDeserializeSnapshot(payload,
                    out PlayerSnapshot snapshot,
                    out IReadOnlyList<MatchEvent> events))
                return;
            latestSnapshot = snapshot;
            latestEvents = events ?? Array.Empty<MatchEvent>();
            latestSnapshotIsRecovery = false;
            SnapshotReceived?.Invoke(snapshot, events);
        }

        private void HandleRejection(ulong senderConnectionId, byte[] payload)
        {
            if (disposed || senderConnectionId != transport.ServerClientId ||
                !NetworkDtoMapper.TryDeserializeRejection(payload,
                    out RejectReason reason))
                return;
            CommandRejected?.Invoke(reason);
        }

        private void HandleReconnectMessage(ulong senderConnectionId,
            UAReconnectMessage message)
        {
            if (disposed)
                return;
            if (transport.IsHost)
            {
                HandleHostReconnect(senderConnectionId, message);
                return;
            }
            if (senderConnectionId != transport.ServerClientId ||
                message == null)
                return;
            switch (message.Kind)
            {
                case UAReconnectMessageKind.Grant:
                    clientReconnectToken = message.Token;
                    break;
                case UAReconnectMessageKind.Result:
                    if (message.Accepted == true)
                    {
                        clientReconnectToken = message.Token;
                        SetConnectionStatus("Restoring match");
                    }
                    else
                    {
                        IsMatchEndedSafely = true;
                        IsMatchPaused = true;
                        SetConnectionStatus(message.Status ?? "Invalid token");
                    }
                    break;
                case UAReconnectMessageKind.Recovery:
                    if (!NetworkDtoMapper.TryDeserializeSnapshot(
                            message.SnapshotPayload,
                            out PlayerSnapshot snapshot, out _))
                    {
                        IsMatchEndedSafely = true;
                        SetConnectionStatus("Invalid recovery snapshot — match ended");
                        return;
                    }
                    latestSnapshot = snapshot;
                    latestEvents = Array.Empty<MatchEvent>();
                    latestSnapshotIsRecovery = true;
                    RecoverySnapshotReceived?.Invoke(snapshot);
                    awaitingClientRecovery = false;
                    clientRecoveryDeadline = null;
                    nextClientReconnectAttempt = null;
                    IsMatchPaused = false;
                    SetConnectionStatus("Reconnected");
                    break;
                case UAReconnectMessageKind.End:
                    awaitingClientRecovery = false;
                    clientRecoveryDeadline = null;
                    nextClientReconnectAttempt = null;
                    IsMatchPaused = true;
                    IsMatchEndedSafely = true;
                    SetConnectionStatus(message.Status);
                    break;
            }
        }

        private void HandleHostReconnect(ulong senderConnectionId,
            UAReconnectMessage message)
        {
            if (!IsMatchPaused || IsMatchEndedSafely || message == null ||
                message.Kind != UAReconnectMessageKind.Request ||
                !unboundConnections.Contains(senderConnectionId) ||
                hostState == null || !message.LastKnownRevision.HasValue ||
                message.LastKnownRevision.Value < 0 ||
                message.LastKnownRevision.Value > hostState.Revision)
            {
                RejectReconnect(senderConnectionId,
                    message?.LastKnownRevision > hostState?.Revision
                        ? "Invalid snapshot revision"
                        : "Invalid token");
                return;
            }

            ReconnectResult result = reconnectService.TryRebind(message.Token,
                senderConnectionId);
            if (!result.Accepted || result.Player.Value != 1)
            {
                RejectReconnect(senderConnectionId, "Invalid token");
                return;
            }

            unboundConnections.Remove(senderConnectionId);
            seatsByConnection[senderConnectionId] = result.Player;
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(hostState,
                result.Player);
            if (SnapshotPrivacyScanner.Scan(snapshot, hostState,
                    result.Player).Count != 0)
            {
                seatsByConnection.Remove(senderConnectionId);
                IsMatchEndedSafely = true;
                SetConnectionStatus("Recovery snapshot failed privacy checks — match ended");
                transport.DisconnectClient(senderConnectionId);
                return;
            }
            bool resultSent = transport.SendReconnect(senderConnectionId,
                UAReconnectMessage.Result(true, "Reconnected",
                    result.NextGrant.Token));
            if (!resultSent || !ConnectionOwnsSeat(senderConnectionId,
                    result.Player))
            {
                FailRebindDelivery(senderConnectionId);
                return;
            }
            bool snapshotSent = transport.SendReconnect(senderConnectionId,
                UAReconnectMessage.Recovery(NetworkDtoMapper.SerializeSnapshot(
                    snapshot, result.Player, Array.Empty<MatchEvent>())));
            if (!snapshotSent || !ConnectionOwnsSeat(senderConnectionId,
                    result.Player))
            {
                FailRebindDelivery(senderConnectionId);
                return;
            }
            IsMatchPaused = false;
            SetConnectionStatus("Reconnected");
        }

        private bool ConnectionOwnsSeat(ulong connectionId, PlayerId player) =>
            seatsByConnection.TryGetValue(connectionId, out PlayerId mapped) &&
            mapped.Equals(player);

        private void FailRebindDelivery(ulong connectionId)
        {
            seatsByConnection.Remove(connectionId);
            unboundConnections.Remove(connectionId);
            IsMatchEndedSafely = true;
            IsMatchPaused = true;
            SetConnectionStatus("Failed to send recovery messages — match ended");
            transport.DisconnectClient(connectionId);
        }

        private void RejectReconnect(ulong senderConnectionId, string status)
        {
            unboundConnections.Remove(senderConnectionId);
            transport.SendReconnect(senderConnectionId,
                UAReconnectMessage.Result(false, status));
            transport.DisconnectClient(senderConnectionId);
        }

        private void SetConnectionStatus(string status)
        {
            ConnectionStatus = status;
            ConnectionStatusChanged?.Invoke(status);
        }

        private static bool RequiresRefresh(RejectReason reason)
        {
            return reason == RejectReason.DuplicateAction ||
                reason == RejectReason.StaleRevision ||
                reason == RejectReason.FutureRevision;
        }

        private static IReadOnlyList<MatchEvent> BuildSafeEvents(
            IReadOnlyList<MatchEvent> events)
        {
            return events.Select(item => new MatchEvent(item.Revision,
                item.EventIndex, item.EventType,
                SafePayload(item.EventType, item.Payload))).ToArray();
        }

        private static string SafePayload(MatchEventType type, string payload)
        {
            switch (type)
            {
                case MatchEventType.HandLimitResolved:
                case MatchEventType.LifeCardsSelected:
                case MatchEventType.LifeTriggersOrdered:
                case MatchEventType.TriggerChoiceResolved:
                case MatchEventType.EffectChoiceResolved:
                case MatchEventType.CardsRevealed:
                    return string.Empty;
                case MatchEventType.CardsReturnedToDeck:
                    return payload ?? string.Empty;
                default:
                    return payload ?? string.Empty;
            }
        }
    }
}
