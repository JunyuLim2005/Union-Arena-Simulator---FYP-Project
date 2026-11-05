$ErrorActionPreference='Stop'
$manifest = (Get-Content .superpowers/task9-protected-backup/manifest.json -Raw -Encoding UTF8 | ConvertFrom-Json)
Write-Output "PS_VERSION=$($PSVersionTable.PSVersion) MANIFEST_COUNT=$($manifest.Count) ELEMENT_TYPE=$($manifest[0].GetType().FullName)"
if($manifest.Count -ne 26939 -or $manifest[0] -is [array]) { throw 'Unexpected manifest shape.' }
