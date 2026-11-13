# UA_FUNC_001 — Search Cards by Name

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_001 | Search Cards by Name | Entering a supported card name displays matching cards. An unmatched search produces an empty result without an application error. | 4 mapped instances passed; 0 failed. FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty: expected 1 instances, observed 3 Deterministic three-card catalog fixture; does not validate remote artwork or every catalog name. | Blocked |

## Original report expected result

Entering a supported card name displays matching cards. An unmatched search produces an empty result without an application error.

## Required checks

- Editor: production IsCardMatchFilters matches supported names, case-insensitive names, and an unmatched name.
- PlayMode: production ApplyFilters and UACardUI.SetupCard instantiate the actual matching card identities; case/whitespace normalization and unmatched search clear the displayed list after deferred destruction.

## Actual execution evidence

- `FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty("pilot",System.Int32[])`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003623 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty("PILOT ALPHA",System.Int32[])`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.001691 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.EditorTests.ReportApplicationCasesTests.NameSearchMatchesSupportedNamesAndUnmatchedSearchIsEmpty("absent-name-927493",System.Int32[])`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003426 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.NameSearchActuallyRebuildsTheDisplayedCardListIncludingEmptyResults`: **Passed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.021090 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`
