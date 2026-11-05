$ErrorActionPreference = 'Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$root = (Get-Location).Path
$backupRoot = Join-Path $root '.superpowers/task9-protected-backup'
if (Test-Path -LiteralPath $backupRoot) { throw 'Fresh backup destination already exists.' }
$files = @()
$files += Get-ChildItem Assets -File -Recurse | Where-Object { $_.Name -match '\.unity(\.meta)?$' -or $_.FullName -match '[\\/]Fonts(?: & Materials)?[\\/]' -or $_.Name -match '\.(ttf|otf|fontsettings)(\.meta)?$' }
foreach ($directory in @('ProjectSettings','Assets/AddressableAssetsData','.superpowers/sdd','tmp')) {
    $files += Get-ChildItem -LiteralPath $directory -File -Recurse
}
foreach ($path in @('Assets/AddressableAssetsData.meta','Assets/TextMesh Pro/Fonts.meta','Assets/TextMesh Pro/Resources/Fonts & Materials.meta')) {
    if (Test-Path -LiteralPath $path) { $files += Get-Item -LiteralPath $path }
}
$files += Get-ChildItem -Path 'TestResults*.xml' -File
$files = @($files | Sort-Object FullName -Unique)
$null = New-Item -ItemType Directory -Path $backupRoot
$initialStatus = git status --short
$initialHead = git rev-parse HEAD
[IO.File]::WriteAllLines((Join-Path $backupRoot 'initial-status.txt'), [string[]]$initialStatus)
[IO.File]::WriteAllText((Join-Path $backupRoot 'initial-head.txt'), "$initialHead`n")
$manifest = foreach ($file in $files) {
    $relative = $file.FullName.Substring($root.Length + 1)
    $destination = Join-Path (Join-Path $backupRoot 'files') $relative
    $null = New-Item -ItemType Directory -Path (Split-Path $destination) -Force
    Copy-Item -LiteralPath $file.FullName -Destination $destination
    [pscustomobject]@{ Path=$file.FullName; Relative=$relative; Backup=$destination; Hash=(Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash; Length=$file.Length }
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $backupRoot 'manifest.json') -Encoding UTF8
Write-Output "HEAD=$initialHead"
Write-Output "PROTECTED_FILES=$($manifest.Count)"
Write-Output "PROTECTED_BYTES=$(($manifest | Measure-Object Length -Sum).Sum)"
