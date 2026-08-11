using System;
using FYP.UA.Network.Adapters;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class UANetworkBootstrapRuntimeOwner : MonoBehaviour
{
    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private UnityTransport unityTransport;
    [SerializeField] private UANetworkBootstrapUI bootstrapUI;
    [SerializeField] private TextAsset evaRedDeckJson;
    [SerializeField] private UACardDatabase cardDatabase;

    private static UANetworkBootstrapRuntimeOwner instance;
    private UANetworkRoomSession roomSession;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (instance != this)
            return;
        try
        {
            if (networkManager == null || unityTransport == null ||
                bootstrapUI == null || evaRedDeckJson == null ||
                cardDatabase == null)
                throw new InvalidOperationException(
                    "Bootstrap scene references are incomplete.");
            FYP.UA.MatchCore.EvaRedDeckDefinition deck = EvaRedDeckLoader.Load(
                evaRedDeckJson, cardDatabase);
            var connection = new UALanConnectionService(networkManager);
            roomSession = new UANetworkRoomSession(connection, deck);
            bootstrapUI.Bind(roomSession);
        }
        catch (Exception exception)
        {
            Debug.LogError("UA LAN Bootstrap 初始化失败: " + exception);
            bootstrapUI?.ShowStatus("网络初始化失败，请检查 EVA Red 牌组资源。");
        }
    }

    private void OnDestroy()
    {
        roomSession?.Dispose();
        roomSession = null;
        if (instance == this)
            instance = null;
    }
}
