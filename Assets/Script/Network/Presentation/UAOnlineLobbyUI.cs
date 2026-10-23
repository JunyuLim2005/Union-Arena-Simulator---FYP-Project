using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public sealed class UAOnlineLobbyUI : MonoBehaviour
    {
        [SerializeField] private GameObject browsingPanel;
        [SerializeField] private GameObject inRoomPanel;
        [SerializeField] private InputField playerNameInput;
        [SerializeField] private InputField roomNameInput;
        [SerializeField] private TMP_Dropdown deckDropdown;
        [SerializeField] private Button createButton;
        [SerializeField] private Button refreshButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Button readyButton;
        [SerializeField] private Button leaveButton;
        [SerializeField] private Transform roomListRoot;
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private TMP_Text emptyListText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text roomNameText;
        [SerializeField] private TMP_Text regionText;
        [SerializeField] private TMP_Text playerNamesText;
        [SerializeField] private TMP_Text readyStatusText;

        private UAOnlineSession session;
        private IUANetworkBootstrapSession roomSession;
        private Func<string, DeckSelectionResult> selectDeck;
        private Func<EvaRedDeckDefinition> getSelectedDeck;
        private Func<Task> returnToMenu;
        private Func<Task> retryInitialization;
        private UAOnlineSessionState state = UAOnlineSessionState.Browsing;
        private readonly List<(Button button, bool joinable)> rows =
            new List<(Button, bool)>();
        private bool controlsWired;
        private bool deckIsValid = true;
        private bool refreshInProgress;
        private bool returningToMenu;
        private int pendingOperations;
        private float lastRefreshTime;

        public Transform RoomListRoot => roomListRoot;
        public Button CreateButton => createButton;
        public Button RefreshButton => refreshButton;
        public TMP_Dropdown DeckDropdown => deckDropdown;
        public TMP_Text StatusText => statusText;

        private void Awake()
        {
            WireControls();
            if (rowTemplate != null) rowTemplate.SetActive(false);
            SetRefreshLabel("刷新");
            RenderState(state);
        }

        public void ConfigureActions(Func<EvaRedDeckDefinition> getSelectedDeck,
            Func<Task> returnToMenu, Func<Task> retryInitialization = null)
        {
            this.getSelectedDeck = getSelectedDeck ??
                throw new ArgumentNullException(nameof(getSelectedDeck));
            this.returnToMenu = returnToMenu ??
                throw new ArgumentNullException(nameof(returnToMenu));
            this.retryInitialization = retryInitialization;
        }

        public void Bind(UAOnlineSession session,
            IReadOnlyList<string> deckNames,
            Func<string, DeckSelectionResult> selectDeck)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (deckNames == null) throw new ArgumentNullException(nameof(deckNames));
            if (selectDeck == null) throw new ArgumentNullException(nameof(selectDeck));
            Unsubscribe();
            this.session = session;
            this.selectDeck = selectDeck;
            session.StateChanged += RenderState;
            session.RoomsChanged += RenderRooms;
            session.ErrorRaised += RenderError;
            session.PlayerNamesChanged += RenderPlayers;
            WireControls();
            lastRefreshTime = Time.unscaledTime;
            if (playerNameInput != null)
                playerNameInput.SetTextWithoutNotify(session.DisplayName);
            deckDropdown.ClearOptions();
            deckDropdown.AddOptions(new List<string>(deckNames));
            deckDropdown.SetValueWithoutNotify(0);
            deckIsValid = false;
            if (deckNames.Count > 0) OnDeckChanged(0);
            else SetText(statusText, "没有已储存的牌组");
            RenderRooms(session.Rooms);
            RenderPlayers(session.PlayerNames);
            RenderState(session.State);
        }

        public void RenderRooms(IReadOnlyList<UAOnlineRoomInfo> rooms)
        {
            rows.Clear();
            for (int i = roomListRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = roomListRoot.GetChild(i);
                if (child.gameObject == rowTemplate) continue;
                child.gameObject.SetActive(false);
                child.SetParent(null);
                Destroy(child.gameObject);
            }
            if (rowTemplate != null) rowTemplate.SetActive(false);
            if (rooms != null)
                foreach (UAOnlineRoomInfo room in rooms)
                {
                    if (room == null) continue;
                    GameObject row = Instantiate(rowTemplate, roomListRoot);
                    row.name = "Room " + room.Id;
                    SetColumn(row, "Room Name", room.Name);
                    SetColumn(row, "Host Name", room.HostName);
                    SetColumn(row, "Players", $"{room.PlayerCount}/{room.MaxPlayers}");
                    SetColumn(row, "Status", RoomStatus(room.Status));
                    SetColumn(row, "Region", room.Region);
                    Button join = row.GetComponent<Button>();
                    bool joinable = room.Status == UAOnlineRoomStatus.WaitingForPlayer &&
                        room.PlayerCount < room.MaxPlayers;
                    join.onClick.RemoveAllListeners();
                    join.onClick.AddListener(() => OnJoinClicked(room));
                    rows.Add((join, joinable));
                    row.SetActive(true);
                }
            if (emptyListText != null)
            {
                emptyListText.text = "没有可加入的房间";
                emptyListText.gameObject.SetActive(rows.Count == 0);
            }
            RefreshControls();
        }

        public void RenderState(UAOnlineSessionState state)
        {
            bool initialized = this.state == UAOnlineSessionState.Initializing &&
                state == UAOnlineSessionState.Browsing;
            this.state = state;
            if (state == UAOnlineSessionState.Initializing)
                SetText(statusText, "正在连接线上服务");
            if (initialized && session != null)
            {
                if (playerNameInput != null)
                    playerNameInput.SetTextWithoutNotify(session.DisplayName);
                if (deckDropdown != null && deckDropdown.options.Count > 0)
                    OnDeckChanged(deckDropdown.value);
                else
                    SetText(statusText, "没有已储存的牌组");
                SetRefreshLabel("刷新");
            }
            bool inRoom = state == UAOnlineSessionState.InRoom ||
                state == UAOnlineSessionState.Reconnecting ||
                (state == UAOnlineSessionState.Leaving && roomSession != null);
            if (browsingPanel != null) browsingPanel.SetActive(!inRoom);
            if (inRoomPanel != null) inRoomPanel.SetActive(inRoom);
            BindRoom(session?.RoomSession);
            RefreshControls();
        }

        public void RenderError(UAOnlineErrorCode code, string message)
        {
            SetText(statusText, message);
            if (code == UAOnlineErrorCode.QueryFailed ||
                state == UAOnlineSessionState.Uninitialized)
                SetRefreshLabel("重试");
        }

        private void WireControls()
        {
            if (controlsWired || createButton == null || refreshButton == null ||
                backButton == null || readyButton == null || leaveButton == null ||
                deckDropdown == null) return;
            createButton.onClick.AddListener(OnCreateClicked);
            refreshButton.onClick.AddListener(OnRefreshClicked);
            backButton.onClick.AddListener(OnBackClicked);
            readyButton.onClick.AddListener(OnReadyClicked);
            leaveButton.onClick.AddListener(OnLeaveClicked);
            deckDropdown.onValueChanged.AddListener(OnDeckChanged);
            controlsWired = true;
        }

        private void Update()
        {
            if (session == null || state != UAOnlineSessionState.Browsing ||
                pendingOperations > 0 || refreshInProgress ||
                (playerNameInput != null && playerNameInput.isFocused) ||
                (roomNameInput != null && roomNameInput.isFocused) ||
                Time.unscaledTime - lastRefreshTime < 5f) return;
            OnRefreshClicked();
        }

        private void OnDeckChanged(int index)
        {
            if (selectDeck == null || session?.State != UAOnlineSessionState.Browsing ||
                index < 0 || index >= deckDropdown.options.Count) return;
            DeckSelectionResult result = selectDeck(deckDropdown.options[index].text);
            deckIsValid = result.IsValid;
            SetText(statusText, result.DisplayStatus);
            RefreshControls();
        }

        private void OnCreateClicked()
        {
            if (!CanEnter()) return;
            _ = RunAsync(() =>
            {
                if (!TrySetPlayerName()) return Task.CompletedTask;
                SetText(roomNameText, roomNameInput.text.Trim());
                SetText(regionText, "自动（QoS）");
                return session.CreateRoomAsync(roomNameInput.text, getSelectedDeck?.Invoke());
            });
        }

        private void OnJoinClicked(UAOnlineRoomInfo room)
        {
            if (!CanEnter() || room.Status != UAOnlineRoomStatus.WaitingForPlayer ||
                room.PlayerCount >= room.MaxPlayers) return;
            _ = RunAsync(() =>
            {
                if (!TrySetPlayerName()) return Task.CompletedTask;
                SetText(roomNameText, room.Name);
                SetText(regionText, room.Region);
                return session.JoinRoomAsync(room.Id, getSelectedDeck?.Invoke());
            });
        }

        private bool CanEnter() => session != null &&
            state == UAOnlineSessionState.Browsing && pendingOperations == 0 && deckIsValid;

        private bool TrySetPlayerName()
        {
            if (session.TrySetDisplayName(playerNameInput.text)) return true;
            RenderError(UAOnlineErrorCode.InvalidInput, "名称或牌组无效");
            return false;
        }

        private void OnRefreshClicked()
        {
            if (state == UAOnlineSessionState.Uninitialized &&
                retryInitialization != null && pendingOperations == 0)
            {
                _ = RunAsync(retryInitialization);
                return;
            }
            if (session == null || state != UAOnlineSessionState.Browsing ||
                pendingOperations > 0 || refreshInProgress) return;
            _ = RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            refreshInProgress = true;
            lastRefreshTime = Time.unscaledTime;
            try
            {
                await RunAsync(async () =>
                {
                    try
                    {
                        await session.RefreshRoomsAsync();
                        if (this != null) SetRefreshLabel("刷新");
                    }
                    catch
                    {
                        if (this != null) SetRefreshLabel("重试");
                        throw;
                    }
                });
            }
            finally
            {
                refreshInProgress = false;
            }
        }

        private void OnReadyClicked()
        {
            if (state != UAOnlineSessionState.InRoom ||
                roomSession?.CanReady != true || pendingOperations > 0) return;
            roomSession.SetReady();
            RenderRoomStatus();
        }

        private void OnLeaveClicked()
        {
            if (session == null || pendingOperations > 0) return;
            _ = RunAsync(() => session.LeaveAsync());
        }

        private void OnBackClicked()
        {
            if (returningToMenu || returnToMenu == null) return;
            _ = ReturnAsync();
        }

        private async Task ReturnAsync()
        {
            returningToMenu = true;
            try { await RunAsync(returnToMenu); }
            finally { returningToMenu = false; }
        }

        private async Task RunAsync(Func<Task> action)
        {
            pendingOperations++;
            SetText(statusText, string.Empty);
            RefreshControls();
            try { await action(); }
            catch (UAOnlineException error)
            {
                if (this != null) RenderError(error.Code, error.Message);
            }
            catch (Exception)
            {
                if (this != null)
                    RenderError(UAOnlineErrorCode.ServiceUnavailable, "线上服务暂时不可用");
            }
            finally
            {
                pendingOperations--;
                if (this != null) RenderState(session?.State ?? state);
            }
        }

        private void RefreshControls()
        {
            bool browsing = state == UAOnlineSessionState.Browsing && pendingOperations == 0;
            if (createButton != null) createButton.interactable = browsing && deckIsValid;
            if (refreshButton != null) refreshButton.interactable = browsing ||
                (state == UAOnlineSessionState.Uninitialized &&
                    retryInitialization != null && pendingOperations == 0);
            if (deckDropdown != null)
                deckDropdown.interactable = browsing && deckDropdown.options.Count > 0;
            if (playerNameInput != null) playerNameInput.interactable = browsing;
            if (roomNameInput != null) roomNameInput.interactable = browsing;
            if (backButton != null) backButton.interactable = true;
            if (readyButton != null) readyButton.interactable =
                state == UAOnlineSessionState.InRoom && pendingOperations == 0 &&
                roomSession?.CanReady == true;
            if (leaveButton != null) leaveButton.interactable = pendingOperations == 0 &&
                (state == UAOnlineSessionState.InRoom || state == UAOnlineSessionState.Leaving);
            foreach (var row in rows)
                row.button.interactable = browsing && deckIsValid && row.joinable;
        }

        private void BindRoom(IUANetworkBootstrapSession room)
        {
            if (ReferenceEquals(roomSession, room)) return;
            if (roomSession != null)
            {
                roomSession.StatusChanged -= HandleRoomStatus;
                roomSession.PhaseChanged -= HandleRoomPhase;
            }
            roomSession = room;
            if (roomSession != null)
            {
                roomSession.StatusChanged += HandleRoomStatus;
                roomSession.PhaseChanged += HandleRoomPhase;
            }
            RenderRoomStatus();
        }

        private void HandleRoomStatus(string _) => RenderRoomStatus();
        private void HandleRoomPhase(UARoomPhase _) => RenderRoomStatus();
        private void RenderRoomStatus()
        {
            SetText(readyStatusText, roomSession == null ? string.Empty :
                SharedRoomStatus(roomSession.Status));
            RefreshControls();
        }
        private void RenderPlayers(IReadOnlyList<string> names) =>
            SetText(playerNamesText, names == null ? string.Empty : string.Join("\n", names));
        private void SetRefreshLabel(string value)
        {
            if (refreshButton != null)
                SetText(refreshButton.GetComponentInChildren<TMP_Text>(true), value);
        }
        private static void SetText(TMP_Text target, string value)
        {
            if (target == null) return;
            target.richText = false;
            target.text = value ?? string.Empty;
        }
        private static void SetColumn(GameObject row, string column, string value) =>
            SetText(row.transform.Find(column).GetComponent<TMP_Text>(), value);
        private static string RoomStatus(UAOnlineRoomStatus value) => value switch
        {
            UAOnlineRoomStatus.Creating => "建立中",
            UAOnlineRoomStatus.WaitingForPlayer => "等待玩家",
            UAOnlineRoomStatus.ValidatingDecks => "验证牌组",
            UAOnlineRoomStatus.WaitingForReady => "等待 Ready",
            UAOnlineRoomStatus.InMatch => "对局中",
            _ => "关闭中"
        };

        private static string SharedRoomStatus(string value) => value switch
        {
            "Not connected" => "尚未连接",
            "Host connected" or "Host connected — waiting for opponent" => "等待对手加入",
            "Connecting to host" => "正在连接房主",
            "Opponent connected — validating deck" => "正在验证对手牌组",
            "Connected — waiting for host to validate deck" => "等待房主验证牌组",
            "Host ready — waiting for opponent" => "已准备，等待对手",
            "Ready — waiting for host" => "已准备，等待房主",
            "Opponent deck accepted" => "对手牌组验证通过",
            "Deck accepted — ready available" => "牌组验证通过，可以准备",
            "Client ready" => "对手已准备",
            "Both players ready — starting match" => "双方已准备，正在开始对局",
            "Host authorized match — waiting for scene synchronization" => "等待战斗场景同步",
            "Host scene failed to start — both players remain in room" => "战斗场景加载失败，请重新准备",
            "Client disconnected" => "对手已断线",
            "Host disconnected" => "房主已断线",
            "Client disconnected — waiting for reconnect" => "对手已断线，等待重连",
            "Connection interrupted — reconnecting" => "连接中断，正在重连",
            "Restoring match" => "正在恢复对局",
            "Reconnected" => "已重新连接",
            "Host disconnected — match ended" => "房主已断线，对局已结束",
            "Reconnect timed out — match ended safely" => "重连超时，对局已结束",
            "Host ended the match" => "房主已结束对局",
            "验证牌组" or "等待 Ready" or "等待玩家" => value,
            _ => "房间状态更新中"
        };

        private void Unsubscribe()
        {
            BindRoom(null);
            if (session == null) return;
            session.StateChanged -= RenderState;
            session.RoomsChanged -= RenderRooms;
            session.ErrorRaised -= RenderError;
            session.PlayerNamesChanged -= RenderPlayers;
            session = null;
        }
        private void OnDestroy() => Unsubscribe();
    }
}
