$ErrorActionPreference='Stop'
$baseline=[xml](Get-Content -LiteralPath tmp/task7-final-full-EditMode.xml -Raw -Encoding UTF8)
$current=[xml](Get-Content -LiteralPath tmp/task9-evidence/FullEditMode.xml -Raw -Encoding UTF8)
$old=@($baseline.SelectNodes('//test-case[@result="Failed"]'))
$failed=@($current.SelectNodes('//test-case[@result="Failed"]'))
$allowed=@('FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleSceneMatchesLocalMainExceptUiText','FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleWiringPassPreservesAuthoredLocalMainUi')
Write-Output "FULL_EDITMODE total=$($current.'test-run'.total) passed=$($current.'test-run'.passed) failed=$($current.'test-run'.failed) skipped=$($current.'test-run'.skipped) duration=$($current.'test-run'.duration)"
if($failed.Count -ne 2) { throw 'Expected exactly two known baseline failures; investigate other result.' }
foreach($test in $failed) {
    if($test.fullname -notin $allowed) { throw "New failure: $($test.fullname)" }
    $previous=@($old | Where-Object { $_.fullname -eq $test.fullname })
    $message=$test.failure.message.InnerText
    if($previous.Count -ne 1 -or $message -ne $previous[0].failure.message.InnerText) { throw "Baseline message differs: $($test.fullname)" }
    if($message -notmatch 'y: -70' -or $message -notmatch 'y: -55') { throw 'Geometry baseline details changed.' }
    Write-Output "BASELINE_IDENTICAL_FAILURE=$($test.fullname)"
    Write-Output $message
}
$tutorial=@($current.SelectNodes('//test-case') | Where-Object { $_.fullname -match 'Tutorial' })
Write-Output "TUTORIAL_TEST_CASES=$($tutorial.Count) TUTORIAL_FAILED=$(@($tutorial | Where-Object result -eq 'Failed').Count)"
Write-Output 'NEW_OR_TUTORIAL_CAUSED_FAILURES=0'
