<#
.SYNOPSIS
    Executa CupheadHallownest v1.0.0 e MoonlightWeb v0.5.0 na sessao interativa da conta padrao
    isolada (CupheadStream), valida settings.json apos inicializacao, identifica o IPv4 da LAN
    real (ignorando VPNs/adaptadores virtuais) e cria convite Share com papel Gamer ou Viewer.
#>
param(
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [string]$ExpectedAccount = "CupheadStream",
    [string]$LanInterface = "",
    [ValidateSet("Gamer", "Viewer")][string]$GuestRole = "Gamer",
    [ValidateSet(3600, 14400, 28800, 86400, 172800)][int]$InviteTtlSeconds = 3600,
    [ValidateRange(2, 4)][int]$ShareSlot = 2,
    [switch]$CreateShareInvite,
    [switch]$SkipGameLaunch
)

$ErrorActionPreference = "Stop"

function Get-PrimaryLanIPv4 {
    param([string]$PreferredAlias)

    $excludedPattern = 'Loopback|vEthernet|Hyper-V|WSL|Docker|Tailscale|WireGuard|ZeroTier|OpenVPN|TAP-Windows|TUN|VPN|VirtualBox|VMware|Hamachi|Radmin|Bluetooth'
    $adapters = Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object {
        $_.Status -eq 'Up' -and
        $_.InterfaceDescription -notmatch $excludedPattern -and
        $_.Name -notmatch $excludedPattern
    }

    if ($PreferredAlias) {
        $chosen = $adapters | Where-Object { $_.Name -eq $PreferredAlias } | Select-Object -First 1
        if (-not $chosen) { throw "Interface LAN especificada nao encontrada ou inativa: '$PreferredAlias'" }
        $ip = Get-NetIPAddress -InterfaceIndex $chosen.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
            Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
            Select-Object -First 1
        if (-not $ip) { throw "Nenhum IPv4 valido encontrado na interface '$PreferredAlias'." }
        return [pscustomobject]@{ InterfaceAlias = $chosen.Name; Description = $chosen.InterfaceDescription; IPAddress = $ip.IPAddress }
    }

    # Seleciona via rota padrao (0.0.0.0/0) de menor metrica entre adaptadores fisicos LAN/Wi-Fi
    $validIndexes = @($adapters | Select-Object -ExpandProperty ifIndex)
    $defaultRoute = Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
        Where-Object { $validIndexes -contains $_.InterfaceIndex } |
        Sort-Object -Property RouteMetric, InterfaceMetric |
        Select-Object -First 1

    if (-not $defaultRoute) {
        throw "Nenhuma interface LAN/Wi-Fi fisica com rota padrao encontrada. Informe -LanInterface explicitamente."
    }

    $chosenAdapter = $adapters | Where-Object { $_.ifIndex -eq $defaultRoute.InterfaceIndex } | Select-Object -First 1
    $ip = Get-NetIPAddress -InterfaceIndex $chosenAdapter.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
        Select-Object -First 1

    if (-not $ip) { throw "Nenhum IPv4 valido encontrado na interface '$($chosenAdapter.Name)'." }
    return [pscustomobject]@{ InterfaceAlias = $chosenAdapter.Name; Description = $chosenAdapter.InterfaceDescription; IPAddress = $ip.IPAddress }
}

function Ensure-HardenedSettings {
    param([Parameter(Mandatory = $true)][string]$SettingsPath)
    $dir = Split-Path -Parent $SettingsPath
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    if (Test-Path -LiteralPath $SettingsPath -PathType Leaf) {
        $cfg = Get-Content -Path $SettingsPath -Raw | ConvertFrom-Json
    } else {
        $cfg = [pscustomobject]@{}
    }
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
        if ($cfg.PSObject.Properties.Name -contains $kv.Key) {
            $cfg.$($kv.Key) = $kv.Value
        } else {
            $cfg | Add-Member -NotePropertyName $kv.Key -NotePropertyValue $kv.Value
        }
    }
    $cfg | ConvertTo-Json -Depth 10 | Set-Content -Path $SettingsPath -Encoding UTF8
}

function Assert-HardenedSettings {
    param([Parameter(Mandatory = $true)][string]$SettingsPath)
    if (-not (Test-Path -LiteralPath $SettingsPath -PathType Leaf)) {
        throw "VALIDACAO FALHOU: settings.json nao encontrado em $SettingsPath"
    }
    $cfg = Get-Content -Path $SettingsPath -Raw | ConvertFrom-Json
    foreach ($key in @("internet_access_enabled", "remote_admin_enabled", "remote_admin_internet", "pair_request_internet", "viewer_mic_allowed", "share_guests_admin_windows")) {
        if ($cfg.$key -ne $false) {
            throw "VALIDACAO DE SEGURANCA FALHOU: '$key'=$($cfg.$key) em $SettingsPath (esperado: false)."
        }
    }
}

Write-Host "=== 1. VALIDACAO DE IDENTIDADE, PRIVILEGIOS E ISOLAMENTO DE SAVES ===" -ForegroundColor Cyan
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if ($isAdmin) {
    throw "SEGURANCA: Nao execute a sessao de streaming como Administrador! Faca logon na conta padrao '$ExpectedAccount'."
}
if ($env:USERNAME -ine $ExpectedAccount) {
    throw "SEGURANCA: Conta ativa='$env:USERNAME'. Faca logon na sessao interativa da conta padrao isolada '$ExpectedAccount' antes de iniciar."
}
if (-not [Environment]::UserInteractive) {
    throw "SEGURANCA: O jogo e a captura nativa D3D11 exigem sessao interativa da conta '$ExpectedAccount'."
}

