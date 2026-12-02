<#
.SYNOPSIS
    Inicia CupheadHallownest v1.0.0 e MoonlightWeb v0.5.0 na sessao interativa da conta padrao
    isolada (CupheadStream), valida settings.json apos reinicio e exibe a URL privada LAN para
    uso do painel oficial Share (exclusivamente Gamer e Viewer).
#>
param(
    [string]$StreamGameRoot = "D:\CupheadHallownest-Stream",
    [string]$ExpectedAccount = "CupheadStream",
    [string]$LanInterface = "",
    [switch]$SkipGameLaunch
)

$ErrorActionPreference = "Stop"

function Get-PrimaryLanIPv4 {
    param([string]$PreferredAlias)
    $excluded = 'Loopback|vEthernet|Hyper-V|WSL|Docker|Tailscale|WireGuard|ZeroTier|OpenVPN|TAP-Windows|TUN|VPN|VirtualBox|VMware|Hamachi|Radmin|Bluetooth'
    $adapters = Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object {
        $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch $excluded -and $_.Name -notmatch $excluded
    }
    if ($PreferredAlias) {
        $chosen = $adapters | Where-Object { $_.Name -eq $PreferredAlias } | Select-Object -First 1
        if (-not $chosen) { throw "Interface LAN nao encontrada/inativa: '$PreferredAlias'" }
    } else {
        $validIdx = @($adapters | Select-Object -ExpandProperty ifIndex)
        $route = Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
            Where-Object { $validIdx -contains $_.InterfaceIndex } |
            Sort-Object -Property RouteMetric, InterfaceMetric | Select-Object -First 1
        if (-not $route) { throw "Nenhuma interface LAN/Wi-Fi fisica com rota padrao. Informe -LanInterface." }
        $chosen = $adapters | Where-Object { $_.ifIndex -eq $route.InterfaceIndex } | Select-Object -First 1
    }
    $ip = Get-NetIPAddress -InterfaceIndex $chosen.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } | Select-Object -First 1
    if (-not $ip) { throw "Nenhum IPv4 valido em '$($chosen.Name)'." }
    return [pscustomobject]@{ InterfaceAlias = $chosen.Name; IPAddress = $ip.IPAddress }
}

function Ensure-And-Verify-Settings {
    param([string]$SettingsPath, [string]$MwExe)
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $SettingsPath) | Out-Null
    $cfg = if (Test-Path -LiteralPath $SettingsPath -PathType Leaf) {
        Get-Content -Path $SettingsPath -Raw | ConvertFrom-Json
    } else { [pscustomobject]@{} }
    $required = [ordered]@{
        internet_access_enabled    = $false
        remote_admin_enabled       = $false
        remote_admin_internet      = $false
        pair_request_internet      = $false
        viewer_mic_allowed         = $false
        share_guests_admin_windows = $false
        share_in_booth_mode        = $false
    }
    foreach ($kv in $required.GetEnumerator()) {
        if ($cfg.PSObject.Properties.Name -contains $kv.Key) { $cfg.$($kv.Key) = $kv.Value }
        else { $cfg | Add-Member -NotePropertyName $kv.Key -NotePropertyValue $kv.Value }
    }
    $cfg | ConvertTo-Json -Depth 10 | Set-Content -Path $SettingsPath -Encoding UTF8

    Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Start-Process -FilePath $MwExe -ArgumentList @("--autostart")
    Start-Sleep -Seconds 4

    $reloaded = Get-Content -Path $SettingsPath -Raw | ConvertFrom-Json
    foreach ($k in @("internet_access_enabled", "remote_admin_enabled", "share_guests_admin_windows")) {
        if ($reloaded.$k -ne $false) { throw "SEGURANCA: '$k'=$($reloaded.$k) apos reinicio." }
    }
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if ($isAdmin) { throw "SEGURANCA: Nao execute como Administrador. Use a sessao interativa de '$ExpectedAccount'." }
if ($env:USERNAME -ine $ExpectedAccount) { throw "SEGURANCA: Conta ativa='$env:USERNAME'. Entre como '$ExpectedAccount'." }
if (-not [Environment]::UserInteractive) { throw "SEGURANCA: Sessao interativa obrigatoria." }

$StreamGameRoot = (Resolve-Path -LiteralPath $StreamGameRoot).Path
$gameExe = Join-Path $StreamGameRoot "Hollow Knight.exe"
if (-not $SkipGameLaunch -and -not (Test-Path -LiteralPath $gameExe -PathType Leaf)) {
    throw "Executavel nao encontrado: $gameExe"
}

$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $mwExe) { throw "MoonlightWeb.exe nao encontrado." }

$settingsPath = Join-Path $env:APPDATA "MoonlightWeb\MoonlightWeb\settings.json"
Ensure-And-Verify-Settings -SettingsPath $settingsPath -MwExe $mwExe

$lan = Get-PrimaryLanIPv4 -PreferredAlias $LanInterface
if (-not $SkipGameLaunch -and -not (Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue)) {
    Start-Process -FilePath $gameExe -WorkingDirectory $StreamGameRoot
}

Write-Host "=== CUPHEADHALLOWNEST BROWSER EDITION ATIVO ===" -ForegroundColor Green
Write-Host "Conta isolada:   $env:USERNAME (padrao, save descartavel em $env:USERPROFILE\AppData\LocalLow\Team Cherry\Hollow Knight)"
Write-Host "settings.json:   $settingsPath (LAN-only validado)"
Write-Host "Host local:      https://localhost"
Write-Host "Rede local LAN:  https://$($lan.IPAddress) ($($lan.InterfaceAlias))"
Write-Host ""
Write-Host "INSTRUCOES DE COMPARTILHAMENTO (PAINEL OFICIAL SHARE):" -ForegroundColor Cyan
Write-Host "  1. Abra https://localhost neste PC e inicie o stream (H.264, 720p/60 FPS; fallback 480p/30 FPS)."
Write-Host "  2. Clique em 'Share' -> convide o jogador ativo com papel 'Gamer' (somente gamepad)."
Write-Host "  3. Espectadores adicionais: somente papel 'Viewer'. NUNCA conceda 'Desktop' ou 'Full'."
Write-Host "  4. Para revogar convidados: use o botao de revogacao no painel Share ou execute .\Stop-CupheadStream.ps1."
