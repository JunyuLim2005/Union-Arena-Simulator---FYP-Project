param(
    [string]$Python = 'C:\Program Files\WindowsApps\OpenAI.CodexPrimaryRuntime.v26-1104-1290-0_26.1104.1290.0_x64__3k8sg7r9htsxt\dependencies\python\python.exe'
)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$manifestPath = Join-Path $projectPath 'docs\testing\report-83-manifest.json'
$manifest = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json
$shellExecutable = (Get-Process -Id $PID).Path
$runPaths = @()
foreach ($platform in @('EditMode','PlayMode','StandaloneWindows64')) {
    $methods = @($manifest.cases.required | Where-Object platform -eq $platform | Select-Object -ExpandProperty method -Unique)
    $testFilter = $methods -join ';'
    $childArguments = @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'RunReportTests.ps1'),
        '-Platform',$platform,'-Filter',$testFilter)
    if ($platform -eq 'EditMode') { $childArguments += '-NoGraphics' }
    $output = & $shellExecutable @childArguments 2>&1
    $output | ForEach-Object { Write-Output $_ }
    $line = $output | ForEach-Object { $_.ToString() } | Where-Object { $_ -like 'REPORT_RUN_PATH=*' } | Select-Object -Last 1
    if (-not $line) { throw "No run path recorded for $platform" }
    $runPaths += $line.Substring('REPORT_RUN_PATH='.Length)
}
$destination = Join-Path $projectPath ('Test Case Result\Report83\' + [DateTime]::UtcNow.AddHours(8).ToString('yyyyMMdd_HHmmss'))
$exportArguments = @((Join-Path $PSScriptRoot 'report_results.py'),'--manifest',$manifestPath,'--output',$destination)
foreach ($path in $runPaths) { $exportArguments += @('--run',$path) }
& $Python @exportArguments
if ($LASTEXITCODE -ne 0) { throw 'Report evidence validation failed; inspect the preserved run logs.' }
Write-Output "REPORT_83_RESULTS=$destination"
$summary = Get-Content -Raw -LiteralPath (Join-Path $destination 'summary.json') | ConvertFrom-Json
if ($summary.statuses.Fail -gt 0 -or $summary.statuses.Blocked -gt 0 -or $summary.statuses.'Not Run' -gt 0) { exit 1 }
