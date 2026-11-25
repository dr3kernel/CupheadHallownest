<#
.SYNOPSIS
    Collect.ps1 - Coleta logs, evidências e relatórios de profiling do jogo.
.PARAMETER GameRoot
    Caminho da instalação do jogo.
#>
param (
    [string]$GameRoot = "C:\Users\andre\Games\CupheadHallownest-Test"
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RootDir = Split-Path -Parent $ScriptDir
$EvidenceDir = Join-Path $RootDir "evidence"
$LogSource = Join-Path $GameRoot "BepInEx\LogOutput.log"
$LogTarget = Join-Path $EvidenceDir "LogOutput_runtime.log"

if (-not (Test-Path $EvidenceDir)) {
    New-Item -ItemType Directory -Path $EvidenceDir -Force | Out-Null
}

Write-Host "=== [CupheadHallownest] Coletando logs e evidências ===" -ForegroundColor Cyan

if (Test-Path $LogSource) {
    Copy-Item $LogSource $LogTarget -Force
    Write-Host "Log coletado em: $LogTarget" -ForegroundColor Green
} else {
    Write-Warning "Log não encontrado em: $LogSource"
}

$evidenceFiles = Get-ChildItem $EvidenceDir -Include *.png,*.log,*.csv -Recurse
Write-Host "Total de arquivos de evidência: $($evidenceFiles.Count)" -ForegroundColor Yellow
$evidenceFiles | ForEach-Object { Write-Host " - $($_.Name) ($([math]::Round($_.Length/1KB, 1)) KB)" }
