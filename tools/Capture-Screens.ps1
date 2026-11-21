# Builds the Windows test player and captures portrait screens (607x1080) into docs/screenshots/<Tag>.
# Usage (repo root):  & .\tools\Capture-Screens.ps1 -Tag v17
# The player runs in render mode: it never writes the real save. Each shot waits ~30 s for the town to settle.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [string]$EditorPath = 'D:\Unity\Editors\6000.6.5f1\Editor\Unity.exe',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$exe = Join-Path $repoRoot 'Artifacts\Windows\RepairTown.exe'
$shotsIn = Join-Path $repoRoot 'Artifacts\Screenshots'
$shotsOut = Join-Path $repoRoot ('docs\screenshots\' + $Tag)
$logs = Join-Path $repoRoot 'Artifacts\logs'
New-Item -ItemType Directory -Force -Path $shotsOut, $logs | Out-Null

if (-not $SkipBuild) {
    if (-not (Test-Path -LiteralPath $EditorPath -PathType Leaf)) { throw "Unity Editor missing: $EditorPath" }
    $buildLog = Join-Path $logs 'capture-windows-build.log'
    Start-Process -FilePath $EditorPath -Wait -NoNewWindow -ArgumentList @(
        '-batchmode', '-quit', '-projectPath', (Join-Path $repoRoot 'game'),
        '-executeMethod', 'RepairTown.EditorTools.PrototypeBuilder.BuildWindows', '-logFile', $buildLog)
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Windows build failed; see $buildLog" }
}

# Name, then the game's own flags.
$shots = @(
    @('01-sehir-acilis',     @('--render-portrait-test')),
    @('02-sehir-gece',       @('--render-portrait-test', '--time', '0.92')),
    @('03-atolye-yakin',     @('--focus-shop', '0')),
    @('04-telefon-dukkani',  @('--render-endgame-test')),
    @('05-yonet-paneli',     @('--render-upgrades-test')),
    @('06-magaza',           @('--open', 'shop')),
    @('07-sandik-acilis',    @('--open', 'chest')),
    @('08-ustalar',          @('--open', 'workers')),
    @('09-logo',             @('--open', 'company')),
    @('10-arkadaslar',       @('--open', 'friends')),
    @('11-oduller',          @('--open', 'rewards')),
    @('12-ayarlar',          @('--render-settings-test')),
    @('13-hedefler',         @('--render-goals-test')),
    @('14-gece-yakin',       @('--focus-shop', '0', '--time', '0.92')),
    @('15-insaat-arsasi',    @('--focus-shop', '1')),
    @('16-sansli-sandiklar', @('--open', 'lucky')),
    @('17-parca-esle',       @('--open', 'match')),
    @('18-dukkan-insaati',   @('--open', 'building')),
    @('19-kasalar',          @('--open', 'till')),
    @('20-kum-saati',        @('--open', 'hourglass')),
    @('21-ikinci-el-kart',   @('--open', 'resale')),
    @('22-yenileme-insaati', @('--open', 'refit')),
    @('23-sehir-paneli',     @('--open', 'city')),
    @('24-magaza-elmas',     @('--open', 'store')),
    @('25-yonetici-satiri',  @('--open', 'upgrades')),
    @('26-oyun-salonu',      @('--open', 'arcade')),
    @('27-hizli-tamir',      @('--open', 'quickfix')),
    @('28-vida-avi',         @('--open', 'screw')),
    @('29-kablo-bagla',      @('--open', 'wire')),
    @('30-gunluk-odul',      @('--open', 'login')),
    @('31-elmas-sandik',     @('--open', 'diamondChest')),
    @('32-sandiklarim',      @('--open', 'shop')),
    @('33-hareket-atolye',   @('--focus-shop', '0', '--burst', '8')),
    @('34-hareket-insaat',   @('--open', 'refit', '--burst', '8')),
    @('35-hareket-sokak',    @('--render-portrait-test', '--burst', '8'))
)

$failed = @()
foreach ($shot in $shots) {
    $name = $shot[0]
    $flags = @($shot[1]) + @('--shot', $name, '-screen-width', '607', '-screen-height', '1080', '-screen-fullscreen', '0', '-logFile', (Join-Path $logs ('shot-' + $name + '.log')))
    $png = Join-Path $shotsIn ($name + '.png')
    if (Test-Path -LiteralPath $png) { Remove-Item -LiteralPath $png -Force }
    Get-ChildItem -LiteralPath $shotsIn -Filter ($name + '-*.png') -ErrorAction SilentlyContinue | Remove-Item -Force
    Write-Output "Capturing $name ..."
    $process = Start-Process -FilePath $exe -ArgumentList $flags -PassThru
    if (-not $process.WaitForExit(120000)) { $process.Kill(); $failed += $name; continue }
    if (Test-Path -LiteralPath $png) { Copy-Item -LiteralPath $png -Destination (Join-Path $shotsOut ($name + '.png')) -Force }
    else { $failed += $name }
    # Burst frames (name-02.png ...) for judging movement.
    Get-ChildItem -LiteralPath $shotsIn -Filter ($name + '-*.png') -ErrorAction SilentlyContinue | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $shotsOut $_.Name) -Force }
}

Write-Output ("Screens in " + $shotsOut)
if ($failed.Count -gt 0) { throw ("Missing screenshots: " + ($failed -join ', ')) }
