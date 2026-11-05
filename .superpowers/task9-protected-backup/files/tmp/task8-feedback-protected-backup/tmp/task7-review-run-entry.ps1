$PSDefaultParameterValues['Get-Content:Encoding']='UTF8'
function Start-Process {
    param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru,$WindowStyle)
    $process = Microsoft.PowerShell.Management\Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle $WindowStyle
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}
& '.\tmp\task7-review-focused-runner.ps1' -Platform 'EditMode' -AssemblyNames '' -TestFilter 'FYP.UA.EditorTests.UANetworkBuildVerifierTests|FYP.UA.EditorTests.UATutorialSceneBuilderTests'
