using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FYP.UA.Networking.Tests
{
    public sealed class UAOnlineSessionTests
    {
        private static readonly UAOnlineCompatibility Compatibility =
            new UAOnlineCompatibility("1", 1, "rules", "cards");

        [Test]
        public async Task InitializeAndRefreshExposeOnlyCompatibleJoinableRooms()
        {
            var platform = new FakeOnlinePlatform();
            platform.Rooms.Add(Room("oldest", createdSeconds: 1));
            platform.Rooms.Add(Room("newest", createdSeconds: 2));
            platform.Rooms.Add(Room("full", playerCount: 2));
            platform.Rooms.Add(Room("closed", status: UAOnlineRoomStatus.Closing));
            platform.Rooms.Add(Room("wrong", compatibility:
                new UAOnlineCompatibility("2", 1, "rules", "cards")));
            using var online = Create(platform);
            await online.InitializeAsync("  玩家-1234  ");
            await online.RefreshRoomsAsync();
            Assert.That(platform.InitializedEnvironment,
                Is.EqualTo(UAOnlineSession.EnvironmentName));
            Assert.That(online.DisplayName, Is.EqualTo("玩家-1234"));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            Assert.That(online.Rooms.Select(room => room.Id),
                Is.EqualTo(new[] { "newest", "oldest" }));
        }

        [UnityTest]
        public IEnumerator RefreshSkipsWhileBusyAndWithinRefreshInterval()
        {
            return Run(async () =>
            {
            var platform = new FakeOnlinePlatform { PauseCreate = true };
            using var online = Create(platform);
            await online.InitializeAsync("Host");
            await online.RefreshRoomsAsync();
            await online.RefreshRoomsAsync();
            Assert.That(platform.QueryCalls, Is.EqualTo(1));
            Task create = online.CreateRoomAsync("Room", ValidDeck());
            await online.RefreshRoomsAsync();
            Assert.That(platform.QueryCalls, Is.EqualTo(1));
            platform.ReleaseCreate();
            await create;
            await online.RefreshRoomsAsync();
            Assert.That(platform.QueryCalls, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task CreateAttachesHostWithoutCallingLanStart()
        {
            var platform = new FakeOnlinePlatform();
            var room = new FakeBootstrapSession();
            using var online = Create(platform, _ => room);
            await online.InitializeAsync("Host");
            await online.CreateRoomAsync("  EVA Room  ", ValidDeck());
            Assert.That(platform.CreatedName, Is.EqualTo("EVA Room"));
            Assert.That(room.AttachHostCalls, Is.EqualTo(1));
            Assert.That(room.StartHostCalls, Is.Zero);
            Assert.That(online.RoomSession, Is.SameAs(room));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
        }

        [Test]
        public async Task JoinRevalidatesAndCleansPartialMembershipOnAttachFailure()
        {
            var platform = new FakeOnlinePlatform();
            platform.Rooms.Add(Room("room"));
            var room = new FakeBootstrapSession { AttachClientResult = false };
            using var online = Create(platform, _ => room);
            await online.InitializeAsync("Client");
            await online.RefreshRoomsAsync();
            UAOnlineException error = Assert.ThrowsAsync<UAOnlineException>(
                () => online.JoinRoomAsync("room", ValidDeck()));
            Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.ConnectionFailed));
            Assert.That(error.Message, Is.EqualTo("Unable to connect to the host"));
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(room.Disposed, Is.True);
            Assert.That(online.RoomSession, Is.Null);
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
        }

        [TestCase(UAOnlineRoomStatus.Closing, 1, "1", UAOnlineErrorCode.RoomClosed)]
        [TestCase(UAOnlineRoomStatus.WaitingForPlayer, 1, "2", UAOnlineErrorCode.IncompatibleVersion)]
        public async Task JoinRevalidatesMembershipBeforeAttach(
            UAOnlineRoomStatus status, int players, string build,
            UAOnlineErrorCode expected)
        {
            var platform = new FakeOnlinePlatform
            {
                JoinResult = new UAOnlineMembership(Room("room", players,
                    status: status, compatibility: new UAOnlineCompatibility(
                        build, 1, "rules", "cards")), false)
            };
            platform.Rooms.Add(Room("room"));
            var room = new FakeBootstrapSession();
            using var online = Create(platform, _ => room);
            await online.InitializeAsync("Client");
            await online.RefreshRoomsAsync();
            UAOnlineException error = Assert.ThrowsAsync<UAOnlineException>(
                () => online.JoinRoomAsync("room", ValidDeck()));
            Assert.That(error.Code, Is.EqualTo(expected));
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(room.AttachClientCalls, Is.Zero);
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
        }

        [UnityTest]
        public IEnumerator JoiningSecondSeatAcceptsTwoOfTwoMembership()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform
                {
                    JoinResult = new UAOnlineMembership(Room("room", 2), false)
                };
                platform.Rooms.Add(Room("room"));
                var bridge = new FakeBootstrapSession();
                using var online = Create(platform, _ => bridge);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
                Assert.That(bridge.AttachClientCalls, Is.EqualTo(1));
                Assert.That(platform.LeaveCalls, Is.Zero);
            });
        }

        [UnityTest]
        public IEnumerator JoinRequiresJoinableListedRoomBeforeSdkCall()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform();
                platform.Rooms.Add(Room("room"));
                using var online = Create(platform);
                await online.InitializeAsync("Client");
                UAOnlineException error = null;
                try { await online.JoinRoomAsync("room", ValidDeck()); }
                catch (UAOnlineException caught) { error = caught; }
                Assert.That(error?.Code, Is.EqualTo(UAOnlineErrorCode.RoomClosed));
                Assert.That(platform.JoinCalls, Is.Zero);
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Assert.That(platform.JoinCalls, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator MembershipOperationsSerializeAndLeaveIsIdempotent()
        {
            return Run(async () =>
            {
            var platform = new FakeOnlinePlatform { PauseCreate = true };
            using var online = Create(platform);
            await online.InitializeAsync("Host");
            Task create = online.CreateRoomAsync("Room", ValidDeck());
            Assert.ThrowsAsync<InvalidOperationException>(() =>
                online.JoinRoomAsync("other", ValidDeck()));
            platform.ReleaseCreate();
            await create;
            await Task.WhenAll(online.LeaveAsync(), online.LeaveAsync());
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [Test]
        public async Task FailedLeaveKeepsMembershipBlockedUntilRetrySucceeds()
        {
            var platform = new FakeOnlinePlatform { FailLeaveAttempts = 1 };
            using var online = Create(platform);
            await online.InitializeAsync("Host");
            await online.CreateRoomAsync("Room", ValidDeck());
            UAOnlineException error = Assert.ThrowsAsync<UAOnlineException>(
                () => online.LeaveAsync());
            Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.ServiceUnavailable));
            Assert.That(error.Message, Is.EqualTo("Online services are temporarily unavailable"));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
            Assert.That(platform.HasActiveSession, Is.True);
            Assert.ThrowsAsync<InvalidOperationException>(() =>
                online.CreateRoomAsync("Other", ValidDeck()));
            await online.LeaveAsync();
            Assert.That(platform.LeaveCalls, Is.EqualTo(2));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
        }

        [UnityTest]
        public IEnumerator ThrowingErrorObserverPreservesLeaveErrorAndRetry()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform
                {
                    FailLeaveAttempts = 1, PauseLeave = true
                };
                using var online = Create(platform);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                var observed = new List<(UAOnlineErrorCode, string)>();
                online.ErrorRaised += (_, __) =>
                    throw new InvalidOperationException("Observer failed.");
                online.ErrorRaised += (code, message) =>
                    observed.Add((code, message));

                Task leave = online.LeaveAsync();
                Assert.That(leave.IsCompleted, Is.False);
                platform.ReleaseLeave();
                UAOnlineException error = null;
                try { await leave; }
                catch (UAOnlineException caught) { error = caught; }
                Assert.That(error?.Code,
                    Is.EqualTo(UAOnlineErrorCode.ServiceUnavailable));
                Assert.That(error?.Message,
                    Is.EqualTo("Online services are temporarily unavailable"));
                Assert.That(observed, Is.EqualTo(new[]
                {
                    (UAOnlineErrorCode.ServiceUnavailable,
                        "Online services are temporarily unavailable")
                }));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
                Assert.That(platform.HasActiveSession, Is.True);
                await online.LeaveAsync();
                Assert.That(platform.LeaveCalls, Is.EqualTo(2));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [UnityTest]
        public IEnumerator TimedOutLeaveRetainsMembershipForRetry()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform
                {
                    NeverCompleteFirstLeave = true
                };
                using var online = Create(platform,
                    leaveTimeout: TimeSpan.FromMilliseconds(30));
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                UAOnlineException error = null;
                try { await online.LeaveAsync(); }
                catch (UAOnlineException caught) { error = caught; }
                Assert.That(error?.Code, Is.EqualTo(UAOnlineErrorCode.Timeout));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
                Assert.That(platform.HasActiveSession, Is.True);
                await online.LeaveAsync();
                Assert.That(platform.LeaveCalls, Is.EqualTo(2));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [Test]
        public async Task EntryErrorSurvivesCleanupFailureAndLeavesRetryableState()
        {
            var platform = new FakeOnlinePlatform { FailLeaveAttempts = 1 };
            platform.Rooms.Add(Room("room"));
            var room = new FakeBootstrapSession { AttachClientResult = false };
            using var online = Create(platform, _ => room);
            var errors = new List<UAOnlineErrorCode>();
            online.ErrorRaised += (code, _) => errors.Add(code);
            await online.InitializeAsync("Client");
            await online.RefreshRoomsAsync();
            UAOnlineException error = Assert.ThrowsAsync<UAOnlineException>(
                () => online.JoinRoomAsync("room", ValidDeck()));
            Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.ConnectionFailed));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
            Assert.That(platform.HasActiveSession, Is.True);
            Assert.That(errors, Is.EqualTo(new[]
            {
                UAOnlineErrorCode.ServiceUnavailable,
                UAOnlineErrorCode.ConnectionFailed
            }));
            await online.LeaveAsync();
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
        }

        [UnityTest]
        public IEnumerator ThrowingErrorObserverPreservesEntryFailureCleanupState()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform
                {
                    FailLeaveAttempts = 1, PauseLeave = true
                };
                platform.Rooms.Add(Room("room"));
                var room = new FakeBootstrapSession
                {
                    AttachClientResult = false
                };
                using var online = Create(platform, _ => room);
                var observed = new List<UAOnlineErrorCode>();
                online.ErrorRaised += (_, __) =>
                    throw new InvalidOperationException("Observer failed.");
                online.ErrorRaised += (code, _) => observed.Add(code);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();

                Task join = online.JoinRoomAsync("room", ValidDeck());
                Assert.That(join.IsCompleted, Is.False);
                platform.ReleaseLeave();
                UAOnlineException error = null;
                try { await join; }
                catch (UAOnlineException caught) { error = caught; }
                Assert.That(error?.Code,
                    Is.EqualTo(UAOnlineErrorCode.ConnectionFailed));
                Assert.That(error?.Message, Is.EqualTo("Unable to connect to the host"));
                Assert.That(observed, Is.EqualTo(new[]
                {
                    UAOnlineErrorCode.ServiceUnavailable,
                    UAOnlineErrorCode.ConnectionFailed
                }));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
                Assert.That(platform.HasActiveSession, Is.True);
                await online.LeaveAsync();
                Assert.That(platform.LeaveCalls, Is.EqualTo(2));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [UnityTest]
        public IEnumerator ConcurrentLeaveCallsReturnTheSamePendingTask()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseLeave = true };
                using var online = Create(platform);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                Task first = online.LeaveAsync();
                Task second = online.LeaveAsync();
                Assert.That(second, Is.SameAs(first));
                Assert.That(first.IsCompleted, Is.False);
                platform.ReleaseLeave();
                await first;
                Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator LeavingStateObserverFailureDoesNotStrandCleanup()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform();
                using var online = Create(platform);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                online.StateChanged += state =>
                {
                    if (state == UAOnlineSessionState.Leaving)
                        throw new InvalidOperationException("Observer failed.");
                };

                Task leave = online.LeaveAsync();
                Assert.That(await Task.WhenAny(leave, Task.Delay(300)),
                    Is.SameAs(leave), "Leave must finish despite the observer.");
                await leave;
                Assert.That(platform.LeaveCalls, Is.EqualTo(1));
                Assert.That(platform.HasActiveSession, Is.False);
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));

                await online.CreateRoomAsync("Again", ValidDeck());
                await online.LeaveAsync();
                Assert.That(platform.LeaveCalls, Is.EqualTo(2));
            });
        }

        [UnityTest]
        public IEnumerator LeaveDeadlineIncludesWaitingForPendingCreate()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseCreate = true };
                using var online = Create(platform,
                    operationTimeout: TimeSpan.FromSeconds(2),
                    leaveTimeout: TimeSpan.FromMilliseconds(30));
                await online.InitializeAsync("Host");
                Task create = online.CreateRoomAsync("Room", ValidDeck());
                Task leave = online.LeaveAsync();
                Assert.That(online.LeaveAsync(), Is.SameAs(leave));
                UAOnlineException error = null;
                try
                {
                    Task first = await Task.WhenAny(leave, Task.Delay(300));
                    Assert.That(first, Is.SameAs(leave),
                        "Leave must time out while waiting for the membership gate.");
                    try { await leave; }
                    catch (UAOnlineException caught) { error = caught; }
                    Assert.That(error?.Code, Is.EqualTo(UAOnlineErrorCode.Timeout));
                    Assert.That(online.State,
                        Is.EqualTo(UAOnlineSessionState.Leaving));
                    Assert.That(platform.LeaveCalls, Is.Zero);
                    Assert.ThrowsAsync<InvalidOperationException>(() =>
                        online.JoinRoomAsync("other", ValidDeck()));
                }
                finally
                {
                    platform.ReleaseCreate();
                    try { await create; }
                    catch (UAOnlineException) { }
                }
                await online.LeaveAsync();
                Assert.That(platform.HasActiveSession, Is.False);
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [UnityTest]
        public IEnumerator IgnoredEntryCancellationKeepsOwnershipWithoutExtendingMembershipDeadline()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseCreate = true };
                using var online = Create(platform,
                    operationTimeout: TimeSpan.FromMilliseconds(30),
                    leaveTimeout: TimeSpan.FromSeconds(2));
                await online.InitializeAsync("Host");
                Task create = online.CreateRoomAsync("Room", ValidDeck());
                try
                {
                    Assert.That(await Task.WhenAny(create, Task.Delay(500)),
                        Is.SameAs(create), "成员 deadline 不应再等待清理 deadline");
                    try { await create; Assert.Fail("应超时"); }
                    catch (UAOnlineException error)
                    { Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.Timeout)); }
                    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
                    Assert.ThrowsAsync<InvalidOperationException>(() =>
                        online.CreateRoomAsync("New Room", ValidDeck()));
                    Assert.That(platform.LeaveCalls, Is.Zero);
                }
                finally
                {
                    platform.ReleaseCreate();
                    try { await create; } catch (UAOnlineException) { }
                }
                await online.LeaveAsync();
                Assert.That(platform.LeaveCalls, Is.EqualTo(1));
                await online.CreateRoomAsync("New Room", ValidDeck());
                Assert.That(platform.HasActiveSession, Is.True);
            });
        }

        [UnityTest]
        public IEnumerator IgnoredLeaveCancellationReturnsAtDeadlineAndRetryOwnsOriginalTask()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseLeave = true };
                using var online = Create(platform,
                    leaveTimeout: TimeSpan.FromMilliseconds(30));
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                Task leave = online.LeaveAsync();
                try
                {
                    Assert.That(await Task.WhenAny(leave, Task.Delay(500)),
                        Is.SameAs(leave), "忽略取消的 SDK 离开仍必须按时返回");
                    try { await leave; Assert.Fail("应超时"); }
                    catch (UAOnlineException error)
                    { Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.Timeout)); }
                    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
                    Task retry = online.LeaveAsync();
                    Assert.That(platform.LeaveCalls, Is.EqualTo(1), "重试必须沿用原 SDK task");
                    platform.ReleaseLeave();
                    await retry;
                    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
                    await online.CreateRoomAsync("New Room", ValidDeck());
                    Assert.That(platform.HasActiveSession, Is.True);
                }
                finally
                {
                    platform.ReleaseLeave();
                    try { await leave; } catch (UAOnlineException) { }
                }
            });
        }

        [UnityTest]
        public IEnumerator IgnoredPhaseCancellationReportsDeadlineAndBlocksCleanupUntilDrained()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseFirstUpdate = true };
                var room = new FakeBootstrapSession();
                using var online = Create(platform, _ => room,
                    operationTimeout: TimeSpan.FromMilliseconds(30),
                    leaveTimeout: TimeSpan.FromMilliseconds(30));
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                var timeout = new TaskCompletionSource<bool>();
                online.ErrorRaised += (code, _) =>
                { if (code == UAOnlineErrorCode.Timeout) timeout.TrySetResult(true); };
                room.RaisePhase(UARoomPhase.ValidatingDecks);
                try
                {
                    Assert.That(await Task.WhenAny(timeout.Task, Task.Delay(500)),
                        Is.SameAs(timeout.Task), "忽略取消的属性写入必须报告超时");
                    room.RaisePhase(UARoomPhase.WaitingForReady);
                    Task leave = online.LeaveAsync();
                    try { await leave; Assert.Fail("等待阶段写入应超时"); }
                    catch (UAOnlineException error)
                    { Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.Timeout)); }
                    Assert.That(platform.LeaveCalls, Is.Zero);
                    Assert.That(platform.Updates.Count, Is.EqualTo(1));
                    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Leaving));
                }
                finally { platform.ReleaseFirstUpdate(); }
                await online.LeaveAsync();
                Assert.That(platform.LeaveCalls, Is.EqualTo(1));
                Assert.That(platform.Updates.Count, Is.EqualTo(1));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [UnityTest]
        public IEnumerator HostPhaseWritesSerializeAndLeaveWaitsForTheirDrain()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseFirstUpdate = true };
                var room = new FakeBootstrapSession();
                using var online = Create(platform, _ => room);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                room.RaisePhase(UARoomPhase.ValidatingDecks);
                room.RaisePhase(UARoomPhase.WaitingForReady);
                Assert.That(platform.Updates.Count, Is.EqualTo(1),
                    "The second phase must wait for the first platform write.");
                Task leave = online.LeaveAsync();
                platform.ReleaseFirstUpdate();
                await leave;
                Assert.That(platform.UpdateOrder, Is.EqualTo(new[]
                {
                    "start:ValidatingDecks", "end:ValidatingDecks",
                    "start:WaitingForReady", "end:WaitingForReady", "leave"
                }));
            });
        }

        [Test]
        public async Task PhaseErrorObserverFailureDoesNotBlockLaterUpdatesOrLeave()
        {
            var platform = new FakeOnlinePlatform { FailFirstUpdate = true };
            var room = new FakeBootstrapSession();
            using var online = Create(platform, _ => room);
            await online.InitializeAsync("Host");
            await online.CreateRoomAsync("Room", ValidDeck());
            online.ErrorRaised += (_, __) => throw new InvalidOperationException(
                "Observer failed.");
            room.RaisePhase(UARoomPhase.ValidatingDecks);
            room.RaisePhase(UARoomPhase.WaitingForReady);
            await online.LeaveAsync();
            Assert.That(platform.Updates.Select(update => update.Item1),
                Is.EqualTo(new[] { UAOnlineRoomStatus.ValidatingDecks,
                    UAOnlineRoomStatus.WaitingForReady }));
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
        }

        [UnityTest]
        public IEnumerator TimedOutCreateCleansMembershipAndReturnsToBrowsing()
        {
            return Run(async () =>
            {
            var platform = new FakeOnlinePlatform { NeverCompleteCreate = true };
            using var online = Create(platform,
                operationTimeout: TimeSpan.FromMilliseconds(20));
            await online.InitializeAsync("Host");
            UAOnlineException error = null;
            try { await online.CreateRoomAsync("Room", ValidDeck()); }
            catch (UAOnlineException caught) { error = caught; }
            Assert.That(error, Is.Not.Null);
            Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.Timeout));
            Assert.That(error.Message, Is.EqualTo("Connection timed out"));
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [Test]
        public async Task HostPhaseUpdatesStatusAndLockButClientDoesNot()
        {
            var hostPlatform = new FakeOnlinePlatform();
            var hostRoom = new FakeBootstrapSession();
            using (var host = Create(hostPlatform, _ => hostRoom))
            {
                await host.InitializeAsync("Host");
                await host.CreateRoomAsync("Room", ValidDeck());
                hostRoom.RaisePhase(UARoomPhase.WaitingForPlayer);
                hostRoom.RaisePhase(UARoomPhase.ValidatingDecks);
                hostRoom.RaisePhase(UARoomPhase.WaitingForReady);
                hostRoom.RaisePhase(UARoomPhase.InMatch);
                await hostPlatform.WaitForUpdatesAsync(4);
                Assert.That(hostPlatform.Updates, Is.EqualTo(new[]
                {
                    (UAOnlineRoomStatus.WaitingForPlayer, false),
                    (UAOnlineRoomStatus.ValidatingDecks, true),
                    (UAOnlineRoomStatus.WaitingForReady, true),
                    (UAOnlineRoomStatus.InMatch, true)
                }));
                await host.LeaveAsync();
                hostRoom.RaisePhase(UARoomPhase.InMatch);
                Assert.That(hostPlatform.Updates.Count, Is.EqualTo(4));
            }

            var clientPlatform = new FakeOnlinePlatform();
            clientPlatform.Rooms.Add(Room("room"));
            var clientRoom = new FakeBootstrapSession();
            using var client = Create(clientPlatform, _ => clientRoom);
            await client.InitializeAsync("Client");
            await client.RefreshRoomsAsync();
            await client.JoinRoomAsync("room", ValidDeck());
            clientRoom.RaisePhase(UARoomPhase.InMatch);
            Assert.That(clientPlatform.Updates, Is.Empty);
        }

        [Test]
        public async Task PlayerNamesAreCopiedAndClearedOnLeave()
        {
            var platform = new FakeOnlinePlatform();
            using var online = Create(platform);
            await online.InitializeAsync("Host");
            await online.CreateRoomAsync("Room", ValidDeck());
            var source = new List<string> { "Host", "Client" };
            platform.RaiseNames(source);
            source[0] = "Changed";
            Assert.That(online.PlayerNames, Is.EqualTo(new[] { "Host", "Client" }));
            Assert.Throws<NotSupportedException>(() =>
                ((IList<string>)online.PlayerNames)[0] = "Changed");
            await online.LeaveAsync();
            Assert.That(online.PlayerNames, Is.Empty);
            platform.RaiseNames(new[] { "Late" });
            Assert.That(online.PlayerNames, Is.Empty);
        }

        [UnityTest]
        public IEnumerator TransientReconnectFailureRetainsRoomAndRetries()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { FailReconnectAttempts = 1 };
                platform.Rooms.Add(Room("room"));
                var bridge = new FakeBootstrapSession();
                using var online = Create(platform, _ => bridge);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());

                Assert.That(online.TryBeginReconnect(), Is.True);
                await online.ReconnectAsync();

                Assert.That(platform.ReconnectCalls, Is.EqualTo(2));
                Assert.That(platform.LeaveCalls, Is.Zero,
                    "A temporary network failure must not dispose the match and its reconnect credentials.");
                Assert.That(bridge.Disposed, Is.False);
                Assert.That(online.RoomSession, Is.SameAs(bridge));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
            });
        }

        [UnityTest]
        public IEnumerator ReconnectWaitsForNgoToBecomeReadyWithoutLeavingRoom()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform();
                platform.Rooms.Add(Room("room"));
                var bridge = new FakeBootstrapSession();
                int attempts = 0;
                using var online = Create(platform, _ => bridge,
                    reattach: () => ++attempts > 1);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Assert.That(online.TryBeginReconnect(), Is.True);

                await online.ReconnectAsync();

                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(platform.ReconnectCalls, Is.EqualTo(1),
                    "Waiting for NGO must not reacquire the cloud membership.");
                Assert.That(platform.LeaveCalls, Is.Zero);
                Assert.That(bridge.Disposed, Is.False);
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
            });
        }

        [UnityTest]
        public IEnumerator ReconnectRetriesStopOnLeaveAndDeadline()
        {
            return Run(async () =>
            {
                foreach (bool leave in new[] { true, false })
                {
                    var platform = new FakeOnlinePlatform
                    {
                        ReconnectError = new UAOnlineException(
                            UAOnlineErrorCode.ConnectionFailed, "Still offline")
                    };
                    platform.Rooms.Add(Room("room"));
                    var bridge = new FakeBootstrapSession();
                    using var online = Create(platform, _ => bridge,
                        operationTimeout: TimeSpan.FromMilliseconds(100));
                    await online.InitializeAsync("Client");
                    await online.RefreshRoomsAsync();
                    await online.JoinRoomAsync("room", ValidDeck());
                    Assert.That(online.TryBeginReconnect(), Is.True);
                    if (leave)
                        await online.LeaveAsync();
                    await online.ReconnectAsync();
                    Assert.That(platform.ReconnectCalls, Is.EqualTo(1));
                    Assert.That(bridge.Disposed, Is.True);
                    Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
                }
            });
        }

        [UnityTest]
        public IEnumerator ClientDisconnectReconnectsSessionThenReattachesNgo()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseReconnect = true };
                platform.Rooms.Add(Room("room"));
                var bridge = new FakeBootstrapSession();
                int ngoReattachCalls = 0;
                using var online = Create(platform, _ => bridge,
                    reattach: () =>
                    {
                        Assert.That(platform.ReconnectedId, Is.EqualTo("room"));
                        ngoReattachCalls++;
                        return true;
                    });
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Assert.That(online.TryBeginReconnect(), Is.True);
                Assert.That(online.TryBeginReconnect(), Is.False);
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Reconnecting));
                platform.ReleaseReconnect();
                await online.ReconnectAsync();
                Assert.That(platform.ReconnectedId, Is.EqualTo("room"));
                Assert.That(bridge.Disposed, Is.False);
                Assert.That(ngoReattachCalls, Is.EqualTo(1));
                Assert.That(bridge.AttachClientCalls, Is.EqualTo(2));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
            });
        }

        [UnityTest]
        public IEnumerator ReconnectingObserverCanAwaitOwnedOperationSynchronously()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseReconnect = true };
                platform.Rooms.Add(Room("room"));
                using var online = Create(platform);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Task observed = null;
                online.StateChanged += state =>
                {
                    if (state == UAOnlineSessionState.Reconnecting)
                        observed = online.ReconnectAsync();
                };

                Assert.That(online.TryBeginReconnect(), Is.True);
                Assert.That(observed, Is.Not.Null);
                Assert.That(observed, Is.SameAs(online.ReconnectAsync()));
                Assert.That(observed.IsCompleted, Is.False);
                platform.ReleaseReconnect();
                await observed;
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
            });
        }

        [UnityTest]
        public IEnumerator InRoomObserverCannotRestartSynchronousReconnect()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform();
                platform.Rooms.Add(Room("room"));
                var bridge = new FakeBootstrapSession();
                using var online = Create(platform, _ => bridge);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                bool? restarted = null;
                Task firstReconnect = null;
                online.StateChanged += state =>
                {
                    if (state != UAOnlineSessionState.InRoom || restarted.HasValue)
                        return;
                    firstReconnect = online.ReconnectAsync();
                    restarted = false;
                    restarted = online.TryBeginReconnect();
                };

                Assert.That(online.TryBeginReconnect(), Is.True);
                Assert.That(firstReconnect, Is.Not.Null);
                await firstReconnect;
                Assert.That(restarted, Is.False);
                Assert.That(platform.ReconnectCalls, Is.EqualTo(1));
                Assert.That(platform.LeaveCalls, Is.Zero);
                Assert.That(bridge.Disposed, Is.False);
                Assert.That(online.RoomSession, Is.SameAs(bridge));
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
            });
        }

        [UnityTest]
        public IEnumerator ReconnectingObserverLeaveOwnsOperationBeforeSdkStarts()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseLeave = true };
                platform.Rooms.Add(Room("room"));
                using var online = Create(platform);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Task leave = null;
                online.StateChanged += state =>
                {
                    if (state == UAOnlineSessionState.Reconnecting)
                        leave = online.LeaveAsync();
                };

                Assert.That(online.TryBeginReconnect(), Is.True);
                Task reconnect = online.ReconnectAsync();
                Assert.That(leave, Is.Not.Null);
                Assert.That(reconnect.IsCompleted, Is.False,
                    "The reconnect operation must wait for its owner to leave.");
                Assert.That(platform.ReconnectedId, Is.Null);
                platform.ReleaseLeave();
                await Task.WhenAll(leave, reconnect);
                Assert.That(platform.ReconnectedId, Is.Null);
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            });
        }

        [UnityTest]
        public IEnumerator ReconnectAcceptsAnExistingLockedMatch()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform
                {
                    ReconnectResult = new UAOnlineMembership(Room("room", 2,
                        status: UAOnlineRoomStatus.InMatch), false)
                };
                platform.Rooms.Add(Room("room"));
                using var online = Create(platform);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                Assert.That(online.TryBeginReconnect(), Is.True);
                await online.ReconnectAsync();
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.InRoom));
                Assert.That(platform.LeaveCalls, Is.Zero);
            });
        }

        [UnityTest]
        public IEnumerator HostLossCleansUpAndReturnsToBrowsingWithoutMigration()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform
                {
                    ReconnectError = new UAOnlineException(
                        UAOnlineErrorCode.HostLeft, "SDK message")
                };
                platform.Rooms.Add(Room("room"));
                var bridge = new FakeBootstrapSession();
                using var online = Create(platform, _ => bridge);
                await online.InitializeAsync("Client");
                await online.RefreshRoomsAsync();
                await online.JoinRoomAsync("room", ValidDeck());
                var errors = new List<(UAOnlineErrorCode, string)>();
                online.ErrorRaised += (code, message) =>
                    errors.Add((code, message));
                Assert.That(online.TryBeginReconnect(), Is.True);
                await online.ReconnectAsync();
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
                Assert.That(platform.LeaveCalls, Is.EqualTo(1));
                Assert.That(bridge.Disposed, Is.True);
                Assert.That(errors, Does.Contain((UAOnlineErrorCode.HostLeft,
                    "The host disconnected. The match has ended.")));
            });
        }

        [UnityTest]
        public IEnumerator OnlineOwnerWaitsForLeaveBeforeDisposalAndSceneLoad()
        {
            return Run(async () =>
            {
                Type ownerType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(assembly => assembly.GetType(
                        "UAOnlineBootstrapRuntimeOwner"))
                    .FirstOrDefault(type => type != null);
                Assert.That(ownerType, Is.Not.Null);
                var platform = new FakeOnlinePlatform { PauseLeave = true };
                using var online = Create(platform);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                GameObject gameObject = new GameObject("online-owner-order-test");
                try
                {
                    Component owner = gameObject.AddComponent(ownerType);
                    ((Behaviour)owner).enabled = false;
                    ownerType.GetField("onlineSession",
                        System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic)
                        .SetValue(owner, online);
                    int sceneLoads = 0;
                    ownerType.GetField("loadScene",
                        System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic)
                        .SetValue(owner, new Action<string>(_ => sceneLoads++));
                    Task returning = (Task)ownerType.GetMethod(
                        "ReturnToMainMenuAsync").Invoke(owner, null);
                    Assert.That(sceneLoads, Is.Zero);
                    Assert.That(returning.IsCompleted, Is.False);
                    platform.ReleaseLeave();
                    await returning;
                    Assert.That(platform.LeaveCalls, Is.EqualTo(1));
                    Assert.That(sceneLoads, Is.EqualTo(1));
                }
                finally
                {
                    if (gameObject != null)
                        UnityEngine.Object.DestroyImmediate(gameObject);
                }
            });
        }

        [UnityTest]
        public IEnumerator DestroyedOwnerRetainsFailedLeaveForExplicitRetry()
        {
            return Run(async () =>
            {
                Type ownerType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(assembly => assembly.GetType(
                        "UAOnlineBootstrapRuntimeOwner"))
                    .FirstOrDefault(type => type != null);
                Assert.That(ownerType, Is.Not.Null);
                var platform = new FakeOnlinePlatform { FailLeaveAttempts = 1 };
                var online = Create(platform);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                GameObject gameObject = new GameObject("failed-owner-destroy");
                Component owner = gameObject.AddComponent(ownerType);
                ((Behaviour)owner).enabled = false;
                ownerType.GetField("onlineSession",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic)
                    .SetValue(owner, online);

                LogAssert.Expect(LogType.Error,
                    new System.Text.RegularExpressions.Regex(
                        "UA online leave failed on destroy"));
                UnityEngine.Object.DestroyImmediate(gameObject);

                var pendingProperty = ownerType.GetProperty(
                    "HasPendingCleanup",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.Public);
                var retry = ownerType.GetMethod("RetryPendingCleanupAsync",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.Public);
                Assert.That(pendingProperty, Is.Not.Null);
                Assert.That(retry, Is.Not.Null);
                Assert.That(pendingProperty.GetValue(null), Is.EqualTo(true));
                Assert.That(platform.HasActiveSession, Is.True);
                await (Task)retry.Invoke(null, null);
                Assert.That(platform.LeaveCalls, Is.EqualTo(2));
                Assert.That(platform.HasActiveSession, Is.False);
                Assert.That(pendingProperty.GetValue(null), Is.EqualTo(false));
                Assert.Throws<ObjectDisposedException>(() => online.LeaveAsync());
            });
        }

        [UnityTest]
        public IEnumerator EmptyReplacementOwnerCannotErasePendingCleanup()
        {
            return Run(async () =>
            {
                Type ownerType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(assembly => assembly.GetType(
                        "UAOnlineBootstrapRuntimeOwner"))
                    .FirstOrDefault(type => type != null);
                var platform = new FakeOnlinePlatform { FailLeaveAttempts = 1 };
                var online = Create(platform);
                await online.InitializeAsync("Host");
                await online.CreateRoomAsync("Room", ValidDeck());
                GameObject first = new GameObject("failed-owner");
                Component firstOwner = first.AddComponent(ownerType);
                ((Behaviour)firstOwner).enabled = false;
                ownerType.GetField("onlineSession",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic)
                    .SetValue(firstOwner, online);
                LogAssert.Expect(LogType.Error,
                    new System.Text.RegularExpressions.Regex(
                        "UA online leave failed on destroy"));
                UnityEngine.Object.DestroyImmediate(first);

                GameObject second = new GameObject("empty-replacement-owner");
                Component secondOwner = second.AddComponent(ownerType);
                ((Behaviour)secondOwner).enabled = false;
                UnityEngine.Object.DestroyImmediate(second);

                var pending = ownerType.GetProperty("HasPendingCleanup");
                Assert.That(pending.GetValue(null), Is.EqualTo(true));
                await (Task)ownerType.GetMethod("RetryPendingCleanupAsync")
                    .Invoke(null, null);
                Assert.That(platform.LeaveCalls, Is.EqualTo(2));
                Assert.That(pending.GetValue(null), Is.EqualTo(false));
            });
        }

        [UnityTest]
        public IEnumerator DisplayNameCanChangeOnlyWhileBrowsing()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform();
                using var online = Create(platform);
                await online.InitializeAsync("Player");
                var method = typeof(UAOnlineSession).GetMethod(
                    "TrySetDisplayName");
                Assert.That(method, Is.Not.Null);
                Assert.That(method.Invoke(online, new object[] { " 新玩家 " }),
                    Is.EqualTo(true));
                Assert.That(online.DisplayName, Is.EqualTo("新玩家"));
                await online.CreateRoomAsync("Room", ValidDeck());
                Assert.That(method.Invoke(online, new object[] { "Other" }),
                    Is.EqualTo(false));
                Assert.That(online.DisplayName, Is.EqualTo("新玩家"));
            });
        }

        [UnityTest]
        public IEnumerator DisposeDuringPendingCreateCleansMembership()
        {
            return Run(async () =>
            {
                var platform = new FakeOnlinePlatform { PauseCreate = true };
                var room = new FakeBootstrapSession();
                var online = Create(platform, _ => room);
                await online.InitializeAsync("Host");
                Task create = online.CreateRoomAsync("Room", ValidDeck());
                online.Dispose();
                online.Dispose();
                platform.ReleaseCreate();
                try { await create; }
                catch (UAOnlineException) { }
                Assert.That(platform.LeaveCalls, Is.EqualTo(1));
                Assert.That(room.AttachHostCalls, Is.Zero);
            });
        }

        [TestCase(UAOnlineErrorCode.InitializationFailed, "Unable to initialize online services")]
        [TestCase(UAOnlineErrorCode.SignInFailed, "Anonymous sign-in failed")]
        [TestCase(UAOnlineErrorCode.QueryFailed, "Unable to retrieve the room list")]
        [TestCase(UAOnlineErrorCode.RoomClosed, "The room is closed")]
        [TestCase(UAOnlineErrorCode.RoomFull, "The room is full")]
        [TestCase(UAOnlineErrorCode.IncompatibleVersion, "Game or card data versions are incompatible")]
        [TestCase(UAOnlineErrorCode.RelayFailed, "Unable to create the Relay connection")]
        [TestCase(UAOnlineErrorCode.ConnectionFailed, "Unable to connect to the host")]
        [TestCase(UAOnlineErrorCode.Timeout, "Connection timed out")]
        [TestCase(UAOnlineErrorCode.HostLeft, "The host disconnected. The match has ended.")]
        [TestCase(UAOnlineErrorCode.ServiceUnavailable, "Online services are temporarily unavailable")]
        [TestCase(UAOnlineErrorCode.InvalidInput, "The name or deck is invalid")]
        public async Task PlatformErrorsRaiseStableEnglishMessages(
            UAOnlineErrorCode code, string expected)
        {
            var platform = new FakeOnlinePlatform();
            using var online = Create(platform);
            await online.InitializeAsync("Host");
            platform.QueryError = new UAOnlineException(
                code, "SDK message");
            UAOnlineErrorCode raised = default;
            string message = null;
            online.ErrorRaised += (code, value) =>
            {
                raised = code;
                message = value;
            };
            UAOnlineException error = Assert.ThrowsAsync<UAOnlineException>(
                () => online.RefreshRoomsAsync());
            Assert.That(error.Message, Is.EqualTo(expected));
            Assert.That(raised, Is.EqualTo(error.Code));
            Assert.That(message, Is.EqualTo(error.Message));
        }

        private static UAOnlineSession Create(FakeOnlinePlatform platform,
            Func<EvaRedDeckDefinition, IUANetworkBootstrapSession> factory = null,
            TimeSpan? operationTimeout = null, TimeSpan? leaveTimeout = null,
            Func<bool> reattach = null)
        {
            return new UAOnlineSession(platform, Compatibility,
                factory ?? (_ => new FakeBootstrapSession()),
                operationTimeout ?? UAOnlineSession.MembershipTimeout,
                leaveTimeout ?? UAOnlineSession.LeaveTimeout, reattach);
        }

        private static IEnumerator Run(Func<Task> action)
        {
            Task task = action();
            while (!task.IsCompleted)
                yield return null;
            task.GetAwaiter().GetResult();
        }

        private static EvaRedDeckDefinition ValidDeck() =>
            new EvaRedDeckDefinition(new[] { "card" },
                new Dictionary<string, CardDefinition>(), "hash");

        private static UAOnlineRoomInfo Room(string id, int playerCount = 1,
            UAOnlineRoomStatus status = UAOnlineRoomStatus.WaitingForPlayer,
            UAOnlineCompatibility compatibility = null, int createdSeconds = 0) =>
            new UAOnlineRoomInfo(id, "Room", "Host", playerCount, 2,
                status, "asia", compatibility ?? Compatibility,
                DateTimeOffset.UnixEpoch.AddSeconds(createdSeconds));

        private sealed class FakeOnlinePlatform : IUAOnlinePlatform
        {
            private readonly TaskCompletionSource<bool> createGate =
                new TaskCompletionSource<bool>();
            private readonly TaskCompletionSource<bool> leaveGate =
                new TaskCompletionSource<bool>();
            private readonly TaskCompletionSource<bool> updateGate =
                new TaskCompletionSource<bool>();
            public readonly List<UAOnlineRoomInfo> Rooms = new List<UAOnlineRoomInfo>();
            public readonly List<(UAOnlineRoomStatus, bool)> Updates =
                new List<(UAOnlineRoomStatus, bool)>();
            public readonly List<string> UpdateOrder = new List<string>();
            public event Action<IReadOnlyList<string>> ActivePlayerNamesChanged;
            public bool HasActiveSession { get; private set; }
            public bool IsHost { get; private set; }
            public string ActiveSessionId { get; private set; }
            public bool PauseCreate;
            public bool NeverCompleteCreate;
            public bool NeverCompleteFirstLeave;
            public bool PauseLeave;
            public bool PauseFirstUpdate;
            public bool FailFirstUpdate;
            public int FailLeaveAttempts;
            public int QueryCalls;
            public int JoinCalls;
            public int LeaveCalls;
            public int ReconnectCalls;
            public int FailReconnectAttempts;
            public bool PauseReconnect;
            public Exception ReconnectError;
            private readonly TaskCompletionSource<bool> reconnectGate =
                new TaskCompletionSource<bool>();
            public string CreatedName;
            public string ReconnectedId;
            public string InitializedEnvironment;
            public Exception QueryError;
            public UAOnlineMembership JoinResult;
            public UAOnlineMembership ReconnectResult;

            public Task InitializeAsync(string environmentName, string displayName,
                CancellationToken token)
            {
                InitializedEnvironment = environmentName;
                return Task.CompletedTask;
            }

            public Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(
                UAOnlineCompatibility compatibility, CancellationToken token)
            {
                QueryCalls++;
                if (QueryError != null)
                    throw QueryError;
                return Task.FromResult<IReadOnlyList<UAOnlineRoomInfo>>(Rooms.ToArray());
            }

            public async Task<UAOnlineMembership> CreateRoomAsync(string roomName,
                string displayName, UAOnlineCompatibility compatibility,
                CancellationToken token)
            {
                CreatedName = roomName;
                HasActiveSession = true;
                IsHost = true;
                ActiveSessionId = "created";
                if (NeverCompleteCreate)
                    await Task.Delay(Timeout.Infinite, token);
                if (PauseCreate)
                    await createGate.Task;
                return new UAOnlineMembership(Room("created"), true);
            }

            public Task<UAOnlineMembership> JoinRoomAsync(string roomId,
                string displayName, UAOnlineCompatibility compatibility,
                CancellationToken token)
            {
                JoinCalls++;
                HasActiveSession = true;
                IsHost = false;
                ActiveSessionId = roomId;
                return Task.FromResult(JoinResult ??
                    new UAOnlineMembership(Room(roomId), false));
            }

            public async Task<UAOnlineMembership> ReconnectAsync(string roomId,
                CancellationToken token)
            {
                ReconnectCalls++;
                ReconnectedId = roomId;
                if (PauseReconnect)
                    await reconnectGate.Task;
                if (FailReconnectAttempts-- > 0)
                    throw new UAOnlineException(UAOnlineErrorCode.ConnectionFailed,
                        "Temporary network failure");
                if (ReconnectError != null)
                    throw ReconnectError;
                HasActiveSession = true;
                IsHost = false;
                return ReconnectResult ??
                    new UAOnlineMembership(Room(roomId), false);
            }

            public async Task UpdateHostRoomAsync(UAOnlineRoomStatus status,
                bool isLocked, CancellationToken token)
            {
                Updates.Add((status, isLocked));
                UpdateOrder.Add("start:" + status);
                if (FailFirstUpdate && Updates.Count == 1)
                    throw new InvalidOperationException("Phase update failed.");
                if (PauseFirstUpdate && Updates.Count == 1)
                    await updateGate.Task;
                UpdateOrder.Add("end:" + status);
            }

            public async Task LeaveAsync(CancellationToken token)
            {
                LeaveCalls++;
                if (PauseLeave)
                    await leaveGate.Task;
                if (FailLeaveAttempts-- > 0)
                    throw new UAOnlineException(
                        UAOnlineErrorCode.ServiceUnavailable, "SDK message");
                if (NeverCompleteFirstLeave && LeaveCalls == 1)
                    await Task.Delay(Timeout.Infinite, token);
                UpdateOrder.Add("leave");
                HasActiveSession = false;
                ActiveSessionId = null;
            }

            public void ReleaseCreate() => createGate.TrySetResult(true);
            public void ReleaseLeave() => leaveGate.TrySetResult(true);
            public void ReleaseFirstUpdate() => updateGate.TrySetResult(true);
            public void ReleaseReconnect() => reconnectGate.TrySetResult(true);
            public void RaiseNames(IReadOnlyList<string> names) =>
                ActivePlayerNamesChanged?.Invoke(names);
            public async Task WaitForUpdatesAsync(int count)
            {
                for (int attempt = 0; attempt < 100 && Updates.Count < count;
                    attempt++)
                    await Task.Delay(10);
                Assert.That(Updates.Count, Is.EqualTo(count));
            }
        }

        private sealed class FakeBootstrapSession : IUANetworkBootstrapSession
        {
            public bool IsConnected => true;
            public bool CanReady => true;
            public string Status => string.Empty;
            public UARoomPhase Phase { get; private set; }
            public event Action<UARoomPhase> PhaseChanged;
            public event Action<string> StatusChanged { add { } remove { } }
            public event Action MatchStarting { add { } remove { } }
            public bool AttachClientResult = true;
            public int AttachHostCalls;
            public int AttachClientCalls;
            public int StartHostCalls;
            public bool Disposed;
            public bool StartHost(ushort port) { StartHostCalls++; return true; }
            public bool StartClient(string address, ushort port) => true;
            public bool AttachHost() { AttachHostCalls++; return true; }
            public bool AttachClient() { AttachClientCalls++; return AttachClientResult; }
            public bool SetReady() => true;
            public void RaisePhase(UARoomPhase phase)
            {
                Phase = phase;
                PhaseChanged?.Invoke(phase);
            }
            public void Dispose() { Disposed = true; }
        }
    }
}
