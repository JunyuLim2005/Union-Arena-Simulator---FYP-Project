# UA_NFR_003 — Indicate Legal Selections and Rejections

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NFR_003 | Indicate Legal Selections and Rejections | Valid targets display the appropriate selection feedback. Invalid targets do not appear valid, and rejected actions produce understandable feedback. | 1 mapped instances passed; 1 failed. Selection tests use authoritative availability snapshots to isolate presentation, rather than re-testing domain legality. The rejection-feedback check can expose an existing implementation gap: its outcome must be read from the execution results, not assumed to pass. Observed:   A rejected action needs a visible explanation of insufficient AP. LastRejectionReason and Console output alone do not satisfy the report.<br>  Expected: True<br>  But was:  False | Fail |

## Original report expected result

Valid targets display the appropriate selection feedback. Invalid targets do not appear valid, and rejected actions produce understandable feedback.

## Required checks

- Production battle scene presents an enabled actionable outline for a permitted local hand card, none for a non-permitted hand card, and clears legality feedback at phase end.
- Production gameplay rejection entry point for InsufficientActionPoints must result in active readable on-screen text explaining insufficient AP; a stored enum or Console message does not satisfy the assertion.

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.LegalLocalSelectionsAreOutlinedAndInvalidSelectionsAreNot`: **Passed**, PlayMode, run `20261106T172712458Z-PlayMode`, 1.426196 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

```text
[UAEffectRuleDatabase] Loaded rules for 7 cards.
Failed to load card art 'images/UA44BT_EVA-1-003U': The active catalog has no sprite address 'images/UA44BT_EVA-1-003U'.
Failed to load card art 'images/UA44BT_EVA-1-003U': The active catalog has no sprite address 'images/UA44BT_EVA-1-003U'.
[UACombatAnimation] Revision 101: step None -> None, cues=
[UACombatAnimation] Revision 101: prepared cues=0.

```
- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.RejectedGameplayActionHasUnderstandableVisibleFeedback`: **Failed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.737342 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`

```text
  A rejected action needs a visible explanation of insufficient AP. LastRejectionReason and Console output alone do not satisfy the report.
  Expected: True
  But was:  False

```

```text
[UAEffectRuleDatabase] Loaded rules for 7 cards.

```
