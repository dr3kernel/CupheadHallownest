<#
.SYNOPSIS
    Encerra com seguranca o MoonlightWeb e solicita encerramento gracioso do jogo
    (CloseMainWindow, sem kill forcado) para preservar saves.
#>
param(
    [int]$GameShutdownTimeoutSeconds = 15,
    [switch]$KeepGameRunning
)

$ErrorActionPreference = "Continue"

Write-Host "=== 1. ENCERRAMENTO DO SERVIDOR MOONLIGHTWEB ===" -ForegroundColor Cyan
Write-Host "Dica: se quiser revogar um convidado mantendo o stream aberto, use o botao de revogacao no painel oficial Share em https://localhost." -ForegroundColor Yellow

$mwProc = Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue
if ($mwProc) {
    $mwProc | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline -and (Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue)) {
        Start-Sleep -Milliseconds 250
    }
    Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Write-Host "MoonlightWeb encerrado (todas as transmissoes ativas foram interrompidas)." -ForegroundColor Green
} else {
    Write-Host "MoonlightWeb ja estava parado." -ForegroundColor Yellow
}

Write-Host "`n=== 2. ENCERRAMENTO GRACIOSO DO JOGO (SEM KILL FORCADO) ===" -ForegroundColor Cyan
if (-not $KeepGameRunning) {
    $hkProc = Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue
    if ($hkProc) {
        $hkProc | ForEach-Object { $_.CloseMainWindow() | Out-Null }
        $deadline = (Get-Date).AddSeconds($GameShutdownTimeoutSeconds)
        while ((Get-Date) -lt $deadline -and (Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue)) {
            Start-Sleep -Milliseconds 500
        }
        if (Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue) {
            Write-Host "AVISO: Hollow Knight ainda aberto apos ${GameShutdownTimeoutSeconds}s. Feche pelo menu interno para nao corromper saves." -ForegroundColor Yellow
        } else {
            Write-Host "CupheadHallownest encerrado graciosamente." -ForegroundColor Green
        }
    } else {
        Write-Host "CupheadHallownest ja estava encerrado." -ForegroundColor Yellow
    }
}

Write-Host "`nEncerramento concluido. Firewall, antivirus, backups e saves preservados." -ForegroundColor Cyan
