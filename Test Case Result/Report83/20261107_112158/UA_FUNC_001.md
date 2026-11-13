# UA_FUNC_001 — Search Cards by Name

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_001 | Search Cards by Name | Entering a supported card name displays matching cards. An unmatched search produces an empty result without an application error. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Entering a supported card name displays matching cards. An unmatched search produces an empty result without an application error.

## Required checks

- Editor: production IsCardMatchFilters matches supported names, case-insensitive names, and an unmatched name.
- PlayMode: production ApplyFilters and UACardUI.SetupCard instantiate the actual matching card identities; case/whitespace normalization and unmatched search clear the displayed list after deferred destruction.

## Test conditions and scope

- Deterministic three-card catalog fixture; does not validate remote artwork or every catalog name.

## Actual execution evidence

- `FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty("pilot",System.Int32[])`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004721 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty("PILOT ALPHA",System.Int32[])`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002202 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty("absent-name-927493",System.Int32[])`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002119 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.NameSearchActuallyRebuildsTheDisplayedCardListIncludingEmptyResults`: **Passed**, PlayMode, run `20261107T031335561Z-PlayMode`, 0.015712 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T031335561Z-PlayMode\results.xml`
