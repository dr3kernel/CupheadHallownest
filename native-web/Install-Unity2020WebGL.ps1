<#
.SYNOPSIS
    Instala Unity Editor 2020.2.2f1, WebGL Build Support (no disco D:) e Unity Hub 4.0.2
    a partir dos instaladores oficiais previamente baixados em D:\HorizonNative\tools\installers.
    Valida SHA-256, assinatura Authenticode (Valid + fabricante Unity Technologies) e ExitCode == 0.
    Requer execucao como Administrador (UAC) uma unica vez.
#>
param(
    [string]$InstallerDir = "D:\HorizonNative\tools\installers",
    [string]$UnityInstallDir = "D:\HorizonNative\unity-editor\2020.2.2f1",
    [switch]$SkipUnityHub
)

$ErrorActionPreference = "Stop"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if (-not $isAdmin) {
    throw "Execute este script em um PowerShell como Administrador (UAC)."
}

function Assert-VerifiedInstaller {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [Parameter(Mandatory = $true)][string]$ExpectedSha256,
        [Parameter(Mandatory = $true)][string]$ExpectedPublisherRegex
    )
    if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) {
        throw "Instalador ausente: $FilePath"
    }
    $actualHash = (Get-FileHash -Path $FilePath -Algorithm SHA256).Hash
    if ($actualHash -ne $ExpectedSha256) {
        throw "SHA-256 divergente em $(Split-Path -Leaf $FilePath)! Esperado=$ExpectedSha256 Atual=$actualHash"
    }
    $sig = Get-AuthenticodeSignature -FilePath $FilePath
    if ($sig.Status -ne "Valid") {
        throw "Assinatura Authenticode invalida em $(Split-Path -Leaf $FilePath): $($sig.Status)"
    }
    $subject = $sig.SignerCertificate.Subject
    if ($subject -notmatch $ExpectedPublisherRegex) {
        throw "Fabricante inesperado em $(Split-Path -Leaf $FilePath): $subject"
    }
    Write-Host "VERIFICADO: $(Split-Path -Leaf $FilePath) | SHA256=OK | Sig=Valid | Publisher=$($sig.SignerCertificate.GetNameInfo('SimpleName', $false))" -ForegroundColor Green
}

function Invoke-VerifiedInstaller {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [Parameter(Mandatory = $true)][string]$Label
    )
    Write-Host "`n=== INSTALANDO: $Label ===" -ForegroundColor Cyan
    $proc = Start-Process -FilePath $FilePath -ArgumentList $Arguments -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        throw "Instalador '$Label' falhou com ExitCode=$($proc.ExitCode)."
    }
    Write-Host "OK: $Label concluido com ExitCode=0." -ForegroundColor Green
}

$editorExe = Join-Path $InstallerDir "UnitySetup64-2020.2.2f1.exe"
$webglExe  = Join-Path $InstallerDir "UnitySetup-WebGL-Support-for-Editor-2020.2.2f1.exe"
$hubExe    = Join-Path $InstallerDir "UnityHubSetup.exe"

Write-Host "=== 1. VALIDACAO DE HASHES E ASSINATURAS DIGITAIS ===" -ForegroundColor Cyan
Assert-VerifiedInstaller -FilePath $editorExe `
    -ExpectedSha256 "F2EFA6BF3928860F490761DCF9B2D309456F50648A514F7BF7BB23550389E731" `
    -ExpectedPublisherRegex "O=Unity Technologies Aps"

Assert-VerifiedInstaller -FilePath $webglExe `
    -ExpectedSha256 "F6418D0F58A1802098FC0CD52E25CB049EECF8A67F2910A46095D69748A48D77" `
    -ExpectedPublisherRegex "O=Unity Technologies Aps"

if (-not $SkipUnityHub) {
    Assert-VerifiedInstaller -FilePath $hubExe `
        -ExpectedSha256 "4B8F119261515F80C4D9B8AA78ED1C74C1F09281CBBF66F994224FB8C55EE56C" `
        -ExpectedPublisherRegex "O=Unity Technologies SF"
}

New-Item -ItemType Directory -Force -Path $UnityInstallDir | Out-Null

Invoke-VerifiedInstaller -FilePath $editorExe -Arguments @("/S", "/D=$UnityInstallDir") -Label "Unity Editor 2020.2.2f1 (D:)"
$unityBin = Join-Path $UnityInstallDir "Editor\Unity.exe"
if (-not (Test-Path -LiteralPath $unityBin -PathType Leaf)) {
    throw "Unity.exe nao encontrado apos instalacao em: $unityBin"
}

Invoke-VerifiedInstaller -FilePath $webglExe -Arguments @("/S", "/D=$UnityInstallDir") -Label "WebGL Build Support 2020.2.2f1 (D:)"
$webglPlayback = Join-Path $UnityInstallDir "Editor\Data\PlaybackEngines\WebGLSupport"
if (-not (Test-Path -LiteralPath $webglPlayback -PathType Container)) {
    throw "WebGLSupport nao encontrado apos instalacao em: $webglPlayback"
}

if (-not $SkipUnityHub) {
    Invoke-VerifiedInstaller -FilePath $hubExe -Arguments @("/S") -Label "Unity Hub 4.0.2"
}

Write-Host "`n=== INSTALACAO CONCLUIDA COM SUCESSO ===" -ForegroundColor Green
Write-Host "Unity Editor:  $unityBin"
Write-Host "WebGL Support: $webglPlayback"
Write-Host "PROXIMO PASSO: Abra o Unity Hub, faca login com sua conta Unity ID para ativar a licenca gratuita Personal e avise o agente." -ForegroundColor Cyan
