using System;
using System.Collections;
using FYP.UA.MatchCore;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine.SceneManagement;

namespace FYP.UA.Networking
{
    internal interface IUANetworkStarter
    {
        bool StartHost();
        bool StartClient();
    }

    internal interface IUAClientRestartStarter : IDisposable
    {
        event Action ClientStopped;
        void Shutdown();
    }

    internal interface IUANamedMessageChannel
    {
        void Register(string name,
            CustomMessagingManager.HandleNamedMessageDelegate handler);
        void Unregister(string name);
        void Send(string name, ulong clientId, FastBufferWriter writer,
            NetworkDelivery delivery);
    }

    internal interface IUANgoSceneAdapter
    {
        SceneEventProgressStatus LoadScene(string sceneName,
            LoadSceneMode mode);
    }

    internal interface IUANetworkTransport : IDisposable
    {
        ulong ServerClientId { get; }
        bool IsHost { get; }
        bool IsClient { get; }

        event Action<ulong> ClientConnected;
        event Action<ulong> ClientDisconnected;
        event Action<ulong, byte[]> CommandReceived;
        event Action<ulong, byte[]> SnapshotReceived;
        event Action<ulong, byte[]> RejectionReceived;
        event Action<ulong, UAReconnectMessage> ReconnectMessageReceived;

        bool StartHost(ushort port);
        bool StartClient(string address, ushort port);
        bool AttachHost();
        bool AttachClient();
        void SetExternalReconnectHandler(Func<bool> handler);
        bool SendCommandToServer(byte[] payload);
        void SendSnapshot(ulong clientId, byte[] payload);
        void SendRejection(ulong clientId, byte[] payload);
        bool SendReconnectToServer(UAReconnectMessage message);
        bool SendReconnect(ulong clientId, UAReconnectMessage message);
        bool RestartClient();
        void DisconnectClient(ulong clientId);
    }

