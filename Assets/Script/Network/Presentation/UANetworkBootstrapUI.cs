using System;
using FYP.UA.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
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
        [SerializeField] private InputField addressInput;
        [SerializeField] private InputField portInput;
        [SerializeField] private UnityEngine.Object statusText;

        private IUANetworkBootstrapSession session;
        private Action loadBattleScene;
        private bool controlsWired;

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
                SetText(statusText, "未连接");
        }

        private void OnHostClicked()
        {
            if (session == null)
            {
                SetStatus("网络服务尚未初始化。");
                return;
            }
            if (!TryReadPort(out ushort port))
                return;
            if (!session.StartHost(port))
                SetStatus(session.Status);
            RefreshReady();
        }

        private void OnJoinClicked()
        {
            if (session == null)
            {
                SetStatus("网络服务尚未初始化。");
                return;
            }
            string address = addressInput?.text;
            if (!ValidAddress(address))
            {
                SetStatus("请输入有效的 IP 或主机名。");
                return;
            }
            if (!TryReadPort(out ushort port))
                return;
            if (!session.StartClient(address, port))
                SetStatus(session.Status);
            RefreshReady();
        }

        private void OnReadyClicked()
        {
            if (session == null || !session.CanReady)
            {
                SetStatus("连接并通过牌组校验后才能准备。");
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
                SetStatus("端口必须是 1 至 65535 的整数。");
                return false;
            }
            return true;
        }

        private void HandleStatusChanged(string status)
        {
            SetStatus(status);
            RefreshReady();
        }

        private void HandleMatchStarting()
        {
            SetStatus("Host 已授权，正在进入比赛。");
            loadBattleScene?.Invoke();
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
