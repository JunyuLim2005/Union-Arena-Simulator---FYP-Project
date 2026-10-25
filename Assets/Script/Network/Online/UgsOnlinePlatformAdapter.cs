using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FYP.UA.Networking
{
    public sealed class UgsOnlinePlatformAdapter : IUAOnlinePlatform
    {
        private const string SessionType = "ua-online-v1";
        private const string Region = "Automatic (QoS)";
        private const string WaitingStatus = "WaitingForPlayer";

        private ISession activeSession;
        private bool activeSessionSubscribed;
        private UAOnlineCompatibility activeCompatibility;
        private DateTimeOffset activeCreated;

        public event Action<IReadOnlyList<string>> ActivePlayerNamesChanged;

        public bool HasActiveSession => activeSession != null;
        public bool IsHost => activeSession?.IsHost == true;
        public string ActiveSessionId => activeSession?.Id;

        public async Task InitializeAsync(string environmentName,
            string displayName, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var options = new InitializationOptions();
                options.SetEnvironmentName(environmentName);
                await UnityServices.InitializeAsync(options);
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                throw Translate("initialize", error,
                    UAOnlineErrorCode.InitializationFailed);
            }

            token.ThrowIfCancellationRequested();
            try
            {
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                throw Translate("sign-in", error,
                    UAOnlineErrorCode.SignInFailed);
            }
            token.ThrowIfCancellationRequested();
        }

        public async Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(
            UAOnlineCompatibility compatibility, CancellationToken token)
        {
            var options = new QuerySessionsOptions
            {
                Count = 50,
                FilterOptions = new List<FilterOption>
                {
                    new(FilterField.AvailableSlots, "0", FilterOperation.Greater),
                    new(FilterField.StringIndex1, compatibility.Key,
                        FilterOperation.Equal),
                    new(FilterField.StringIndex2, WaitingStatus,
                        FilterOperation.Equal)
                },
                SortOptions = new List<SortOption>
                {
                    new(SortOrder.Descending, SortField.CreationTime)
                }
            };

            try
            {
                QuerySessionsResults results = await MultiplayerService.Instance
                    .QuerySessionsAsync(options, token);
                return (results?.Sessions ?? Array.Empty<ISessionInfo>())
                    .Where(session => session != null && session.MaxPlayers == 2)
                    .Select(session => RoomInfo(session, compatibility))
                    .ToArray();
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                throw Translate("query", error, UAOnlineErrorCode.QueryFailed);
            }
        }

        public async Task<UAOnlineMembership> CreateRoomAsync(string roomName,
            string displayName, UAOnlineCompatibility compatibility,
            CancellationToken token)
        {
            var options = new SessionOptions
            {
                Type = SessionType,
                Name = roomName,
                MaxPlayers = 2,
                IsPrivate = false,
                IsLocked = false,
                SessionProperties = PublicProperties(compatibility, displayName),
                PlayerProperties = PlayerProperties(displayName)
            }.WithRelayNetwork();

            try
            {
                ISession session = await MultiplayerService.Instance
                    .CreateSessionAsync(options, token);
                SetActiveSession(session, compatibility);
                return new UAOnlineMembership(
                    RoomInfo(session, compatibility, activeCreated), true);
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                throw Translate("create", error, UAOnlineErrorCode.RelayFailed);
            }
        }

        public async Task<UAOnlineMembership> JoinRoomAsync(string roomId,
            string displayName, UAOnlineCompatibility compatibility,
            CancellationToken token)
        {
            var options = new JoinSessionOptions
            {
                Type = SessionType,
                PlayerProperties = PlayerProperties(displayName)
            };

            try
            {
                ISession session = await MultiplayerService.Instance
                    .JoinSessionByIdAsync(roomId, options, token);
                SetActiveSession(session, compatibility);
                return new UAOnlineMembership(
                    RoomInfo(session, compatibility, activeCreated), false);
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                UAOnlineErrorCode fallback = UAOnlineErrorCode.ConnectionFailed;
                if (error is SessionException sessionError &&
                    sessionError.Error == SessionError.Unknown)
                    fallback = await RecheckJoinFailureAsync(roomId,
                        compatibility, token);
                throw Translate("join", error, fallback);
            }
        }

        private static async Task<UAOnlineErrorCode> RecheckJoinFailureAsync(
            string roomId, UAOnlineCompatibility compatibility, CancellationToken token)
        {
            // 2.4.1 将 LobbyFull 丢成 Unknown；通过 Sessions 公开资料重新核实，
            // 不解析服务英文讯息，也不接入独立 Lobby API。
            var options = new QuerySessionsOptions
            {
                Count = 100,
                FilterOptions = new List<FilterOption>
                {
                    new(FilterField.MaxPlayers, "2", FilterOperation.Equal),
                    new(FilterField.StringIndex1, compatibility.Key, FilterOperation.Equal)
                }
            };
            try
            {
                do
                {
                    token.ThrowIfCancellationRequested();
                    QuerySessionsResults result = await MultiplayerService.Instance
                        .QuerySessionsAsync(options, token);
                    if (result == null)
                        break;
                    ISessionInfo room = result.Sessions?.FirstOrDefault(item => item.Id == roomId);
                    if (room != null)
                    {
                        if (Status(room.Properties) != UAOnlineRoomStatus.WaitingForPlayer)
                            return UAOnlineErrorCode.RoomClosed;
                        if (room.AvailableSlots <= 0)
                            return UAOnlineErrorCode.RoomFull;
                        return room.IsLocked ? UAOnlineErrorCode.RoomClosed :
                            UAOnlineErrorCode.ConnectionFailed;
                    }
                    if (string.IsNullOrEmpty(result.ContinuationToken))
                        return UAOnlineErrorCode.RoomClosed;
                    if (options.ContinuationToken == result.ContinuationToken)
                        break;
                    options.ContinuationToken = result.ContinuationToken;
                } while (true);
            }
            catch (Exception) when (!token.IsCancellationRequested)
            { /* 核实失败不能猜测满员或已关闭，保留原连接失败。 */ }
            token.ThrowIfCancellationRequested();
            return UAOnlineErrorCode.ConnectionFailed;
        }

        public async Task<UAOnlineMembership> ReconnectAsync(string roomId,
            CancellationToken token)
        {
            try
            {
                ISession session = await MultiplayerService.Instance
                    .ReconnectToSessionAsync(roomId,
                        new ReconnectSessionOptions { Type = SessionType },
                        token);
                UAOnlineCompatibility compatibility = activeCompatibility;
                DateTimeOffset created = activeCreated;
                SetActiveSession(session, compatibility, created);
                return new UAOnlineMembership(
                    RoomInfo(session, compatibility, activeCreated),
                    session.IsHost);
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                UAOnlineException translated = Translate("reconnect", error,
                    UAOnlineErrorCode.ConnectionFailed);
                throw translated.Code == UAOnlineErrorCode.RoomClosed
                    ? new UAOnlineException(UAOnlineErrorCode.HostLeft,
                        "The host disconnected. The match has ended.", translated)
                    : translated;
            }
        }

        public async Task UpdateHostRoomAsync(UAOnlineRoomStatus status,
            bool isLocked, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ISession session = activeSession;
            if (session == null || !session.IsHost)
                throw new UAOnlineException(UAOnlineErrorCode.RoomClosed,
                    Message(UAOnlineErrorCode.RoomClosed));

            try
            {
                IHostSession host = session.AsHost();
                host.IsLocked = isLocked;
                host.SetProperty("status", new SessionProperty(status.ToString(),
                    VisibilityPropertyOptions.Public, PropertyIndex.String2));
                await host.SavePropertiesAsync();
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                throw Translate("update", error,
                    UAOnlineErrorCode.ServiceUnavailable);
            }
        }

        public async Task LeaveAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ISession session = activeSession;
            if (session == null)
                return;
            if (activeSessionSubscribed)
            {
                Unsubscribe(session);
                activeSessionSubscribed = false;
            }

            try
            {
                if (session.IsHost)
                    await session.AsHost().DeleteAsync();
                else
                    await session.LeaveAsync();
                ClearActiveSession();
            }
            catch (SessionException error) when (
                error.Error == SessionError.SessionNotFound ||
                error.Error == SessionError.SessionDeleted ||
                error.Error == SessionError.NotInLobby)
            {
                ClearActiveSession();
            }
            catch (RequestFailedException error) when (
                error.ErrorCode == CommonErrorCodes.NotFound)
            {
                ClearActiveSession();
            }
            catch (Exception error) when (!(error is OperationCanceledException &&
                token.IsCancellationRequested))
            {
                throw Translate("leave", error,
                    UAOnlineErrorCode.ServiceUnavailable);
            }
        }

        private void ClearActiveSession()
        {
            activeSession = null;
            activeCompatibility = null;
            activeCreated = default;
        }

        private void SetActiveSession(ISession session,
            UAOnlineCompatibility compatibility,
            DateTimeOffset created = default)
        {
            if (activeSession != null && activeSessionSubscribed)
                Unsubscribe(activeSession);
            activeSession = session;
            activeCompatibility = compatibility;
            activeCreated = created == default ? DateTimeOffset.UtcNow : created;
            session.PlayerJoined += OnPlayerChanged;
            session.PlayerHasLeft += OnPlayerChanged;
            session.PlayerPropertiesChanged += PublishPlayerNames;
            activeSessionSubscribed = true;
            PublishPlayerNames();
        }

        private void Unsubscribe(ISession session)
        {
            session.PlayerJoined -= OnPlayerChanged;
            session.PlayerHasLeft -= OnPlayerChanged;
            session.PlayerPropertiesChanged -= PublishPlayerNames;
        }

        private void OnPlayerChanged(string _) => PublishPlayerNames();

        private void PublishPlayerNames()
        {
            IReadOnlyList<string> names = activeSession?.Players?
                .OrderBy(player => player.Joined)
                .ThenBy(player => player.Id, StringComparer.Ordinal)
                .Select(player => Property(player.Properties, "displayName"))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToArray() ?? Array.Empty<string>();
            ActivePlayerNamesChanged?.Invoke(names);
        }

        private static Dictionary<string, SessionProperty> PublicProperties(
            UAOnlineCompatibility compatibility, string hostName) => new()
        {
            ["compatibility"] = new SessionProperty(compatibility.Key,
                VisibilityPropertyOptions.Public, PropertyIndex.String1),
            ["status"] = new SessionProperty(WaitingStatus,
                VisibilityPropertyOptions.Public, PropertyIndex.String2),
            ["region"] = new SessionProperty(Region,
                VisibilityPropertyOptions.Public, PropertyIndex.String3),
            ["hostName"] = new SessionProperty(hostName,
                VisibilityPropertyOptions.Public)
        };

        private static Dictionary<string, PlayerProperty> PlayerProperties(
            string displayName) => new()
        {
            ["displayName"] = new PlayerProperty(displayName,
                VisibilityPropertyOptions.Public)
        };

        private static UAOnlineRoomInfo RoomInfo(ISessionInfo session,
            UAOnlineCompatibility compatibility)
        {
            DateTime created = DateTime.SpecifyKind(session.Created,
                DateTimeKind.Utc);
            return new UAOnlineRoomInfo(session.Id, session.Name,
                Property(session.Properties, "hostName"),
                session.MaxPlayers - session.AvailableSlots, session.MaxPlayers,
                Status(session.Properties), Region,
                Compatible(session.Properties, compatibility),
                new DateTimeOffset(created));
        }

        private static UAOnlineRoomInfo RoomInfo(ISession session,
            UAOnlineCompatibility compatibility, DateTimeOffset created)
        {
            return new UAOnlineRoomInfo(session.Id, session.Name,
                Property(session.Properties, "hostName"),
                session.MaxPlayers - session.AvailableSlots, session.MaxPlayers,
                Status(session.Properties), Region,
                Compatible(session.Properties, compatibility), created);
        }

        private static UAOnlineCompatibility Compatible(
            IReadOnlyDictionary<string, SessionProperty> properties,
            UAOnlineCompatibility compatibility)
        {
            return compatibility != null && string.Equals(
                Property(properties, "compatibility"), compatibility.Key,
                StringComparison.Ordinal) ? compatibility : null;
        }

        private static UAOnlineRoomStatus Status(
            IReadOnlyDictionary<string, SessionProperty> properties)
        {
            return Enum.TryParse(Property(properties, "status"), false,
                out UAOnlineRoomStatus status) ? status :
                UAOnlineRoomStatus.Closing;
        }

        private static string Property(
            IReadOnlyDictionary<string, SessionProperty> properties, string key)
        {
            return properties != null && properties.TryGetValue(key,
                out SessionProperty value) ? value?.Value : null;
        }

        private static string Property(
            IReadOnlyDictionary<string, PlayerProperty> properties, string key)
        {
            return properties != null && properties.TryGetValue(key,
                out PlayerProperty value) ? value?.Value : null;
        }

        private static UAOnlineException Translate(string operation,
            Exception error, UAOnlineErrorCode fallback)
        {
            string serviceCode = error is SessionException sessionError
                ? sessionError.Error.ToString()
                : error is RequestFailedException requestError
                    ? requestError.ErrorCode.ToString()
                    : "none";
            Debug.LogWarning($"UGS {operation}: {error.GetType().Name}, " +
                $"code={serviceCode}");

            UAOnlineErrorCode code = fallback;
            if (error is SessionException session)
            {
                switch (session.Error)
                {
                    case SessionError.SessionNotFound:
                    case SessionError.SessionDeleted:
                    case SessionError.NotInLobby:
                        code = UAOnlineErrorCode.RoomClosed;
                        break;
                    case SessionError.InvalidParameter:
                    case SessionError.InvalidSessionIdentifier:
                        code = UAOnlineErrorCode.InvalidInput;
                        break;
                    case SessionError.MigrationDataRequestTimeout:
                        code = UAOnlineErrorCode.Timeout;
                        break;
                    case SessionError.RateLimitExceeded:
                        code = UAOnlineErrorCode.ServiceUnavailable;
                        break;
                }
            }
            else if (error is RequestFailedException request)
            {
                switch (request.ErrorCode)
                {
                    case CommonErrorCodes.Timeout:
                        code = UAOnlineErrorCode.Timeout;
                        break;
                    case CommonErrorCodes.NotFound:
                        code = UAOnlineErrorCode.RoomClosed;
                        break;
                    case CommonErrorCodes.ServiceUnavailable:
                    case CommonErrorCodes.TooManyRequests:
                        code = UAOnlineErrorCode.ServiceUnavailable;
                        break;
                }
            }
            return new UAOnlineException(code, Message(code));
        }

        private static string Message(UAOnlineErrorCode code)
        {
            switch (code)
            {
                case UAOnlineErrorCode.InitializationFailed: return "Unable to initialize online services";
                case UAOnlineErrorCode.SignInFailed: return "Anonymous sign-in failed";
                case UAOnlineErrorCode.QueryFailed: return "Unable to retrieve the room list";
                case UAOnlineErrorCode.RoomClosed: return "The room is closed";
                case UAOnlineErrorCode.RoomFull: return "The room is full";
                case UAOnlineErrorCode.IncompatibleVersion:
                    return "Game or card data versions are incompatible";
                case UAOnlineErrorCode.RelayFailed: return "Unable to create the Relay connection";
                case UAOnlineErrorCode.ConnectionFailed: return "Unable to connect to the host";
                case UAOnlineErrorCode.Timeout: return "Connection timed out";
                case UAOnlineErrorCode.HostLeft: return "The host disconnected. The match has ended.";
                case UAOnlineErrorCode.ServiceUnavailable:
                    return "Online services are temporarily unavailable";
                case UAOnlineErrorCode.InvalidInput: return "The name or deck is invalid";
                default: throw new ArgumentOutOfRangeException(nameof(code));
            }
        }
    }
}
