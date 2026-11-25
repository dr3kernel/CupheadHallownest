<#
.SYNOPSIS
    Run.ps1 - Inicia o Hollow Knight com flags seguras de janela e verifica a injeção do BepInEx.
.PARAMETER GameRoot
    Caminho da instalação do Hollow Knight.
#>
param (
    [string]$GameRoot = "C:\Users\andre\Games\CupheadHallownest-Test"
)

$ErrorActionPreference = "Stop"
$ExePath = Join-Path $GameRoot "Hollow Knight.exe"
$LogPath = Join-Path $GameRoot "BepInEx\LogOutput.log"

Write-Host "=== [CupheadHallownest] Inicializando jogo para validação ===" -ForegroundColor Cyan

# Termina instâncias existentes
Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1

if (-not (Test-Path $ExePath)) {
    throw "Executável não encontrado: $ExePath"
}

Write-Host "Iniciando: $ExePath em modo janela (1280x720)..."
$proc = Start-Process -FilePath $ExePath -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 720" -WorkingDirectory $GameRoot -PassThru

Write-Host "Processo iniciado. PID: $($proc.Id)" -ForegroundColor Green
Write-Host "Aguardando injeção do BepInEx..."

$injected = $false
for ($i = 0; $i -lt 20; $i++) {
    Start-Sleep -Seconds 1
    if (Test-Path $LogPath) {
        $logContent = Get-Content $LogPath -Raw -ErrorAction SilentlyContinue
        if ($logContent -match "Loading \[Cuphead Hallownest" -or $logContent -match "CH_READY") {
            $injected = $true
            Write-Host "BepInEx injetou o plugin com sucesso!" -ForegroundColor Green
            break
        }
    }
}

if (-not $injected) {
    Write-Warning "O plugin ainda não reportou inicialização no log. Verifique $LogPath."
}
