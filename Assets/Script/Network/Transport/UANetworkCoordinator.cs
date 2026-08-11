using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

namespace FYP.UA.Networking
{
    public sealed class UANetworkCoordinator : IDisposable
    {
        private readonly IUALanTransport transport;
        private readonly MatchState hostState;
        private readonly MatchCommandProcessor processor =
            new MatchCommandProcessor();
        private readonly Dictionary<ulong, PlayerId> seatsByConnection =
            new Dictionary<ulong, PlayerId>();
        private readonly HashSet<int> reservedSeats = new HashSet<int>();
        private bool disposed;

        public UANetworkCoordinator(
            UALanConnectionService connectionService,
            MatchState hostState)
            : this((IUALanTransport)connectionService, hostState)
        {
        }

        internal UANetworkCoordinator(
            IUALanTransport transport,
            MatchState hostState)
        {
            this.transport = transport ??
                throw new ArgumentNullException(nameof(transport));
            this.hostState = hostState;
            transport.ClientConnected += HandleConnected;
            transport.ClientDisconnected += HandleDisconnected;
            transport.CommandReceived += HandleCommand;
            transport.SnapshotReceived += HandleSnapshot;
            transport.RejectionReceived += HandleRejection;
        }

        public event Action<PlayerSnapshot, IReadOnlyList<MatchEvent>>
            SnapshotReceived;

        public event Action<RejectReason> CommandRejected;

        public bool StartHost(ushort port)
        {
            if (disposed || hostState == null || !transport.StartHost(port))
                return false;
            AssignHostSeat();
            return true;
        }

        public bool StartClient(string address, ushort port)
        {
            return !disposed && transport.StartClient(address, port);
        }

        public bool Submit(MatchCommandEnvelope command)
        {
            if (disposed || command == null)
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

        internal bool TryGetSeat(ulong connectionId, out PlayerId seat)
        {
            return seatsByConnection.TryGetValue(connectionId, out seat);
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
            if (disposed || !transport.IsHost ||
                seatsByConnection.ContainsKey(connectionId))
                return;
            if (!reservedSeats.Contains(1))
            {
                var seat = new PlayerId(1);
                seatsByConnection[connectionId] = seat;
                reservedSeats.Add(seat.Value);
                return;
            }
            Reject(connectionId, RejectReason.InvalidCommand);
            transport.DisconnectClient(connectionId);
        }

        private void HandleDisconnected(ulong connectionId)
        {
            if (disposed)
                return;
            seatsByConnection.Remove(connectionId);
        }

        private void HandleCommand(ulong senderConnectionId, byte[] payload)
        {
            if (disposed || !transport.IsHost || hostState == null)
                return;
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
                default:
                    return payload ?? string.Empty;
            }
        }
    }
}
