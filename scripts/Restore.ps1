<#
.SYNOPSIS
    Restore.ps1 - Remove arquivos legados de automação da instalação indicada.
.PARAMETER GameRoot
    Caminho da instalação do jogo.
#>
param (
    [Parameter(Mandatory = $true)][string]$GameRoot
)

$ErrorActionPreference = "Stop"
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path

Write-Host "=== [CupheadHallownest] Executando restauração e limpeza segura ===" -ForegroundColor Cyan

# Remove arquivos transitórios de automação
$tempFiles = @("skip_opening_video.txt", "auto_start_slot3.txt")
foreach ($tf in $tempFiles) {
    $p = Join-Path $GameRoot $tf
    if (Test-Path $p) {
        Remove-Item $p -Force -ErrorAction SilentlyContinue
        Write-Host "Removido arquivo de automação: $tf" -ForegroundColor Gray
    }
}

Write-Host "=== Limpeza de arquivos de automação concluída ===" -ForegroundColor Green
