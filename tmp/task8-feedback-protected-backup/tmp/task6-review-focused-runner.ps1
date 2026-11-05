param([ValidateSet('EditMode','PlayMode')][string]$Platform = 'EditMode', [string]$AssemblyNames = '', [string]$TestFilter = '')
$ErrorActionPreference = 'Stop'

function ConvertTo-WindowsCommandLineArgument([string]$Value)
{
  $escapedValue = [regex]::Replace($Value, '(\\*)"', '$1$1\\"')
  $escapedValue = [regex]::Replace($escapedValue, '(\\+)$', '$1$1')
  return '"' + $escapedValue + '"'
}

$projectPath = (Resolve-Path 'C:\Users\Inori\Unity\FYP').Path
$resultPath = Join-Path $projectPath "TestResults-$Platform.xml"
$logDirectory = Join-Path $projectPath 'Logs'
$logPath = Join-Path $logDirectory "UnityTests-$Platform-$([DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')).log"
$editor = Get-Process Unity -ErrorAction SilentlyContinue |
  Where-Object { $_.Path -like '*6000.3.9f1*' } |
  Select-Object -First 1 -ExpandProperty Path
if (-not $editor) {
  $roots = @("$env:ProgramFiles\Unity\Hub\Editor", 'C:\Unity\Hub\Editor', 'D:\Unity', 'D:\Unity\Hub\Editor')
  $editor = Get-ChildItem $roots -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like '*6000.3.9f1*' } |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $editor) { throw 'Unity 6000.3.9f1 Unity.exe was not found. Open this project in that Editor once and rerun.' }
$null = New-Item -ItemType Directory -Path $logDirectory -Force
if (Test-Path -LiteralPath $resultPath) { Remove-Item -LiteralPath $resultPath -Force }
$arguments = @('-batchmode','-nographics','-projectPath',$projectPath,'-runTests','-testPlatform',$Platform,'-testResults',$resultPath,'-logFile',$logPath)
if ($AssemblyNames) { $arguments += @('-assemblyNames', $AssemblyNames) }
if ($TestFilter) { $arguments += @('-testFilter', $TestFilter) }; $commandLine = ($arguments | ForEach-Object { ConvertTo-WindowsCommandLineArgument $_ }) -join ' '
$process = Start-Process -FilePath $editor -ArgumentList $commandLine -Wait -PassThru -WindowStyle Hidden
if ($process.ExitCode -ne 0) { exit $process.ExitCode }
if (-not (Test-Path -LiteralPath $resultPath)) { throw "Unity did not produce test results. See $logPath" }
[xml]$results = Get-Content -Raw $resultPath
if ([int]$results.'test-run'.failed -ne 0) { throw "Unity tests failed: $($results.'test-run'.failed)" }
Write-Output "Unity $Platform tests passed: $($results.'test-run'.passed)"

