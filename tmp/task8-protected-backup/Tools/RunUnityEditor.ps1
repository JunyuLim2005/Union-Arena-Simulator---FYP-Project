param([Parameter(Mandatory = $true)][string]$ExecuteMethod)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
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
& $editor -batchmode -nographics -projectPath $projectPath -executeMethod $ExecuteMethod -quit -logFile '-'
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
