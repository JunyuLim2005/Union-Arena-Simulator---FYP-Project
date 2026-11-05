### Task 6: Spotlight, Coach Card, Hint, Pause, Recovery, and Summary

**Files:**
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialSpotlight.cs`
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialTargetResolver.cs`
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/UATutorialBootstrapRuntimeOwner.cs`
- Create: `Assets/Tests/PlayMode/UATutorialOverlayUITests.cs`

**Interfaces:**
- Produces: `UABattlePresenter.TryGetCardRect(string presentationKey, out RectTransform)`.
- Produces: `UATutorialTargetResolver.Resolve(UATutorialViewState, UABattlePresenter)`.
- Produces: `UATutorialOverlayUI.Render(UATutorialViewState, RectTransform target)`.
- Produces: events `ContinueRequested`, `ResumeRequested`, `RetryRequested`, `RestartRequested`, `ExitRequested`, `PlayAgainRequested`.

- [ ] **Step 1: Write failing UI behavior tests**

Test exact requirements:

```csharp
[UnityTest]
public IEnumerator HintAppearsAfterSixSecondsWithoutValidAction()
{
    overlay.ConfigureClock(() => now);
    overlay.Render(new UATutorialViewState(
        lessonNumber: 3,
        lessonCount: 8,
        title: "AP and Energy",
        body: "Play this card to your Energy Line.",
        hint: "Need a hint? Look for the highlighted card.",
        targetKind: UATutorialTargetKind.HandCard,
        targetInstanceId: "p0-c0",
        inputBlocked: false,
        showContinue: false,
        showRecovery: false,
        showPause: false,
        showSummary: false), target);
    now = 5.9f;
    overlay.Tick();
    Assert.That(hint.gameObject.activeSelf, Is.False);
    now = 6.0f;
    overlay.Tick();
    Assert.That(hint.text,
        Is.EqualTo("Need a hint? Look for the highlighted card."));
    yield return null;
}
```

Also test:

- four blockers surround but do not overlap the target rect;
- click on any shaded blocker emits `Follow the highlighted step.` and no battle command;
- `NotifyValidAction` resets the six-second timer;
- system view blocks all battle input and shows `Opponent is taking a turn…`;
- Escape opens exactly Resume／Restart／Exit;
- recovery and fatal system error show the approved buttons;
- Summary shows `Tutorial Complete`, `Play Again`, `Return to Main Menu`;
- 1920×1080、1600×900 and 1280×720 keep coach card inside safe bounds.

- [ ] **Step 2: Run Networking PlayMode tests and verify RED**

Use the Task 4 PlayMode command.

Expected: missing overlay and spotlight types.

- [ ] **Step 3: Expose a read-only card Rect lookup**

Add to `UABattlePresenter` only:

```csharp
public bool TryGetCardRect(string presentationKey, out RectTransform rect)
{
    rect = null;
    if (string.IsNullOrWhiteSpace(presentationKey) ||
        !visuals.TryGetValue(presentationKey, out GameObject visual) ||
        visual == null)
        return false;
    rect = visual.transform as RectTransform;
    return rect != null;
}
```

This method must not expose hidden identity or alter visual ownership.

- [ ] **Step 4: Implement the four-panel spotlight**

Convert the target world corners into the overlay root's local space. Position Left, Right, Top and Bottom blocker Images around the hole, expand the focus border by 8 px, and clamp the coach card to a 24 px safe margin. When target is null, stretch one blocker over the full screen and hide the border.

- [ ] **Step 5: Implement target resolution without scene searches per frame**

`UATutorialTargetResolver` receives serialized references for Continue, phase bar, Energy Line, Front Line, Next phase, opponent Life and Pass Block. For `HandCard`／`LocalFrontCard`, build `"instance:" + view.TargetInstanceId` and call `presenter.TryGetCardRect`. Return null only for `None` or while a just-rebuilt card visual is unavailable; Host retries rendering on the next accepted Snapshot or frame.

- [ ] **Step 6: Implement Overlay state rendering and runtime binding**

`Render` must set exact English title/body/hint from `UATutorialViewState`, set `Tutorial {LessonNumber} / 8`, show only controls valid for the state, and call `NotifyValidAction` whenever the Director advances. `Tick` uses an injected clock in tests and `Time.unscaledTime` in production. Escape is ignored while fatal/summary is visible; otherwise it toggles Pause.

Extend `UATutorialBootstrapRuntimeOwner.HandleSceneLoaded` to require one Overlay and one Target Resolver, render every Host `ViewChanged`, route Continue／Retry／Restart／Exit／Play Again back to Director or owner, and use `host.Tick(presenter.AllowsInteraction && !overlay.IsBlockingModalVisible)` from `Update`.

The view callback must resolve and render in one place:

```csharp
host.ViewChanged += view => overlay.Render(
    view, targetResolver.Resolve(view, presenter));
host.FeedbackRequested += overlay.ShowFeedback;
```

- [ ] **Step 7: Run UI tests and verify GREEN**

Use the Task 4 PlayMode command.

Expected: all new UI tests and existing presenter tests pass.

- [ ] **Step 8: Commit Task 6**

```powershell
git add -- 'Assets/Script/Network/Presentation/Tutorial/UATutorialSpotlight.cs' 'Assets/Script/Network/Presentation/Tutorial/UATutorialTargetResolver.cs' 'Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs' 'Assets/Tests/PlayMode/UATutorialOverlayUITests.cs'
git commit -m "feat: add tutorial spotlight and coach overlay"
```

---

