using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using FYP.UA.MatchCore;

[assembly: InternalsVisibleTo("FYP.UA.Networking.Tests")]

namespace FYP.UA.Networking
{
    public sealed class UAOnlineSession : IDisposable
    {
        public const string EnvironmentName = "development";
        public static readonly TimeSpan MembershipTimeout =
            TimeSpan.FromSeconds(15);
        public static readonly TimeSpan LeaveTimeout = TimeSpan.FromSeconds(10);
        public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

        private readonly IUAOnlinePlatform platform;
        private readonly UAOnlineCompatibility compatibility;
        private readonly Func<EvaRedDeckDefinition, IUANetworkBootstrapSession>
            roomFactory;
        private readonly Func<bool> reattachClient;
        private readonly TimeSpan membershipTimeout;
        private readonly TimeSpan leaveTimeout;
        private readonly SemaphoreSlim operationGate = new SemaphoreSlim(1, 1);
        private readonly object leaveLock = new object();
        private CancellationTokenSource entryCancellation;
        private Task phaseUpdateTask = Task.CompletedTask;
        private Task pendingAcquisition;
        private Task platformLeaveTask;
        private Task initializationTask;
        private bool phaseWritesTimedOut;
        private IUANetworkBootstrapSession roomSession;
        private IReadOnlyList<UAOnlineRoomInfo> rooms =
            Array.Empty<UAOnlineRoomInfo>();
        private IReadOnlyList<string> playerNames = Array.Empty<string>();
        private Task leaveTask;
        private Task reconnectTask;
        private CancellationTokenSource reconnectCancellation;
        private DateTimeOffset lastRefresh = DateTimeOffset.MinValue;
        private string activeRoomId;
        private EvaRedDeckDefinition activeDeck;
        private bool leaveRequested;
        private bool disposed;

        public UAOnlineSession(IUAOnlinePlatform platform,
            UAOnlineCompatibility compatibility,
            Func<EvaRedDeckDefinition, IUANetworkBootstrapSession> roomFactory,
            Func<bool> reattachClient = null)
            : this(platform, compatibility, roomFactory, MembershipTimeout,
                LeaveTimeout, reattachClient) { }

        internal UAOnlineSession(IUAOnlinePlatform platform,
            UAOnlineCompatibility compatibility,
            Func<EvaRedDeckDefinition, IUANetworkBootstrapSession> roomFactory,
            TimeSpan membershipTimeout, TimeSpan leaveTimeout,
            Func<bool> reattachClient = null)
        {
            this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
            this.compatibility = compatibility ??
                throw new ArgumentNullException(nameof(compatibility));
            this.roomFactory = roomFactory ??
                throw new ArgumentNullException(nameof(roomFactory));
            this.reattachClient = reattachClient;
            this.membershipTimeout = membershipTimeout;
            this.leaveTimeout = leaveTimeout;
            platform.ActivePlayerNamesChanged += HandlePlayerNamesChanged;
        }

        public UAOnlineSessionState State { get; private set; }
        public IReadOnlyList<UAOnlineRoomInfo> Rooms => rooms;
        public IReadOnlyList<string> PlayerNames => playerNames;
        public IUANetworkBootstrapSession RoomSession => roomSession;
        public string DisplayName { get; private set; }
        public event Action<UAOnlineSessionState> StateChanged;
        public event Action<IReadOnlyList<UAOnlineRoomInfo>> RoomsChanged;
        public event Action<IReadOnlyList<string>> PlayerNamesChanged;
        public event Action<UAOnlineErrorCode, string> ErrorRaised;

        public bool TrySetDisplayName(string value)
        {
            ThrowIfDisposed();
            if (State != UAOnlineSessionState.Browsing ||
                !UAOnlineInput.TryNormalizeName(value, 20,
                    out string normalized))
                return false;
            DisplayName = normalized;
            return true;
        }

