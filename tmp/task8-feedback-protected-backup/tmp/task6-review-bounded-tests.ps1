param([string]$Platform='PlayMode',[string]$AssemblyNames='FYP.UA.Networking.Tests',[string]$Phase='green',[string]$TestFilter='',[int]$TimeoutSeconds=300)
$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$entry = @'
$PSDefaultParameterValues['Get-Content:Encoding']='UTF8'
function Start-Process {
    param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru,$WindowStyle)
    $process = Microsoft.PowerShell.Management\Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle $WindowStyle
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}
'@
$runnerPath = '.\Tools\RunUnityTests.ps1'
if ($TestFilter) {
    $focused = Get-Content -Raw -Encoding UTF8 $runnerPath
    $focused = $focused.Replace("param([ValidateSet('EditMode','PlayMode')][string]`$Platform = 'EditMode', [string]`$AssemblyNames = '')", "param([ValidateSet('EditMode','PlayMode')][string]`$Platform = 'EditMode', [string]`$AssemblyNames = '', [string]`$TestFilter = '')")
    $focused = $focused.Replace("(Join-Path `$PSScriptRoot '..')", "'C:\Users\Inori\Unity\FYP'")
    $focused = $focused.Replace("`$commandLine =", "if (`$TestFilter) { `$arguments += @('-testFilter', `$TestFilter) }; `$commandLine =")
    Set-Content tmp/task6-review-focused-runner.ps1 -Value $focused -Encoding UTF8
    $runnerPath = '.\tmp\task6-review-focused-runner.ps1'
}
$entry += "`r`n& '$runnerPath' -Platform '$Platform' -AssemblyNames '$AssemblyNames'"
if ($TestFilter) { $entry += " -TestFilter '$TestFilter'" }
Set-Content tmp/task6-review-run-entry.ps1 -Value $entry -Encoding UTF8
$exitCode = 1
try {
    $runner = Start-Process powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File','.\tmp\task6-review-run-entry.ps1') -PassThru -WindowStyle Hidden -RedirectStandardOutput "tmp/task6-review-$Phase-$Platform.stdout" -RedirectStandardError "tmp/task6-review-$Phase-$Platform.stderr"
    $null = $runner.Handle
    if (-not $runner.WaitForExit($TimeoutSeconds * 1000)) {
        Get-CimInstance Win32_Process -Filter "ParentProcessId = $($runner.Id)" | Where-Object Name -eq 'Unity.exe' | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
        Stop-Process -Id $runner.Id -Force
        throw "Task 6 $Platform runner exceeded $TimeoutSeconds seconds."
    }
    $exitCode = 1
    Get-Content "tmp/task6-review-$Phase-$Platform.stdout"
    Get-Content "tmp/task6-review-$Phase-$Platform.stderr"
    Write-Output "NATIVE_ENTRY_EXIT_CODE=$($runner.ExitCode)"
    if (Test-Path "TestResults-$Platform.xml") {
        Copy-Item "TestResults-$Platform.xml" "tmp/task6-review-$Phase-$Platform.xml" -Force
        [xml]$results = Get-Content -Raw -Encoding UTF8 "TestResults-$Platform.xml"
        Write-Output "RESULT: total=$($results.'test-run'.total), passed=$($results.'test-run'.passed), failed=$($results.'test-run'.failed)"
        if ([int]$results.'test-run'.failed -eq 0 -and [int]$results.'test-run'.total -gt 0) { $exitCode = 0 }
    }
    Write-Output "VERIFIED_EXIT_CODE=$exitCode"
}
finally {
    foreach ($entry in (Get-Content -Raw -Encoding UTF8 tmp/task6-review-protected-backup/manifest.json | ConvertFrom-Json)) {
        if (-not (Test-Path -LiteralPath $entry.Path) -or (Get-FileHash -LiteralPath $entry.Path -Algorithm SHA256).Hash -ne $entry.Hash) {
            Copy-Item -LiteralPath $entry.Backup -Destination $entry.Path -Force
        }
        if ((Get-FileHash -LiteralPath $entry.Path -Algorithm SHA256).Hash -ne $entry.Hash) { throw "Protected restore failed: $($entry.Path)" }
    }
    Write-Output 'PROTECTED_RESTORE=SHA256_MATCH'
}
exit $exitCode

