using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FYP.UA.Network.Adapters;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(100)]
public sealed class UANetworkBootstrapRuntimeOwner : MonoBehaviour
{
    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private UnityTransport unityTransport;
    [SerializeField] private UANetworkBootstrapUI bootstrapUI;
    [SerializeField] private TextAsset evaRedDeckJson;
    [SerializeField] private TextAsset restrictionSnapshot;
    [SerializeField] private UACardDatabase cardDatabase;

    private static UANetworkBootstrapRuntimeOwner instance;
    private UANetworkRoomSession roomSession;
    private UANetworkBattleBinding battleBinding;
    private CardUsageRestrictionPolicy restrictions;
    private bool returningToMenu;
    private Action<string> loadScene = sceneName => SceneManager.LoadScene(
        sceneName);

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
                bootstrapUI == null || restrictionSnapshot == null ||
                cardDatabase == null)
                throw new InvalidOperationException(
                    "Bootstrap scene references are incomplete.");
            restrictions = EvaRedDeckLoader.LoadRestrictions(
                restrictionSnapshot);
            bootstrapUI.BindBack(ReturnToMainMenu);
            bootstrapUI.ConfigureDecks(UADeckFileStore.GetAllDeckNames(),
                SelectDeck);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }
        catch (Exception exception)
        {
            Debug.LogError("UA LAN bootstrap failed: " + exception);
            bootstrapUI?.ShowStatus(
                "Network setup failed — check the card database and rules");
        }
    }

    private DeckSelectionResult SelectDeck(string deckName)
    {
        if (roomSession != null && roomSession.IsConnected)
            return DeckSelectionResult.Invalid(
                "Deck selection is locked after connecting");
        if (!UADeckFileStore.TryRead(deckName, out DeckSaveData data,
                out string error))
            return DeckSelectionResult.Invalid("Deck could not be loaded");

        try
        {
            if (!EvaRedDeckLoader.TryLoad(data.CardIds, cardDatabase,
                    restrictions, out EvaRedDeckDefinition deck,
                    out DeckValidationResult validation))
                return DeckSelectionResult.Invalid(ValidationStatus(validation));

            var replacement = new UANetworkRoomSession(
                new UALanConnectionService(networkManager), deck,
                ValidateRemoteDeck);
            roomSession?.Dispose();
            roomSession = replacement;
            bootstrapUI.Bind(roomSession);
            return DeckSelectionResult.Valid(
                $"Deck valid — {deck.CardIds.Count} cards", deckName);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Saved deck validation failed: " + exception);
            return DeckSelectionResult.Invalid("Deck could not be validated");
        }
    }

    private EvaRedDeckDefinition ValidateRemoteDeck(
        IReadOnlyList<string> cardIds)
    {
        return EvaRedDeckLoader.TryLoad(cardIds, cardDatabase, restrictions,
            out EvaRedDeckDefinition deck, out _) ? deck : null;
    }

    private static string ValidationStatus(DeckValidationResult validation)
    {
        if (validation?.RestrictionViolations.Count > 0)
        {
            var violation = validation.RestrictionViolations[0];
            return $"Deck invalid — {violation.CardNumber} allows " +
                $"{violation.MaxCopies} copies";
        }
        return "Deck invalid — check the deck rules";
    }

    private void ReturnToMainMenu() => ReturnToScene("UA Main Menu");

    private Task ReturnToNetworkLobbyAsync()
    {
        ReturnToScene("UA Network Bootstrap");
        return Task.CompletedTask;
    }

    private void ReturnToScene(string sceneName)
    {
        if (returningToMenu)
            return;
        returningToMenu = true;
        try
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            battleBinding?.Dispose();
            battleBinding = null;
            roomSession?.Dispose();
            roomSession = null;
            if (networkManager != null && networkManager.IsListening)
                networkManager.Shutdown();
            if (instance == this)
                instance = null;
            Action<string> transition = loadScene;
            Destroy(gameObject);
            transition(sceneName);
        }
        catch (Exception error)
        {
            returningToMenu = false;
            Debug.LogWarning(
                "[UANetworkBootstrapRuntimeOwner] Leave failed: " +
                error.GetType().Name);
            throw;
        }
    }

    private void Update()
    {
        roomSession?.Tick();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != UANetworkRoomSession.BattleSceneName ||
            roomSession?.Coordinator == null ||
            !roomSession.LocalPlayer.HasValue)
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
            bootstrapUI.ShowStatus(
                "Battle scene network wiring is incomplete. Match ended.");
            return;
        }
        battleBinding = new UANetworkBattleBinding(roomSession.Coordinator,
            roomSession.LocalPlayer.Value, presenter, adapter, effect,
            inMemory, bootstrapUI.ShowStatus, ReturnToNetworkLobbyAsync);
        roomSession.Coordinator.PublishCurrentSnapshots();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        battleBinding?.Dispose();
        battleBinding = null;
        roomSession?.Dispose();
        roomSession = null;
        if (instance == this)
            instance = null;
    }
}
