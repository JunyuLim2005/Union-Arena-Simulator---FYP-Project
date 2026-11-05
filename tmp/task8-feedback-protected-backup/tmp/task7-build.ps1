$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$allowed=@('C:\Users\Inori\Unity\FYP\Assets\Scenes\UA\UA Main Menu.unity','C:\Users\Inori\Unity\FYP\Assets\Scenes\UA\UA Battle Zone.unity','C:\Users\Inori\Unity\FYP\ProjectSettings\EditorBuildSettings.asset')
try {
  & '.\Tools\RunUnityEditor.ps1' -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate *> tmp/task7-builder.log
  $code=$LASTEXITCODE
  Write-Output "BUILDER_EXIT_CODE=$code"
  Get-Content tmp/task7-builder.log -Tail 30
}
finally {
 foreach($entry in (Get-Content -Raw -Encoding UTF8 tmp/task7-protected/manifest.json | ConvertFrom-Json)) {
  if ($entry.Path -in $allowed) {continue}
  if (-not (Test-Path -LiteralPath $entry.Path) -or (Get-FileHash -LiteralPath $entry.Path).Hash -ne $entry.Hash) {Copy-Item -LiteralPath $entry.Backup -Destination $entry.Path -Force}
  if ((Get-FileHash -LiteralPath $entry.Path).Hash -ne $entry.Hash) {throw "Protected restore failed: $($entry.Path)"}
 }
 Write-Output 'UNRELATED_PROTECTED_RESTORE=SHA256_MATCH'
}
exit $code
