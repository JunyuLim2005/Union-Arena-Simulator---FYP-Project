using System;
using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class UATutorialOverlayUI : MonoBehaviour
{
    [SerializeField] private UATutorialSpotlight spotlight;
    [SerializeField] private RectTransform coach;
    [SerializeField] private TMP_Text progress, title, body, hint, feedback;
    [SerializeField] private Button continueButton, resume, retry, restart, exit, playAgain;
    private UATutorialViewState current;
    private RectTransform target;
    private Func<float> clock = () => Time.unscaledTime;
    private float lastValidAction;
    private bool paused;
    private bool presentationReady = true;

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
        hint.gameObject.SetActive(false);
    }

    public void ConfigureClock(Func<float> value)
    {
        clock = value ?? throw new ArgumentNullException(nameof(value));
        NotifyValidAction();
    }

    public void Render(UATutorialViewState view, RectTransform focus)
    {
        if (view == null) throw new ArgumentNullException(nameof(view));
        bool enteringRecovery = view.ShowRecovery && (current == null || !current.ShowRecovery);
        bool advanced = current == null || current.LessonNumber != view.LessonNumber ||
            current.Title != view.Title || current.TargetKind != view.TargetKind ||
            current.TargetInstanceId != view.TargetInstanceId || current.Body != view.Body ||
            current.ShowContinue != view.ShowContinue || current.InputBlocked != view.InputBlocked;
        current = view;
        target = focus;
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

    public void ShowFeedback(string message) => feedback.text = message ?? string.Empty;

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
        hint.text = current.Hint;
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
        progress.text = $"Tutorial {current.LessonNumber} / 8";
        title.text = SummaryVisible ? "Tutorial Complete" : current.ShowSummary ?
            UATutorialDirector.CompletionPendingTitle : current.Title;
        bool system = (current.InputBlocked || !presentationReady) &&
            !current.ShowContinue && !IsBlockingModalVisible;
        body.text = paused ? "Tutorial paused." : system ? "Opponent is taking a turn…" : current.Body;
        continueButton.gameObject.SetActive(!IsBlockingModalVisible && current.ShowContinue);
        resume.gameObject.SetActive(paused);
        retry.gameObject.SetActive(!paused && current.ShowRecovery && !Fatal && !current.ShowSummary);
        restart.gameObject.SetActive(!current.ShowSummary && IsBlockingModalVisible);
        exit.gameObject.SetActive(IsBlockingModalVisible);
        SetCaption(exit, SummaryVisible ? "Return to Main Menu" : "Exit to Main Menu");
        playAgain.gameObject.SetActive(SummaryVisible);
        Tick();
        Layout();
    }

    private void Layout() => spotlight.Render(IsBlockingModalVisible || !presentationReady ||
        (current.InputBlocked && !current.ShowContinue) ? null : target, coach);

    private static void SetCaption(Button button, string caption)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) throw new InvalidOperationException("Tutorial button caption is missing.");
        label.text = caption;
    }
}
