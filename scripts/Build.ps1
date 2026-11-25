<#
.SYNOPSIS
    Build.ps1 - Compila o projeto CupheadHallownest v1.4 em Release.
.PARAMETER Configuration
    Configuração de build (padrão: Release).
.PARAMETER GameRoot
    Caminho da instalação de teste do Hollow Knight.
#>
param (
    [string]$Configuration = "Release",
    [string]$GameRoot = "C:\Users\andre\Games\CupheadHallownest-Test"
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RootDir = Split-Path -Parent $ScriptDir
$ProjPath = Join-Path $RootDir "src\CupheadHallownest.csproj"
$BinDir = Join-Path $RootDir "bin"

Write-Host "=== [CupheadHallownest] Iniciando compilação ($Configuration) ===" -ForegroundColor Cyan
Write-Host "Projeto: $ProjPath"
Write-Host "GameRoot: $GameRoot"

if (-not (Test-Path $ProjPath)) {
    throw "Arquivo de projeto não encontrado: $ProjPath"
}

if (-not (Test-Path $BinDir)) {
    New-Item -ItemType Directory -Path $BinDir -Force | Out-Null
}

$buildCmd = "dotnet build `"$ProjPath`" -c $Configuration -p:GameRoot=`"$GameRoot`""
Write-Host "Executando: $buildCmd" -ForegroundColor Gray
Invoke-Expression $buildCmd

$builtDll = Join-Path $RootDir "src\bin\$Configuration\netstandard2.0\CupheadHallownest.dll"
$targetDll = Join-Path $BinDir "CupheadHallownest.dll"

if (Test-Path $builtDll) {
    Copy-Item $builtDll $targetDll -Force
    $hash = (Get-FileHash $targetDll -Algorithm SHA256).Hash
    Write-Host "=== Compilação concluída com sucesso! ===" -ForegroundColor Green
    Write-Host "Destino: $targetDll"
    Write-Host "SHA-256: $hash" -ForegroundColor Yellow
} else {
    throw "DLL resultante não encontrada em: $builtDll"
}
