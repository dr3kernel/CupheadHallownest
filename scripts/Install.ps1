<#
.SYNOPSIS
    Install.ps1 - Instala a DLL e os arquivos do mod na pasta do BepInEx do jogo.
.PARAMETER GameRoot
    Caminho da instalação do Hollow Knight com BepInEx.
#>
param (
    [string]$GameRoot = "C:\Users\andre\Games\CupheadHallownest-Test"
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RootDir = Split-Path -Parent $ScriptDir
$SourceDll = Join-Path $RootDir "bin\CupheadHallownest.dll"
$PluginTargetDir = Join-Path $GameRoot "BepInEx\plugins\CupheadHallownest"

Write-Host "=== [CupheadHallownest] Instalando Mod ===" -ForegroundColor Cyan
Write-Host "Origem: $SourceDll"
Write-Host "Destino: $PluginTargetDir"

if (-not (Test-Path $SourceDll)) {
    throw "DLL compilada não encontrada em: $SourceDll. Execute Build.ps1 primeiro."
}

if (-not (Test-Path $PluginTargetDir)) {
    New-Item -ItemType Directory -Path $PluginTargetDir -Force | Out-Null
}

Copy-Item $SourceDll (Join-Path $PluginTargetDir "CupheadHallownest.dll") -Force

# Copiar asset-root.txt se existir
$assetTxt = Join-Path $RootDir "asset-root.txt"
if (Test-Path $assetTxt) {
    Copy-Item $assetTxt (Join-Path $PluginTargetDir "asset-root.txt") -Force
}

$installedHash = (Get-FileHash (Join-Path $PluginTargetDir "CupheadHallownest.dll") -Algorithm SHA256).Hash
Write-Host "=== Instalação realizada com sucesso! ===" -ForegroundColor Green
Write-Host "SHA-256 no jogo: $installedHash" -ForegroundColor Yellow
