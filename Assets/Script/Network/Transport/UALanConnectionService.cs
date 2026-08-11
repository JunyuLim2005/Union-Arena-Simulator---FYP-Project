using System;
using FYP.UA.MatchCore;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace FYP.UA.Networking
{
    internal interface IUANetworkStarter
    {
        bool StartHost();
        bool StartClient();
    }

    internal interface IUALanTransport : IDisposable
    {
        ulong ServerClientId { get; }
        bool IsHost { get; }
        bool IsClient { get; }

        event Action<ulong> ClientConnected;
        event Action<ulong> ClientDisconnected;
        event Action<ulong, byte[]> CommandReceived;
        event Action<byte[]> SnapshotReceived;
        event Action<byte[]> RejectionReceived;

        bool StartHost(ushort port);
        bool StartClient(string address, ushort port);
        bool SendCommandToServer(byte[] payload);
        void SendSnapshot(ulong clientId, byte[] payload);
        void SendRejection(ulong clientId, byte[] payload);
        void DisconnectClient(ulong clientId);
    }

    public sealed class UALanConnectionService : IUALanTransport
    {
        private const string CommandMessage = "fyp.ua.command.v1";
        private const string SnapshotMessage = "fyp.ua.snapshot.v1";
        private const string RejectionMessage = "fyp.ua.rejection.v1";

        private readonly NetworkManager networkManager;
        private readonly UnityTransport unityTransport;
        private readonly IUANetworkStarter starter;
        private bool hooked;
        private bool disposed;

        public UALanConnectionService(NetworkManager networkManager)
            : this(networkManager, FindTransport(networkManager),
                networkManager == null
                    ? null
                    : new NetworkManagerStarter(networkManager))
        {
        }

        internal UALanConnectionService(NetworkManager networkManager,
            UnityTransport unityTransport, IUANetworkStarter starter)
        {
            this.networkManager = networkManager;
            this.unityTransport = unityTransport;
            this.starter = starter;
        }

        public ulong ServerClientId => NetworkManager.ServerClientId;
        public bool IsHost => networkManager != null && networkManager.IsHost;
        public bool IsClient => networkManager != null &&
            networkManager.IsClient;

        public event Action<ulong> ClientConnected;
        public event Action<ulong> ClientDisconnected;
        public event Action<ulong, byte[]> CommandReceived;
        public event Action<byte[]> SnapshotReceived;
        public event Action<byte[]> RejectionReceived;

        public bool StartHost(ushort port)
        {
            if (!CanStart(port))
                return false;
            unityTransport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            if (!starter.StartHost())
                return false;
            Hook();
            return true;
        }

        public bool StartClient(string address, ushort port)
        {
            if (!CanStart(port) || !ValidAddress(address))
                return false;
            unityTransport.SetConnectionData(address.Trim(), port);
            if (!starter.StartClient())
                return false;
            Hook();
            return true;
        }

        public bool SendCommandToServer(byte[] payload)
        {
            return Send(CommandMessage, NetworkManager.ServerClientId,
                payload);
        }

        public void SendSnapshot(ulong clientId, byte[] payload)
        {
            Send(SnapshotMessage, clientId, payload);
        }

        public void SendRejection(ulong clientId, byte[] payload)
        {
            Send(RejectionMessage, clientId, payload);
        }

        public void DisconnectClient(ulong clientId)
        {
            if (!disposed && networkManager != null && networkManager.IsHost &&
                clientId != NetworkManager.ServerClientId)
                networkManager.DisconnectClient(clientId);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            if (!hooked || networkManager == null)
                return;
            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            CustomMessagingManager messaging =
                networkManager.CustomMessagingManager;
            if (messaging != null)
            {
                messaging.UnregisterNamedMessageHandler(CommandMessage);
                messaging.UnregisterNamedMessageHandler(SnapshotMessage);
                messaging.UnregisterNamedMessageHandler(RejectionMessage);
            }
            hooked = false;
        }

        private bool CanStart(ushort port)
        {
            if (disposed || port == 0 || networkManager == null ||
                unityTransport == null || starter == null ||
                networkManager.IsListening)
                return false;
            if (networkManager.NetworkConfig == null)
                networkManager.NetworkConfig = new NetworkConfig();
            networkManager.NetworkConfig.NetworkTransport = unityTransport;
            return true;
        }

        private void Hook()
        {
            if (hooked)
                return;
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            CustomMessagingManager messaging =
                networkManager.CustomMessagingManager;
            if (messaging != null)
            {
                messaging.RegisterNamedMessageHandler(CommandMessage,
                    (sender, reader) => ReadPayload(reader, payload =>
                        CommandReceived?.Invoke(sender, payload), true));
                messaging.RegisterNamedMessageHandler(SnapshotMessage,
                    (_, reader) => ReadPayload(reader, payload =>
                        SnapshotReceived?.Invoke(payload), false));
                messaging.RegisterNamedMessageHandler(RejectionMessage,
                    (_, reader) => ReadPayload(reader, payload =>
                        RejectionReceived?.Invoke(payload), false));
            }
            hooked = true;
        }

        private bool Send(string messageName, ulong clientId, byte[] payload)
        {
            if (disposed || networkManager == null ||
                !networkManager.IsListening || payload == null ||
                payload.Length == 0 ||
                payload.Length > NetworkDtoMapper.MaximumPayloadBytes)
                return false;
            using var writer = new FastBufferWriter(payload.Length,
                Allocator.Temp);
            writer.WriteBytesSafe(payload);
            networkManager.CustomMessagingManager.SendNamedMessage(
                messageName, clientId, writer, NetworkDelivery.ReliableSequenced);
            return true;
        }

        private static void ReadPayload(FastBufferReader reader,
            Action<byte[]> receiver, bool reportInvalid)
        {
            int length = reader.Length - reader.Position;
            if (length <= 0 || length > NetworkDtoMapper.MaximumPayloadBytes)
            {
                if (reportInvalid)
                    receiver(null);
                return;
            }
            var payload = new byte[length];
            try
            {
                reader.ReadBytesSafe(ref payload, length);
                receiver(payload);
            }
            catch (OverflowException)
            {
                if (reportInvalid)
                    receiver(null);
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            ClientConnected?.Invoke(clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            ClientDisconnected?.Invoke(clientId);
        }

        private static UnityTransport FindTransport(NetworkManager manager)
        {
            if (manager == null)
                return null;
            return manager.NetworkConfig?.NetworkTransport as UnityTransport ??
                manager.GetComponent<UnityTransport>();
        }

        private static bool ValidAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address) ||
                address.Length > 255 || address.Trim() != address)
                return false;
            return Uri.CheckHostName(address) != UriHostNameType.Unknown;
        }

        private sealed class NetworkManagerStarter : IUANetworkStarter
        {
            private readonly NetworkManager manager;

            internal NetworkManagerStarter(NetworkManager manager)
            {
                this.manager = manager;
            }

            public bool StartHost() => manager.StartHost();
            public bool StartClient() => manager.StartClient();
        }
    }
}
