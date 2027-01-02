param([string]$GameDirectory='E:/Steam/steamapps/common/ProjectZomboid')
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$output=Join-Path $repo ('artifacts/live-environment-'+[guid]::NewGuid().ToString('N'))
$classes=Join-Path $output 'classes'
New-Item -ItemType Directory -Path $classes -Force|Out-Null
$agent=Join-Path $output 'OrangeLive.jar'
if(Test-Path (Join-Path $repo 'Build-LiveComponent.ps1')){& (Join-Path $repo 'Build-LiveComponent.ps1') -OutputPath $agent}
$tests=@('LiveManifestTest.java','VersionedIdentityTest.java','ModRequirementContractTest.java','PlayerDataTimeoutTest.java') | ForEach-Object {Join-Path $PSScriptRoot ('java/live/'+$_)}
& javac -encoding UTF-8 --release 8 -Xlint:-options -cp $agent -d $classes $tests
if($LASTEXITCODE -ne 0){throw 'Live test compilation failed'}
& java -cp ($classes+';'+$agent) ozl.environment.PlayerDataTimeoutTest $GameDirectory
if($LASTEXITCODE -ne 0){throw 'Player data timeout assertions failed'}
& java -cp ($classes+';'+$agent) ozl.environment.ModRequirementContractTest
if($LASTEXITCODE -ne 0){throw 'Mod dependency getter compatibility assertions failed'}
& java -cp ($classes+';'+$agent) ozl.environment.LiveManifestTest (Join-Path $output 'fixture') $GameDirectory
if($LASTEXITCODE -ne 0){throw 'Live manifest assertions failed'}
& java -cp ($classes+';'+$agent) ozl.environment.VersionedIdentityTest (Join-Path $output 'versioned-fixture')
if($LASTEXITCODE -ne 0){throw 'Version-specific live identity assertions failed'}
