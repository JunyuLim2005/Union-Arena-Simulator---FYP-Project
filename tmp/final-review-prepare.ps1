$ErrorActionPreference = 'Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$root = (Get-Location).Path
$backup = Join-Path $root '.superpowers/final-review-protected-backup'
if (Test-Path -LiteralPath $backup) { throw 'Fresh backup already exists.' }
$files = @(Get-ChildItem Assets -File -Recurse | Where-Object { $_.Name -match '\.unity(\.meta)?$' -or $_.FullName -match '[\\/]Fonts(?: & Materials)?[\\/]' -or $_.Name -match '\.(ttf|otf|fontsettings)(\.meta)?$' })
foreach ($directory in @('ProjectSettings','Assets/AddressableAssetsData','.superpowers/sdd')) { $files += Get-ChildItem -LiteralPath $directory -File -Recurse }
foreach ($path in @('Assets/AddressableAssetsData.meta','Assets/TextMesh Pro/Fonts.meta','Assets/TextMesh Pro/Resources/Fonts & Materials.meta')) { if (Test-Path -LiteralPath $path) { $files += Get-Item -LiteralPath $path } }
$files += Get-ChildItem -Path 'TestResults*.xml' -File
$null = New-Item -ItemType Directory -Path $backup
git status --short | Set-Content -LiteralPath (Join-Path $backup 'initial-status.txt') -Encoding UTF8
git rev-parse HEAD | Set-Content -LiteralPath (Join-Path $backup 'initial-head.txt') -Encoding UTF8
$manifest = @(foreach ($file in @($files | Sort-Object FullName -Unique)) {
  $relative = $file.FullName.Substring($root.Length + 1)
  $destination = Join-Path (Join-Path $backup 'files') $relative
  $null = New-Item -ItemType Directory -Path (Split-Path $destination) -Force
  Copy-Item -LiteralPath $file.FullName -Destination $destination
  [pscustomobject]@{Path=$file.FullName; Relative=$relative; Backup=$destination; Hash=(Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash; Length=$file.Length}
})
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $backup 'manifest.json') -Encoding UTF8
Write-Output "FRESH_BACKUP=$backup COUNT=$($manifest.Count) BYTES=$(($manifest | Measure-Object Length -Sum).Sum)"
