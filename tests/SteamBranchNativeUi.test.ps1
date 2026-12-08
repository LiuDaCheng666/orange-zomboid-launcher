param(
    [string]$EvidenceDirectory='',
    [string]$WebViewSdk='',
    [string[]]$GameJars=@()
)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
. (Join-Path $repo 'build/ProductionSources.ps1')
if(-not $EvidenceDirectory){$EvidenceDirectory=Join-Path $repo 'artifacts/steam-branches'}
if(-not $WebViewSdk){$WebViewSdk=Join-Path $repo 'Dependencies/WebView2/lib/net462'}
[IO.Directory]::CreateDirectory($EvidenceDirectory)|Out-Null
$bin=Join-Path ([IO.Path]::GetTempPath()) ('ozl-branch-tests-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($bin)|Out-Null
$refs=@('System.Windows.Forms.dll','System.Drawing.dll','System.Web.Extensions.dll','System.Web.dll','System.Management.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Security.dll','System.Net.Http.dll')|ForEach-Object{"/reference:$_"}
$refs+="/reference:$WebViewSdk/Microsoft.Web.WebView2.Core.dll"
$refs+="/reference:$WebViewSdk/Microsoft.Web.WebView2.WinForms.dll"
$sources=@(Get-OzlProductionSources -ProjectDirectory (Join-Path $repo 'Orange3DTool'))+@('SteamVersionWorkflowTests.cs','GameVersionProbeTests.cs','LauncherTestPaths.cs'|ForEach-Object{Join-Path "$repo/Orange3DTool" $_})
$testExe=Join-Path $bin 'Branches.exe'
$bridgeExe=Join-Path $bin 'SteamBranchUi.exe'
try{
    & C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /nowarn:0649 /target:exe /main:PZ3D.SteamVersionWorkflowTests "/out:$testExe" $refs $sources
    if($LASTEXITCODE){throw 'Workflow test compilation failed'}
    & $testExe | Tee-Object (Join-Path $EvidenceDirectory 'branches-green.log')
    if($LASTEXITCODE){throw 'Workflow regression failed'}
    $sources+=Join-Path $PSScriptRoot 'SteamBranchNativeUi.cs'
    & C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /nowarn:0649 /target:exe /main:PZ3D.SteamBranchNativeUi "/out:$bridgeExe" $refs $sources
    if($LASTEXITCODE){throw 'Native path UI test compilation failed'}
    & node (Join-Path $PSScriptRoot 'SteamBranchNativeUi.cjs') $bridgeExe $EvidenceDirectory @GameJars | Tee-Object (Join-Path $EvidenceDirectory 'ui.log')
    if($LASTEXITCODE){throw 'Native path UI regression failed'}
}finally{
    $full=[IO.Path]::GetFullPath($bin)
    if(([IO.Path]::GetDirectoryName($full) -eq [IO.Path]::GetTempPath().TrimEnd('\')) -and ([IO.Path]::GetFileName($full) -match '^ozl-branch-tests-[a-f0-9]{32}$')){
        Remove-Item -LiteralPath $full -Recurse -Force
    }
}