        public async Task InitializeAsync(string displayName,
            CancellationToken token = default)
        {
            ThrowIfDisposed();
            if (State != UAOnlineSessionState.Uninitialized)
                throw new InvalidOperationException("Already initialized.");
            if (!UAOnlineInput.TryNormalizeName(displayName, 20,
                out string normalized))
                throw Fail(UAOnlineErrorCode.InvalidInput);
            SetState(UAOnlineSessionState.Initializing);
            try
            {
                await WithTimeoutAsync(ct => initializationTask != null &&
                    !initializationTask.IsCompleted ? initializationTask :
                    initializationTask = platform.InitializeAsync(
                        EnvironmentName, normalized, ct), membershipTimeout, token);
                DisplayName = normalized;
                SetState(UAOnlineSessionState.Browsing);
            }
            catch (Exception error)
            {
                SetState(UAOnlineSessionState.Uninitialized);
                throw Translate(error, UAOnlineErrorCode.InitializationFailed,
                    token);
            }
        }

        public async Task RefreshRoomsAsync(CancellationToken token = default)
        {
            ThrowIfDisposed();
            if (State != UAOnlineSessionState.Browsing ||
                DateTimeOffset.UtcNow - lastRefresh < RefreshInterval ||
                !operationGate.Wait(0))
                return;
            try
            {
                IReadOnlyList<UAOnlineRoomInfo> queried = await WithTimeoutAsync(
                    ct => platform.QueryRoomsAsync(compatibility, ct),
                    membershipTimeout, token);
                rooms = new ReadOnlyCollection<UAOnlineRoomInfo>(
                    (queried ?? Array.Empty<UAOnlineRoomInfo>())
                    .Where(room => room != null && room.CanJoin(compatibility))
                    .OrderByDescending(room => room.Created).ToArray());
                lastRefresh = DateTimeOffset.UtcNow;
                RoomsChanged?.Invoke(rooms);
            }
            catch (Exception error)
            {
                throw Translate(error, UAOnlineErrorCode.QueryFailed, token);
            }
            finally
            {
                operationGate.Release();
            }
        }

        public Task CreateRoomAsync(string roomName, EvaRedDeckDefinition deck,
            CancellationToken token = default)
        {
            ThrowIfDisposed();
            if (!UAOnlineInput.TryNormalizeName(roomName, 32,
                out string normalized) || deck == null)
                throw Fail(UAOnlineErrorCode.InvalidInput);
            return EnterRoomAsync(UAOnlineSessionState.Creating, deck,
                ct => platform.CreateRoomAsync(normalized, DisplayName,
                    compatibility, ct), true, null, token);
        }

