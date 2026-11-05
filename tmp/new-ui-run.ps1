param(
    [string]$RunName = 'style-tests',
    [string]$TestFilter = 'FYP.UA.EditorTests.UAApplicationStyleBuilderTests',
    [string]$Platform = 'EditMode',
    [string]$ExecuteMethod = '',
    [switch]$Graphics,
    [switch]$AllTests,
    [int]$TimeoutSeconds = 600
)
$ErrorActionPreference = 'Stop'
if ($AllTests) { $TestFilter = '' }
$projectRoot = 'C:\Users\Inori\Unity\FYP'
$editorPath = 'D:\Unity\6000.3.9f1\Editor\Unity.exe'
$evidence = Join-Path $projectRoot 'tmp\new-ui'
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
if (Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*6000.3.9f1\Editor\Unity.exe' }) { throw 'Unity editor is already running. Refusing a concurrent editor launch.' }
$arguments = @('-batchmode','-projectPath',('"' + $projectRoot + '"'),'-logFile',('"' + (Join-Path $evidence ($RunName + '.log')) + '"'))
if (-not $Graphics) { $arguments += '-nographics' }
if ($ExecuteMethod) { $arguments += @('-executeMethod',$ExecuteMethod,'-quit') }
else { $arguments += @('-runTests','-testPlatform',$Platform,'-testResults',('"' + (Join-Path $evidence ($RunName + '.xml')) + '"')); if ($TestFilter) { $arguments += @('-testFilter',$TestFilter) } }
$process = Start-Process -FilePath $editorPath -ArgumentList $arguments -PassThru -WindowStyle Hidden
$null = $process.Handle
Write-Output "UNITY_PID=$($process.Id)"
if (-not $process.WaitForExit($TimeoutSeconds * 1000)) { Stop-Process -Id $process.Id -Force; throw "Unity exceeded $TimeoutSeconds seconds." }
Write-Output "UNITY_EXIT=$($process.ExitCode)"
$resultPath = Join-Path $evidence ($RunName + '.xml')
if (-not $ExecuteMethod -and (Test-Path -LiteralPath $resultPath)) {
    [xml]$results = Get-Content -LiteralPath $resultPath -Raw -Encoding UTF8
    Write-Output "TOTAL=$($results.'test-run'.total) PASSED=$($results.'test-run'.passed) FAILED=$($results.'test-run'.failed)"
    $results.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output "FAILED $($_.fullname) :: $($_.failure.message.InnerText)" }
}
Get-Content -LiteralPath (Join-Path $evidence ($RunName + '.log')) -Tail 12 | Where-Object { $_ -notlike '##utp:*' }
exit $process.ExitCode
