param([string]$Phase, [string]$Filter = 'UsableEventShowsGreenOutlineAndClearsWhenNoLongerAvailable')
$ErrorActionPreference = 'Stop'
$taskRoot = 'C:\Users\Inori\Unity\FYP'
$projectRoot = Join-Path $taskRoot 'tmp/event-outline-check/UnityProject'
$resultPath = Join-Path $taskRoot "tmp/event-outline-check/$Phase.xml"
$logPath = Join-Path $taskRoot "tmp/event-outline-check/$Phase.log"
$unityArgs = @('-batchmode', '-nographics', '-projectPath', ('"' + $projectRoot + '"'), '-runTests', '-testPlatform', 'PlayMode', '-assemblyNames', 'FYP.UA.Networking.Tests', '-testResults', ('"' + $resultPath + '"'), '-logFile', ('"' + $logPath + '"'))
if ($Filter) { $unityArgs += @('-testFilter', $Filter) }
$unityRun = Start-Process -FilePath 'D:/Unity/6000.3.9f1/Editor/Unity.exe' -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
$null = $unityRun.Handle
Write-Output "Unity test PID=$($unityRun.Id)"
$deadline = [DateTime]::UtcNow.AddMinutes(8)
while (-not $unityRun.WaitForExit(1000)) {
    if ([DateTime]::UtcNow -gt $deadline) {
        Stop-Process -Id $unityRun.Id -Force
        throw 'Isolated Unity tests exceeded eight minutes.'
    }
}
Write-Output "Unity exit=$($unityRun.ExitCode)"
if (-not (Test-Path -LiteralPath $resultPath)) {
    Get-Content -LiteralPath $logPath -Tail 25
    exit 1
}
[xml]$report = Get-Content -Raw -Encoding UTF8 -LiteralPath $resultPath
$report.'test-run' | Select-Object total,passed,failed,result
Select-Xml -Xml $report -XPath '//test-case[@result="Failed"]' | ForEach-Object {
    $failureText = $_.Node.failure.message.InnerText
    $_.Node.fullname + ': ' + $failureText.Substring(0, [Math]::Min(500, $failureText.Length))
}
if ($report.'test-run'.result -ne 'Passed') { exit 1 }
