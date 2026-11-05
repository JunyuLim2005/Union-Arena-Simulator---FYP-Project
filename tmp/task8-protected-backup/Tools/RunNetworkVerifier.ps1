param()
$ErrorActionPreference = 'Stop'

function ConvertTo-WindowsCommandLineArgument([string]$Value)
{
  $escapedValue = [regex]::Replace($Value, '(\\*)"', '$1$1\\"')
  $escapedValue = [regex]::Replace($escapedValue, '(\\+)$', '$1$1')
  return '"' + $escapedValue + '"'
}

$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$logDirectory = Join-Path $projectPath 'Logs'
$logPath = Join-Path $logDirectory 'NetworkVerifier.log'

$editor = Get-Process Unity -ErrorAction SilentlyContinue |
  Where-Object { $_.Path -like '*6000.3.9f1*' } |
  Select-Object -First 1 -ExpandProperty Path
if (-not $editor) {
  $roots = @("$env:ProgramFiles\Unity\Hub\Editor", 'C:\Unity\Hub\Editor', 'D:\Unity', 'D:\Unity\Hub\Editor')
  $editor = Get-ChildItem $roots -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like '*6000.3.9f1*' } |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $editor) { throw 'Unity 6000.3.9f1 Unity.exe was not found.' }

$null = New-Item -ItemType Directory -Path $logDirectory -Force
if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }

$arguments = @('-batchmode','-nographics','-projectPath',$projectPath,
  '-executeMethod','FYP.UA.Editor.UANetworkBuildVerifier.Verify',
  '-quit','-logFile',$logPath)
$commandLine = ($arguments | ForEach-Object {
  ConvertTo-WindowsCommandLineArgument $_ }) -join ' '

$process = Start-Process -FilePath $editor -ArgumentList $commandLine -Wait -PassThru -WindowStyle Hidden
if ($process.ExitCode -ne 0) { exit $process.ExitCode }

$content = Get-Content -Raw $logPath
if ($content -notmatch 'UA_NETWORK_BUILD_VERIFY_OK') {
  throw "Network build verifier did not pass. See $logPath"
}

Write-Output 'UA network build verifier passed.'
