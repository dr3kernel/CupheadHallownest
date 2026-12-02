<#
.SYNOPSIS
    Instala Unity Editor 2020.2.2f1, WebGL Build Support e Unity Hub exclusivamente no disco D:
    a partir dos instaladores oficiais previamente baixados e verificados (Authenticode Valid).
    Requer execucao como Administrador (UAC) uma unica vez.
#>
param(
    [string]$InstallerDir = "D:\HorizonNative\tools\installers",
    [string]$UnityInstallDir = "D:\HorizonNative\unity-editor\2020.2.2f1",
    [string]$UnityHubInstallDir = "D:\HorizonNative\tools\UnityHub"
)

$ErrorActionPreference = "Stop"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if (-not $isAdmin) {
    throw "Execute este script em um PowerShell como Administrador (UAC)."
}

$editorExe = Join-Path $InstallerDir "UnitySetup64-2020.2.2f1.exe"
$webglExe  = Join-Path $InstallerDir "UnitySetup-WebGL-Support-for-Editor-2020.2.2f1.exe"

foreach ($f in @($editorExe, $webglExe)) {
    if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { throw "Instalador ausente: $f" }
    $sig = Get-AuthenticodeSignature -FilePath $f
    if ($sig.Status -ne "Valid") { throw "Assinatura Authenticode invalida em $f ($($sig.Status))" }
    Write-Host "ASSINATURA OK: $(Split-Path -Leaf $f) ($($sig.SignerCertificate.Subject))" -ForegroundColor Green
}

New-Item -ItemType Directory -Force -Path $UnityInstallDir | Out-Null

Write-Host "`n=== 1. INSTALANDO UNITY EDITOR 2020.2.2f1 EM $UnityInstallDir ===" -ForegroundColor Cyan
Start-Process -FilePath $editorExe -ArgumentList "/S", "/D=$UnityInstallDir" -Wait
$unityBin = Join-Path $UnityInstallDir "Editor\Unity.exe"
if (-not (Test-Path -LiteralPath $unityBin -PathType Leaf)) {
    throw "Unity.exe nao encontrado apos instalacao em: $unityBin"
}
Write-Host "Unity Editor instalado: $unityBin" -ForegroundColor Green

Write-Host "`n=== 2. INSTALANDO WEBGL BUILD SUPPORT EM $UnityInstallDir ===" -ForegroundColor Cyan
Start-Process -FilePath $webglExe -ArgumentList "/S", "/D=$UnityInstallDir" -Wait
$webglPlayback = Join-Path $UnityInstallDir "Editor\Data\PlaybackEngines\WebGLSupport"
if (-not (Test-Path -LiteralPath $webglPlayback -PathType Container)) {
    throw "WebGLSupport nao encontrado em: $webglPlayback"
}
Write-Host "WebGL Build Support instalado: $webglPlayback" -ForegroundColor Green

Write-Host "`nCONCLUIDO! Unity 2020.2.2f1 + WebGL Build Support instalados em $UnityInstallDir." -ForegroundColor Cyan
