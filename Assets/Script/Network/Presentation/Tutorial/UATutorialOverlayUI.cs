using System;
using System.Text.RegularExpressions;
using FYP.CardContent;
using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class UATutorialOverlayUI : MonoBehaviour
{
    private static readonly Color FrontLineTint = new Color32(255, 115, 115, 255);
    private static readonly Color EnergyLineTint = new Color32(88, 214, 141, 255);
    [SerializeField] private UATutorialSpotlight spotlight;
    [SerializeField] private RectTransform coach;
    [SerializeField] private TMP_Text progress, title, body, hint, feedback;
    [SerializeField] private Button continueButton, resume, retry, restart, exit, playAgain;
    [SerializeField] private RectTransform triggerCards;
    [SerializeField] private Image triggerSourceImage, drawnCardImage;
    [SerializeField] private MonoBehaviour definitionArtResolverProvider;
    [SerializeField] private Image anatomyCardImage;
    private string boundTriggerSource, boundDrawnCard;
    private string boundAnatomyCard;
    private UATutorialViewState current;
    private RectTransform target;
    private RectTransform secondaryTarget;
    private Func<float> clock = () => Time.unscaledTime;
    private float lastValidAction;
    private bool paused;
    private bool presentationReady = true;
    private Button lessonsButton;
    private Action returnToLessons;

    public void ConfigureLessonNavigation(Action action)
    {
        returnToLessons = action;
        if (action != null && lessonsButton == null)
        {
            lessonsButton = Instantiate(exit, exit.transform.parent);
            lessonsButton.name = "Lessons";
            lessonsButton.onClick = new Button.ButtonClickedEvent();
            lessonsButton.onClick.AddListener(() => returnToLessons?.Invoke());
            SetCaption(lessonsButton, "Lessons");
            var rect = (RectTransform)lessonsButton.transform;
            rect.sizeDelta = new Vector2(216, 44);
            rect.anchoredPosition = new Vector2(-112, -282);
            var exitRect = (RectTransform)exit.transform;
            exitRect.sizeDelta = new Vector2(216, 44);
            exitRect.anchoredPosition = new Vector2(112, -282);
            TMP_Text caption = exit.GetComponentInChildren<TMP_Text>(true);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 14;
            caption.fontSizeMax = 22;
        }
        if (lessonsButton != null) lessonsButton.gameObject.SetActive(action != null && current != null && IsBlockingModalVisible);
    }

    public event Action ContinueRequested;
    public event Action ResumeRequested;
    public event Action RetryRequested;
    public event Action RestartRequested;
    public event Action ExitRequested;
    public event Action PlayAgainRequested;
    public bool IsPaused => paused;
    public bool IsBlockingModalVisible => current != null &&
        (paused || current.ShowRecovery || SummaryVisible || Fatal);
    public RectTransform ContinueButtonRect => (RectTransform)continueButton.transform;
    private bool Fatal => current.Title == "Tutorial cannot continue.";
    private bool SummaryVisible => current.ShowSummary && presentationReady;

    private void Awake()
    {
        if (spotlight == null || coach == null || progress == null || title == null ||
            body == null || hint == null || feedback == null || continueButton == null ||
            resume == null || retry == null || restart == null || exit == null || playAgain == null)
            throw new InvalidOperationException("Tutorial overlay references are missing.");
        spotlight.ShadedClicked += () => ShowFeedback("Follow the highlighted step.");
        continueButton.onClick.AddListener(() => ContinueRequested?.Invoke());
        resume.onClick.AddListener(Resume);
        retry.onClick.AddListener(() => RetryRequested?.Invoke());
        restart.onClick.AddListener(() => RestartRequested?.Invoke());
        exit.onClick.AddListener(() => ExitRequested?.Invoke());
        playAgain.onClick.AddListener(() => PlayAgainRequested?.Invoke());
        SetCaption(continueButton, "Continue");
        SetCaption(resume, "Resume");
        SetCaption(retry, "Retry Step");
        SetCaption(restart, "Restart Tutorial");
        SetCaption(exit, "Exit to Main Menu");
        SetCaption(playAgain, "Play Again");
        foreach (TMP_Text text in new[] { title, body, hint, feedback }) text.richText = true;
        hint.gameObject.SetActive(false);
    }

    public void ConfigureClock(Func<float> value)
    {
        clock = value ?? throw new ArgumentNullException(nameof(value));
        NotifyValidAction();
    }

    public void Render(UATutorialViewState view, RectTransform focus, RectTransform secondaryFocus = null)
    {
        if (view == null) throw new ArgumentNullException(nameof(view));
        bool enteringRecovery = view.ShowRecovery && (current == null || !current.ShowRecovery);
        bool advanced = current == null || current.LessonNumber != view.LessonNumber ||
            current.Title != view.Title || current.TargetKind != view.TargetKind ||
            current.TargetInstanceId != view.TargetInstanceId || current.Body != view.Body ||
            current.ShowContinue != view.ShowContinue || current.InputBlocked != view.InputBlocked;
        current = view;
        target = focus;
        secondaryTarget = secondaryFocus;
        if (advanced) NotifyValidAction();
        if (Fatal || view.ShowSummary || enteringRecovery) paused = false;
        else if (view.ShowPause) paused = true;
        if (!string.IsNullOrEmpty(view.Feedback)) ShowFeedback(view.Feedback);
        Draw();
    }

    public void NotifyValidAction()
    {
        lastValidAction = clock();
        if (hint != null) hint.gameObject.SetActive(false);
        if (feedback != null) feedback.text = string.Empty;
    }

    public void ShowFeedback(string message) => feedback.text = ColorLineNames(message ?? string.Empty);

    public void SetTargetDragActive(bool active) => spotlight.SetRaycastBlocking(!active);

    public void SetPresentationReady(bool ready)
    {
        if (presentationReady == ready) return;
        presentationReady = ready;
        NotifyValidAction();
        if (current != null) Draw();
    }

    public void Tick()
    {
        if (current == null) return;
        hint.text = ColorLineNames(current.Hint);
        hint.gameObject.SetActive(!current.InputBlocked && !IsBlockingModalVisible &&
            presentationReady && clock() - lastValidAction >= 6f);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
        Tick();
        if (current != null) Layout();
    }

    public void HandleEscape()
    {
        if (current == null || Fatal || current.ShowSummary) return;
        if (paused) Resume();
        else { paused = true; NotifyValidAction(); Draw(); }
    }

    private void Resume()
    {
        paused = false;
        NotifyValidAction();
        Draw();
        ResumeRequested?.Invoke();
    }

    private void Draw()
    {
        if (IsBlockingModalVisible || current.TargetKind == UATutorialTargetKind.EffectCardPanel ||
            current.TargetKind == UATutorialTargetKind.EffectOptionPanel ||
            current.TargetKind == UATutorialTargetKind.BlockConfirmationPanel)
            transform.SetAsLastSibling();
        progress.text = current.CardAnatomyPart >= 0 ? $"Card basics {current.CardAnatomyPart + 1} / 5" :
            $"Tutorial {current.LessonNumber} / {current.LessonCount}";
        title.text = ColorLineNames(SummaryVisible ? (current.LessonCount == 8 ? "Tutorial Complete" : current.Title) : current.ShowSummary ?
            (current.LessonCount == 8 ? UATutorialDirector.CompletionPendingTitle : current.Title) : current.Title);
        body.text = ColorLineNames(paused ? "Tutorial paused." : !presentationReady && current.ShowSummary
            ? (current.LessonCount != 8 ? "Resolving the final action…" :
                "Resolving the final battle result… The 2000 BP attacker wins, and your 1000 BP blocker is sidelined.")
            : !presentationReady && (!current.InputBlocked || current.ShowContinue)
                ? "Resolving the current action…" : current.Body);
        continueButton.gameObject.SetActive(!IsBlockingModalVisible && current.ShowContinue && presentationReady);
        resume.gameObject.SetActive(paused);
        retry.gameObject.SetActive(!paused && current.ShowRecovery && !Fatal && !current.ShowSummary);
        restart.gameObject.SetActive(!current.ShowSummary && IsBlockingModalVisible);
        exit.gameObject.SetActive(IsBlockingModalVisible);
        SetCaption(exit, SummaryVisible ? "Return to Main Menu" : "Exit to Main Menu");
        playAgain.gameObject.SetActive(SummaryVisible);
        if (lessonsButton != null) lessonsButton.gameObject.SetActive(returnToLessons != null && IsBlockingModalVisible);
        if (anatomyCardImage != null)
        {
            bool visible = current.CardAnatomyPart >= 0 && !IsBlockingModalVisible;
            anatomyCardImage.gameObject.SetActive(visible);
            if (visible) BindTriggerArt(anatomyCardImage, UATutorialDeckOrder.Eva084, ref boundAnatomyCard);
        }
        DrawTriggerCards();
        Tick();
        Layout();
    }

    private void DrawTriggerCards()
    {
        if (triggerCards == null) return;
        bool visible = !paused && !string.IsNullOrEmpty(current.TriggerSourceDefinitionId);
        triggerCards.gameObject.SetActive(visible);
        body.rectTransform.anchoredPosition = visible ? new Vector2(0, 105) : Vector2.zero;
        body.rectTransform.sizeDelta = visible ? new Vector2(440, 150) : new Vector2(440, 370);
        hint.rectTransform.anchoredPosition = new Vector2(0, visible ? -205 : -185);
        feedback.rectTransform.anchoredPosition = new Vector2(0, visible ? -240 : -220);
        if (!visible) return;
        BindTriggerArt(triggerSourceImage, current.TriggerSourceDefinitionId, ref boundTriggerSource);
        bool result = !string.IsNullOrEmpty(current.DrawnDefinitionId);
        drawnCardImage.transform.parent.gameObject.SetActive(result && presentationReady);
        if (result) BindTriggerArt(drawnCardImage, current.DrawnDefinitionId, ref boundDrawnCard);
    }

    private void BindTriggerArt(Image image, string definitionId, ref string boundDefinition)
    {
        if (image == null || definitionId == boundDefinition) return;
        boundDefinition = definitionId;
        var resolver = definitionArtResolverProvider as IUACardDefinitionArtResolver;
        image.GetComponent<CardArtBinder>().Bind(image, resolver?.Resolve(definitionId));
    }

    private void Layout()
    {
        bool covered = IsBlockingModalVisible || !presentationReady ||
            current.InputBlocked && !current.ShowContinue;
        if (current.AllowFreeInteraction && !covered)
        {
            spotlight.RenderOpenBoard(coach);
            return;
        }
        Color? focusColor = current.TargetKind switch
        {
            UATutorialTargetKind.FrontAndEnergyLines or UATutorialTargetKind.FrontLine => FrontLineTint,
            UATutorialTargetKind.EnergyLine => EnergyLineTint,
            _ => null
        };
        spotlight.Render(covered ? null : target, coach, covered ? null : secondaryTarget,
            focusColor, current.TargetKind == UATutorialTargetKind.FrontAndEnergyLines ? EnergyLineTint : (Color?)null);
    }

    private static string ColorLineNames(string text) => Regex.Replace(text ?? string.Empty,
        @"\b(?:Energy Line|Front Line)\b", match =>
        {
            Color tint = match.Value.Equals("Energy Line", StringComparison.OrdinalIgnoreCase) ? EnergyLineTint : FrontLineTint;
            return $"<color=#{ColorUtility.ToHtmlStringRGB(tint)}>{match.Value}</color>";
        }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static void SetCaption(Button button, string caption)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) throw new InvalidOperationException("Tutorial button caption is missing.");
        label.text = caption;
    }
}
