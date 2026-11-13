# UA_EFFECT_093_03 — Handle Limited Search Pool

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_093_03 | Handle Limited Search Pool | When fewer than five cards remain, the available cards form the search pool without duplication or loss. | 9 mapped instances passed; 0 failed. | Pass |

## Original report expected result

When fewer than five cards remain, the available cards form the search pool without duplication or loss.

## Required checks

- Deck sizes0 through4, optional take/no-take branches
- Available pool candidate validation
- Exact bottom order and card conservation without duplicates

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(0,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003885 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(1,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003378 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(1,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.008506 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(2,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006693 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(2,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006482 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(3,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006610 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(3,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004775 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(4,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.007909 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(4,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.007080 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
