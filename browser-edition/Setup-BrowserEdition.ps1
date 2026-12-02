<#
.SYNOPSIS
    Configura o ambiente isolado do CupheadHallownest Browser Edition (MoonlightWeb v0.5.0).
    Requer execucao como Administrador (UAC) apenas no setup inicial para:
      1. Validar SHA-256 do instalador MoonlightWeb v0.5.0.
      2. Criar a conta padrao isolada CupheadStream usando SIDs independentes de idioma.
      3. Aplicar permissoes minimas em -GameRoot (sem acesso a perfis pessoais).
      4. Executar o instalador MoonlightWeb v0.5.0 (instruindo Skip/Passer em Internet Link).
      5. Remover/desativar TODAS as regras permissivas de Firewall criadas pelo instalador
         (ex.: regra "MoonlightWeb" com Profile=Any) e manter somente Private + LocalSubnet.
      6. Preparar o hardening em %APPDATA%\MoonlightWeb\MoonlightWeb\settings.json da conta alvo.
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

function Resolve-GroupNameBySid {
    param([Parameter(Mandatory = $true)][string]$Sid)
    $ntAccount = ([System.Security.Principal.SecurityIdentifier]$Sid).Translate([System.Security.Principal.NTAccount]).Value
    return ($ntAccount -split '\\')[-1]
}

