param([string]$Name,[string]$Platform='EditMode',[string]$Assembly='', [string]$Filter='', [string]$Method='', [int]$TimeoutSeconds=600,[switch]$KeepAuthored)
$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$root=(Get-Location).Path
$backup=Join-Path $root '.superpowers/final-review-protected-backup'
$manifestPath=Join-Path $backup 'manifest.json'
if(Test-Path -LiteralPath (Join-Path $backup 'generated-manifest.json')) { $manifestPath=Join-Path $backup 'generated-manifest.json' }
$manifest=Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$evidence=Join-Path $root 'tmp/final-review-evidence'
$null=New-Item -ItemType Directory -Path $evidence -Force
$editor='C:\Program Files\Unity\Hub\Editor\6000.3.9f1\Editor\Unity.exe'
if (-not(Test-Path -LiteralPath $editor)) { $editor=(Get-ChildItem 'C:\Program Files\Unity\Hub\Editor','D:\Unity' -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue | Where-Object FullName -like '*6000.3.9f1*' | Select-Object -First 1).FullName }
$result=Join-Path $evidence ($Name+'.xml')
$log=Join-Path $evidence ($Name+'.log')
$arguments=@('-batchmode','-nographics','-projectPath',$root,'-logFile',$log)
if($Method) { $arguments+=@('-executeMethod',$Method,'-quit') } else { $arguments+=@('-runTests','-testPlatform',$Platform,'-testResults',$result); if($Assembly){$arguments+=@('-assemblyNames',$Assembly)}; if($Filter){$arguments+=@('-testFilter',$Filter)} }
$commandLine=($arguments | ForEach-Object {'"'+$_+'"'}) -join ' '
$code=1
$drift=@()
try {
  if(Get-Process Unity -ErrorAction SilentlyContinue){throw 'Refusing concurrent Unity.'}
  $process=Start-Process -FilePath $editor -ArgumentList $commandLine -PassThru -WindowStyle Hidden
  $null=$process.Handle
  if(-not $process.WaitForExit($TimeoutSeconds*1000)){Stop-Process -Id $process.Id -Force; throw 'Bounded Unity timeout.'}
  $code=$process.ExitCode
  Write-Output "RUN=$Name NATIVE_EXIT=$code"
  if(Test-Path -LiteralPath $result){[xml]$xml=Get-Content -LiteralPath $result -Raw -Encoding UTF8; Write-Output "RESULT total=$($xml.'test-run'.total) passed=$($xml.'test-run'.passed) failed=$($xml.'test-run'.failed) skipped=$($xml.'test-run'.skipped)"; $xml.SelectNodes('//test-case[@result="Failed"]')|ForEach-Object {Write-Output "FAILED $($_.fullname) :: $($_.failure.message)"}}
  else {Get-Content -LiteralPath $log -Tail 30}
  if($Method){Select-String -LiteralPath $log -Pattern 'Tutorial build SHA256|repeated build|Exception|error CS' | ForEach-Object Line}
} finally {
  foreach($file in $manifest){
    $actual='MISSING'; if(Test-Path -LiteralPath $file.Path){$actual=(Get-FileHash -LiteralPath $file.Path -Algorithm SHA256).Hash}
    if($actual -ne $file.Hash){
      $authored=$file.Relative -in @('Assets\Scenes\UA\UA Battle Zone.unity','Assets\Scenes\UA\UA Main Menu.unity','Assets\Scenes\UA\UA Tutorial Bootstrap.unity','ProjectSettings\EditorBuildSettings.asset')
      $drift += [pscustomobject]@{Path=$file.Relative;Before=$file.Hash;After=$actual;Kept=($KeepAuthored -and $authored)}
      if($KeepAuthored -and $authored){continue}
      Copy-Item -LiteralPath $file.Backup -Destination $file.Path -Force
      if((Get-FileHash -LiteralPath $file.Path -Algorithm SHA256).Hash -ne $file.Hash){throw 'Protected restore mismatch.'}
    }
  }
  $drift | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence ($Name+'-drift.json')) -Encoding UTF8
  Write-Output "PROTECTED_COUNT=$($manifest.Count) DRIFT=$($drift.Count) RESTORE=SHA256_MATCH"
  $drift | Format-Table -AutoSize
  if(Get-Process Unity -ErrorAction SilentlyContinue){throw 'Unity remains running.'}
}
exit $code
