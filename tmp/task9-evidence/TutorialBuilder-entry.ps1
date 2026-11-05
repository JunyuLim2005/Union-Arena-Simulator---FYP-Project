$ErrorActionPreference = 'Stop'
$PSDefaultParameterValues['Get-Content:Encoding']='UTF8'
function Start-Process {
    param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru,$WindowStyle)
    $process = Microsoft.PowerShell.Management\Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle $WindowStyle
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate
$builderUnity = Get-Process Unity -ErrorAction Stop
if (@($builderUnity).Count -ne 1) { throw 'Expected one builder Unity process.' }
$null = $builderUnity.Handle
$builderUnity.WaitForExit()
$builderExit = $builderUnity.ExitCode
Write-Output ('UNITY_BUILDER_EXIT=' + $builderExit)
exit $builderExit
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
