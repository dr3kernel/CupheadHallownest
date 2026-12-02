<#
.SYNOPSIS
    Configura o ambiente isolado do CupheadHallownest Browser Edition (MoonlightWeb v0.5.0).
    Requer execucao como Administrador (UAC) para criar conta padrao isolada, instalar
    MoonlightWeb + ViGEmBus e aplicar regra de Firewall restrita a rede local (Private/LocalSubnet).
#>
param(
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [string]$InstallerPath = "$env:USERPROFILE\Downloads\MoonlightWeb-Stage\MoonlightWeb-installer-0.5.0-win-x64.exe",
    [string]$ExpectedSha256 = "E859AACEFB347FD786152189300678ADDE46ED3DAFA6D632DB83E7B805060485",
    [string]$StreamAccount = "CupheadStream",
    [switch]$SkipAccountCreation,
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if (-not $isAdmin) {
    throw "Este script requer privilegios de Administrador (UAC). Execute o PowerShell como Administrador e rode novamente."
}

Write-Host "=== 1. VERIFICACAO DE INTEGRIDADE DO INSTALADOR ===" -ForegroundColor Cyan
if (-not $SkipInstaller) {
    if (-not (Test-Path -LiteralPath $InstallerPath -PathType Leaf)) {
        throw "Instalador nao encontrado em: $InstallerPath"
    }
    $actual = (Get-FileHash -Path $InstallerPath -Algorithm SHA256).Hash
    if ($actual -ne $ExpectedSha256) {
        throw "SHA-256 divergente! Esperado=$ExpectedSha256 Atual=$actual. Instalacao abortada."
    }
    Write-Host "SHA-256 verificado com sucesso: $actual" -ForegroundColor Green
}

Write-Host "`n=== 2. CONTA WINDOWS ISOLADA ($StreamAccount) ===" -ForegroundColor Cyan
if (-not $SkipAccountCreation) {
    $existing = Get-LocalUser -Name $StreamAccount -ErrorAction SilentlyContinue
    if (-not $existing) {
        $pwd = Read-Host "Defina uma senha forte para a conta padrao isolada '$StreamAccount'" -AsSecureString
        New-LocalUser -Name $StreamAccount -Password $pwd -FullName "CupheadHallownest Stream Sandbox" `
            -Description "Conta padrao isolada (nao-administradora) para streaming local do CupheadHallownest" `
            -PasswordNeverExpires:$false | Out-Null
        Add-LocalGroupMember -Group "Users" -Member $StreamAccount -ErrorAction SilentlyContinue
        Write-Host "Conta padrao '$StreamAccount' criada (sem privilegios de Administrador)." -ForegroundColor Green
    } else {
        Write-Host "Conta '$StreamAccount' ja existe." -ForegroundColor Yellow
    }

    # Garante que a conta isolada NAO pertence ao grupo Administrators
    $admins = Get-LocalGroupMember -Group "Administrators" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name
    if ($admins -match "\\$StreamAccount$") {
        throw "SEGURANCA: A conta '$StreamAccount' pertence a Administrators! Remova-a antes de continuar."
    }

    # Concede acesso de leitura/execucao somente ao diretorio isolado do jogo (sem acesso a perfis pessoais)
    if (Test-Path -LiteralPath $GameRoot) {
        & icacls $GameRoot /grant "${StreamAccount}:(OI)(CI)RX" /T /Q | Out-Null
        $bepLog = Join-Path $GameRoot "BepInEx"
        if (Test-Path -LiteralPath $bepLog) {
            & icacls $bepLog /grant "${StreamAccount}:(OI)(CI)M" /T /Q | Out-Null
        }
        Write-Host "Permissoes minimas aplicadas em $GameRoot para $StreamAccount." -ForegroundColor Green
    }
}

Write-Host "`n=== 3. INSTALACAO DO MOONLIGHTWEB v0.5.0 ===" -ForegroundColor Cyan
if (-not $SkipInstaller) {
    Write-Host "IMPORTANTE: Na tela 'Internet Link' do instalador, clique em SKIP / PASSER para manter UPnP e acesso externo DESATIVADOS." -ForegroundColor Yellow
    Start-Process -FilePath $InstallerPath -Wait
}

Write-Host "`n=== 4. HARDENING DE CONFIGURACAO (LAN-ONLY, SEM ADMIN REMOTO, SEM UPNP) ===" -ForegroundColor Cyan
$settingsCandidates = @(
    (Join-Path $env:LOCALAPPDATA "MoonlightWeb\MoonlightWeb\settings.json"),
    (Join-Path $env:APPDATA "MoonlightWeb\MoonlightWeb\settings.json"),
    "C:\ProgramData\MoonlightWeb\settings.json"
)
$settingsPath = $settingsCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $settingsPath) {
    $settingsPath = Join-Path $env:LOCALAPPDATA "MoonlightWeb\MoonlightWeb\settings.json"
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $settingsPath) | Out-Null
    '{}' | Set-Content -Path $settingsPath -Encoding UTF8
}

$cfg = Get-Content -Path $settingsPath -Raw | ConvertFrom-Json
$hardened = @{
    internet_access_enabled = $false
    remote_admin_enabled    = $false
    remote_admin_internet   = $false
    pair_request_internet   = $false
    viewer_mic_allowed      = $false
}
foreach ($kv in $hardened.GetEnumerator()) {
    if ($cfg.PSObject.Properties.Name -contains $kv.Key) {
        $cfg.$($kv.Key) = $kv.Value
    } else {
        $cfg | Add-Member -NotePropertyName $kv.Key -NotePropertyValue $kv.Value
    }
}
$cfg | ConvertTo-Json -Depth 10 | Set-Content -Path $settingsPath -Encoding UTF8
Write-Host "Configuracao endurecida salva em: $settingsPath" -ForegroundColor Green

Write-Host "`n=== 5. FIREWALL RESTRITO A REDE LOCAL (PRIVATE / LOCALSUBNET) ===" -ForegroundColor Cyan
$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

if ($mwExe) {
    Remove-NetFirewallRule -DisplayName "CupheadHallownest MoonlightWeb (LAN Only)" -ErrorAction SilentlyContinue
    New-NetFirewallRule -DisplayName "CupheadHallownest MoonlightWeb (LAN Only)" `
        -Direction Inbound -Action Allow -Program $mwExe `
        -Profile Private -RemoteAddress LocalSubnet | Out-Null
    Write-Host "Regra de Firewall criada (Private + LocalSubnet apenas) para: $mwExe" -ForegroundColor Green
} else {
    Write-Host "AVISO: MoonlightWeb.exe nao encontrado nos caminhos padrao; verifique o caminho de instalacao." -ForegroundColor Yellow
}

Write-Host "`nSetup concluido! Proximo passo: execute .\Start-CupheadStream.ps1" -ForegroundColor Cyan
