param([ValidateSet('EditMode','PlayMode')][string]$Platform = 'EditMode', [string]$AssemblyNames = '')
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$resultPath = Join-Path $projectPath "TestResults-$Platform.xml"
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
$arguments = @('-batchmode','-nographics','-projectPath',$projectPath,'-runTests','-testPlatform',$Platform,'-testResults',$resultPath,'-quit')
if ($AssemblyNames) { $arguments += @('-assemblyNames', $AssemblyNames) }
& $editor @arguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
[xml]$results = Get-Content -Raw $resultPath
if ([int]$results.'test-run'.failed -ne 0) { throw "Unity tests failed: $($results.'test-run'.failed)" }
Write-Output "Unity $Platform tests passed: $($results.'test-run'.passed)"
