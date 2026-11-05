param([string]$Platform, [string]$AssemblyNames = '', [string]$Phase = 'red', [string]$TestFilter = '', [int]$TimeoutSeconds = 900)
$ErrorActionPreference = 'Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', '.\Tools\RunUnityTests.ps1', '-Platform', $Platform)
if ($AssemblyNames) { $arguments += @('-AssemblyNames', $AssemblyNames) }
if ($TestFilter) {
    $focusedRunner = Get-Content -Raw '.\Tools\RunUnityTests.ps1'
    $focusedRunner = $focusedRunner.Replace("param([ValidateSet('EditMode','PlayMode')][string]`$Platform = 'EditMode', [string]`$AssemblyNames = '')", "param([ValidateSet('EditMode','PlayMode')][string]`$Platform = 'EditMode', [string]`$AssemblyNames = '', [string]`$TestFilter = '')")
    $focusedRunner = $focusedRunner.Replace("(Join-Path `$PSScriptRoot '..')", "'C:\Users\Inori\Unity\FYP'")
    $focusedRunner = $focusedRunner.Replace("`$commandLine =", "if (`$TestFilter) { `$arguments += @('-testFilter', `$TestFilter) }; `$commandLine =")
    Set-Content -LiteralPath 'tmp/task5-focused-runner.ps1' -Value $focusedRunner -Encoding UTF8
    $arguments[4] = '.\tmp\task5-focused-runner.ps1'
    $arguments += @('-TestFilter', $TestFilter)
}
$runner = $null
try {
    $runner = Start-Process -FilePath powershell.exe -ArgumentList $arguments -PassThru -WindowStyle Hidden -RedirectStandardOutput "tmp/task5-$Phase-$Platform.stdout" -RedirectStandardError "tmp/task5-$Phase-$Platform.stderr"
    $null = $runner.Handle
    if (-not $runner.WaitForExit($TimeoutSeconds * 1000)) {
        Get-CimInstance Win32_Process -Filter "ParentProcessId = $($runner.Id)" | Where-Object { $_.Name -eq 'Unity.exe' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
        Stop-Process -Id $runner.Id -Force -ErrorAction SilentlyContinue
        throw "Task 5 $Platform runner exceeded $TimeoutSeconds seconds."
    }
    Get-Content "tmp/task5-$Phase-$Platform.stdout"
    Get-Content "tmp/task5-$Phase-$Platform.stderr"
    $runner.Refresh()
    $exitCode = $runner.ExitCode
    Write-Output "RUNNER_EXIT_CODE=$exitCode"
    if (Test-Path "TestResults-$Platform.xml") { Copy-Item "TestResults-$Platform.xml" "tmp/task5-$Phase-$Platform.xml" -Force }
    if ($null -eq $exitCode) { throw 'Native runner exit code was unavailable.' }
    exit $exitCode
}
finally {
    foreach ($manifestPath in @('tmp/task5-salvage-scenes/manifest.json', 'tmp/task5-protected-backup/manifest.json')) {
        foreach ($entry in (Get-Content -Raw $manifestPath | ConvertFrom-Json)) {
            Copy-Item -LiteralPath $entry.Backup -Destination $entry.Path -Force
            if ((Get-FileHash -LiteralPath $entry.Path -Algorithm SHA256).Hash -ne $entry.Hash) { throw "Protected restore failed: $($entry.Path)" }
        }
    }
}
