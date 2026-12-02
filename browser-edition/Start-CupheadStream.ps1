<#
.SYNOPSIS
    Inicia o CupheadHallownest v1.0.0 e o servidor MoonlightWeb em modo LAN privada,
    gera um PIN temporario de 6 digitos e exibe a URL privada de acesso local.
#>
param(
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [switch]$BoothModeNoAdmin,
    [switch]$SkipGameLaunch
)

$ErrorActionPreference = "Stop"

$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

if (-not $mwExe) {
    throw "MoonlightWeb.exe nao encontrado. Execute primeiro .\Setup-BrowserEdition.ps1 como Administrador."
}

$gameExe = Join-Path $GameRoot "Hollow Knight.exe"
if (-not $SkipGameLaunch -and -not (Test-Path -LiteralPath $gameExe -PathType Leaf)) {
    throw "Executavel do jogo nao encontrado em: $gameExe"
}

# 1. Garante MoonlightWeb ativo (sem abrir admin remoto)
$mwProc = Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue
if (-not $mwProc) {
    $args = @("--autostart")
    if ($BoothModeNoAdmin) { $args += "--noadmin" }
    Start-Process -FilePath $mwExe -ArgumentList $args
    Start-Sleep -Seconds 3
}

# 2. Inicia CupheadHallownest v1.0.0 se nao estiver aberto
if (-not $SkipGameLaunch) {
    $hkProc = Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue
    if (-not $hkProc) {
        Start-Process -FilePath $gameExe -WorkingDirectory $GameRoot
        Write-Host "CupheadHallownest v1.0.0 iniciado." -ForegroundColor Green
    } else {
        Write-Host "CupheadHallownest ja esta em execucao." -ForegroundColor Yellow
    }
}

# 3. Exibe status e gera novo PIN temporario de uso unico
Write-Host "`n=== STATUS MOONLIGHTWEB ===" -ForegroundColor Cyan
& $mwExe --status

Write-Host "`n=== NOVO PIN TEMPORARIO (USO UNICO) ===" -ForegroundColor Cyan
& $mwExe --new-pin

$lanIp = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object {
    $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' -and $_.InterfaceAlias -notlike '*vEthernet*'
} | Select-Object -First 1 -ExpandProperty IPAddress)

Write-Host "`n=== ACESSO PRIVADO NA REDE LOCAL ===" -ForegroundColor Green
Write-Host "Navegador local (host/admin): https://localhost"
if ($lanIp) {
    Write-Host "Celular / PC na mesma rede Wi-Fi: https://$lanIp"
}
Write-Host "Perfil recomendado no navegador: H.264 | 720p @ 60 FPS (fallback: 480p @ 30 FPS)"
Write-Host "Papel para convidado jogador (1 ativo): Gamer (somente gamepad, sem desktop/admin/clipboard)"
Write-Host "Papel para espectadores: Viewer"
Write-Host "Para encerrar tudo com seguranca: .\Stop-CupheadStream.ps1" -ForegroundColor Yellow
