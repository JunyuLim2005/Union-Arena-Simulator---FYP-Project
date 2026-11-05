$ErrorActionPreference = 'Stop'
$PSDefaultParameterValues['Get-Content:Encoding']='UTF8'
function Start-Process {
    param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru,$WindowStyle)
    $process = Microsoft.PowerShell.Management\Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle $WindowStyle
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
