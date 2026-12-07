# Creates the Google Play upload keystore for Repair Town with Unity's bundled keytool.
# keytool asks for the passwords itself; they are never written to this script, the repo or a log.
# Keep the keystore and both passwords somewhere safe: every later update must be signed with the same key
# (Play App Signing can reset a lost upload key, but only through Play Console support).
# If the keystore already exists the script only reports it and stops: an existing upload key is never replaced.
[CmdletBinding()]
param(
    [string]$EditorPath = 'D:\Unity\Editors\6000.6.5f1\Editor\Unity.exe',
    [string]$KeystorePath = (Join-Path $env:USERPROFILE 'RepairTownSigning\repairtown-upload.keystore'),
    [string]$Alias = 'repairtown-upload',
    [string]$DistinguishedName = 'CN=Takosware, O=Takosware, C=TR',
    [switch]$NoPause
)

function Wait-BeforeClose {
    # A window opened with "Run with PowerShell" closes as soon as the script ends; keep it open to read the result.
    if (-not $NoPause -and [Environment]::UserInteractive) { [void](Read-Host 'Kapatmak için Enter') }
}

$ErrorActionPreference = 'Stop'
try {
    if (Test-Path -LiteralPath $KeystorePath) {
        Write-Host "Yükleme anahtarı zaten var: $KeystorePath" -ForegroundColor Green
        Write-Host 'Yeni anahtar üretilmedi; mevcut anahtar Play paketlerini imzalamak için kullanılıyor.'
        Wait-BeforeClose
        return
    }
    $keytool = Join-Path (Split-Path -Parent $EditorPath) 'Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe'
    if (-not (Test-Path -LiteralPath $keytool -PathType Leaf)) { throw "keytool not found: $keytool (install Android Build Support for this Unity version)" }
    $repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path.TrimEnd('\') + '\'
    if ([IO.Path]::GetFullPath($KeystorePath).StartsWith($repoRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Keep the keystore outside the repository.'
    }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $KeystorePath) | Out-Null

    Write-Host "keytool will now ask for a keystore password (twice) and may ask for a key password." -ForegroundColor Cyan
    & $keytool -genkeypair -v -storetype PKCS12 -keystore $KeystorePath -alias $Alias -keyalg RSA -keysize 2048 -validity 10000 -dname $DistinguishedName
    if ($LASTEXITCODE -ne 0) { throw "keytool failed with exit code $LASTEXITCODE" }

    Write-Host ''
    Write-Host "Keystore: $KeystorePath" -ForegroundColor Green
    Write-Host "Alias:    $Alias"
    Write-Host 'Next: Unity > Edit > Project Settings > Player > Android > Publishing Settings >'
    Write-Host '      Custom Keystore, select this file, type the passwords, pick the alias.'
    Write-Host '      Then: Repair Town > Build Android Store Bundle (AAB).'
}
catch {
    Write-Host "HATA: $($_.Exception.Message)" -ForegroundColor Red
    Wait-BeforeClose
    exit 1
}
Wait-BeforeClose
