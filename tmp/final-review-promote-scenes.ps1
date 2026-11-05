$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$root=(Get-Location).Path
$backup=Join-Path $root '.superpowers/final-review-protected-backup'
$manifest=Get-Content -LiteralPath (Join-Path $backup 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$authored=@('Assets\Scenes\UA\UA Battle Zone.unity','Assets\Scenes\UA\UA Main Menu.unity','Assets\Scenes\UA\UA Tutorial Bootstrap.unity','ProjectSettings\EditorBuildSettings.asset')
foreach($file in $manifest){
    if($file.Relative -notin $authored){continue}
    $destination=Join-Path (Join-Path $backup 'generated-files') $file.Relative
    $null=New-Item -ItemType Directory -Path (Split-Path $destination) -Force
    Copy-Item -LiteralPath $file.Path -Destination $destination -Force
    $file.Backup=$destination
    $file.Hash=(Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
    $file.Length=(Get-Item -LiteralPath $destination).Length
    Write-Output "$($file.Relative) SHA256=$($file.Hash)"
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $backup 'generated-manifest.json') -Encoding UTF8
