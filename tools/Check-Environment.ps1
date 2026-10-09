[CmdletBinding()]
param([string]$EditorPath)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Write-Output ('Repository: ' + $repoRoot)
Write-Output ('Desktop: ' + [Environment]::GetFolderPath('Desktop'))

foreach ($name in @('git', 'gh')) {
    $command = Get-Command $name -ErrorAction SilentlyContinue
    if ($command) { Write-Output ($name + ': ' + $command.Source) }
    else { Write-Output ($name + ': NOT FOUND') }
}

if (Get-Command gh -ErrorAction SilentlyContinue) {
    $login = & gh api user --jq .login 2>$null
    if ($LASTEXITCODE -eq 0) { Write-Output ('GitHub login: ' + $login) }
    else { Write-Output 'GitHub login: NOT VERIFIED (do not print tokens)'; }
}

Get-PSDrive -PSProvider FileSystem | ForEach-Object {
    Write-Output ('Disk {0}: {1:N1} GB free' -f $_.Name, ($_.Free / 1GB))
}

$hubCandidates = @(
    'D:\Unity\Editors\Unity Hub\Unity Hub.exe',
    'C:\Program Files\Unity Hub\Unity Hub.exe',
    (Join-Path $env:LOCALAPPDATA 'Programs\Unity Hub\Unity Hub.exe')
)
$hubs = @($hubCandidates | Where-Object { Test-Path -LiteralPath $_ })
if ($hubs.Count -eq 0) { Write-Output 'Unity Hub: NOT FOUND in common locations' }
else { $hubs | ForEach-Object { Write-Output ('Unity Hub: ' + $_) } }

$editors = @()
if ($EditorPath) {
    if (-not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) {
        throw ('EditorPath is not a file: ' + $EditorPath)
    }
    $editors += $EditorPath
}
foreach ($root in @('D:\Unity\Editors', 'C:\Program Files\Unity\Hub\Editor')) {
    if (Test-Path -LiteralPath $root) {
        Get-ChildItem -LiteralPath $root -Directory | ForEach-Object {
            $candidate = Join-Path $_.FullName 'Editor\Unity.exe'
            if (Test-Path -LiteralPath $candidate) { $editors += $candidate }
        }
    }
}
$editors = @($editors | Sort-Object -Unique)
if ($editors.Count -eq 0) { Write-Output 'Unity Editor: NOT FOUND; custom path can be supplied with -EditorPath' }
foreach ($editor in $editors) {
    Write-Output ('Unity Editor: ' + $editor)
    Write-Output ('Editor file version: ' + (Get-Item -LiteralPath $editor).VersionInfo.ProductVersion)
    $androidPlayer = Join-Path (Split-Path -Parent $editor) 'Data\PlaybackEngines\AndroidPlayer'
    foreach ($relative in @('', 'SDK', 'NDK', 'OpenJDK')) {
        $component = $androidPlayer
        if ($relative) { $component = Join-Path $androidPlayer $relative }
        Write-Output ('Android component: {0} exists={1}' -f $component, (Test-Path -LiteralPath $component))
    }
}
$unityCli = 'D:\Unity\Editors\Unity Hub\resources\unity.exe'
if (Test-Path -LiteralPath $unityCli) {
    Write-Output ('Unity CLI: ' + $unityCli)
    try {
        $authRaw = & $unityCli auth status --json --non-interactive 2>$null
        $authState = $authRaw | ConvertFrom-Json
        Write-Output ('Unity signed in: ' + $authState.data.loggedIn)
        $licenseRaw = & $unityCli license status --json --non-interactive 2>$null
        $licenseState = $licenseRaw | ConvertFrom-Json
        Write-Output ('Unity license active: ' + $licenseState.data.active)
    } catch {
        Write-Output 'Unity CLI state check unavailable; verify in Hub. No credential details printed.'
    }
} else {
    Write-Output 'Unity license: NOT CHECKED; verify in Hub and by launching Editor.'
}

$sdk = Join-Path $env:LOCALAPPDATA 'Android\Sdk'
Write-Output ('Android Studio SDK: {0} exists={1}' -f $sdk, (Test-Path -LiteralPath $sdk))
foreach ($part in @('platforms', 'ndk', 'build-tools')) {
    $folder = Join-Path $sdk $part
    if (Test-Path -LiteralPath $folder) {
        Write-Output ($part + ': ' + ((Get-ChildItem -LiteralPath $folder -Directory).Name -join ', '))
    }
}

$avdRoot = Join-Path $env:USERPROFILE '.android\avd'
if (Test-Path -LiteralPath $avdRoot) {
    Get-ChildItem -LiteralPath $avdRoot -Directory -Filter '*.avd' | ForEach-Object {
        $config = Join-Path $_.FullName 'config.ini'
        Write-Output ('AVD: ' + $_.Name)
        if (Test-Path -LiteralPath $config) {
            Get-Content -LiteralPath $config | Where-Object {
                $_ -match '^(abi\.type|hw\.cpu\.arch|image\.sysdir\.1)\s*='
            } | ForEach-Object { Write-Output ('  ' + $_) }
        }
    }
}
Write-Output 'Environment scan finished. This does not certify a working license, build or device.'
