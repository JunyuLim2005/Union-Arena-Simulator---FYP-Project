using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.Networking.Tests
{
    public sealed class UAOnlineLobbyUITests
    {
        private static readonly UAOnlineCompatibility Compatibility =
            new UAOnlineCompatibility("test", 1, "rules", "cards");
        private readonly List<GameObject> cleanup = new List<GameObject>();
        private readonly List<UAOnlineSession> sessions = new List<UAOnlineSession>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in cleanup)
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            foreach (UAOnlineSession session in sessions) session.Dispose();
            cleanup.Clear();
            sessions.Clear();
        }

        [UnityTest]
        public IEnumerator EmptyDeckInitializationSuccessRestoresSavedDeckHint()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseInitialization = true };
            UAOnlineSession session = CreateSession(platform);
            ui.Bind(session, Array.Empty<string>(), _ =>
                throw new AssertionException("空牌组不能尝试选择"));
            Assert.That(ui.StatusText.text, Is.EqualTo("No saved decks"));
            Task initializing = session.InitializeAsync("Player");
            Assert.That(ui.StatusText.text, Is.EqualTo("Connecting to online services"));
            platform.InitializationGate.SetResult(true);
            yield return Wait(initializing);
            Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Browsing));
            Assert.That(ui.StatusText.text, Is.EqualTo("No saved decks"));
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.DeckDropdown.interactable, Is.False);
            Assert.That(ui.RefreshButton.interactable, Is.True);
        }

        [UnityTest]
        public IEnumerator EmptyDeckInitializationRetrySuccessRestoresSavedDeckHint()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseInitialization = true };
            UAOnlineSession session = CreateSession(platform);
            ui.ConfigureActions(() => null, () => Task.CompletedTask,
                () => session.InitializeAsync("Player"));
            ui.Bind(session, Array.Empty<string>(), _ =>
                throw new AssertionException("空牌组不能尝试选择"));
            Task initializing = session.InitializeAsync("Player");
            platform.InitializationGate.SetException(new InvalidOperationException("SDK details"));
            yield return Until(() => initializing.IsCompleted);
            Assert.That(initializing.Exception.GetBaseException(), Is.TypeOf<UAOnlineException>());
            Assert.That(ui.StatusText.text, Is.EqualTo("Unable to initialize online services"));
            Assert.That(ui.RefreshButton.interactable, Is.True);
            platform.PauseInitialization = false;
            ui.RefreshButton.onClick.Invoke();
            yield return Until(() => session.State == UAOnlineSessionState.Browsing &&
                ui.RefreshButton.interactable);
            Assert.That(ui.StatusText.text, Is.EqualTo("No saved decks"));
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.DeckDropdown.interactable, Is.False);
            Assert.That(ui.RefreshButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Refresh"));
        }

        [UnityTest]
        public IEnumerator OwnerStartBindsBeforeInitializationAndFailureOffersWorkingRetry()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseInitialization = true };
            UAOnlineSession session = CreateSession(platform);
            Component owner = CreateOwner(ui, session, _ => { });
            owner.GetType().GetMethod("Start", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(owner, null);
            Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Initializing));
            Assert.That(ui.StatusText.text, Is.EqualTo("Connecting to online services"));
            Assert.That(ui.RefreshButton.interactable, Is.False);
            LogAssert.Expect(LogType.Error, "UA online bootstrap failed: UAOnlineException");
            platform.InitializationGate.SetException(new InvalidOperationException("SDK details"));
            yield return Until(() => session.State == UAOnlineSessionState.Uninitialized);
            Assert.That(ui.StatusText.text, Is.EqualTo("Unable to initialize online services"));
            Assert.That(ui.RefreshButton.interactable, Is.True);
            Assert.That(ui.RefreshButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Retry"));
            platform.PauseInitialization = false;
            ui.RefreshButton.onClick.Invoke();
            yield return Until(() => session.State == UAOnlineSessionState.Browsing);
            Assert.That(ui.RefreshButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Refresh"));
            Assert.That(Field<InputField>(ui, "playerNameInput").text, Is.Not.Empty);
            Assert.That(Field<GameObject>(ui, "browsingPanel").activeSelf, Is.True);
        }

        [TestCase("Host connected — waiting for opponent", "Waiting for opponent")]
        [TestCase("Connecting to host", "Connecting to host")]
        [TestCase("Opponent connected — validating deck", "Validating opponent deck")]
        [TestCase("Connected — waiting for host to validate deck", "Waiting for host deck validation")]
        [TestCase("Host ready — waiting for opponent", "Ready — waiting for opponent")]
        [TestCase("Ready — waiting for host", "Ready — waiting for host")]
        [TestCase("Opponent deck accepted", "Opponent deck accepted")]
        [TestCase("Deck accepted — ready available", "Deck accepted — ready is available")]
        [TestCase("Client ready", "Opponent is ready")]
        [TestCase("Both players ready — starting match", "Both players are ready — starting match")]
        [TestCase("Host authorized match — waiting for scene synchronization", "Waiting for battle scene synchronization")]
        [TestCase("Host scene failed to start — both players remain in room", "Battle scene failed to load. Please ready up again.")]
        [TestCase("Client disconnected", "Opponent disconnected")]
        [TestCase("Host disconnected", "Host disconnected")]
        [TestCase("untrusted SDK details", "Updating room status")]
        public async Task SharedRoomStatusIsDisplayedAsStableEnglish(string source, string expected)
        {
            UAOnlineLobbyUI ui = CreateUi();
            var room = new FakeRoom();
            UAOnlineSession session = CreateSession(new FakePlatform(), _ => room);
            await session.InitializeAsync("Player");
            Bind(ui, session);
            await session.CreateRoomAsync("Room", Deck("chosen"));
            room.Raise(UARoomPhase.WaitingForReady, true, source);
            Assert.That(Field<TMP_Text>(ui, "readyStatusText").text, Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator RoomRowShowsAllRequiredColumns()
        {
            UAOnlineLobbyUI ui = CreateUi();
            ui.RenderRooms(new[] { Room("room") });
            Transform row = ui.RoomListRoot.GetChild(0);
            Assert.That(Text(row, "Room Name"), Is.EqualTo("Room"));
            Assert.That(Text(row, "Host Name"), Is.EqualTo("Host"));
            Assert.That(Text(row, "Players"), Is.EqualTo("1/2"));
            Assert.That(Text(row, "Status"), Is.EqualTo("Waiting for player"));
            Assert.That(Text(row, "Region"), Is.EqualTo("asia"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator BusyLocksControlsAndErrorUnlocksThem()
        {
            UAOnlineLobbyUI ui = CreateUi();
            ui.RenderState(UAOnlineSessionState.Joining);
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.RefreshButton.interactable, Is.False);
            Assert.That(ui.DeckDropdown.interactable, Is.False);
            Assert.That(Field<Button>(ui, "backButton").interactable, Is.False);
            ui.RenderError(UAOnlineErrorCode.RoomFull, "The room is full");
            ui.RenderState(UAOnlineSessionState.Browsing);
            Assert.That(ui.CreateButton.interactable, Is.True);
            Assert.That(ui.StatusText.text, Is.EqualTo("The room is full"));
            yield return null;
        }

        [Test]
        public void OnlineLobbyContainsNoIpOrPortControls()
        {
            string[] names = CreateUi().GetComponentsInChildren<Transform>(true)
                .Select(item => item.name).ToArray();
            Assert.That(names, Has.None.Contains("IP").IgnoreCase);
            Assert.That(names, Has.None.Contains("Port").IgnoreCase);
        }

        [UnityTest]
        public IEnumerator EmptyListAndFullRoomCannotJoin()
        {
            UAOnlineLobbyUI ui = CreateUi();
            ui.RenderRooms(Array.Empty<UAOnlineRoomInfo>());
            Assert.That(ui.RoomListRoot.childCount, Is.Zero);
            Assert.That(Field<TMP_Text>(ui, "emptyListText").gameObject.activeSelf,
                Is.True);
            ui.RenderRooms(new[] { Room("full", 2) });
            Assert.That(ui.RoomListRoot.GetChild(0).GetComponent<Button>()
                .interactable, Is.False);
            Assert.That(Field<TMP_Text>(ui, "emptyListText").gameObject.activeSelf,
                Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BindSelectsDeckAndInvalidSelectionBlocksEntry()
        {
            UAOnlineLobbyUI ui = CreateUi();
            UAOnlineSession session = CreateSession(new FakePlatform());
            yield return Wait(session.InitializeAsync("Player"));
            string selected = null;
            ui.Bind(session, new[] { "Good", "Bad" }, name =>
            {
                selected = name;
                return name == "Good" ? DeckSelectionResult.Valid("有效") :
                    DeckSelectionResult.Invalid("无效");
            });
            Assert.That(selected, Is.EqualTo("Good"));
            Assert.That(Field<InputField>(ui, "playerNameInput").text,
                Is.EqualTo("Player"));
            ui.DeckDropdown.value = 1;
            Assert.That(selected, Is.EqualTo("Bad"));
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.StatusText.text, Is.EqualTo("无效"));
            ui.Bind(session, Array.Empty<string>(), _ =>
                throw new AssertionException("Empty decks must not be selected"));
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.DeckDropdown.interactable, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator QueryFailureShowsRetryAtRefreshAndRecoversWithoutOverlap()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseQuery = true };
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            Bind(ui, session);
            ui.RefreshButton.onClick.Invoke();
            ui.RefreshButton.onClick.Invoke();
            Assert.That(platform.QueryCalls, Is.EqualTo(1));
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(Field<Button>(ui, "backButton").interactable, Is.True);
            platform.QueryGate.SetException(new UAOnlineException(
                UAOnlineErrorCode.QueryFailed, "SDK details"));
            yield return Until(() => ui.RefreshButton.interactable);
            Assert.That(ui.RefreshButton.GetComponentInChildren<TMP_Text>().text,
                Is.EqualTo("Retry"));
            Assert.That(ui.StatusText.text, Is.EqualTo("Unable to retrieve the room list"));
            platform.PauseQuery = false;
            ui.RefreshButton.onClick.Invoke();
            yield return Until(() => ui.RefreshButton.interactable);
            Assert.That(platform.QueryCalls, Is.EqualTo(2));
            Assert.That(ui.RefreshButton.GetComponentInChildren<TMP_Text>().text,
                Is.EqualTo("Refresh"));
            Assert.That(ui.CreateButton.interactable, Is.True);
            Assert.That(ui.StatusText.text, Is.Not.EqualTo("Unable to retrieve the room list"));
        }

        [UnityTest]
        public IEnumerator AutoRefreshRequiresBrowsingIntervalAndNoNameEditing()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseQuery = true };
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            Bind(ui, session);
            ui.enabled = false;
            InvokeUpdate(ui);
            Assert.That(platform.QueryCalls, Is.Zero);
            Set(ui, "lastRefreshTime", Time.unscaledTime - 6f);
            ui.RenderState(UAOnlineSessionState.Joining);
            InvokeUpdate(ui);
            Assert.That(platform.QueryCalls, Is.Zero);
            ui.RenderState(UAOnlineSessionState.Browsing);
            var events = new GameObject("Events", typeof(EventSystem),
                typeof(StandaloneInputModule));
            cleanup.Add(events);
            InputField input = Field<InputField>(ui, "playerNameInput");
            input.ActivateInputField();
            yield return null;
            Assert.That(input.isFocused, Is.True);
            InvokeUpdate(ui);
            Assert.That(platform.QueryCalls, Is.Zero);
            input.DeactivateInputField();
            input = Field<InputField>(ui, "roomNameInput");
            input.ActivateInputField();
            yield return null;
            Assert.That(input.isFocused, Is.True);
            InvokeUpdate(ui);
            Assert.That(platform.QueryCalls, Is.Zero);
            input.DeactivateInputField();
            InvokeUpdate(ui);
            InvokeUpdate(ui);
            Assert.That(platform.QueryCalls, Is.EqualTo(1));
            platform.QueryGate.SetResult(Array.Empty<UAOnlineRoomInfo>());
            yield return Until(() => ui.RefreshButton.interactable);
        }

        [UnityTest]
        public IEnumerator ServiceFailureDuringQueryAlsoOffersRetry()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseQuery = true };
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            Bind(ui, session);
            ui.RefreshButton.onClick.Invoke();
            platform.QueryGate.SetException(new UAOnlineException(
                UAOnlineErrorCode.ServiceUnavailable, "SDK details"));
            yield return Until(() => ui.RefreshButton.interactable);
            Assert.That(ui.RefreshButton.GetComponentInChildren<TMP_Text>().text,
                Is.EqualTo("Retry"));
        }

        [UnityTest]
        public IEnumerator CreateUsesSelectedDeckAndLeaveReturnsToBrowsing()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform();
            EvaRedDeckDefinition used = null;
            UAOnlineSession session = CreateSession(platform, deck =>
            {
                used = deck;
                return new FakeRoom();
            });
            yield return Wait(session.InitializeAsync("Player"));
            EvaRedDeckDefinition chosen = Deck("second");
            ui.ConfigureActions(() => chosen, () => Task.CompletedTask);
            Bind(ui, session);
            Field<InputField>(ui, "playerNameInput").text = " New Player ";
            Field<InputField>(ui, "roomNameInput").text = " New Room ";
            ui.CreateButton.onClick.Invoke();
            yield return Until(() => session.State == UAOnlineSessionState.InRoom);
            Assert.That(used, Is.SameAs(chosen));
            Assert.That(platform.CreatedName, Is.EqualTo("New Room"));
            Assert.That(session.DisplayName, Is.EqualTo("New Player"));
            Assert.That(Field<GameObject>(ui, "inRoomPanel").activeSelf, Is.True);
            Assert.That(Field<TMP_Text>(ui, "roomNameText").text,
                Is.EqualTo("New Room"));
            Assert.That(Field<TMP_Text>(ui, "regionText").text,
                Is.EqualTo("Automatic (QoS)"));
            Field<Button>(ui, "leaveButton").onClick.Invoke();
            yield return Until(() => session.State == UAOnlineSessionState.Browsing);
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(Field<GameObject>(ui, "browsingPanel").activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator JoinShowsRegionPlayersAndReadyTracksRoomStatus()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform();
            platform.Rooms.Add(Room("join"));
            var room = new FakeRoom();
            EvaRedDeckDefinition used = null;
            UAOnlineSession session = CreateSession(platform, deck =>
            {
                used = deck;
                return room;
            });
            yield return Wait(session.InitializeAsync("Player"));
            EvaRedDeckDefinition chosen = Deck("join-deck");
            ui.ConfigureActions(() => chosen, () => Task.CompletedTask);
            Bind(ui, session);
            ui.RefreshButton.onClick.Invoke();
            yield return Until(() => ui.RoomListRoot.childCount == 1);
            ui.RoomListRoot.GetChild(0).GetComponent<Button>().onClick.Invoke();
            yield return Until(() => session.State == UAOnlineSessionState.InRoom);
            Assert.That(used, Is.SameAs(chosen));
            Assert.That(platform.JoinedId, Is.EqualTo("join"));
            Assert.That(Field<TMP_Text>(ui, "regionText").text, Is.EqualTo("asia"));
            platform.RaiseNames("Host", "Player");
            Assert.That(Field<TMP_Text>(ui, "playerNamesText").text,
                Does.Contain("Host").And.Contain("Player"));
            Assert.That(Field<Button>(ui, "readyButton").interactable, Is.False);
            room.Raise(UARoomPhase.ValidatingDecks, false, "Validating decks");
            Assert.That(Field<TMP_Text>(ui, "readyStatusText").text,
                Is.EqualTo("Validating decks"));
            room.Raise(UARoomPhase.WaitingForReady, true, "Waiting for ready");
            Assert.That(Field<Button>(ui, "readyButton").interactable, Is.True);
            Field<Button>(ui, "readyButton").onClick.Invoke();
            Assert.That(room.ReadyCalls, Is.EqualTo(1));
            Assert.That(Field<Button>(ui, "readyButton").interactable, Is.False);
        }

        [UnityTest]
        public IEnumerator JoiningRoomOverlayShowsTargetAndBlocksControlsUntilJoinCompletes()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var feedback = ConfigureRoomEntryOverlay(ui);
            var platform = new FakePlatform { PauseJoin = true };
            var target = new UAOnlineRoomInfo("joinable", "Eva Lounge", "Host", 1, 2,
                UAOnlineRoomStatus.WaitingForPlayer, "asia", Compatibility,
                DateTimeOffset.UtcNow);
            platform.Rooms.Add(target);
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            yield return Wait(session.RefreshRoomsAsync());
            int menuCalls = 0;
            ui.ConfigureActions(() => Deck("chosen"), () =>
            {
                menuCalls++;
                return Task.CompletedTask;
            });
            Bind(ui, session);
            Button join = ui.RoomListRoot.GetChild(0).GetComponent<Button>();
            int queryCalls = platform.QueryCalls;

            join.onClick.Invoke();

            Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Joining));
            Assert.That(platform.JoinCalls, Is.EqualTo(1));
            Assert.That(platform.JoinedId, Is.EqualTo("joinable"));
            Assert.That(feedback.overlay.activeSelf, Is.True);
            Assert.That(feedback.title.text, Is.EqualTo("Joining room"));
            Assert.That(feedback.message.text,
                Is.EqualTo("Connecting to “Eva Lounge”…"));
            InvokeUpdate(ui);
            Assert.That(feedback.progress.text, Does.Match("^\\.{1,3}$"));
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.RefreshButton.interactable, Is.False);
            Assert.That(ui.DeckDropdown.interactable, Is.False);
            Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.False);
            Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.False);
            Assert.That(join.interactable, Is.False);
            Assert.That(Field<Button>(ui, "backButton").interactable, Is.False);
            Assert.That(Field<Button>(ui, "readyButton").interactable, Is.False);
            Assert.That(Field<Button>(ui, "leaveButton").interactable, Is.False);

            join.onClick.Invoke();
            ui.CreateButton.onClick.Invoke();
            ui.RefreshButton.onClick.Invoke();
            Field<Button>(ui, "backButton").onClick.Invoke();
            Field<Button>(ui, "readyButton").onClick.Invoke();
            Field<Button>(ui, "leaveButton").onClick.Invoke();
            Assert.That(platform.JoinCalls, Is.EqualTo(1));
            Assert.That(platform.CreatedName, Is.Null);
            Assert.That(platform.QueryCalls, Is.EqualTo(queryCalls));
            Assert.That(platform.LeaveCalls, Is.Zero);
            Assert.That(menuCalls, Is.Zero);

            platform.JoinGate.SetResult(true);
            yield return Until(() => session.State == UAOnlineSessionState.InRoom);
            Assert.That(feedback.overlay.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator FailedRoomJoinHidesOverlayRestoresBrowsingAndPreservesError()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var feedback = ConfigureRoomEntryOverlay(ui);
            var platform = new FakePlatform { PauseJoin = true };
            var target = new UAOnlineRoomInfo("joinable", "Failed Room", "Host", 1, 2,
                UAOnlineRoomStatus.WaitingForPlayer, "asia", Compatibility,
                DateTimeOffset.UtcNow);
            platform.Rooms.Add(target);
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            yield return Wait(session.RefreshRoomsAsync());
            ui.ConfigureActions(() => Deck("chosen"), () => Task.CompletedTask);
            Bind(ui, session);

            ui.RoomListRoot.GetChild(0).GetComponent<Button>().onClick.Invoke();
            Assert.That(feedback.overlay.activeSelf, Is.True);
            platform.JoinGate.SetException(new InvalidOperationException("service detail"));

            yield return Until(() => session.State == UAOnlineSessionState.Browsing &&
                ui.CreateButton.interactable);
            Assert.That(feedback.overlay.activeSelf, Is.False);
            Assert.That(Field<string>(ui, "joiningRoomName"), Is.Empty);
            Assert.That(Field<Button>(ui, "backButton").interactable, Is.True);
            Assert.That(ui.RefreshButton.interactable, Is.True);
            Assert.That(ui.DeckDropdown.interactable, Is.True);
            Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.True);
            Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.True);
            Assert.That(ui.RoomListRoot.GetChild(0).GetComponent<Button>().interactable,
                Is.True);
            Assert.That(ui.StatusText.text, Is.EqualTo("Unable to connect to the host"));
        }

        [UnityTest]
        public IEnumerator CreatingRoomOverlayBlocksAllControlsUntilCreationCompletes()
        {
            UAOnlineLobbyUI ui = CreateUi();
            FieldInfo overlayField = typeof(UAOnlineLobbyUI).GetField(
                "creatingRoomOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(overlayField, Is.Not.Null);
            var overlay = new GameObject("Creating room overlay");
            overlay.SetActive(false);
            cleanup.Add(overlay);
            overlayField.SetValue(ui, overlay);
            var platform = new FakePlatform { PauseCreate = true };
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            bool menu = false;
            ui.ConfigureActions(() => Deck("chosen"), async () =>
            {
                await session.LeaveAsync();
                menu = true;
            });
            Bind(ui, session);
            ui.RenderRooms(new[] { Room("joinable") });
            ui.CreateButton.onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Creating));
            Assert.That(overlay.activeSelf, Is.True);
            Assert.That(ui.CreateButton.interactable, Is.False);
            Assert.That(ui.RefreshButton.interactable, Is.False);
            Assert.That(ui.DeckDropdown.interactable, Is.False);
            Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.False);
            Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.False);
            Assert.That(ui.RoomListRoot.GetChild(0).GetComponent<Button>().interactable, Is.False);
            Assert.That(Field<Button>(ui, "readyButton").interactable, Is.False);
            Assert.That(Field<Button>(ui, "leaveButton").interactable, Is.False);
            Button back = Field<Button>(ui, "backButton");
            Assert.That(back.interactable, Is.False);
            back.onClick.Invoke();
            Assert.That(menu, Is.False);
            platform.CreateGate.SetResult(true);
            yield return Until(() => session.State == UAOnlineSessionState.InRoom &&
                back.interactable);
            Assert.That(overlay.activeSelf, Is.False);
            Assert.That(menu, Is.False);
            Assert.That(platform.LeaveCalls, Is.Zero);
            back.onClick.Invoke();
            yield return Until(() => menu);
            Assert.That(platform.LeaveCalls, Is.EqualTo(1));
            Assert.That(platform.HasActiveSession, Is.False);
        }

        [UnityTest]
        public IEnumerator FailedRoomCreationHidesOverlayAndRestoresBrowsingControls()
        {
            UAOnlineLobbyUI ui = CreateUi();
            FieldInfo overlayField = typeof(UAOnlineLobbyUI).GetField(
                "creatingRoomOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(overlayField, Is.Not.Null);
            var overlay = new GameObject("Creating room overlay");
            overlay.SetActive(false);
            cleanup.Add(overlay);
            overlayField.SetValue(ui, overlay);
            var platform = new FakePlatform { PauseCreate = true };
            UAOnlineSession session = CreateSession(platform);
            yield return Wait(session.InitializeAsync("Player"));
            ui.ConfigureActions(() => Deck("chosen"), () => Task.CompletedTask);
            Bind(ui, session);
            ui.RenderRooms(new[] { Room("joinable") });
            ui.CreateButton.onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Creating));
            Assert.That(overlay.activeSelf, Is.True);
            platform.CreateGate.SetException(new InvalidOperationException("service detail"));
            yield return Until(() => session.State == UAOnlineSessionState.Browsing &&
                ui.CreateButton.interactable);
            Assert.That(overlay.activeSelf, Is.False);
            Assert.That(Field<Button>(ui, "backButton").interactable, Is.True);
            Assert.That(ui.RefreshButton.interactable, Is.True);
            Assert.That(ui.DeckDropdown.interactable, Is.True);
            Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.True);
            Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.True);
            Assert.That(ui.RoomListRoot.GetChild(0).GetComponent<Button>().interactable, Is.True);
            Assert.That(ui.StatusText.text, Is.EqualTo("Unable to create the Relay connection"));
        }

        [UnityTest]
        public IEnumerator FailedMenuReturnRestoresBackAndAllowsRetry()
        {
            UAOnlineLobbyUI ui = CreateUi();
            ui.enabled = false; // Automatic room refresh must not mask Back recovery.
            UAOnlineSession session = CreateSession(new FakePlatform());
            yield return Wait(session.InitializeAsync("Player"));
            var returnGate = new TaskCompletionSource<bool>();
            int returnCalls = 0;
            ui.ConfigureActions(() => Deck("chosen"), () =>
            {
                returnCalls++;
                return returnCalls == 1 ? returnGate.Task : Task.CompletedTask;
            });
            Bind(ui, session);
            Button back = Field<Button>(ui, "backButton");
            back.onClick.Invoke();
            Assert.That(back.interactable, Is.False);
            back.onClick.Invoke();
            Assert.That(returnCalls, Is.EqualTo(1));
            returnGate.SetException(new InvalidOperationException("menu load failed"));
            yield return null;
            Assert.That(ui.gameObject.activeInHierarchy, Is.True);
            Assert.That(back.interactable, Is.True);
            Assert.That(ui.StatusText.text,
                Is.EqualTo("Online services are temporarily unavailable"));
            back.onClick.Invoke();
            Assert.That(returnCalls, Is.EqualTo(2));
            Assert.That(back.interactable, Is.True);
        }

        [UnityTest]
        public IEnumerator OwnerBackWhileInitializationPendingCleansBeforeMenu()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseInitialization = true };
            UAOnlineSession session = CreateSession(platform);
            Task initializing = session.InitializeAsync("Player");
            int sceneLoads = 0;
            bool disposedBeforeMenu = false;
            CreateOwner(ui, session, _ =>
            {
                try { session.LeaveAsync(); }
                catch (ObjectDisposedException) { disposedBeforeMenu = true; }
                sceneLoads++;
            });
            try
            {
                Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Initializing));
                Assert.That(initializing.IsCompleted, Is.False);
                Button back = Field<Button>(ui, "backButton");
                Assert.That(back.interactable, Is.True);
                back.onClick.Invoke();
                yield return null;
                Assert.That(sceneLoads, Is.EqualTo(1),
                    "Back must invoke the real owner action while initialization is pending");
                Assert.That(disposedBeforeMenu, Is.True,
                    "Owner must finish Leave and Dispose before loading the menu");
                platform.InitializationGate.SetResult(true);
                yield return Wait(initializing);
            }
            finally
            {
                platform.InitializationGate.TrySetResult(true);
            }
        }

        [UnityTest]
        public IEnumerator OwnerBackAfterInitializationFailureStillReturnsToMenu()
        {
            UAOnlineLobbyUI ui = CreateUi();
            var platform = new FakePlatform { PauseInitialization = true };
            UAOnlineSession session = CreateSession(platform);
            Task initializing = session.InitializeAsync("Player");
            int sceneLoads = 0;
            CreateOwner(ui, session, _ => sceneLoads++);
            platform.InitializationGate.SetException(new UAOnlineException(
                UAOnlineErrorCode.InitializationFailed, "SDK details"));
            yield return Until(() => initializing.IsCompleted);
            Assert.That(initializing.Exception.GetBaseException(),
                Is.TypeOf<UAOnlineException>());
            Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Uninitialized));
            Button back = Field<Button>(ui, "backButton");
            Assert.That(back.interactable, Is.True);
            back.onClick.Invoke();
            yield return null;
            Assert.That(sceneLoads, Is.EqualTo(1),
                "Failed initialization must not leave Back without its owner action");
        }

        [Test]
        public void OwnerHasSerializedTypedLobbyReference()
        {
            Type owner = AppDomain.CurrentDomain.GetAssemblies()
                .Select(item => item.GetType("UAOnlineBootstrapRuntimeOwner"))
                .First(item => item != null);
            FieldInfo field = owner.GetFields(BindingFlags.Instance |
                BindingFlags.NonPublic).Single(item => item.FieldType ==
                    typeof(UAOnlineLobbyUI));
            Assert.That(field.GetCustomAttribute<SerializeField>(), Is.Not.Null);
        }

        private (GameObject overlay, TMP_Text title, TMP_Text message,
            TMP_Text progress) ConfigureRoomEntryOverlay(UAOnlineLobbyUI ui)
        {
            var overlay = new GameObject("Creating room overlay");
            var modal = Child(overlay.transform, "Modal");
            TMP_Text title = Child(modal.transform, "Title")
                .AddComponent<TextMeshProUGUI>();
            TMP_Text message = Child(modal.transform, "Message")
                .AddComponent<TextMeshProUGUI>();
            TMP_Text progress = Child(modal.transform, "Progress")
                .AddComponent<TextMeshProUGUI>();
            title.text = "Creating room";
            message.text = "Setting up the online session and Relay connection.\n" +
                "Please wait. Do not close the game.";
            progress.text = "...";
            overlay.SetActive(false);
            cleanup.Add(overlay);
            Set(ui, "creatingRoomOverlay", overlay);
            Set(ui, "creatingRoomTitleText", title);
            Set(ui, "creatingRoomMessageText", message);
            Set(ui, "creatingProgressText", progress);
            return (overlay, title, message, progress);
        }

        private UAOnlineLobbyUI CreateUi()
        {
            var root = new GameObject("Online Lobby", typeof(RectTransform));
            cleanup.Add(root);
            root.SetActive(false);
            UAOnlineLobbyUI ui = root.AddComponent<UAOnlineLobbyUI>();
            Set(ui, "browsingPanel", Child(root.transform, "Browsing"));
            Set(ui, "inRoomPanel", Child(root.transform, "In Room"));
            foreach (string name in new[] { "createButton", "refreshButton",
                "backButton", "readyButton", "leaveButton" })
            {
                Button button = Child(root.transform, name).AddComponent<Button>();
                Child(button.transform, "Label").AddComponent<TextMeshProUGUI>();
                Set(ui, name, button);
            }
            Set(ui, "deckDropdown", Child(root.transform, "Deck")
                .AddComponent<TMP_Dropdown>());
            foreach (string name in new[] { "playerNameInput", "roomNameInput" })
            {
                InputField input = Child(root.transform, name).AddComponent<InputField>();
                input.textComponent = Child(input.transform, "Text").AddComponent<Text>();
                input.textComponent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                input.text = name == "roomNameInput" ? "Room" : "Player";
                Set(ui, name, input);
            }
            foreach (string name in new[] { "statusText", "emptyListText",
                "roomNameText", "regionText", "playerNamesText", "readyStatusText" })
                Set(ui, name, Child(root.transform, name).AddComponent<TextMeshProUGUI>());
            Set(ui, "roomListRoot", Child(root.transform, "Rooms").transform);
            GameObject template = Child(root.transform, "Room Template");
            template.AddComponent<Button>();
            foreach (string name in new[] { "Room Name", "Host Name", "Players",
                "Status", "Region" })
                Child(template.transform, name).AddComponent<TextMeshProUGUI>();
            template.SetActive(false);
            Set(ui, "rowTemplate", template);
            root.SetActive(true);
            return ui;
        }

        private UAOnlineSession CreateSession(FakePlatform platform,
            Func<EvaRedDeckDefinition, IUANetworkBootstrapSession> factory = null)
        {
            var session = new UAOnlineSession(platform, Compatibility,
                factory ?? (_ => new FakeRoom()));
            sessions.Add(session);
            return session;
        }

        private Component CreateOwner(UAOnlineLobbyUI ui, UAOnlineSession session,
            Action<string> loadScene)
        {
            Type ownerType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(item => item.GetType("UAOnlineBootstrapRuntimeOwner"))
                .First(item => item != null);
            var root = new GameObject("Online Owner");
            root.SetActive(false);
            cleanup.Add(root);
            var owner = (Behaviour)root.AddComponent(ownerType);
            owner.enabled = false;
            Set(owner, "lobbyUI", ui);
            Set(owner, "onlineSession", session);
            Set(owner, "loadScene", loadScene);
            root.SetActive(true);
            return owner;
        }

        private static void Bind(UAOnlineLobbyUI ui, UAOnlineSession session) =>
            ui.Bind(session, new[] { "Deck" }, _ => DeckSelectionResult.Valid("有效"));
        private static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }
        private static string Text(Transform row, string name) =>
            row.Find(name).GetComponent<TMP_Text>().text;
        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.Instance |
                BindingFlags.NonPublic).GetValue(target);
        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance |
                BindingFlags.NonPublic).SetValue(target, value);
        private static void InvokeUpdate(UAOnlineLobbyUI ui) =>
            typeof(UAOnlineLobbyUI).GetMethod("Update", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(ui, null);
        private static IEnumerator Wait(Task task)
        {
            while (!task.IsCompleted) yield return null;
            task.GetAwaiter().GetResult();
        }
        private static IEnumerator Until(Func<bool> predicate)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!predicate() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(predicate(), Is.True, "UI operation did not complete");
        }
        private static EvaRedDeckDefinition Deck(string hash) =>
            new EvaRedDeckDefinition(new[] { "card" },
                new Dictionary<string, CardDefinition>(), hash);
        private static UAOnlineRoomInfo Room(string id, int count = 1) =>
            new UAOnlineRoomInfo(id, "Room", "Host", count, 2,
                UAOnlineRoomStatus.WaitingForPlayer, "asia", Compatibility,
                DateTimeOffset.UtcNow);

        private sealed class FakePlatform : IUAOnlinePlatform
        {
            public event Action<IReadOnlyList<string>> ActivePlayerNamesChanged;
            public bool HasActiveSession { get; private set; }
            public bool IsHost { get; private set; }
            public string ActiveSessionId { get; private set; }
            public readonly List<UAOnlineRoomInfo> Rooms = new List<UAOnlineRoomInfo>();
            public readonly TaskCompletionSource<IReadOnlyList<UAOnlineRoomInfo>>
                QueryGate = new TaskCompletionSource<IReadOnlyList<UAOnlineRoomInfo>>();
            public readonly TaskCompletionSource<bool> CreateGate =
                new TaskCompletionSource<bool>();
            public readonly TaskCompletionSource<bool> JoinGate =
                new TaskCompletionSource<bool>();
            public readonly TaskCompletionSource<bool> InitializationGate =
                new TaskCompletionSource<bool>();
            public bool PauseQuery;
            public bool PauseCreate;
            public bool PauseJoin;
            public bool PauseInitialization;
            public int QueryCalls;
            public int JoinCalls;
            public int LeaveCalls;
            public string CreatedName;
            public string JoinedId;
            public Task InitializeAsync(string environment, string name,
                CancellationToken token) => PauseInitialization ?
                    InitializationGate.Task : Task.CompletedTask;
            public Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(
                UAOnlineCompatibility compatibility, CancellationToken token)
            {
                QueryCalls++;
                return PauseQuery ? QueryGate.Task :
                    Task.FromResult<IReadOnlyList<UAOnlineRoomInfo>>(Rooms.ToArray());
            }
            public async Task<UAOnlineMembership> CreateRoomAsync(string name,
                string player, UAOnlineCompatibility compatibility, CancellationToken token)
            {
                CreatedName = name;
                HasActiveSession = true;
                IsHost = true;
                ActiveSessionId = "created";
                if (PauseCreate) await CreateGate.Task;
                return new UAOnlineMembership(Room("created"), true);
            }
            public async Task<UAOnlineMembership> JoinRoomAsync(string id, string player,
                UAOnlineCompatibility compatibility, CancellationToken token)
            {
                JoinCalls++;
                JoinedId = id;
                HasActiveSession = true;
                ActiveSessionId = id;
                if (PauseJoin) await JoinGate.Task;
                return new UAOnlineMembership(Room(id), false);
            }
            public Task<UAOnlineMembership> ReconnectAsync(string id,
                CancellationToken token) => throw new NotSupportedException();
            public Task UpdateHostRoomAsync(UAOnlineRoomStatus status, bool locked,
                CancellationToken token) => Task.CompletedTask;
            public Task LeaveAsync(CancellationToken token)
            {
                LeaveCalls++;
                HasActiveSession = false;
                ActiveSessionId = null;
                return Task.CompletedTask;
            }
            public void RaiseNames(params string[] names) =>
                ActivePlayerNamesChanged?.Invoke(names);
        }

        private sealed class FakeRoom : IUANetworkBootstrapSession
        {
            public bool IsConnected => true;
            public bool CanReady { get; private set; }
            public string Status { get; private set; } = "Waiting for player";
            public UARoomPhase Phase { get; private set; } = UARoomPhase.WaitingForPlayer;
            public event Action<UARoomPhase> PhaseChanged;
            public event Action<string> StatusChanged;
            public event Action MatchStarting { add { } remove { } }
            public int ReadyCalls;
            public bool StartHost(ushort value) => throw new NotSupportedException();
            public bool StartClient(string value, ushort number) =>
                throw new NotSupportedException();
            public bool AttachHost() => true;
            public bool AttachClient() => true;
            public bool SetReady()
            {
                ReadyCalls++;
                CanReady = false;
                return true;
            }
            public void Raise(UARoomPhase phase, bool ready, string status)
            {
                Phase = phase;
                CanReady = ready;
                Status = status;
                PhaseChanged?.Invoke(phase);
                StatusChanged?.Invoke(status);
            }
            public void Dispose() { }
        }
    }
}
