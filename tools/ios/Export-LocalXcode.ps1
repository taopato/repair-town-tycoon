[CmdletBinding()]
param(
    [string]$EditorPath = 'D:\Unity\Editors\6000.6.5f1\Editor\Unity.exe',
    [string]$BundleId = 'com.taopato.repairtown',
    [string]$TeamId = 'YZHYVJAD32',
    [string]$ProfilePlist = (Join-Path $env:LOCALAPPDATA 'RepairTown\Signing\profile.plist'),
    [string]$BuildNumber = [string][DateTimeOffset]::UtcNow.ToUnixTimeSeconds(),
    [string]$ProjectPath
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$projectPath = if ([string]::IsNullOrWhiteSpace($ProjectPath)) { Join-Path $repoRoot 'game' } else { [IO.Path]::GetFullPath($ProjectPath) }
$allowedRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot 'Artifacts')).TrimEnd('\') + '\'
if ($projectPath -ne (Join-Path $repoRoot 'game') -and -not $projectPath.StartsWith($allowedRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Only the main Unity project or a project below Artifacts may be exported: $projectPath"
}
if (-not (Test-Path -LiteralPath (Join-Path $projectPath 'Assets') -PathType Container)) {
    throw "Unity project assets are missing: $projectPath"
}
$iosRoot = Join-Path (Split-Path -Parent $projectPath) 'Artifacts\iOS'
$outputPath = Join-Path $iosRoot 'RepairTown'
$archivePath = Join-Path $iosRoot 'RepairTown-Xcode.tgz'
$logPath = Join-Path $repoRoot 'Artifacts\logs\local-ios-export.log'

if (-not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) { throw "Unity Editor missing: $EditorPath" }
$modulePath = Join-Path (Split-Path -Parent $EditorPath) 'Data\PlaybackEngines\iOSSupport'
if (-not (Test-Path -LiteralPath $modulePath -PathType Container)) { throw "Unity iOS Build Support missing: $modulePath" }
if (-not (Test-Path -LiteralPath $ProfilePlist -PathType Leaf)) { throw "Decoded provisioning profile missing: $ProfilePlist" }
if ($BuildNumber -notmatch '^\d+$') { throw 'iOS build number must contain digits only' }

# Avoid deleting a prior export if a path was accidentally redirected outside this repository.
$repoPrefix = $repoRoot.TrimEnd('\') + '\'
$resolvedOutput = [IO.Path]::GetFullPath($outputPath)
if (-not $resolvedOutput.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Output is outside the repository: $resolvedOutput"
}
if (Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -like "*$projectPath*" }) {
    throw 'This Unity project is already open. Close its Editor before a batch export.'
}

[xml]$profileXml = Get-Content -LiteralPath $ProfilePlist -Raw
$nodes = @($profileXml.plist.dict.ChildNodes | Where-Object NodeType -eq Element)
$profileId = $null
for ($i = 0; $i -lt $nodes.Count - 1; $i++) {
    if ($nodes[$i].Name -eq 'key' -and $nodes[$i].InnerText -eq 'UUID') {
        $profileId = $nodes[$i + 1].InnerText
        break
    }
}
if ($profileId -notmatch '^[0-9A-Fa-f-]{36}$') { throw 'The provisioning profile UUID could not be read' }

New-Item -ItemType Directory -Path $iosRoot, (Split-Path -Parent $logPath) -Force | Out-Null
$unityArgs = @(
    '-batchmode', '-nographics', '-quit', '-projectPath', $projectPath,
    '-logFile', $logPath, '-executeMethod', 'RepairTown.EditorTools.IosCiBuild.Build',
    '-iosBundleId', $BundleId, '-appleTeamId', $TeamId,
    '-iosBuildNumber', $BuildNumber, '-iosProfileId', $profileId
)
# Unity.exe is a Windows GUI executable; PowerShell's direct call can return before it exits.
$unityProcess = Start-Process -FilePath $EditorPath -ArgumentList $unityArgs -Wait -PassThru -WindowStyle Hidden
if ($unityProcess.ExitCode -ne 0) { throw "Unity iOS export failed (exit $($unityProcess.ExitCode)). See $logPath" }
$plistText = if (Test-Path -LiteralPath (Join-Path $outputPath 'Info.plist')) { Get-Content -LiteralPath (Join-Path $outputPath 'Info.plist') -Raw } else { '' }
if ((Get-Content -LiteralPath (Join-Path $projectPath 'Packages\manifest.json') -Raw) -match 'com\.unity\.ads\.ios-support' -and $plistText -notmatch 'NSUserTrackingUsageDescription') {
    throw "iOS export is missing NSUserTrackingUsageDescription; iOS would close the app when it asks for tracking. See $outputPath\Info.plist"
}
if (-not (Test-Path -LiteralPath (Join-Path $outputPath 'Info.plist') -PathType Leaf)) {
    throw "Unity reported success but Info.plist is missing. See $logPath"
}
[xml]$builtPlist = Get-Content -LiteralPath (Join-Path $outputPath 'Info.plist') -Raw
$builtNodes = @($builtPlist.plist.dict.ChildNodes | Where-Object NodeType -eq Element)
$hasEncryptionDeclaration = $false
$hasAdMobAppId = $false
for ($i = 0; $i -lt $builtNodes.Count - 1; $i++) {
    if ($builtNodes[$i].Name -eq 'key' -and $builtNodes[$i].InnerText -eq 'ITSAppUsesNonExemptEncryption') {
        $hasEncryptionDeclaration = $builtNodes[$i + 1].Name -eq 'false'
        break
    }
}
for ($i = 0; $i -lt $builtNodes.Count - 1; $i++) {
    if ($builtNodes[$i].Name -eq 'key' -and $builtNodes[$i].InnerText -eq 'GADApplicationIdentifier') {
        $hasAdMobAppId = $builtNodes[$i + 1].Name -eq 'string' -and $builtNodes[$i + 1].InnerText -match '^ca-app-pub-\d+~\d+$'
        break
    }
}
if (-not $hasEncryptionDeclaration) {
    throw "iOS export is missing the expected encryption declaration. See $outputPath\Info.plist"
}
if (-not $hasAdMobAppId) {
    throw "iOS export is missing GADApplicationIdentifier; Google Mobile Ads can abort on launch. See $outputPath\Info.plist"
}

& tar.exe -czf $archivePath -C $iosRoot RepairTown
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $archivePath -PathType Leaf)) {
    throw 'Could not pack the Xcode project'
}
Write-Output "Xcode project: $outputPath"
Write-Output "Private release asset: $archivePath"
Write-Output "Build number: $BuildNumber"
