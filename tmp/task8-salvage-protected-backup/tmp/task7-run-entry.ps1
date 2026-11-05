$PSDefaultParameterValues['Get-Content:Encoding']='UTF8'
function Start-Process {
    param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru,$WindowStyle)
    $process = Microsoft.PowerShell.Management\Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle $WindowStyle
    $null = $process.Handle
    $process.WaitForExit()
    return $process
}
& '.\tmp\task7-focused-runner.ps1' -Platform 'PlayMode' -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UATutorialBootstrapRuntimeOwnerTests|FYP.UA.Networking.Tests.UATutorialOverlayUITests|FYP.UA.Networking.Tests.UANetworkBootstrapTests|SceneHasAuthoritativePresentationWiringAndNoMissingScripts|ProductionBattleBindingUsesCoordinatorAndDisablesInMemoryHost'
