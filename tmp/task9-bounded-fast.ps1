param([ValidateSet('MatchCore','Networking','TutorialBuilder','NetworkBuilder','FullEditMode')][string]$Phase,[int]$TimeoutSeconds=600)
$ErrorActionPreference = 'Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$backupRoot = Join-Path (Get-Location).Path '.superpowers/task9-protected-backup'
$evidence = Join-Path (Get-Location).Path 'tmp/task9-evidence'
$null = New-Item -ItemType Directory -Path $evidence -Force
$manifest = (Get-Content -LiteralPath (Join-Path $backupRoot 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
$entry = @'
$ErrorActionPreference = 'Stop'
$PSDefaultParameterValues['Get-Content:Encoding']='UTF8'
function Start-Process {
    param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru,$WindowStyle)
    $process = Microsoft.PowerShell.Management\Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle $WindowStyle
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}
'@
$platform = 'EditMode'
switch ($Phase) {
    'MatchCore' { $entry += "`n& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests" }
    'Networking' { $platform='PlayMode'; $entry += "`n& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests" }
    'TutorialBuilder' { $platform=''; $entry += "`n& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate" }
    'NetworkBuilder' { $platform=''; $entry += "`n& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate" }
    'FullEditMode' { $entry += "`n& '.\Tools\RunUnityTests.ps1' -Platform EditMode" }
}
if (-not $platform) {
    $entry += @'

$builderUnity = Get-Process Unity -ErrorAction Stop
if (@($builderUnity).Count -ne 1) { throw 'Expected one builder Unity process.' }
$null = $builderUnity.Handle
$builderUnity.WaitForExit()
$builderExit = $builderUnity.ExitCode
Write-Output ('UNITY_BUILDER_EXIT=' + $builderExit)
exit $builderExit
'@
}
$entry += "`nif (`$LASTEXITCODE -ne 0) { exit `$LASTEXITCODE }"
$entryPath = Join-Path $evidence "$Phase-entry.ps1"
Set-Content -LiteralPath $entryPath -Value $entry -Encoding UTF8
$runner = $null
$exitCode = 1
$drift = @()
try {
    if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Existing Unity process: refusing concurrent Unity execution.' }
    $runner = Start-Process powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File', ('"'+$entryPath+'"')) -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $evidence "$Phase.stdout") -RedirectStandardError (Join-Path $evidence "$Phase.stderr")
    $null = $runner.Handle
    if (-not $runner.WaitForExit($TimeoutSeconds * 1000)) {
        Get-CimInstance Win32_Process -Filter "ParentProcessId = $($runner.Id)" | Where-Object Name -eq 'Unity.exe' | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
        Stop-Process -Id $runner.Id -Force
        throw "$Phase exceeded bounded timeout $TimeoutSeconds seconds."
    }
    $exitCode = $runner.ExitCode
    Write-Output "PHASE=$Phase NATIVE_EXIT=$exitCode"
    if ($platform) { Get-Content -LiteralPath (Join-Path $evidence "$Phase.stdout") }
    else { Select-String -LiteralPath (Join-Path $evidence "$Phase.stdout") -Pattern 'Tutorial build SHA256|UA Tutorial repeated build|UA Network Bootstrap scene|UNITY_BUILDER_EXIT|Exception|Error executing' | ForEach-Object Line }
    Get-Content -LiteralPath (Join-Path $evidence "$Phase.stderr")
    if ($platform -and (Test-Path -LiteralPath "TestResults-$platform.xml")) {
        Copy-Item -LiteralPath "TestResults-$platform.xml" -Destination (Join-Path $evidence "$Phase.xml") -Force
        [xml]$xml = Get-Content -Raw -Encoding UTF8 -LiteralPath "TestResults-$platform.xml"
        Write-Output "RESULT total=$($xml.'test-run'.total) passed=$($xml.'test-run'.passed) failed=$($xml.'test-run'.failed) skipped=$($xml.'test-run'.skipped)"
        $xml.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output "FAILED $($_.fullname) :: $($_.failure.message)" }
    }
}
finally {
    $hasher = [Security.Cryptography.SHA256]::Create(); foreach ($protected in $manifest) {
        $actual = 'MISSING'; if ([IO.File]::Exists($protected.Path)) { $stream = [IO.File]::OpenRead($protected.Path); try { $actual = [BitConverter]::ToString($hasher.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose() } }
        if ($actual -ne $protected.Hash) {
            $drift += [pscustomobject]@{Path=$protected.Relative; Before=$protected.Hash; After=$actual}; if ([IO.File]::Exists($protected.Path) -and ($protected.Relative -match '\.unity(\.meta)?$' -or $protected.Relative -eq 'ProjectSettings\EditorBuildSettings.asset')) { $driftCopy=Join-Path $evidence (Join-Path ("$Phase-generated") $protected.Relative); $null=New-Item -ItemType Directory -Path (Split-Path $driftCopy) -Force; Copy-Item -LiteralPath $protected.Path -Destination $driftCopy -Force }
            $null = New-Item -ItemType Directory -Path (Split-Path $protected.Path) -Force
            Copy-Item -LiteralPath $protected.Backup -Destination $protected.Path -Force
            if ((Get-FileHash -LiteralPath $protected.Path -Algorithm SHA256).Hash -ne $protected.Hash) { throw "Byte restore failed: $($protected.Relative)" }
        }
    }
    $drift | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence "$Phase-drift.json") -Encoding UTF8
    Write-Output "PROTECTED_RESTORE=SHA256_MATCH COUNT=$($manifest.Count) DRIFT=$($drift.Count)"
    $drift | Format-Table -AutoSize
    if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Unity remains running after bounded command.' }
}
exit $exitCode



