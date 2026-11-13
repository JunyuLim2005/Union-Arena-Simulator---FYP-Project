param([string]$Phase, [string]$Platform = 'PlayMode', [string]$Filter = 'Eva094AttachmentStaysFaceDownDespiteKnownIdentity', [string]$Assembly = 'FYP.UA.Networking.Tests')
$ErrorActionPreference = 'Stop'
$taskRoot = 'C:\Users\Inori\Unity\FYP'
$resultPath = Join-Path $taskRoot "tmp/face-down-attachment-check/$Phase.xml"
$logPath = Join-Path $taskRoot "tmp/face-down-attachment-check/$Phase.log"
$unityArgs = @('-batchmode', '-nographics', '-projectPath', ('"' + $taskRoot + '"'), '-runTests', '-testPlatform', $Platform, '-assemblyNames', $Assembly, '-testResults', ('"' + $resultPath + '"'), '-logFile', ('"' + $logPath + '"'))
if ($Filter) { $unityArgs += @('-testFilter', $Filter) }
$unityRun = Start-Process -FilePath 'D:/Unity/6000.3.9f1/Editor/Unity.exe' -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
$null = $unityRun.Handle
Write-Output "Unity test PID=$($unityRun.Id)"
$deadline = [DateTime]::UtcNow.AddMinutes(5)
while (-not $unityRun.WaitForExit(1000)) {
    if ([DateTime]::UtcNow -gt $deadline) {
        Stop-Process -Id $unityRun.Id -Force
        throw 'Unity tests exceeded five minutes.'
    }
}
Write-Output "Unity exit=$($unityRun.ExitCode)"
if (-not (Test-Path -LiteralPath $resultPath)) {
    Get-Content -LiteralPath $logPath -Tail 35
    exit 1
}
[xml]$testReport = Get-Content -Raw -Encoding UTF8 -LiteralPath $resultPath
$testReport.'test-run' | Select-Object total,passed,failed,result
Select-Xml -Xml $testReport -XPath '//test-case[@result="Failed"]' | ForEach-Object {
    $_.Node.fullname
    $_.Node.failure.message
}
if ($testReport.'test-run'.result -ne 'Passed') { exit 1 }
