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
    private UATutorialDirector lessonDirector;
    private UATutorialLesson selectedLesson = UATutorialLesson.FullBasics;
    private UATutorialLessonMenu lessonMenu;
    private int lastLessonNumber = 1;
    private bool completionRecorded;
    private UATutorialMatchHost host;
    private UABattlePresenter presenter;
    private UAInputCommandAdapter input;
    private UATutorialOverlayUI overlay;
    private UATutorialTargetResolver targetResolver;
    private bool overlayPaused;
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
        Canvas canvas = bootstrapUI != null ? bootstrapUI.GetComponentInParent<Canvas>() : null;
        if (canvas != null)
        {
            lessonMenu = UATutorialLessonMenu.Create(canvas.transform);
            lessonMenu.LessonRequested += StartLesson;
            lessonMenu.BackRequested += ExitToMainMenu;
            lessonMenu.Show();
        }
    }

    public void StartLesson(UATutorialLesson lesson)
    {
        if (exiting) return;
        UATutorialLessons.Get(lesson);
        selectedLesson = lesson;
        if (lessonMenu != null) lessonMenu.gameObject.SetActive(false);
        UnbindOverlay();
        host?.Dispose();
        host = null;
        PrepareAndLoad();
    }

    public void ReturnToLessons() => LeaveTutorial("UA Tutorial Bootstrap");

    public void RestartTutorial()
    {
        if (exiting) return;
        UnbindOverlay();
        host?.Dispose();
        host = null;
        PrepareAndLoad();
    }

    public void ExitToMainMenu()
    {
        LeaveTutorial(MainMenuSceneName);
    }

    private void LeaveTutorial(string destination)
    {
        if (exiting) return;
        exiting = true;
        Unsubscribe();
        UnbindOverlay();
        host?.Dispose();
        host = null;
        Destroy(gameObject);
        loadScene(destination);
    }

    private void Update()
    {
        if (host == null || presenter == null || overlay == null) return;
        if (overlayPaused != overlay.IsPaused)
        {
            overlayPaused = overlay.IsPaused;
            host.SetPaused(overlayPaused);
        }
        RenderView(host.CurrentView);
        host.Tick(presenter.IsTutorialPresentationReady && !overlay.IsBlockingModalVisible);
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

            UATutorialScenario scenario = UATutorialScenario.Create(
                "tutorial-" + Guid.NewGuid().ToString("N"), deck, selectedLesson, TutorialSeed);
            state = scenario.State;
            lessonDirector = scenario.Director;
            lastLessonNumber = lessonDirector.View.LessonNumber;
            completionRecorded = false;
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

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != BattleSceneName || state == null || exiting) return;
        UnbindOverlay();
        host?.Dispose();
        host = null;
        presenter = FindFirstObjectByType<UABattlePresenter>();
        input = FindFirstObjectByType<UAInputCommandAdapter>();
        UAEffectSessionPresenter effects = FindFirstObjectByType<UAEffectSessionPresenter>();
        UAInMemoryMatchHost inMemory = FindFirstObjectByType<UAInMemoryMatchHost>();
        UATutorialOverlayUI[] overlays = FindObjectsByType<UATutorialOverlayUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        UATutorialTargetResolver[] resolvers = FindObjectsByType<UATutorialTargetResolver>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (inMemory != null) inMemory.enabled = false;
        if (presenter == null || input == null || effects == null ||
            overlays.Length != 1 || resolvers.Length != 1)
        {
            bootstrapUI?.ShowFailure(UATutorialBootstrapUI.FailureMessage);
            return;
        }
        overlay = overlays[0];
        targetResolver = resolvers[0];
        overlay.gameObject.SetActive(true);
        targetResolver.BindContinueButton(overlay.ContinueButtonRect);
        host = new UATutorialMatchHost(state, presenter, input, effects, inMemory, lessonDirector);
        host.ViewChanged += RenderView;
        host.FeedbackRequested += overlay.ShowFeedback;
        overlay.ContinueRequested += host.ContinueLesson;
        overlay.ResumeRequested += ResumeTutorial;
        overlay.RetryRequested += RetryTutorialStep;
        overlay.RestartRequested += RestartTutorial;
        overlay.ExitRequested += ExitToMainMenu;
        overlay.PlayAgainRequested += RestartTutorial;
        overlay.ConfigureLessonNavigation(ReturnToLessons);
        input.CardDragStarted += HandleCardDragStarted;
        input.CardDragEnded += HandleCardDragEnded;
        RenderView(host.CurrentView);
    }

    private void HandleCardDragStarted(string presentationKey)
    {
        overlay?.SetTargetDragActive(host != null &&
            presentationKey == "instance:" + host.CurrentView.TargetInstanceId);
    }

    private void HandleCardDragEnded(string presentationKey) =>
        overlay?.SetTargetDragActive(false);

    private void RenderView(UATutorialViewState view)
    {
        if (view.TargetKind == UATutorialTargetKind.EffectOptionPanel)
        {
            UAOptionSelectionModalUI options = FindFirstObjectByType<UAOptionSelectionModalUI>();
            options?.SetTutorialActivationRequired(true);
        }
        bool ready = view.ShowSummary ? presenter.IsTutorialPresentationReady :
            presenter.AllowsTutorialInteraction || presenter.IsReadOnlyInspectionMode;
        overlay.SetPresentationReady(ready);
        overlay.Render(view, targetResolver.Resolve(view, presenter), targetResolver.ResolveSecondary(view));
        if (selectedLesson == UATutorialLesson.FullBasics &&
            lessonDirector != null && lessonDirector.CurrentStep != UATutorialStep.Failed)
        {
            for (int completed = lastLessonNumber; completed < view.LessonNumber && completed <= 8; completed++)
                UATutorialProgressStore.MarkComplete((UATutorialLesson)completed);
            lastLessonNumber = view.LessonNumber;
        }
        if (view.ShowSummary && ready && !completionRecorded)
        {
            if (selectedLesson == UATutorialLesson.FullBasics)
                UATutorialProgressStore.MarkComplete(UATutorialLesson.BlockAndBP);
            UATutorialProgressStore.MarkComplete(selectedLesson);
            completionRecorded = true;
        }
        if (host.LastSnapshot.Outcome != MatchOutcome.InProgress)
            FindFirstObjectByType<UAMatchResultDialog>(FindObjectsInactive.Include)?.HideForLifecycle();
    }

    private void RetryTutorialStep()
    {
        if (host == null) return;
        if (host.LastSnapshot.Outcome != MatchOutcome.InProgress) RestartTutorial();
        else host.RetryCurrentStep();
    }

    private void ResumeTutorial()
    {
        overlayPaused = false;
        host?.SetPaused(false);
    }

    private void UnbindOverlay()
    {
        if (input != null)
        {
            input.CardDragStarted -= HandleCardDragStarted;
            input.CardDragEnded -= HandleCardDragEnded;
            overlay?.SetTargetDragActive(false);
            input = null;
        }
        if (overlay != null)
        {
            if (host != null)
            {
                host.ViewChanged -= RenderView;
                host.FeedbackRequested -= overlay.ShowFeedback;
                overlay.ContinueRequested -= host.ContinueLesson;
                overlay.RetryRequested -= RetryTutorialStep;
            }
            overlay.ResumeRequested -= ResumeTutorial;
            overlay.RestartRequested -= RestartTutorial;
            overlay.ExitRequested -= ExitToMainMenu;
            overlay.PlayAgainRequested -= RestartTutorial;
            overlay.ConfigureLessonNavigation(null);
        }
        overlay = null;
        targetResolver = null;
        overlayPaused = false;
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
        if (lessonMenu != null)
        {
            lessonMenu.LessonRequested -= StartLesson;
            lessonMenu.BackRequested -= ExitToMainMenu;
            if (Application.isPlaying) Destroy(lessonMenu.gameObject);
            else DestroyImmediate(lessonMenu.gameObject);
        }
        Unsubscribe();
        UnbindOverlay();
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
