using System;
using System.Collections.Generic;
using FYP.UA.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public readonly struct DeckSelectionResult
    {
        private DeckSelectionResult(bool isValid, string displayStatus,
            string selectedDeckName)
        {
            IsValid = isValid;
            DisplayStatus = displayStatus ?? string.Empty;
            SelectedDeckName = selectedDeckName;
        }

        public bool IsValid { get; }
        public string DisplayStatus { get; }
        public string SelectedDeckName { get; }

        public static DeckSelectionResult Valid(string displayStatus,
            string selectedDeckName = null) => new DeckSelectionResult(true,
                displayStatus, selectedDeckName);

        public static DeckSelectionResult Invalid(string displayStatus) =>
            new DeckSelectionResult(false, displayStatus, null);
    }

    public sealed class UANetworkBootstrapUI : MonoBehaviour
    {
        public const ushort DefaultPort = 7777;
        public const string BootstrapScenePath =
            "Assets/Scenes/UA/UA Network Bootstrap.unity";
        public const string BattleSceneName =
            UANetworkRoomSession.BattleSceneName;

        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button readyButton;
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Dropdown deckDropdown;
        [SerializeField] private InputField addressInput;
        [SerializeField] private InputField portInput;
        [SerializeField] private UnityEngine.Object statusText;

        private IUANetworkBootstrapSession session;
        private Action loadBattleScene;
        private Action loadMainMenu;
        private Func<string, DeckSelectionResult> selectDeck;
        private bool controlsWired;
        private bool deckIsValid;
        private bool connectionStarted;

        private void Awake()
        {
            WireControls();
            InitializeView();
        }

        public void Bind(IUANetworkBootstrapSession bootstrapSession,
            Action injectedSceneLoader = null)
        {
            if (bootstrapSession == null)
                throw new ArgumentNullException(nameof(bootstrapSession));
            UnsubscribeSession();
            session = bootstrapSession;
            loadBattleScene = injectedSceneLoader;
            session.StatusChanged += HandleStatusChanged;
            session.MatchStarting += HandleMatchStarting;
            WireControls();
            InitializeView();
            SetStatus(session.Status);
            RefreshReady();
        }

        public void ShowStatus(string status)
        {
            SetStatus(status);
        }

        public void ConfigureDecks(IReadOnlyList<string> deckNames,
            Func<string, DeckSelectionResult> selectDeck)
        {
            if (deckNames == null)
                throw new ArgumentNullException(nameof(deckNames));
            this.selectDeck = selectDeck ??
                throw new ArgumentNullException(nameof(selectDeck));
            WireControls();
            connectionStarted = false;
            deckDropdown.ClearOptions();
            deckDropdown.AddOptions(new List<string>(deckNames));
            if (deckNames.Count == 0)
            {
                deckIsValid = false;
                deckDropdown.interactable = false;
                SetConnectionControls(false);
                SetStatus("No saved decks found");
                return;
            }

            deckDropdown.interactable = true;
            deckDropdown.SetValueWithoutNotify(0);
            SelectDeck(deckNames[0]);
        }

        public void BindBack(Action injectedMainMenuLoader)
        {
            loadMainMenu = injectedMainMenuLoader ??
                throw new ArgumentNullException(nameof(injectedMainMenuLoader));
            WireControls();
        }

        private void OnDestroy()
        {
            UnsubscribeSession();
        }

        private void WireControls()
        {
            if (controlsWired || hostButton == null || joinButton == null ||
                readyButton == null || addressInput == null ||
                portInput == null || statusText == null)
                return;
            hostButton.onClick.AddListener(OnHostClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
            readyButton.onClick.AddListener(OnReadyClicked);
            if (backButton != null)
                backButton.onClick.AddListener(OnBackClicked);
            if (deckDropdown != null)
                deckDropdown.onValueChanged.AddListener(OnDeckChanged);
            controlsWired = true;
        }

        private void InitializeView()
        {
            if (portInput != null && string.IsNullOrEmpty(portInput.text))
                portInput.text = DefaultPort.ToString();
            if (addressInput != null && string.IsNullOrEmpty(addressInput.text))
                addressInput.text = "127.0.0.1";
            RefreshReady();
            if (statusText != null && string.IsNullOrEmpty(GetText(statusText)))
                SetText(statusText, "Not connected");
        }

        private void OnHostClicked()
        {
            if (session == null)
            {
                SetStatus("Select a valid deck first");
                return;
            }
            if (!TryReadPort(out ushort port))
                return;
            if (session.StartHost(port))
                LockConnectionInputs();
            else
                SetStatus(session.Status);
            RefreshReady();
        }

        private void OnJoinClicked()
        {
            if (session == null)
            {
                SetStatus("Select a valid deck first");
                return;
            }
            string address = addressInput?.text;
            if (!ValidAddress(address))
            {
                SetStatus("Enter a valid IP address or host name");
                return;
            }
            if (!TryReadPort(out ushort port))
                return;
            if (session.StartClient(address, port))
                LockConnectionInputs();
            else
                SetStatus(session.Status);
            RefreshReady();
        }

        private void OnReadyClicked()
        {
            if (session == null || !session.CanReady)
            {
                SetStatus("Connect and pass deck validation before readying");
                RefreshReady();
                return;
            }
            if (!session.SetReady())
                SetStatus(session.Status);
            RefreshReady();
        }

        private bool TryReadPort(out ushort port)
        {
            if (!ushort.TryParse(portInput?.text, out port) || port == 0)
            {
                SetStatus("Port must be an integer from 1 to 65535");
                return false;
            }
            return true;
        }

        private void HandleStatusChanged(string status)
        {
            if (connectionStarted && session?.Phase == UARoomPhase.NotConnected)
            {
                connectionStarted = false;
                if (deckDropdown != null) deckDropdown.interactable = true;
                if (addressInput != null) addressInput.interactable = true;
                if (portInput != null) portInput.interactable = true;
                SetConnectionControls(deckIsValid);
            }
            SetStatus(status);
            RefreshReady();
        }

        private void HandleMatchStarting()
        {
            SetStatus("Host authorized — entering the match");
            loadBattleScene?.Invoke();
        }

        private void OnDeckChanged(int index)
        {
            if (connectionStarted || selectDeck == null ||
                deckDropdown == null || index < 0 ||
                index >= deckDropdown.options.Count)
                return;
            SelectDeck(deckDropdown.options[index].text);
        }

        private void SelectDeck(string deckName)
        {
            DeckSelectionResult result = selectDeck(deckName);
            deckIsValid = result.IsValid;
            SetStatus(result.DisplayStatus);
            SetConnectionControls(deckIsValid);
        }

        private void LockConnectionInputs()
        {
            connectionStarted = true;
            if (deckDropdown != null)
                deckDropdown.interactable = false;
            if (addressInput != null)
                addressInput.interactable = false;
            if (portInput != null)
                portInput.interactable = false;
            SetConnectionControls(false);
        }

        private void SetConnectionControls(bool interactable)
        {
            if (hostButton != null)
                hostButton.interactable = interactable;
            if (joinButton != null)
                joinButton.interactable = interactable;
        }

        private void OnBackClicked()
        {
            loadMainMenu?.Invoke();
        }

        private void RefreshReady()
        {
            if (readyButton != null)
                readyButton.interactable = session != null && session.CanReady;
        }

        private void SetStatus(string status)
        {
            SetText(statusText, status ?? string.Empty);
        }

        private static void SetText(UnityEngine.Object target, string value)
        {
            if (target == null)
                return;
            System.Reflection.PropertyInfo property = target.GetType()
                .GetProperty("text");
            if (property != null && property.CanWrite &&
                property.PropertyType == typeof(string))
                property.SetValue(target, value);
        }

        private static string GetText(UnityEngine.Object target)
        {
            if (target == null)
                return null;
            System.Reflection.PropertyInfo property = target.GetType()
                .GetProperty("text");
            return property?.GetValue(target) as string;
        }

        private void UnsubscribeSession()
        {
            if (session == null)
                return;
            session.StatusChanged -= HandleStatusChanged;
            session.MatchStarting -= HandleMatchStarting;
            session = null;
        }

        private static bool ValidAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address) ||
                address.Trim() != address || address.Length > 255)
                return false;
            return Uri.CheckHostName(address) != UriHostNameType.Unknown;
        }
    }
}
