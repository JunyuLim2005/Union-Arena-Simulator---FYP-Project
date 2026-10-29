using System;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using FYP.UA.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(100)]
public sealed class UATutorialBootstrapRuntimeOwner : MonoBehaviour
{
    private const int TutorialSeed = 12012;
    private const string BattleSceneName = "UA Battle Zone";
    private const string MainMenuSceneName = "UA Main Menu";

    [SerializeField] private TextAsset evaRedDeckJson;
    [SerializeField] private TextAsset restrictionSnapshot;
    [SerializeField] private UACardDatabase cardDatabase;
    [SerializeField] private UATutorialBootstrapUI bootstrapUI;

    private Func<EvaRedDeckDefinition> deckFactory;
    private Func<CardUsageRestrictionPolicy> restrictionsFactory;
    private Action<string> loadScene = SceneManager.LoadScene;
    private Action<MatchState> stateSink;
    private EvaRedDeckDefinition preparedDeck;
    private CardUsageRestrictionPolicy preparedRestrictions;
    private MatchState state;
    private UATutorialMatchHost host;
    private UABattlePresenter presenter;
    private bool subscribed;
    private bool exiting;

    public UATutorialMatchHost Host => host;

    private void Start()
    {
        if (exiting) return;
        if (bootstrapUI != null)
        {
            bootstrapUI.ShowPreparing();
            bootstrapUI.BindBack(ExitToMainMenu);
        }
        DontDestroyOnLoad(gameObject);
        Subscribe();
        PrepareAndLoad();
    }

    public void RestartTutorial()
    {
        if (exiting) return;
        host?.Dispose();
        host = null;
        PrepareAndLoad();
    }

    public void ExitToMainMenu()
    {
        if (exiting) return;
        exiting = true;
        Unsubscribe();
        host?.Dispose();
        host = null;
        Destroy(gameObject);
        loadScene(MainMenuSceneName);
    }

    private void Update()
    {
        host?.Tick(presenter != null && presenter.isActiveAndEnabled &&
            presenter.gameObject.activeInHierarchy);
    }

    private void PrepareAndLoad()
    {
        state = null;
        presenter = null;
        try
        {
            CardUsageRestrictionPolicy restrictions = restrictionsFactory != null
                ? restrictionsFactory()
                : preparedRestrictions ?? EvaRedDeckLoader.LoadRestrictions(restrictionSnapshot);
            EvaRedDeckDefinition deck = deckFactory != null
                ? deckFactory()
                : preparedDeck ?? EvaRedDeckLoader.Load(evaRedDeckJson, cardDatabase);
            if (deck == null || restrictions == null)
                throw new InvalidOperationException("Tutorial resources are missing.");
            DeckValidationResult validation = DeckValidator.Validate(
                deck.CardIds, deck.Catalog, restrictions);
            if (!validation.IsValid)
                throw new InvalidOperationException("The EVA tutorial deck is invalid.");

            EvaRedDeckDefinition playerZero = UATutorialDeckOrder.CreatePlayerZero(deck);
            EvaRedDeckDefinition playerOne = UATutorialDeckOrder.CreatePlayerOne(deck);
            state = MatchSetupEngine.CreateOrdered(
                "tutorial-" + Guid.NewGuid().ToString("N"), playerZero,
                playerOne, TutorialSeed);
            Submit(new PlayerId(0), new DecideMulliganCommand(false), 1);
            Submit(new PlayerId(1), new DecideMulliganCommand(false), 2);
            Submit(new PlayerId(0), new DecideExtraDrawCommand(false), 3);
            preparedDeck = deck;
            preparedRestrictions = restrictions;
            stateSink?.Invoke(state);
            loadScene(BattleSceneName);
        }
        catch (Exception error)
        {
            state = null;
            Debug.LogWarning("Tutorial could not be prepared: " + error.Message);
            bootstrapUI?.ShowFailure(UATutorialBootstrapUI.FailureMessage);
        }
    }

    private void Submit(PlayerId player, MatchCommand command, int sequence)
    {
        var envelope = new MatchCommandEnvelope(state.MatchId,
            "tutorial-setup-" + sequence, state.Revision, command);
        CommandResult result = new MatchCommandProcessor().Process(state,
            player, envelope);
        if (!result.Accepted)
            throw new InvalidOperationException(
                "Tutorial setup command was rejected: " + result.Reason);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != BattleSceneName || state == null || exiting) return;
        host?.Dispose();
        host = null;
        presenter = FindFirstObjectByType<UABattlePresenter>();
        UAInputCommandAdapter input = FindFirstObjectByType<UAInputCommandAdapter>();
        UAEffectSessionPresenter effects = FindFirstObjectByType<UAEffectSessionPresenter>();
        UAInMemoryMatchHost inMemory = FindFirstObjectByType<UAInMemoryMatchHost>();
        if (inMemory != null) inMemory.enabled = false;
        if (presenter == null || input == null || effects == null)
        {
            bootstrapUI?.ShowFailure(UATutorialBootstrapUI.FailureMessage);
            return;
        }
        host = new UATutorialMatchHost(state, presenter, input, effects, inMemory);
    }

    private void Subscribe()
    {
        if (subscribed) return;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        subscribed = false;
    }

    private void OnDestroy()
    {
        Unsubscribe();
        host?.Dispose();
        host = null;
    }

    private void ConfigureForTests(Func<EvaRedDeckDefinition> deck,
        Func<CardUsageRestrictionPolicy> restrictions, Action<string> sceneLoader,
        Action<MatchState> onStateCreated)
    {
        deckFactory = deck;
        restrictionsFactory = restrictions;
        loadScene = sceneLoader ?? throw new ArgumentNullException(nameof(sceneLoader));
        stateSink = onStateCreated;
    }
}