function Set-HardenedMoonlightSettings {
    param([Parameter(Mandatory = $true)][string]$SettingsPath)
    $dir = Split-Path -Parent $SettingsPath
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    if (Test-Path -LiteralPath $SettingsPath -PathType Leaf) {
        $cfg = Get-Content -Path $SettingsPath -Raw | ConvertFrom-Json
    } else {
        $cfg = [pscustomobject]@{}
    }
    $hardened = [ordered]@{
        internet_access_enabled    = $false
        remote_admin_enabled       = $false
        remote_admin_internet      = $false
        pair_request_internet      = $false
        viewer_mic_allowed         = $false
        share_guests_admin_windows = $false
        share_in_booth_mode        = $false
    }
    foreach ($kv in $hardened.GetEnumerator()) {
        if ($cfg.PSObject.Properties.Name -contains $kv.Key) {
            $cfg.$($kv.Key) = $kv.Value
        } else {
            $cfg | Add-Member -NotePropertyName $kv.Key -NotePropertyValue $kv.Value
        }
    }
    $cfg | ConvertTo-Json -Depth 10 | Set-Content -Path $SettingsPath -Encoding UTF8
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if (-not $isAdmin) {
    throw "Este script requer privilegios de Administrador (UAC). Execute o PowerShell como Administrador e rode novamente."
}

$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$usersGroupName = Resolve-GroupNameBySid -Sid "S-1-5-32-545"       # BUILTIN\Users (independente de idioma)
$adminsGroupName = Resolve-GroupNameBySid -Sid "S-1-5-32-544"      # BUILTIN\Administrators (independente de idioma)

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

Write-Host "`n=== 2. CONTA WINDOWS ISOLADA ($StreamAccount) VIA SIDS ===" -ForegroundColor Cyan
if (-not $SkipAccountCreation) {
    $existing = Get-LocalUser -Name $StreamAccount -ErrorAction SilentlyContinue
    if (-not $existing) {
        $pwd = Read-Host "Defina uma senha forte para a conta padrao isolada '$StreamAccount'" -AsSecureString
        New-LocalUser -Name $StreamAccount -Password $pwd -FullName "CupheadHallownest Stream Sandbox" `
            -Description "Conta padrao isolada (nao-administradora) para streaming local do CupheadHallownest" `
            -PasswordNeverExpires:$false | Out-Null
        Add-LocalGroupMember -Group $usersGroupName -Member $StreamAccount -ErrorAction SilentlyContinue
        Write-Host "Conta padrao '$StreamAccount' criada no grupo '$usersGroupName' (S-1-5-32-545)." -ForegroundColor Green
    } else {
        Write-Host "Conta '$StreamAccount' ja existe." -ForegroundColor Yellow
    }

    # Garante via SID S-1-5-32-544 que a conta isolada NAO pertence a Administrators/Administradores
    $adminMembers = Get-LocalGroupMember -Group $adminsGroupName -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name
    if ($adminMembers -match "\\$StreamAccount$") {
        throw "SEGURANCA: A conta '$StreamAccount' pertence ao grupo '$adminsGroupName' (S-1-5-32-544)! Remova-a antes de continuar."
    }

    # Concede permissoes minimas somente ao diretorio isolado do jogo (sem acesso a perfis pessoais)
    & icacls $GameRoot /grant "${StreamAccount}:(OI)(CI)RX" /T /Q | Out-Null
    $bepDir = Join-Path $GameRoot "BepInEx"
    if (Test-Path -LiteralPath $bepDir) {
        & icacls $bepDir /grant "${StreamAccount}:(OI)(CI)M" /T /Q | Out-Null
    }
    Write-Host "Permissoes minimas aplicadas em $GameRoot para $StreamAccount (RX no jogo, M em BepInEx)." -ForegroundColor Green
}

Write-Host "`n=== 3. INSTALACAO DO MOONLIGHTWEB v0.5.0 ===" -ForegroundColor Cyan
if (-not $SkipInstaller) {
    Write-Host "IMPORTANTE: Na tela 'Internet Link' do instalador, clique em SKIP / PASSER para manter UPnP e acesso externo DESATIVADOS." -ForegroundColor Yellow
    Write-Host "IMPORTANTE: Desmarque 'Start MoonlightWeb at logon' se nao desejar autostart na conta administradora." -ForegroundColor Yellow
    Start-Process -FilePath $InstallerPath -Wait
}

$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1

if (-not $mwExe) {
    throw "MoonlightWeb.exe nao encontrado apos a instalacao."
}

Write-Host "`n=== 4. AUDITORIA E HARDENING DE FIREWALL (SOMENTE PRIVATE + LOCALSUBNET) ===" -ForegroundColor Cyan
# Remove a regra permissiva criada pelo instalador (moonlightweb.iss: netsh ... name="MoonlightWeb" profile=any)
# e quaisquer outras regras de entrada associadas ao executavel MoonlightWeb.exe
$rulesByName = Get-NetFirewallRule -ErrorAction SilentlyContinue | Where-Object {
    $_.DisplayName -eq "MoonlightWeb" -or $_.DisplayName -like "*MoonlightWeb*"
}
$rulesByApp = Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue | Where-Object {
    $_.Program -and ($_.Program -ieq $mwExe -or $_.Program -like "*MoonlightWeb.exe")
} | Get-NetFirewallRule -ErrorAction SilentlyContinue

$allOldRules = @($rulesByName) + @($rulesByApp) | Sort-Object -Property Name -Unique
foreach ($r in $allOldRules) {
    Remove-NetFirewallRule -Name $r.Name -ErrorAction SilentlyContinue
    Write-Host "Regra anterior removida: $($r.DisplayName) (Profile=$($r.Profile), Direction=$($r.Direction))" -ForegroundColor Yellow
}

$lanRuleName = "CupheadHallownest MoonlightWeb (LAN Only)"
New-NetFirewallRule -DisplayName $lanRuleName `
    -Direction Inbound -Action Allow -Program $mwExe `
    -Profile Private -RemoteAddress LocalSubnet | Out-Null

# Auditoria efetiva de TODAS as regras ativas de entrada para MoonlightWeb.exe
$effectiveRules = Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue | Where-Object {
    $_.Program -and ($_.Program -ieq $mwExe -or $_.Program -like "*MoonlightWeb.exe")
} | Get-NetFirewallRule -ErrorAction SilentlyContinue | Where-Object {
    $_.Enabled -eq "True" -and $_.Direction -eq "Inbound"
}

foreach ($er in $effectiveRules) {
    $addr = ($er | Get-NetFirewallAddressFilter).RemoteAddress
    Write-Host "REGRA EFETIVA: Name=$($er.DisplayName) Profile=$($er.Profile) RemoteAddress=$($addr -join ',')" -ForegroundColor Green
    if ($er.Profile -ne "Private" -or ($addr -notcontains "LocalSubnet")) {
        throw "FALHA DE AUDITORIA FIREWALL: Regra permissiva detectada ($($er.DisplayName), Profile=$($er.Profile), Remote=$($addr -join ','))"
    }
}
if (-not $effectiveRules) {
    throw "FALHA DE AUDITORIA FIREWALL: Nenhuma regra efetiva Private/LocalSubnet encontrada para $mwExe."
}

Write-Host "`n=== 5. HARDENING DO ARQUIVO OFICIAL %APPDATA%\MoonlightWeb\MoonlightWeb\settings.json ===" -ForegroundColor Cyan
# Caminho oficial documentado em docs/wiki/07-Settings-Reference.md (v0.5.0):
# %APPDATA%\MoonlightWeb\MoonlightWeb\settings.json
$streamProfileRoot = Join-Path "C:\Users" $StreamAccount
if (Test-Path -LiteralPath $streamProfileRoot) {
    $streamSettings = Join-Path $streamProfileRoot "AppData\Roaming\MoonlightWeb\MoonlightWeb\settings.json"
    Set-HardenedMoonlightSettings -SettingsPath $streamSettings
    & icacls (Split-Path -Parent $streamSettings) /grant "${StreamAccount}:(OI)(CI)M" /T /Q | Out-Null
    Write-Host "Hardening aplicado no perfil '$StreamAccount': $streamSettings" -ForegroundColor Green
} else {
    Write-Host "NOTA: O perfil '$StreamAccount' ainda nao foi inicializado (primeiro logon pendente)." -ForegroundColor Yellow
    Write-Host "Ao entrar na sessao interativa do Windows como '$StreamAccount', Start-CupheadStream.ps1 aplicara e validara %APPDATA%\MoonlightWeb\MoonlightWeb\settings.json automaticamente." -ForegroundColor Yellow
}

Write-Host "`nSetup administrativo concluido!" -ForegroundColor Cyan
Write-Host "PROXIMO PASSO: Faca logon na sessao interativa do Windows com a conta padrao '$StreamAccount' e execute:" -ForegroundColor Cyan
Write-Host "  powershell -ExecutionPolicy Bypass -File `"<repo>\browser-edition\Start-CupheadStream.ps1`" -GameRoot `"$GameRoot`"" -ForegroundColor White
