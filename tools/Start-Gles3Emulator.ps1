param([switch]$Headless)

$repoRoot = Split-Path -Parent $PSScriptRoot
$sdkRoot = Join-Path $repoRoot 'Artifacts/AndroidSDK'
$emulator = Join-Path $sdkRoot 'emulator/emulator.exe'
$adb = Join-Path $sdkRoot 'platform-tools/adb.exe'
$avdName = 'RepairTown_GLES3_API30'

if (-not (Test-Path -LiteralPath $emulator) -or -not (Test-Path -LiteralPath $adb)) {
    throw 'Project Android SDK is missing from Artifacts/AndroidSDK.'
}

$runningProcess = Get-CimInstance Win32_Process -Filter "name = 'emulator.exe'" |
    Where-Object { $_.CommandLine -match '(?i)-avd\s+RepairTown_GLES3_API30(?:\s|$)' } |
    Select-Object -First 1
if ($runningProcess) {
    Write-Output "$avdName is already starting or running (PID $($runningProcess.ProcessId))."
    return
}

$devices = & $adb devices | Select-String '^(emulator-\d+)\s+device$'
foreach ($device in $devices) {
    $serial = $device.Matches[0].Groups[1].Value
    $avdResponse = & $adb -s $serial emu avd name 2>$null | Select-Object -First 1
    $runningAvd = if ($avdResponse) { $avdResponse.Trim() } else { '' }
    if ($runningAvd -eq $avdName) {
        Write-Output "$avdName is already running as $serial."
        return
    }
}

$arguments = @('-avd', $avdName, '-no-snapshot-load', '-no-snapshot-save', '-no-boot-anim', '-gpu', 'host', '-feature', 'GLESDynamicVersion', '-feature', '-Vulkan')
if ($Headless) { $arguments += '-no-window' }
$launchOptions = @{ FilePath = $emulator; ArgumentList = $arguments; PassThru = $true }
if ($Headless) { $launchOptions.WindowStyle = 'Hidden' }
$process = Start-Process @launchOptions
Write-Output "Started $avdName (PID $($process.Id)). Wait for Android to boot, then open Repair Town."
