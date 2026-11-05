$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$allowed=@(
 'Assets/Scenes/UA/UA Battle Zone.unity',
 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs',
 'Assets/Script/Editor/Tests/UATutorialSceneBuilderTests.cs',
 'Assets/Script/Editor/UANetworkBuildVerifier.cs',
 'Assets/Script/Editor/UATutorialSceneBuilder.cs',
 'Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs',
 'Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs',
 'Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs',
 'Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs',
 'Assets/Script/Network/Presentation/Tutorial/UATutorialSpotlight.cs',
 'Assets/Script/Network/Presentation/Tutorial/UATutorialTargetResolver.cs',
 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs',
 'Assets/Tests/EditMode/UATutorialDirectorTests.cs',
 'Assets/Tests/EditMode/UATutorialScenarioTests.cs',
 'Assets/Tests/PlayMode/UATutorialBootstrapRuntimeOwnerTests.cs',
 'Assets/Tests/PlayMode/UATutorialFullFlowTests.cs',
 'Assets/Tests/PlayMode/UATutorialMatchHostTests.cs',
 'Assets/Tests/PlayMode/UATutorialOverlayUITests.cs',
 'docs/testing/ua-tutorial-acceptance-checklist.md'
)
if(@(git diff --cached --name-only).Count){throw 'Index was not empty before this scoped commit.'}
$changed=@(git -c core.quotepath=false diff --name-only -- Assets ProjectSettings docs/testing/ua-tutorial-acceptance-checklist.md)
if(Compare-Object ($allowed | Sort-Object) ($changed | Sort-Object)){throw 'Changed production scope differs from allowlist.'}
git add -- $allowed
if($LASTEXITCODE){throw 'Scoped stage failed.'}
$staged=@(git -c core.quotepath=false diff --cached --name-only)
$staged | Set-Content -LiteralPath 'tmp/final-review-evidence/staged-scope.txt' -Encoding UTF8
if(Compare-Object ($allowed | Sort-Object) ($staged | Sort-Object)){throw 'Staged scope differs from allowlist.'}
git diff --cached --check
if($LASTEXITCODE){throw 'Staged whitespace check failed.'}
git commit -m 'fix: finish tutorial guidance and presentation timing'
if($LASTEXITCODE){throw 'Commit failed.'}
git rev-parse HEAD
git show --stat --oneline HEAD
