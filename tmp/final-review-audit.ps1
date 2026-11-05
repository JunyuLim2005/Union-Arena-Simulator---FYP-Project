$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$backup='.superpowers/final-review-protected-backup'
$original=Get-Content -LiteralPath (Join-Path $backup 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$expected=Get-Content -LiteralPath (Join-Path $backup 'generated-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$mismatches=@()
foreach($file in $expected){
    $actual='MISSING'
    if(Test-Path -LiteralPath $file.Path){$actual=(Get-FileHash -LiteralPath $file.Path -Algorithm SHA256).Hash}
    if($actual -ne $file.Hash){$mismatches+=$file.Relative}
}
Write-Output "FINAL_PROTECTED_COUNT=$($expected.Count) MISMATCHES=$($mismatches.Count)"
$mismatches | ForEach-Object {Write-Output "MISMATCH=$_"}
if($mismatches.Count){throw 'Final protection audit failed.'}
$intentional=@()
$byRelative=@{}
foreach($file in $expected){$byRelative[$file.Relative]=$file}
foreach($file in $original){
    $new=$byRelative[$file.Relative]
    if($file.Hash -ne $new.Hash){$intentional+=$file.Relative}
}
Write-Output "INTENTIONAL_PROTECTED_CHANGES=$($intentional.Count)"
$intentional
foreach($path in @('core-red','overlay-red','host-red','editor-red','flow-red','core-green','host-overlay-green','editor-green','acceptance-final-green','core-full','networking-full','editmode-full')){
    $result=Join-Path 'tmp/final-review-evidence' ($path+'.xml')
    if(Test-Path -LiteralPath $result){[xml]$xml=Get-Content -LiteralPath $result -Raw -Encoding UTF8; Write-Output "$path total=$($xml.'test-run'.total) passed=$($xml.'test-run'.passed) failed=$($xml.'test-run'.failed) skipped=$($xml.'test-run'.skipped)"}
}
if(Test-Path -LiteralPath 'tmp/final-review-evidence/editmode-full.xml'){
    [xml]$before=Get-Content -LiteralPath 'tmp/task9-evidence/FullEditMode.xml' -Raw -Encoding UTF8
    [xml]$after=Get-Content -LiteralPath 'tmp/final-review-evidence/editmode-full.xml' -Raw -Encoding UTF8
    $baseline=@($before.SelectNodes('//test-case[@result="Failed"]'))
    $current=@($after.SelectNodes('//test-case[@result="Failed"]'))
    if($current.Count -ne 2 -or $baseline.Count -ne 2){throw 'Expected exactly two known geometry failures.'}
    foreach($test in $current){
        $old=$baseline | Where-Object fullname -eq $test.fullname
        if(-not $old -or $old.failure.message.InnerText.Trim() -ne $test.failure.message.InnerText.Trim()){throw "Geometry baseline mismatch $($test.fullname)"}
        Write-Output "KNOWN_GEOMETRY_EXACT=$($test.fullname)"
    }
}
git diff --check -- Assets docs/testing/ua-tutorial-acceptance-checklist.md
if($LASTEXITCODE){throw 'Scoped diff check failed.'}
git diff --name-only -- Assets ProjectSettings docs/testing/ua-tutorial-acceptance-checklist.md
