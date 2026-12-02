<#
.SYNOPSIS
    Encerra com seguranca a sessao do CupheadHallownest Browser Edition:
    rotaciona/invalida PINs pendentes, encerra o servidor MoonlightWeb e fecha o jogo.
#>
param(
    [switch]$KeepGameRunning
)

$ErrorActionPreference = "Continue"

$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

$mwProc = Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue
if ($mwProc) {
    if ($mwExe) {
        # Rotaciona PIN antes de encerrar para invalidar qualquer PIN compartilhado anteriormente
        & $mwExe --new-pin | Out-Null
    }
    Stop-Process -Name "MoonlightWeb" -Force -ErrorAction SilentlyContinue
    Write-Host "MoonlightWeb encerrado e sessoes de streaming finalizadas." -ForegroundColor Green
} else {
    Write-Host "MoonlightWeb ja estava parado." -ForegroundColor Yellow
}

if (-not $KeepGameRunning) {
    $hkProc = Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue
    if ($hkProc) {
        $hkProc | ForEach-Object { $_.CloseMainWindow() | Out-Null }
        Start-Sleep -Seconds 2
        Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Write-Host "CupheadHallownest encerrado." -ForegroundColor Green
    } else {
        Write-Host "CupheadHallownest ja estava encerrado." -ForegroundColor Yellow
    }
}

Write-Host "Encerramento concluido. Firewall, antivirus, backups e saves preservados." -ForegroundColor Cyan
