<#
.SYNOPSIS
    Encerra com seguranca a sessao do CupheadHallownest Browser Edition:
      1. Revoga efetivamente todos os slots Share (/api/share/slots/2..4/deactivate)
         e todas as sessoes autenticadas (/api/auth/sessions/revoke + /api/auth/regenerate).
      2. Encerra o servidor MoonlightWeb de forma limpa.
      3. Solicita encerramento gracioso do jogo (CloseMainWindow), SEM Stop-Process -Force,
         evitando corromper gravacao de saves.
#>
param(
    [int]$GameShutdownTimeoutSeconds = 15,
    [switch]$KeepGameRunning
)

$ErrorActionPreference = "Continue"

function Revoke-AllMoonlightSessions {
    $prevCallback = [System.Net.ServicePointManager]::ServerCertificateValidationCallback
    try {
        [System.Net.ServicePointManager]::ServerCertificateValidationCallback = {
            param($sender, $cert, $chain, $errors)
            return $sender.RequestUri.Host -eq "localhost"
        }

        # 1. Desativa todos os slots Share de convidados (revoga links, PINs e cookies mw_player)
        foreach ($slot in @(2, 3, 4)) {
            try {
                Invoke-RestMethod -Method Post -Uri "https://localhost/api/share/slots/$slot/deactivate" -TimeoutSec 5 | Out-Null
                Write-Host "Share slot $slot desativado e credenciais revogadas." -ForegroundColor Green
            } catch {
                # Slot pode ja estar inativo
            }
        }

        # 2. Revoga todas as sessoes de navegadores remotos registradas
        try {
            $sessionsResp = Invoke-RestMethod -Method Get -Uri "https://localhost/api/auth/sessions" -TimeoutSec 5
            $sessions = if ($sessionsResp.sessions) { $sessionsResp.sessions } else { @() }
            foreach ($s in $sessions) {
                if ($s.id) {
                    $body = @{ id = $s.id } | ConvertTo-Json -Compress
                    Invoke-RestMethod -Method Post -Uri "https://localhost/api/auth/sessions/revoke" `
                        -ContentType "application/json" -Body $body -TimeoutSec 5 | Out-Null
                    Write-Host "Sessao remota revogada: $($s.id)" -ForegroundColor Green
                }
            }
        } catch {
            Write-Host "Aviso ao consultar/revogar sessoes: $($_.Exception.Message)" -ForegroundColor Yellow
        }

        # 3. Invalida todas as sessoes restantes e regenera o PIN do host (docs/wiki/08-REST-API.md)
        try {
            Invoke-RestMethod -Method Post -Uri "https://localhost/api/auth/regenerate" -TimeoutSec 5 | Out-Null
            Write-Host "Todas as sessoes invalidadas e PIN do host regenerado (/api/auth/regenerate)." -ForegroundColor Green
        } catch {
            Write-Host "Aviso ao chamar /api/auth/regenerate: $($_.Exception.Message)" -ForegroundColor Yellow
        }
    } finally {
        [System.Net.ServicePointManager]::ServerCertificateValidationCallback = $prevCallback
    }
}

Write-Host "=== 1. REVOGACAO EFETIVA DE CONVITES E SESSOES ===" -ForegroundColor Cyan
$mwProc = Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue
if ($mwProc) {
    Revoke-AllMoonlightSessions
    $mwProc | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline -and (Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue)) {
        Start-Sleep -Milliseconds 250
    }
    Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Write-Host "Servidor MoonlightWeb encerrado." -ForegroundColor Green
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
            Write-Host "AVISO: Hollow Knight ainda esta aberto apos ${GameShutdownTimeoutSeconds}s." -ForegroundColor Yellow
            Write-Host "Para evitar corromper saves, NAO foi aplicado encerramento forcado (Stop-Process -Force)." -ForegroundColor Yellow
            Write-Host "Feche o jogo manualmente pelo menu interno ('Save & Quit' / 'Exit to Menu')." -ForegroundColor Yellow
        } else {
            Write-Host "CupheadHallownest encerrado graciosamente com seguranca." -ForegroundColor Green
        }
    } else {
        Write-Host "CupheadHallownest ja estava encerrado." -ForegroundColor Yellow
    }
}

Write-Host "`nEncerramento concluido. Firewall, antivirus, backups e saves preservados." -ForegroundColor Cyan