$disposableSaveDir = Join-Path $env:USERPROFILE "AppData\LocalLow\Team Cherry\Hollow Knight"
Write-Host "Conta interativa validada: $env:USERNAME (padrao, nao-administradora)." -ForegroundColor Green
Write-Host "Perfil de save descartavel isolado: $disposableSaveDir" -ForegroundColor Green

$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$gameExe = Join-Path $GameRoot "Hollow Knight.exe"
if (-not $SkipGameLaunch -and -not (Test-Path -LiteralPath $gameExe -PathType Leaf)) {
    throw "Executavel do jogo nao encontrado em: $gameExe"
}

$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $mwExe) {
    throw "MoonlightWeb.exe nao encontrado. Execute Setup-BrowserEdition.ps1 primeiro."
}

Write-Host "`n=== 2. APLICACAO E VALIDACAO DE %APPDATA%\MoonlightWeb\MoonlightWeb\settings.json ===" -ForegroundColor Cyan
$settingsPath = Join-Path $env:APPDATA "MoonlightWeb\MoonlightWeb\settings.json"
Ensure-HardenedSettings -SettingsPath $settingsPath

# Reinicia MoonlightWeb na sessao interativa de CupheadStream para garantir leitura do settings.json endurecido
$existingMw = Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue
if ($existingMw) {
    $existingMw | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    Start-Sleep -Seconds 2
    Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
}

Start-Process -FilePath $mwExe -ArgumentList @("--autostart")
Start-Sleep -Seconds 4
Assert-HardenedSettings -SettingsPath $settingsPath
Write-Host "settings.json validado apos reinicializacao: $settingsPath" -ForegroundColor Green

Write-Host "`n=== 3. STATUS MOONLIGHTWEB & INTERFACE LAN ===" -ForegroundColor Cyan
& $mwExe --status
$lan = Get-PrimaryLanIPv4 -PreferredAlias $LanInterface
Write-Host "Interface LAN selecionada: $($lan.InterfaceAlias) ($($lan.Description)) -> $($lan.IPAddress)" -ForegroundColor Green

if (-not $SkipGameLaunch) {
    $hkProc = Get-Process -Name "Hollow Knight" -ErrorAction SilentlyContinue
    if (-not $hkProc) {
        Start-Process -FilePath $gameExe -WorkingDirectory $GameRoot
        Write-Host "CupheadHallownest v1.0.0 iniciado na sessao isolada '$env:USERNAME'." -ForegroundColor Green
    } else {
        Write-Host "CupheadHallownest ja esta em execucao." -ForegroundColor Yellow
    }
}

Write-Host "`n=== 4. CONVITE SHARE (PAPEL $GuestRole — SEM PIN GERAL / SEM DESKTOP / SEM FULL) ===" -ForegroundColor Cyan
Write-Host "NAO utilize --new-pin para convidados (o PIN geral concede acesso amplo ao host)." -ForegroundColor Yellow
if ($CreateShareInvite) {
    # Usa exclusivamente as rotas documentadas em docs/wiki/08-REST-API.md (v0.5.0) em https://localhost
    # Nota: certificado autoassinado local e validado apenas em loopback https://localhost
    $prevCallback = [System.Net.ServicePointManager]::ServerCertificateValidationCallback
    try {
        [System.Net.ServicePointManager]::ServerCertificateValidationCallback = {
            param($sender, $cert, $chain, $errors)
            return $sender.RequestUri.Host -eq "localhost"
        }
        $permBody = if ($GuestRole -eq "Gamer") {
            @{ gamepad = $true; keyboardMouse = $false; hid = $false } | ConvertTo-Json -Compress
        } else {
            @{ gamepad = $false; keyboardMouse = $false; hid = $false } | ConvertTo-Json -Compress
        }
        Invoke-RestMethod -Method Post -Uri "https://localhost/api/share/slots/$ShareSlot/permissions" `
            -ContentType "application/json" -Body $permBody | Out-Null

        $actBody = @{ ttl_secs = $InviteTtlSeconds } | ConvertTo-Json -Compress
        $invite = Invoke-RestMethod -Method Post -Uri "https://localhost/api/share/slots/$ShareSlot/activate" `
            -ContentType "application/json" -Body $actBody

        Write-Host "Slot $ShareSlot ativado com papel '$GuestRole' (TTL=${InviteTtlSeconds}s, keyboardMouse=false, hid=false)." -ForegroundColor Green
        Write-Host "Link do convidado: $($invite.url)" -ForegroundColor White
        Write-Host "PIN temporario do slot: $($invite.pin)" -ForegroundColor White
    } finally {
        [System.Net.ServicePointManager]::ServerCertificateValidationCallback = $prevCallback
    }
} else {
    Write-Host "1. Abra https://localhost nesta sessao '$env:USERNAME' e inicie a transmissao local do display com o jogo."
    Write-Host "2. Clique em 'Share' -> escolha o Slot 2 com papel 'Gamer' (somente gamepad) para o jogador ativo."
    Write-Host "3. Opcionalmente, adicione espectadores nos Slots 3-4 com papel 'Viewer' (sem entrada)."
    Write-Host "4. Ou execute novamente com -CreateShareInvite -GuestRole Gamer (ou Viewer) apos iniciar o stream local."
}

Write-Host "`n=== URL DE ACESSO PRIVADO NA REDE LOCAL ===" -ForegroundColor Green
Write-Host "Host local (admin): https://localhost"
Write-Host "Rede local (LAN):   https://$($lan.IPAddress)"
Write-Host "Qualidade alvo:     H.264 | 720p @ 60 FPS (fallback: 480p @ 30 FPS)"
Write-Host "Encerramento seguro: .\Stop-CupheadStream.ps1" -ForegroundColor Yellow