        public Task JoinRoomAsync(string roomId, EvaRedDeckDefinition deck,
            CancellationToken token = default)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(roomId) || deck == null)
                throw Fail(UAOnlineErrorCode.InvalidInput);
            if (State != UAOnlineSessionState.Browsing)
                throw new InvalidOperationException("Cannot enter a room now.");
            roomId = roomId.Trim();
            UAOnlineRoomInfo selected = rooms.FirstOrDefault(room => room.Id == roomId);
            if (selected == null || !selected.CanJoin(compatibility))
                throw Fail(selected == null ? UAOnlineErrorCode.RoomClosed :
                    JoinError(selected));
            return EnterRoomAsync(UAOnlineSessionState.Joining, deck,
                ct => platform.JoinRoomAsync(roomId, DisplayName,
                    compatibility, ct), false, roomId, token);
        }

        public Task ReconnectAsync(CancellationToken token = default)
        {
            ThrowIfDisposed();
            if (reconnectTask == null)
                throw new InvalidOperationException("No room to reconnect.");
            return reconnectTask;
        }

        public bool TryBeginReconnect()
        {
            ThrowIfDisposed();
            if (State != UAOnlineSessionState.InRoom || platform.IsHost ||
                string.IsNullOrEmpty(activeRoomId) || activeDeck == null ||
                roomSession == null || reconnectCancellation != null ||
                (reconnectTask != null && !reconnectTask.IsCompleted))
                return false;
            var completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var cancellation = new CancellationTokenSource();
            reconnectTask = completion.Task;
            reconnectCancellation = cancellation;
            SetState(UAOnlineSessionState.Reconnecting);
            _ = CompleteReconnectAsync(activeRoomId, activeDeck,
                cancellation, completion);
            return true;
        }

        private async Task CompleteReconnectAsync(string roomId,
            EvaRedDeckDefinition deck, CancellationTokenSource cancellation,
            TaskCompletionSource<bool> completion)
        {
            try
            {
                if (cancellation.IsCancellationRequested ||
                    State != UAOnlineSessionState.Reconnecting)
                {
                    if (leaveTask != null)
                        await leaveTask;
                    completion.TrySetResult(true);
                    return;
                }
                await EnterRoomAsync(UAOnlineSessionState.Reconnecting, deck,
                    ct => ReconnectMembershipAsync(roomId, ct), false, roomId,
                    cancellation.Token);
            }
            catch (Exception error)
            {
                if (leaveRequested)
                {
                    try
                    {
                        if (leaveTask != null)
                            await leaveTask;
                    }
                    catch (Exception)
                    {
                        // LeaveAsync owns and reports its own failure.
                    }
                }
                else if (State == UAOnlineSessionState.Reconnecting)
                {
                    Translate(error, UAOnlineErrorCode.ConnectionFailed,
                        CancellationToken.None);
                    try { await LeaveAsync(); }
                    catch (Exception)
                    {
                        // LeaveAsync reports cleanup failure and remains retryable.
                    }
                }
            }
            finally
            {
                if (ReferenceEquals(reconnectCancellation, cancellation))
                    reconnectCancellation = null;
                cancellation.Dispose();
                completion.TrySetResult(true);
            }
        }

        private async Task<UAOnlineMembership> ReconnectMembershipAsync(
            string roomId, CancellationToken token)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    return await platform.ReconnectAsync(roomId, token);
                }
                catch (UAOnlineException error) when (!token.IsCancellationRequested &&
                    (error.Code == UAOnlineErrorCode.ConnectionFailed ||
                     error.Code == UAOnlineErrorCode.RelayFailed ||
                     error.Code == UAOnlineErrorCode.Timeout ||
                     error.Code == UAOnlineErrorCode.ServiceUnavailable))
                {
                    // Preserve the room/coordinator until the existing operation deadline.
                    await Task.Delay(TimeSpan.FromSeconds(1), token);
                }
            }
        }

        private async Task WaitForReconnectedClientAsync(CancellationToken token)
        {
            bool transportAttached = reattachClient == null;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (!transportAttached)
                    transportAttached = reattachClient();
                if (transportAttached && roomSession.AttachClient())
                    return;
                await Task.Delay(TimeSpan.FromMilliseconds(100), token);
            }
        }

        public Task LeaveAsync(CancellationToken token = default)
        {
            ThrowIfDisposed();
            lock (leaveLock)
            {
                if (leaveTask != null && !leaveTask.IsCompleted)
                    return leaveTask;
                if (State == UAOnlineSessionState.Uninitialized ||
                    (State == UAOnlineSessionState.Browsing &&
                        !platform.HasActiveSession && !HasPendingPlatformWork))
                    return Task.CompletedTask;
                var completion = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                leaveTask = completion.Task;
                leaveRequested = true;
                SetState(UAOnlineSessionState.Leaving);
                reconnectCancellation?.Cancel();
                entryCancellation?.Cancel();
                _ = CompleteLeaveAsync(completion, token);
                return leaveTask;
            }
        }

        private async Task CompleteLeaveAsync(
            TaskCompletionSource<bool> completion, CancellationToken token)
        {
            try
            {
                await LeaveCoreAsync(token);
                completion.TrySetResult(true);
            }
            catch (Exception error)
            {
                completion.TrySetException(error);
            }
        }

        private async Task LeaveCoreAsync(CancellationToken token)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(leaveTimeout);
            try
            {
                await operationGate.WaitAsync(deadline.Token);
                try
                {
                    await CleanupAsync(deadline.Token);
                }
                finally
                {
                    operationGate.Release();
                }
                leaveRequested = false;
                SetState(UAOnlineSessionState.Browsing);
            }
            catch (Exception error)
            {
                if (!platform.HasActiveSession && !HasPendingPlatformWork &&
                    operationGate.CurrentCount != 0)
                {
                    leaveRequested = false;
                    SetState(UAOnlineSessionState.Browsing);
                }
                else
                    SetState(UAOnlineSessionState.Leaving);
                if (error is OperationCanceledException &&
                    deadline.IsCancellationRequested &&
                    !token.IsCancellationRequested)
                    throw Fail(UAOnlineErrorCode.Timeout, error);
                throw Translate(error, UAOnlineErrorCode.ServiceUnavailable, token);
            }
        }

        private async Task EnterRoomAsync(UAOnlineSessionState entering,
            EvaRedDeckDefinition deck,
            Func<CancellationToken, Task<UAOnlineMembership>> acquire,
            bool host, string expectedRoomId, CancellationToken token)
        {
            if (!operationGate.Wait(0))
                throw new InvalidOperationException("Membership operation in progress.");
            try
            {
                if (State != UAOnlineSessionState.Browsing &&
                    !(entering == UAOnlineSessionState.Reconnecting &&
                        State == UAOnlineSessionState.Reconnecting))
                    throw new InvalidOperationException("Cannot enter a room now.");
                SetState(entering);
                var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                lock (leaveLock)
                {
                    entryCancellation = cancellation;
                    if (leaveRequested)
                        cancellation.Cancel();
                }
                try
                {
                    UAOnlineMembership membership = await WithTimeoutAsync(
                        ct =>
                        {
                            Task<UAOnlineMembership> acquisition = acquire(ct);
                            pendingAcquisition = acquisition;
                            return acquisition;
                        }, membershipTimeout, cancellation.Token);
                    pendingAcquisition = null;
                    ThrowIfDisposed();
                    if (leaveRequested)
                        throw new OperationCanceledException(
                            "Leave requested during room entry.");
                    if (membership?.Room == null)
                        throw new UAOnlineException(
                            UAOnlineErrorCode.ConnectionFailed, string.Empty);
                    if (!host && (membership.IsHost ||
                        membership.Room.Id != expectedRoomId))
                        throw new UAOnlineException(entering ==
                            UAOnlineSessionState.Reconnecting ?
                            UAOnlineErrorCode.HostLeft :
                            UAOnlineErrorCode.RoomClosed, string.Empty);
                    if (!host && (membership.Room.Compatibility == null ||
                        !membership.Room.Compatibility.IsCompatibleWith(
                            compatibility)))
                        throw new UAOnlineException(
                            UAOnlineErrorCode.IncompatibleVersion,
                            string.Empty);
                    if (entering == UAOnlineSessionState.Joining &&
                        (membership.Room.Status == UAOnlineRoomStatus.Closing ||
                         membership.Room.Status == UAOnlineRoomStatus.InMatch))
                        throw new UAOnlineException(UAOnlineErrorCode.RoomClosed,
                            string.Empty);
                    if (entering == UAOnlineSessionState.Reconnecting &&
                        membership.Room.Status == UAOnlineRoomStatus.Closing)
                        throw new UAOnlineException(UAOnlineErrorCode.HostLeft,
                            string.Empty);
                    bool reusedRoom = entering ==
                        UAOnlineSessionState.Reconnecting;
                    if (!reusedRoom)
                        roomSession = roomFactory(deck) ??
                            throw new InvalidOperationException(
                                "Room factory returned null.");
                    if (reusedRoom)
                        await WithTimeoutAsync(WaitForReconnectedClientAsync,
                            membershipTimeout, cancellation.Token);
                    bool attached = reusedRoom || (host
                        ? roomSession.AttachHost() : roomSession.AttachClient());
                    if (!attached)
                        throw new UAOnlineException(host ?
                            UAOnlineErrorCode.RelayFailed :
                            UAOnlineErrorCode.ConnectionFailed, string.Empty);
                    if (!reusedRoom)
                        roomSession.PhaseChanged += HandleRoomPhaseChanged;
                    activeRoomId = membership.Room.Id;
                    activeDeck = deck;
                    SetState(UAOnlineSessionState.InRoom);
                    if (host)
                        HandleRoomPhaseChanged(roomSession.Phase);
                }
                catch (Exception error)
                {
                    if (pendingAcquisition != null && !pendingAcquisition.IsCompleted)
                        await Task.Yield(); // 让已响应取消的 SDK continuation 排空当前帧。
                    try
                    {
                        // 不响应取消的进入任务仍可能迟到建立成员资格。先按成员期限返回，
                        // 保留所有权，后续 Leave 排空原任务后再清理。
                        if (pendingAcquisition == null || pendingAcquisition.IsCompleted)
                            await CleanupWithTimeoutAsync();
                        else
                            ReleaseRoomSession();
                    }
                    catch (Exception cleanupError)
                    {
                        Translate(cleanupError,
                            UAOnlineErrorCode.ServiceUnavailable,
                            CancellationToken.None);
                    }
                    SetState(platform.HasActiveSession || HasPendingPlatformWork || leaveRequested ?
                        UAOnlineSessionState.Leaving :
                        UAOnlineSessionState.Browsing);
                    throw Translate(error, host ? UAOnlineErrorCode.RelayFailed :
                        UAOnlineErrorCode.ConnectionFailed, token);
                }
                finally
                {
                    lock (leaveLock)
                    {
                        entryCancellation = null;
                        cancellation.Dispose();
                    }
                }
            }
            finally
            {
                operationGate.Release();
            }
        }

        private UAOnlineErrorCode JoinError(UAOnlineRoomInfo room)
        {
            if (room.Compatibility == null ||
                !room.Compatibility.IsCompatibleWith(compatibility))
                return UAOnlineErrorCode.IncompatibleVersion;
            if (room.PlayerCount >= room.MaxPlayers)
                return UAOnlineErrorCode.RoomFull;
            return UAOnlineErrorCode.RoomClosed;
        }

        private async Task CleanupWithTimeoutAsync()
        {
            using var timeout = new CancellationTokenSource();
            timeout.CancelAfter(leaveTimeout);
            try
            {
                await CleanupAsync(timeout.Token);
            }
            catch (OperationCanceledException error) when (timeout.IsCancellationRequested)
            {
                throw new UAOnlineException(UAOnlineErrorCode.Timeout,
                    Message(UAOnlineErrorCode.Timeout), error);
            }
        }

        private async Task CleanupAsync(CancellationToken token)
        {
            ReleaseRoomSession();
            try
            {
                Task acquisition = pendingAcquisition;
                if (acquisition != null)
                {
                    try { await AwaitWithCancellationAsync(acquisition, token); }
                    catch when (acquisition.IsCompleted)
                    { /* 失败的进入操作仍由原调用方报告；清理继续。 */ }
                    pendingAcquisition = null;
                }
                await AwaitWithCancellationAsync(phaseUpdateTask, token);
                if (platform.HasActiveSession || platformLeaveTask != null)
                {
                    bool reusedTask = platformLeaveTask != null;
                    Task leaving = platformLeaveTask ??=
                        platform.LeaveAsync(token);
                    try { await AwaitWithCancellationAsync(leaving, token); }
                    catch (OperationCanceledException) when (reusedTask &&
                        leaving.IsCanceled && !token.IsCancellationRequested)
                    {
                        // 前次操作已确认响应取消，才允许重试一次真正的 SDK 离开。
                        leaving = platformLeaveTask = platform.LeaveAsync(token);
                        await AwaitWithCancellationAsync(leaving, token);
                    }
                    finally
                    {
                        if (leaving.IsCompleted)
                            platformLeaveTask = null;
                    }
                }
            }
            finally
            {
                SetPlayerNames(Array.Empty<string>());
                if (!platform.HasActiveSession && !HasPendingPlatformWork)
                {
                    activeRoomId = null;
                    activeDeck = null;
                    phaseUpdateTask = Task.CompletedTask;
                    phaseWritesTimedOut = false;
                }
            }
        }

        private bool HasPendingPlatformWork =>
            pendingAcquisition != null && !pendingAcquisition.IsCompleted ||
            platformLeaveTask != null && !platformLeaveTask.IsCompleted ||
            !phaseUpdateTask.IsCompleted;

        private static async Task AwaitWithCancellationAsync(Task task,
            CancellationToken token)
        {
            if (task.IsCompleted)
            {
                await task;
                return;
            }
            Task canceled = Task.Delay(Timeout.Infinite, token);
            if (await Task.WhenAny(task, canceled) == canceled)
            {
                _ = task.ContinueWith(completed => { _ = completed.Exception; },
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted |
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                await canceled;
            }
            await task;
        }

        private void ReleaseRoomSession()
        {
            IUANetworkBootstrapSession room = roomSession;
            roomSession = null;
            if (room == null)
                return;
            room.PhaseChanged -= HandleRoomPhaseChanged;
            room.Dispose();
        }

        private void HandleRoomPhaseChanged(UARoomPhase phase)
        {
            if (State != UAOnlineSessionState.InRoom || !platform.IsHost)
                return;
            UAOnlineRoomStatus status;
            switch (phase)
            {
                case UARoomPhase.WaitingForPlayer:
                    status = UAOnlineRoomStatus.WaitingForPlayer;
                    break;
                case UARoomPhase.ValidatingDecks:
                    status = UAOnlineRoomStatus.ValidatingDecks;
                    break;
                case UARoomPhase.WaitingForReady:
                    status = UAOnlineRoomStatus.WaitingForReady;
                    break;
                case UARoomPhase.InMatch:
                    status = UAOnlineRoomStatus.InMatch;
                    break;
                default:
                    return;
            }
            phaseUpdateTask = UpdateHostPhaseAsync(phaseUpdateTask, status);
        }

        private async Task UpdateHostPhaseAsync(Task previous,
            UAOnlineRoomStatus status)
        {
            try { await previous; }
            catch { /* A failed earlier update must not stop the queue. */ }
            if (phaseWritesTimedOut)
                return;
            Task update = null;
            try
            {
                await WithTimeoutAsync(ct => update = platform.UpdateHostRoomAsync(status,
                    status != UAOnlineRoomStatus.WaitingForPlayer, ct),
                    membershipTimeout, CancellationToken.None);
            }
            catch (Exception error)
            {
                if (error is UAOnlineException online &&
                    online.Code == UAOnlineErrorCode.Timeout)
                    phaseWritesTimedOut = true;
                try
                {
                    Translate(error, UAOnlineErrorCode.ServiceUnavailable,
                        CancellationToken.None);
                }
                catch { /* An error observer must not fault the update queue. */ }
            }
            // 超时只结束等待，旧 SDK 写入仍占有本房间，完成前不能清理或写下一阶段。
            if (update != null)
            {
                try { await update; }
                catch { /* 已在上方报告，排空后才能离开。 */ }
            }
        }

        private void HandlePlayerNamesChanged(IReadOnlyList<string> names)
        {
            if (State == UAOnlineSessionState.Creating ||
                State == UAOnlineSessionState.Joining ||
                State == UAOnlineSessionState.InRoom ||
                State == UAOnlineSessionState.Reconnecting)
                SetPlayerNames(names ?? Array.Empty<string>());
        }

        private void SetPlayerNames(IReadOnlyList<string> names)
        {
            playerNames = new ReadOnlyCollection<string>(names.ToArray());
            PlayerNamesChanged?.Invoke(playerNames);
        }

        private void SetState(UAOnlineSessionState value)
        {
            if (State == value)
                return;
            State = value;
            try { StateChanged?.Invoke(value); }
            catch { /* An observer must not interrupt the session lifecycle. */ }
        }

        private static async Task WithTimeoutAsync(
            Func<CancellationToken, Task> action, TimeSpan timeout,
            CancellationToken token)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token);
            linked.CancelAfter(timeout);
            try { await AwaitWithCancellationAsync(action(linked.Token), linked.Token); }
            catch (OperationCanceledException error) when (!token.IsCancellationRequested &&
                linked.IsCancellationRequested)
            {
                throw new UAOnlineException(UAOnlineErrorCode.Timeout,
                    Message(UAOnlineErrorCode.Timeout), error);
            }
        }

        private static async Task<T> WithTimeoutAsync<T>(
            Func<CancellationToken, Task<T>> action, TimeSpan timeout,
            CancellationToken token)
        {
            T result = default;
            await WithTimeoutAsync(async ct => { result = await action(ct); },
                timeout, token);
            return result;
        }

        private UAOnlineException Fail(UAOnlineErrorCode code,
            Exception inner = null)
        {
            string message = Message(code);
            Action<UAOnlineErrorCode, string> observers = ErrorRaised;
            if (observers != null)
            {
                foreach (Action<UAOnlineErrorCode, string> observer in
                    observers.GetInvocationList())
                {
                    try { observer(code, message); }
                    catch { /* An observer must not replace the original error. */ }
                }
            }
            return new UAOnlineException(code, message, inner);
        }

        private Exception Translate(Exception error, UAOnlineErrorCode fallback,
            CancellationToken token)
        {
            if (error is OperationCanceledException && token.IsCancellationRequested)
                return error;
            UAOnlineErrorCode code = error is UAOnlineException online ?
                online.Code : fallback;
            return Fail(code, error);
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

        private void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(UAOnlineSession));
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            platform.ActivePlayerNamesChanged -= HandlePlayerNamesChanged;
            ReleaseRoomSession();
        }
    }
}
