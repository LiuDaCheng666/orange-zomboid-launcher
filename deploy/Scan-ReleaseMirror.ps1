# Called by release_protection.py only for a verified private copy of a release.
param(
    [Parameter(Mandatory=$true)][string]$Stage,
    [Parameter(Mandatory=$true)][string]$Source,
    [ValidateRange(1, [long]::MaxValue)][long]$ReviewSince
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$env:PSModulePath = Join-Path $PSHOME 'Modules'
$stageItem = Get-Item -LiteralPath $Stage
$Stage = $stageItem.FullName
$Source = (Get-Item -LiteralPath $Source).FullName
if ($stageItem.Name -notmatch '^v\d+\.\d+\.\d+$' -or $stageItem.Parent.Name -ne 'releases' -or
    $stageItem.Parent.Parent.Name -ne 'verified' -or $Stage -eq $Source -or
    @(Get-ChildItem -LiteralPath $Stage -Force).Count -ne 10) {
    throw 'Expected the authenticated ten-file distribution mirror'
}

$log = 'Microsoft-Windows-Windows Defender/Operational'
$before = Get-MpComputerStatus
if (-not ($before.AntivirusEnabled -and $before.RealTimeProtectionEnabled)) {
    throw 'Active Defender and real-time protection are required'
}
if ($PSBoundParameters.ContainsKey('ReviewSince')) {
    # The second call checks for late alerts during upload. Never repeat the scan.
    $checkpoint = $ReviewSince
    $exitCode = $null
    $output = ''
} else {
    $platform = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'Microsoft\Windows Defender\Platform'
    $scanner = Join-Path $platform 'CurrentVersion\MpCmdRun.exe'
    $signature = Get-AuthenticodeSignature -LiteralPath $scanner
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch ', O=Microsoft Corporation,') {
        throw 'Cannot verify the Microsoft Defender scanner'
    }
    $checkpoint = (Get-WinEvent -LogName $log -MaxEvents 1).RecordId
    $output = & $scanner -Scan -ScanType 3 -File $Stage
    $exitCode = $LASTEXITCODE
}
# Bind start and completion by scan ID. Defender also reports real-time alerts
# independently of the custom scan, including a path inside a ZIP container.
$xpath = "*[System[(EventRecordID > $checkpoint) and (EventID=1000 or EventID=1001 or EventID=1002 or EventID=1116 or EventID=1117 or EventID=1118 or EventID=1119)]]"
function Read-OzlScanEvents {
    try {
        Get-WinEvent -LogName $log -FilterXPath $xpath -Oldest -ErrorAction Stop
    } catch {
        if ($_.FullyQualifiedErrorId -notlike 'NoMatchingEventsFound,*') { throw }
    }
}

# The event log may flush after MpCmdRun exits. Poll the journal only.
$deadline = [DateTime]::UtcNow.AddSeconds(10)
do {
    Start-Sleep -Milliseconds 350
    $started = @()
    $ended = @()
    $aborted = @()
    $alerts = @()
    foreach ($event in Read-OzlScanEvents) {
        $data = @{}
        foreach ($field in ([xml]$event.ToXml()).Event.EventData.Data) {
            $data[$field.Name] = $field.InnerText
        }
        if ($event.Id -eq 1000 -and ([string]$data['Scan Resources']).TrimEnd('\') -eq "folder:_$Stage") {
            $started += $data['Scan ID']
        } elseif ($event.Id -eq 1001) {
            $ended += $data['Scan ID']
        } elseif ($event.Id -eq 1002) {
            $aborted += $data['Scan ID']
        } elseif ($event.Id -ge 1116) {
            $path = [string]$data['Path']
            foreach ($directory in @($Stage, $Source)) {
                if ($path.IndexOf($directory + '\', [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    $alerts += [ordered]@{event=$event.Id; record=$event.RecordId; threat=$data['Threat Name']; action=$data['Action Name']}
                    break
                }
            }
        }
    }
    $id = $started | Select-Object -First 1
    if ($alerts.Count -or $aborted -contains $id -or ($id -and $ended -contains $id)) { break }
} while ([DateTime]::UtcNow -lt $deadline)
$after = Get-MpComputerStatus
[ordered]@{
    checkpoint = $checkpoint
    active = ($after.AntivirusEnabled -and $after.RealTimeProtectionEnabled)
    engine = $after.AMEngineVersion
    definitions = $after.AntivirusSignatureVersion
    scanId = $id
    completed = ($started.Count -eq 1 -and $ended -contains $id -and $aborted -notcontains $id)
    exitCode = $exitCode
    output = ($output -join [Environment]::NewLine)
    alerts = $alerts
} | ConvertTo-Json -Depth 5 -Compress
