using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FYP.CardContent;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(100)]
public sealed class UAOnlineBootstrapRuntimeOwner : MonoBehaviour
{
    private const string RestrictionVersion = "ua-restrictions-jp-v1";
    private const string BuiltinContentVersion = "builtin-ua-cards-v1";

    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private TextAsset restrictionSnapshot;
    [SerializeField] private UACardDatabase cardDatabase;
    [SerializeField] private UAOnlineLobbyUI lobbyUI;

    private static UAOnlineBootstrapRuntimeOwner instance;
    private static string generatedDisplayName;
    private static UAOnlineSession pendingCleanupSession;
    private static Task pendingCleanupTask;
    private UAOnlineSession onlineSession;
    private UALanConnectionService connectionService;
    private UANetworkBattleBinding battleBinding;
    private CardUsageRestrictionPolicy restrictions;
    private EvaRedDeckDefinition selectedDeck;
    private bool returningToMenu;
    private bool battleSceneActive;
    private Task initializationTask;
    private Action<string> loadScene = name => SceneManager.LoadScene(name);

    public UAOnlineSession Session => onlineSession;
    public static bool HasPendingCleanup => pendingCleanupSession != null;
    public EvaRedDeckDefinition SelectedDeck => selectedDeck;
    public IReadOnlyList<string> AvailableDeckNames =>
        UADeckFileStore.GetAllDeckNames();
    public event Action<string> StatusChanged;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        if (lobbyUI != null)
            lobbyUI.ConfigureActions(() => SelectedDeck, ReturnToMainMenuAsync,
                RetryInitializationAsync);
    }

    private async void Start()
    {
        if (instance != this)
            return;
        await RetryInitializationAsync();
    }

    public Task RetryInitializationAsync()
    {
        if (initializationTask != null && !initializationTask.IsCompleted)
            return initializationTask;
        initializationTask = InitializeOnlineAsync();
        return initializationTask;
    }

    private async Task InitializeOnlineAsync()
    {
        try
        {
            await RetryPendingCleanupAsync();
            if (this == null)
                return;
            if (onlineSession == null)
            {
                if (networkManager == null || restrictionSnapshot == null ||
                    cardDatabase == null)
                    throw new InvalidOperationException(
                        "Online bootstrap scene references are incomplete.");
                restrictions = EvaRedDeckLoader.LoadRestrictions(restrictionSnapshot);
                string contentVersion = new ActiveContentStore().Load()
                    ?.ContentVersion ?? BuiltinContentVersion;
                var compatibility = new UAOnlineCompatibility(
                    Application.version, UANetworkRoomSession.RoomProtocolVersion,
                    RestrictionVersion, contentVersion);
                onlineSession = new UAOnlineSession(
                    new UgsOnlinePlatformAdapter(), compatibility, CreateRoomSession,
                    () => connectionService != null && connectionService.AttachClient());
                onlineSession.ErrorRaised += HandleOnlineError;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            generatedDisplayName ??= "Player-" +
                UnityEngine.Random.Range(1000, 10000);
            if (lobbyUI != null)
                lobbyUI.Bind(Session, AvailableDeckNames, SelectDeck);
            await onlineSession.InitializeAsync(generatedDisplayName);
        }
        catch (Exception error)
        {
            LogSafeFailure("UA online bootstrap failed", error, LogType.Error);
            if (this != null && lobbyUI != null)
            {
                lobbyUI.RenderState(UAOnlineSessionState.Uninitialized);
                lobbyUI.RenderError(UAOnlineErrorCode.InitializationFailed,
                    "Unable to initialize online services");
            }
            StatusChanged?.Invoke("Unable to initialize online services");
        }
    }

    public static Task RetryPendingCleanupAsync()
    {
        if (pendingCleanupSession == null)
            return Task.CompletedTask;
        if (pendingCleanupTask != null && !pendingCleanupTask.IsCompleted)
            return pendingCleanupTask;
        pendingCleanupTask = CompletePendingCleanupAsync(
            pendingCleanupSession);
        return pendingCleanupTask;
    }

    private static async Task CompletePendingCleanupAsync(
        UAOnlineSession session)
    {
        await session.LeaveAsync();
        session.Dispose();
        if (ReferenceEquals(pendingCleanupSession, session))
            pendingCleanupSession = null;
    }

    public bool TrySetDisplayName(string name) =>
        onlineSession != null && onlineSession.TrySetDisplayName(name);

    public DeckSelectionResult SelectDeck(string deckName)
    {
        if (onlineSession?.State != UAOnlineSessionState.Browsing)
            return DeckSelectionResult.Invalid("Return to the room list first");
        if (!UADeckFileStore.TryRead(deckName, out DeckSaveData data,
            out _))
            return DeckSelectionResult.Invalid("Unable to read the deck");
        try
        {
            if (!EvaRedDeckLoader.TryLoad(data.CardIds, cardDatabase,
                    restrictions, out EvaRedDeckDefinition deck,
                    out DeckValidationResult validation))
                return DeckSelectionResult.Invalid(
                    ValidationStatus(validation));
            selectedDeck = deck;
            return DeckSelectionResult.Valid(
                $"Deck valid — {deck.CardIds.Count} cards", deckName);
        }
        catch (Exception error)
        {
            LogSafeFailure("Saved deck validation failed", error,
                LogType.Warning);
            return DeckSelectionResult.Invalid("Unable to validate the deck");
        }
    }

    public Task ReturnToMainMenuAsync() => ReturnToSceneAsync("UA Main Menu");

    private async Task ReturnToOnlineLobbyAsync()
    {
        try { await ReturnToSceneAsync("UA Online Lobby"); }
        catch (Exception error)
        {
            LogSafeFailure("UA online battle cleanup failed", error, LogType.Warning);
            StatusChanged?.Invoke("Leaving the room timed out or failed. Retrying.");
        }
    }

    private async Task ReturnToSceneAsync(string sceneName)
    {
        if (returningToMenu)
            return;
        returningToMenu = true;
        try
        {
            if (onlineSession != null)
                await onlineSession.LeaveAsync();
        }
        catch
        {
            returningToMenu = false;
            throw;
        }
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        battleBinding?.Dispose();
        battleBinding = null;
        if (onlineSession != null)
        {
            onlineSession.ErrorRaised -= HandleOnlineError;
            onlineSession.Dispose();
            onlineSession = null;
        }
        connectionService = null;
        if (instance == this)
            instance = null;
        Action<string> transition = loadScene;
        Destroy(gameObject);
        // 等旧 NetworkManager/owner 销毁后，新大厅才可建立自己的持久实例。
        if (sceneName == "UA Online Lobby")
            while (this != null)
                await Task.Yield();
        transition(sceneName);
    }

    private IUANetworkBootstrapSession CreateRoomSession(
        EvaRedDeckDefinition deck)
    {
        connectionService = new UALanConnectionService(networkManager);
        connectionService.SetExternalReconnectHandler(() =>
            onlineSession != null && onlineSession.TryBeginReconnect());
        return new UANetworkRoomSession(connectionService, deck,
            ValidateRemoteDeck);
    }

    private EvaRedDeckDefinition ValidateRemoteDeck(
        IReadOnlyList<string> cardIds) =>
        EvaRedDeckLoader.TryLoad(cardIds, cardDatabase, restrictions,
            out EvaRedDeckDefinition deck, out _) ? deck : null;

    private static string ValidationStatus(DeckValidationResult validation)
    {
        if (validation?.RestrictionViolations.Count > 0)
        {
            var violation = validation.RestrictionViolations[0];
            return $"Deck invalid — {violation.CardNumber} allows at most " +
                $"{violation.MaxCopies} copies";
        }
        return "The deck does not meet the rules";
    }

    private void HandleOnlineError(UAOnlineErrorCode _, string message) =>
        StatusChanged?.Invoke(message);

    private void Update()
    {
        var room = onlineSession?.RoomSession as UANetworkRoomSession;
        room?.Tick();
        if (battleSceneActive && !returningToMenu && onlineSession != null &&
            (room?.Coordinator?.IsMatchEndedSafely == true ||
             onlineSession.State == UAOnlineSessionState.Browsing ||
             onlineSession.State == UAOnlineSessionState.Leaving && room == null))
            _ = ReturnToOnlineLobbyAsync();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != UANetworkRoomSession.BattleSceneName)
            return;
        battleSceneActive = true;
        if (onlineSession?.RoomSession is not UANetworkRoomSession room ||
            room.Coordinator == null || !room.LocalPlayer.HasValue)
            return;
        battleBinding?.Dispose();
        UABattlePresenter presenter = UnityEngine.Object
            .FindFirstObjectByType<UABattlePresenter>();
        UAInputCommandAdapter adapter = UnityEngine.Object
            .FindFirstObjectByType<UAInputCommandAdapter>();
        UAEffectSessionPresenter effect = UnityEngine.Object
            .FindFirstObjectByType<UAEffectSessionPresenter>();
        UAInMemoryMatchHost inMemory = UnityEngine.Object
            .FindFirstObjectByType<UAInMemoryMatchHost>();
        if (presenter == null || adapter == null || effect == null)
        {
            StatusChanged?.Invoke("Battle scene networking is incomplete. The match has ended.");
            return;
        }
        battleBinding = new UANetworkBattleBinding(room.Coordinator,
            room.LocalPlayer.Value, presenter, adapter, effect, inMemory,
            message => StatusChanged?.Invoke(message),
            ReturnToOnlineLobbyAsync);
        room.Coordinator.PublishCurrentSnapshots();
    }

    private async void OnDestroy()
    {
        if (instance != this)
            return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        instance = null;
        if (onlineSession != null)
        {
            pendingCleanupSession = onlineSession;
            try
            {
                await RetryPendingCleanupAsync();
            }
            catch (Exception error)
            {
                LogSafeFailure("UA online leave failed on destroy", error,
                    LogType.Error);
            }
        }
        battleBinding?.Dispose();
    }

    private static void LogSafeFailure(string operation, Exception error,
        LogType level)
    {
        Debug.unityLogger.Log(level,
            operation + ": " + error.GetType().Name);
    }
}