    public sealed class UALanConnectionService : IUANetworkTransport,
        IUARoomTransport
    {
        private const string CommandMessage = "fyp.ua.command.v1";
        private const string SnapshotMessage = "fyp.ua.snapshot.v1";
        private const string RejectionMessage = "fyp.ua.rejection.v1";
        private const string RoomMessage = "fyp.ua.room.v1";
        private const string ReconnectMessage = "fyp.ua.reconnect.v1";

        private readonly NetworkManager networkManager;
        private readonly UnityTransport unityTransport;
        private readonly IUANetworkStarter starter;
        private readonly IUANamedMessageChannel injectedChannel;
        private readonly IUANgoSceneAdapter sceneAdapter;
        private IUANamedMessageChannel channel;
        private event Action<ulong> clientConnected;
        private event Action<ulong> clientDisconnected;
        private event Action<ulong, byte[]> commandReceived;
        private event Action<ulong, byte[]> snapshotReceived;
        private event Action<ulong, byte[]> rejectionReceived;
        private event Action<ulong, UAReconnectMessage>
            reconnectMessageReceived;
        private event Action<ulong, UARoomMessage> roomMessageReceived;
        private bool hooked;
        private bool disposed;
        private bool restartingClient;
        private bool clientConnectionStopped;
        private bool ownsNetworkLifecycle;
        private Func<bool> externalReconnectHandler;
        private string clientAddress;
        private ushort clientPort;
        private ConnectionRole role;

        public UALanConnectionService(NetworkManager networkManager)
            : this(networkManager, FindTransport(networkManager),
                networkManager == null
                    ? null
                    : new NetworkManagerStarter(networkManager), null,
                networkManager == null
                    ? null
                    : new NetworkManagerSceneAdapter(networkManager))
        {
        }

        internal UALanConnectionService(NetworkManager networkManager,
            UnityTransport unityTransport, IUANetworkStarter starter)
            : this(networkManager, unityTransport, starter, null,
                networkManager == null
                    ? null
                    : new NetworkManagerSceneAdapter(networkManager))
        {
        }

        internal UALanConnectionService(NetworkManager networkManager,
            UnityTransport unityTransport, IUANetworkStarter starter,
            IUANamedMessageChannel namedMessageChannel)
            : this(networkManager, unityTransport, starter,
                namedMessageChannel, networkManager == null
                    ? null
                    : new NetworkManagerSceneAdapter(networkManager))
        {
        }

        internal static UALanConnectionService CreateWithInjectedChannel(
            NetworkManager networkManager, IUANamedMessageChannel channel)
        {
            return new UALanConnectionService(networkManager,
                FindTransport(networkManager),
                networkManager == null
                    ? null
                    : new NetworkManagerStarter(networkManager), channel,
                networkManager == null
                    ? null
                    : new NetworkManagerSceneAdapter(networkManager));
        }

        internal UALanConnectionService(NetworkManager networkManager,
            UnityTransport unityTransport, IUANetworkStarter starter,
            IUANamedMessageChannel namedMessageChannel,
            IUANgoSceneAdapter sceneAdapter)
        {
            this.networkManager = networkManager;
            this.unityTransport = unityTransport;
            this.starter = starter;
            injectedChannel = namedMessageChannel;
            this.sceneAdapter = sceneAdapter;
            if (starter is IUAClientRestartStarter restartStarter)
                restartStarter.ClientStopped += HandleClientStopped;
        }

        ulong IUANetworkTransport.ServerClientId => NetworkManager.ServerClientId;
        bool IUANetworkTransport.IsHost => role == ConnectionRole.Host;
        bool IUANetworkTransport.IsClient => role == ConnectionRole.Client;

        event Action<ulong> IUANetworkTransport.ClientConnected
        {
            add => clientConnected += value;
            remove => clientConnected -= value;
        }

        event Action<ulong> IUANetworkTransport.ClientDisconnected
        {
            add => clientDisconnected += value;
            remove => clientDisconnected -= value;
        }

        event Action<ulong, byte[]> IUANetworkTransport.CommandReceived
        {
            add => commandReceived += value;
            remove => commandReceived -= value;
        }

        event Action<ulong, byte[]> IUANetworkTransport.SnapshotReceived
        {
            add => snapshotReceived += value;
            remove => snapshotReceived -= value;
        }

        event Action<ulong, byte[]> IUANetworkTransport.RejectionReceived
        {
            add => rejectionReceived += value;
            remove => rejectionReceived -= value;
        }

        event Action<ulong, UAReconnectMessage>
            IUANetworkTransport.ReconnectMessageReceived
        {
            add => reconnectMessageReceived += value;
            remove => reconnectMessageReceived -= value;
        }

        event Action<ulong, UARoomMessage> IUARoomTransport.RoomMessageReceived
        {
            add => roomMessageReceived += value;
            remove => roomMessageReceived -= value;
        }

        public bool StartHost(ushort port)
        {
            ResetStoppedClient();
            if (!CanStart(port))
                return false;
            unityTransport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            if (!starter.StartHost())
                return false;
            role = ConnectionRole.Host;
            ownsNetworkLifecycle = true;
            if (!Hook())
            {
                role = ConnectionRole.None;
                networkManager.Shutdown();
                return false;
            }
            return true;
        }

        public bool StartClient(string address, ushort port)
        {
            ResetStoppedClient();
            if (!CanStart(port) || !ValidAddress(address))
                return false;
            unityTransport.SetConnectionData(address.Trim(), port);
            if (!starter.StartClient())
                return false;
            role = ConnectionRole.Client;
            ownsNetworkLifecycle = true;
            if (!Hook())
            {
                role = ConnectionRole.None;
                networkManager.Shutdown();
                return false;
            }
            clientAddress = address;
            clientPort = port;
            clientConnectionStopped = false;
            return true;
        }

        public bool AttachHost()
        {
            if (disposed || networkManager == null || !networkManager.IsHost)
                return false;
            if (hooked && role == ConnectionRole.Host)
                return true;
            role = ConnectionRole.Host;
            ownsNetworkLifecycle = false;
            if (!Hook())
            {
                role = ConnectionRole.None;
                return false;
            }
            foreach (ulong id in networkManager.ConnectedClientsIds)
                OnClientConnected(id);
            return true;
        }

        public bool AttachClient()
        {
            if (disposed || networkManager == null || !networkManager.IsClient)
                return false;
            if (hooked && role == ConnectionRole.Client)
                Unhook();
            role = ConnectionRole.Client;
            ownsNetworkLifecycle = false;
            if (!Hook())
            {
                role = ConnectionRole.None;
                return false;
            }
            if (networkManager.IsConnectedClient)
                OnClientConnected(NetworkManager.ServerClientId);
            return true;
        }

        public void SetExternalReconnectHandler(Func<bool> handler)
        {
            externalReconnectHandler = handler;
        }

        bool IUANetworkTransport.SendCommandToServer(byte[] payload)
        {
            return role == ConnectionRole.Client &&
                Send(CommandMessage, NetworkManager.ServerClientId,
                payload);
        }

        void IUANetworkTransport.SendSnapshot(ulong clientId, byte[] payload)
        {
            if (role == ConnectionRole.Host)
                Send(SnapshotMessage, clientId, payload);
        }

        void IUANetworkTransport.SendRejection(ulong clientId, byte[] payload)
        {
            if (role == ConnectionRole.Host)
                Send(RejectionMessage, clientId, payload);
        }

        bool IUANetworkTransport.SendReconnectToServer(
            UAReconnectMessage message)
        {
            return role == ConnectionRole.Client && message != null &&
                message.Kind == UAReconnectMessageKind.Request &&
                SendReconnectMessage(NetworkManager.ServerClientId, message);
        }

        bool IUANetworkTransport.SendReconnect(ulong clientId,
            UAReconnectMessage message)
        {
            return role == ConnectionRole.Host && message != null &&
                message.Kind != UAReconnectMessageKind.Request &&
                SendReconnectMessage(clientId, message);
        }

        bool IUANetworkTransport.RestartClient()
        {
            if (disposed || restartingClient || role != ConnectionRole.Client)
                return false;
            if (externalReconnectHandler != null)
                return externalReconnectHandler();
            if (disposed || restartingClient ||
                role != ConnectionRole.Client ||
                starter is not IUAClientRestartStarter restartStarter ||
                string.IsNullOrEmpty(clientAddress) || clientPort == 0)
                return false;
            restartingClient = true;
            Unhook();
            role = ConnectionRole.None;
            try
            {
                restartStarter.Shutdown();
                return true;
            }
            catch (InvalidOperationException)
            {
                restartingClient = false;
                return false;
            }
        }

        void IUANetworkTransport.DisconnectClient(ulong clientId)
        {
            if (!disposed && networkManager != null &&
                role == ConnectionRole.Host &&
                clientId != NetworkManager.ServerClientId)
                networkManager.DisconnectClient(clientId);
        }

        bool IUARoomTransport.SendRoomMessageToServer(UARoomMessage message)
        {
            if (role != ConnectionRole.Client)
                return false;
            try
            {
                return Send(RoomMessage, NetworkManager.ServerClientId,
                    UARoomMessageCodec.Serialize(message));
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        bool IUARoomTransport.SendRoomMessage(ulong clientId,
            UARoomMessage message)
        {
            if (role != ConnectionRole.Host)
                return false;
            try
            {
                return Send(RoomMessage, clientId,
                    UARoomMessageCodec.Serialize(message));
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        bool IUARoomTransport.TryLoadScene(string sceneName)
        {
            if (role != ConnectionRole.Host ||
                sceneName != UANetworkRoomSession.BattleSceneName ||
                sceneAdapter == null)
                return false;
            return sceneAdapter.LoadScene(sceneName,
                LoadSceneMode.Single) == SceneEventProgressStatus.Started;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            if (starter is IUAClientRestartStarter restartStarter)
            {
                restartStarter.ClientStopped -= HandleClientStopped;
                restartStarter.Dispose();
            }
            Unhook();
            restartingClient = false;
            role = ConnectionRole.None;
            externalReconnectHandler = null;
            if (ownsNetworkLifecycle && networkManager != null)
                networkManager.Shutdown();
        }

        private void Unhook()
        {
            if (!hooked || networkManager == null)
                return;
            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            channel.Unregister(CommandMessage);
            channel.Unregister(SnapshotMessage);
            channel.Unregister(RejectionMessage);
            channel.Unregister(RoomMessage);
            channel.Unregister(ReconnectMessage);
            hooked = false;
            channel = null;
        }

        private void HandleClientStopped()
        {
            if (disposed || !restartingClient)
                return;
            restartingClient = false;
            if (!StartClient(clientAddress, clientPort))
            {
                // Retain the client intent so the coordinator can retry a failed start.
                role = ConnectionRole.Client;
                clientConnectionStopped = true;
                clientDisconnected?.Invoke(NetworkManager.ServerClientId);
            }
        }

        private void ResetStoppedClient()
        {
            if (!disposed && !restartingClient && clientConnectionStopped &&
                role == ConnectionRole.Client && networkManager != null &&
                !networkManager.IsListening && !networkManager.ShutdownInProgress)
            {
                Unhook();
                role = ConnectionRole.None;
            }
        }

        private bool CanStart(ushort port)
        {
            if (disposed || port == 0 || networkManager == null ||
                unityTransport == null || starter == null ||
                role != ConnectionRole.None || networkManager.IsListening)
                return false;
            if (networkManager.NetworkConfig == null)
                networkManager.NetworkConfig = new NetworkConfig();
            networkManager.NetworkConfig.NetworkTransport = unityTransport;
            return true;
        }

        private bool Hook()
        {
            if (hooked)
                return true;
            channel = injectedChannel;
            if (channel == null)
            {
                CustomMessagingManager messaging =
                    networkManager.CustomMessagingManager;
                if (messaging == null)
                    return false;
                channel = new NgoNamedMessageChannel(messaging);
            }
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            channel.Register(CommandMessage,
                (sender, reader) =>
                {
                    if (role == ConnectionRole.Host)
                        ReadPayload(reader, payload =>
                            commandReceived?.Invoke(sender, payload), true);
                });
            channel.Register(SnapshotMessage, (sender, reader) =>
            {
                if (sender == NetworkManager.ServerClientId)
                    ReadPayload(reader, payload =>
                        snapshotReceived?.Invoke(sender, payload), false);
            });
            channel.Register(RejectionMessage, (sender, reader) =>
            {
                if (sender == NetworkManager.ServerClientId)
                    ReadPayload(reader, payload =>
                        rejectionReceived?.Invoke(sender, payload), false);
            });
            channel.Register(RoomMessage, (sender, reader) =>
            {
                if (role == ConnectionRole.Host ||
                    role == ConnectionRole.Client &&
                    sender == NetworkManager.ServerClientId)
                {
                    ReadRoomPayload(reader, message =>
                        roomMessageReceived?.Invoke(sender, message));
                }
            });
            channel.Register(ReconnectMessage, (sender, reader) =>
            {
                ReadReconnectPayload(reader, message =>
                {
                    if (role == ConnectionRole.Host &&
                        (message == null || message.Kind ==
                            UAReconnectMessageKind.Request) ||
                        role == ConnectionRole.Client &&
                        sender == NetworkManager.ServerClientId &&
                        message != null &&
                        message.Kind != UAReconnectMessageKind.Request)
                    {
                        reconnectMessageReceived?.Invoke(sender, message);
                    }
                }, role == ConnectionRole.Host);
            });
            hooked = true;
            return true;
        }

        private bool Send(string messageName, ulong clientId, byte[] payload)
        {
            if (disposed || channel == null || role == ConnectionRole.None ||
                payload == null ||
                payload.Length == 0 ||
                payload.Length > NetworkDtoMapper.MaximumPayloadBytes)
                return false;
            using var writer = new FastBufferWriter(payload.Length,
                Allocator.Temp);
            writer.WriteBytesSafe(payload);
            channel.Send(messageName, clientId, writer,
                NetworkDelivery.ReliableFragmentedSequenced);
            return true;
        }

        private bool SendReconnectMessage(ulong clientId,
            UAReconnectMessage message)
        {
            try
            {
                return Send(ReconnectMessage, clientId,
                    UAReconnectMessageCodec.Serialize(message));
            }
            catch (Exception exception) when (exception is ArgumentException ||
                exception is InvalidOperationException)
            {
                return false;
            }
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

        private static void ReadRoomPayload(FastBufferReader reader,
            Action<UARoomMessage> receiver)
        {
            int length = reader.Length - reader.Position;
            if (length <= 0 || length > NetworkDtoMapper.MaximumPayloadBytes)
            {
                receiver(null);
                return;
            }
            var payload = new byte[length];
            try
            {
                reader.ReadBytesSafe(ref payload, length);
                receiver(UARoomMessageCodec.TryDeserialize(payload,
                    out UARoomMessage message) ? message : null);
            }
            catch (OverflowException)
            {
                receiver(null);
            }
        }

        private static void ReadReconnectPayload(FastBufferReader reader,
            Action<UAReconnectMessage> receiver, bool reportInvalid)
        {
            int length = reader.Length - reader.Position;
            if (length <= 0 ||
                length > NetworkDtoMapper.MaximumPayloadBytes)
            {
                if (reportInvalid)
                    receiver(null);
                return;
            }
            var payload = new byte[length];
            try
            {
                reader.ReadBytesSafe(ref payload, length);
                if (UAReconnectMessageCodec.TryDeserialize(payload,
                        out UAReconnectMessage message))
                    receiver(message);
                else if (reportInvalid)
                    receiver(null);
            }
            catch (OverflowException)
            {
                if (reportInvalid)
                    receiver(null);
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (role == ConnectionRole.Client)
                clientConnectionStopped = false;
            clientConnected?.Invoke(role == ConnectionRole.Client
                ? NetworkManager.ServerClientId
                : clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (role == ConnectionRole.Client)
                clientConnectionStopped = true;
            clientDisconnected?.Invoke(role == ConnectionRole.Client
                ? NetworkManager.ServerClientId
                : clientId);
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

        private sealed class NetworkManagerStarter : IUANetworkStarter,
            IUAClientRestartStarter, IDisposable
        {
            private readonly NetworkManager manager;

            internal NetworkManagerStarter(NetworkManager manager)
            {
                this.manager = manager;
                manager.OnClientStopped += HandleClientStopped;
            }

            public event Action ClientStopped;
            public bool StartHost() => manager.StartHost();
            public bool StartClient() => manager.StartClient();
            public void Shutdown()
            {
                if (!manager.IsClient && !manager.IsServer && !manager.ShutdownInProgress)
                    manager.StartCoroutine(NotifyAfterNgoCleanup());
                else
                    manager.Shutdown();
            }
            public void Dispose() =>
                manager.OnClientStopped -= HandleClientStopped;

            private void HandleClientStopped(bool wasHost)
            {
                if (!wasHost)
                    manager.StartCoroutine(NotifyAfterNgoCleanup());
            }

            private IEnumerator NotifyAfterNgoCleanup()
            {
                yield return null;
                ClientStopped?.Invoke();
            }
        }

        private sealed class NetworkManagerSceneAdapter : IUANgoSceneAdapter
        {
            private readonly NetworkManager manager;

            internal NetworkManagerSceneAdapter(NetworkManager manager)
            {
                this.manager = manager;
            }

            public SceneEventProgressStatus LoadScene(string sceneName,
                LoadSceneMode mode)
            {
                return manager.SceneManager == null
                    ? SceneEventProgressStatus.SceneManagementNotEnabled
                    : manager.SceneManager.LoadScene(sceneName, mode);
            }
        }

        private sealed class NgoNamedMessageChannel : IUANamedMessageChannel
        {
            private readonly CustomMessagingManager messaging;

            internal NgoNamedMessageChannel(CustomMessagingManager messaging)
            {
                this.messaging = messaging;
            }

            public void Register(string name,
                CustomMessagingManager.HandleNamedMessageDelegate handler)
            {
                messaging.RegisterNamedMessageHandler(name, handler);
            }

            public void Unregister(string name)
            {
                messaging.UnregisterNamedMessageHandler(name);
            }

            public void Send(string name, ulong clientId,
                FastBufferWriter writer, NetworkDelivery delivery)
            {
                messaging.SendNamedMessage(name, clientId, writer, delivery);
            }
        }

        private enum ConnectionRole
        {
            None,
            Host,
            Client
        }
    }
}
