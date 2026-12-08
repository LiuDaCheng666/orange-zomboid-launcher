param([Parameter(Mandatory)][string]$ApiJar,[Parameter(Mandatory)][string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
if(!$env:PZ_TEST_LEASE_PID -or !$env:PZ_TEST_SANDBOX -or !$env:PZ_TEST_JAVA){throw 'Run through the shared PZ test entry.'}
$identity=(Get-FileHash -Algorithm SHA256 -LiteralPath $ApiJar).Hash
if($identity -ne '99E9D7C5F055CA66DE6BDF8D415734B2DFA9B436FD17762DFD02763F3B5B98FC'){throw 'Unexpected RC2 API jar.'}
$root=[IO.Path]::GetFullPath($env:PZ_TEST_SANDBOX)
$case=Join-Path $root ('ozl-api-'+[Guid]::NewGuid().ToString('N'))
$classes=Join-Path $case 'classes'
[IO.Directory]::CreateDirectory($classes)|Out-Null
[IO.Directory]::CreateDirectory($EvidenceDirectory)|Out-Null
$oldDirectory=Get-Location
try{
 Set-Location -LiteralPath $case
 & javac --release 17 -encoding UTF-8 -d $classes (Join-Path $PSScriptRoot 'java/ModStorageApiProbe.java')
 if($LASTEXITCODE){throw 'API probe compilation failed.'}
 $cache=Join-Path $case '中文 用户'
 $homeDir=Join-Path $case 'home'
 $stable=Join-Path $env:PZ_TEST_GAME 'projectzomboid.jar'
 $classpath=$classes+';'+[IO.Path]::GetFullPath($ApiJar)+';'+$stable
 $argsJava=@("-Duser.home=$homeDir","-Ddeployment.user.cachedir=$case",'-Dfile.encoding=UTF-8','-Djava.awt.headless=true')
 $log=@("SharedGame=$env:PZ_TEST_GAME","SharedJava=$env:PZ_TEST_JAVA","OfficialJarSHA256=$identity")
 $code=0
 foreach($arguments in @(
   ,@('-cp',$classpath,'ModStorageApiProbe',$ApiJar,$cache)
   ,@('-cp',$classpath,'ModStorageApiProbe',$ApiJar,$cache,'42.23.0-RC2')
   ,@('-cp',($classes+';'+$stable),'ModStorageApiProbe',$stable,$cache,'42.22.2')
 )){
  $log+=@(& $env:PZ_TEST_JAVA @argsJava @arguments 2>&1)
  if($LASTEXITCODE){$code=$LASTEXITCODE}
 }
 $log | Tee-Object -FilePath (Join-Path $EvidenceDirectory 'native-modstorage.log')
 if($code){throw "RC2 API returned $code."}
}finally{
 Set-Location -LiteralPath $oldDirectory
 $resolved=[IO.Path]::GetFullPath($case)
 if([IO.Path]::GetDirectoryName($resolved) -eq $root -and [IO.Path]::GetFileName($resolved) -match '^ozl-api-[a-f0-9]{32}$'){Remove-Item -LiteralPath $resolved -Force -Recurse}
}
