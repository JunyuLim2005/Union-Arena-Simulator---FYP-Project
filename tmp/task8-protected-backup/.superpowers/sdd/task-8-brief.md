### Task 8: Full Tutorial PlayMode Acceptance and Recovery Paths

**Files:**
- Create: `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`
- Modify only when an acceptance assertion identifies a defect: the single Task 1–7 runtime file that owns the failed behavior.

**Interfaces:**
- Consumes all prior task interfaces.
- Produces one automated acceptance path from Bootstrap to Summary plus restart/exit coverage.

- [ ] **Step 1: Write the full failing PlayMode flow**

Load `UA Tutorial Bootstrap`, wait for Battle, then drive the same UI actions a player uses. Assert after every action:

1. correct English coach text and `Tutorial n / 8`;
2. only the intended target remains interactable;
3. Snapshot revision increases only after a legal command;
4. system turn locks input and eventually returns control;
5. player normal draw is 085, Trigger draw is 074;
6. Draw Trigger Life is 084;
7. the BP 1000 blocker enters Outside after blocking BP 2000;
8. Summary appears without a Match Result popup;
9. Restart returns to the same starting hand/Life/draw order;
10. Exit loads `UA Main Menu` and destroys the persistent Tutorial owner.

- [ ] **Step 2: Add explicit wrong-input and fatal-system cases**

Before every legal player action, send one different command through the configured adapter. Assert revision unchanged and feedback equals `Follow the highlighted step.`. Inject three processor rejections to verify Recovery, then inject an opponent rejection to verify `Tutorial cannot continue.` exposes only Restart and Exit.

- [ ] **Step 3: Run Networking PlayMode tests and verify the new tests fail for a real missing behavior**

Use the Task 4 command.

Expected: the test should pass using the contracts delivered by Tasks 1–7. Any failure blocks this task and must identify a specific wiring, state or timing defect; do not weaken assertions to make it green.

- [ ] **Step 4: Fix only the responsible boundary and rerun**

Allowed minimal corrections are limited to the owning boundary: wait for `presenter.AllowsInteraction` before opponent command, refresh target rect after card visual rebuild, or publish Director view after recovery Snapshot. Do not add sleeps, direct MatchState writes or test-only production branches.

- [ ] **Step 5: Run PlayMode acceptance to GREEN**

Use the Task 4 command.

Expected: complete Tutorial acceptance, restart, exit and recovery tests pass.

- [ ] **Step 6: Commit Task 8**

```powershell
git add -- 'Assets/Tests/PlayMode/UATutorialFullFlowTests.cs'
git add -- 'Assets/Script/Network/Domain/Tutorial' 'Assets/Script/Network/Presentation/Tutorial' 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs'
git commit -m "test: cover complete EVA tutorial flow"
```

Before committing, run `git diff --cached --name-only` and unstage any unchanged or unrelated path; the second `git add` is only for a production correction actually made in Step 4.

---

