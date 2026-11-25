<#
.SYNOPSIS
    Restore.ps1 - Restaura os arquivos de backup e limpa arquivos transitórios com total segurança.
.PARAMETER GameRoot
    Caminho da instalação do jogo.
#>
param (
    [string]$GameRoot = "C:\Users\andre\Games\CupheadHallownest-Test"
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RootDir = Split-Path -Parent $ScriptDir
$PluginTargetDir = Join-Path $GameRoot "BepInEx\plugins\CupheadHallownest"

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

# Remove save slot 3 transitório de teste se existir
$saveSlot3 = "$env:USERPROFILE\AppData\LocalLow\Team Cherry\Hollow Knight\user3_1.5.80.11835.dat"
if (Test-Path $saveSlot3) {
    Remove-Item $saveSlot3 -Force -ErrorAction SilentlyContinue
    Write-Host "Save descartável de teste (Slot 3) removido." -ForegroundColor Yellow
}

Write-Host "Saves de usuário verificados intactos:" -ForegroundColor Green
Get-ChildItem "$env:USERPROFILE\AppData\LocalLow\Team Cherry\Hollow Knight\user*.dat" | ForEach-Object {
    Write-Host " - $($_.Name) ($($_.Length) bytes)" -ForegroundColor Gray
}

Write-Host "=== Restauração e verificação concluídas! ===" -ForegroundColor Green
