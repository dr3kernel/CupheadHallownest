<#
.SYNOPSIS
    Prepara o ambiente isolado do CupheadHallownest Browser Edition (MoonlightWeb v0.5.0).
    Requer execucao como Administrador (UAC) para:
      1. Validar SHA-256 do instalador MoonlightWeb v0.5.0.
      2. Criar a conta padrao isolada CupheadStream via SIDs (sem privilegios admin).
      3. Criar copia dedicada do jogo em -StreamGameRoot (sem backups, logs ou saves pessoais)
         e copiar ativos locais para <StreamGameRoot>\OriginalAssets (isolamento total).
      4. Executar o instalador MoonlightWeb v0.5.0 (clique Skip/Passer em Internet Link).
      5. Desativar inicializacao automatica do MoonlightWeb na conta pessoal.
      6. Remover todas as regras permissivas de Firewall e manter somente Private/LocalSubnet.
#>
param(
    [Parameter(Mandatory = $true)][string]$SourceGameRoot,
    [string]$StreamGameRoot = "D:\CupheadHallownest-Stream",
    [string]$InstallerPath = "$env:USERPROFILE\Downloads\MoonlightWeb-Stage\MoonlightWeb-installer-0.5.0-win-x64.exe",
    [string]$ExpectedSha256 = "E859AACEFB347FD786152189300678ADDE46ED3DAFA6D632DB83E7B805060485",
    [string]$StreamAccount = "CupheadStream",
    [switch]$SkipAccountCreation,
    [switch]$SkipGameCopy,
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
    $cfg = if (Test-Path -LiteralPath $SettingsPath -PathType Leaf) {
        Get-Content -Path $SettingsPath -Raw | ConvertFrom-Json
    } else {
        [pscustomobject]@{}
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
        if ($cfg.PSObject.Properties.Name -contains $kv.Key) { $cfg.$($kv.Key) = $kv.Value }
        else { $cfg | Add-Member -NotePropertyName $kv.Key -NotePropertyValue $kv.Value }
    }
    $cfg | ConvertTo-Json -Depth 10 | Set-Content -Path $SettingsPath -Encoding UTF8
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)
if (-not $isAdmin) {
    throw "Execute este script em um PowerShell como Administrador (UAC)."
}

$SourceGameRoot = (Resolve-Path -LiteralPath $SourceGameRoot).Path
$usersGroupName = Resolve-GroupNameBySid -Sid "S-1-5-32-545"
$adminsGroupName = Resolve-GroupNameBySid -Sid "S-1-5-32-544"

Write-Host "=== 1. VERIFICACAO SHA-256 DO INSTALADOR ===" -ForegroundColor Cyan
if (-not $SkipInstaller) {
    if (-not (Test-Path -LiteralPath $InstallerPath -PathType Leaf)) {
        throw "Instalador nao encontrado: $InstallerPath"
    }
    $actual = (Get-FileHash -Path $InstallerPath -Algorithm SHA256).Hash
    if ($actual -ne $ExpectedSha256) {
        throw "SHA-256 divergente! Esperado=$ExpectedSha256 Atual=$actual"
    }
    Write-Host "SHA-256 OK: $actual" -ForegroundColor Green
}

Write-Host "`n=== 2. CONTA PADRAO ISOLADA ($StreamAccount) ===" -ForegroundColor Cyan
if (-not $SkipAccountCreation) {
    if (-not (Get-LocalUser -Name $StreamAccount -ErrorAction SilentlyContinue)) {
        $pwd = Read-Host "Defina uma senha para a conta padrao '$StreamAccount'" -AsSecureString
        New-LocalUser -Name $StreamAccount -Password $pwd -FullName "CupheadHallownest Stream Sandbox" `
            -Description "Conta padrao isolada para streaming local" -PasswordNeverExpires:$false | Out-Null
        Add-LocalGroupMember -Group $usersGroupName -Member $StreamAccount -ErrorAction SilentlyContinue
        Write-Host "Conta '$StreamAccount' criada em '$usersGroupName' (S-1-5-32-545)." -ForegroundColor Green
    } else {
        Write-Host "Conta '$StreamAccount' ja existe." -ForegroundColor Yellow
    }
    $adminMembers = Get-LocalGroupMember -Group $adminsGroupName -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name
    if ($adminMembers -match "\\$StreamAccount$") {
        throw "SEGURANCA: '$StreamAccount' nao pode pertencer a '$adminsGroupName' (S-1-5-32-544)."
    }
}

Write-Host "`n=== 3. COPIA DEDICADA DO JOGO ($StreamGameRoot) ===" -ForegroundColor Cyan
if (-not $SkipGameCopy) {
    New-Item -ItemType Directory -Force -Path $StreamGameRoot | Out-Null
    & robocopy $SourceGameRoot $StreamGameRoot /MIR /XD "athena_backups" /XF "*.log" "*.bak*" "user*.dat*" /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Robocopy falhou com codigo $LASTEXITCODE." }

    # Copia ativos originais referenciados em asset-root.txt para dentro da copia dedicada (zero acesso a perfil pessoal)
    $assetTxt = Join-Path $StreamGameRoot "BepInEx\plugins\CupheadHallownest\asset-root.txt"
    if (Test-Path -LiteralPath $assetTxt -PathType Leaf) {
        $srcAssets = (Get-Content -Path $assetTxt -Raw).Trim()
        if ($srcAssets -and (Test-Path -LiteralPath $srcAssets -PathType Container)) {
            $dstAssets = Join-Path $StreamGameRoot "OriginalAssets"
            New-Item -ItemType Directory -Force -Path $dstAssets | Out-Null
            & robocopy $srcAssets $dstAssets /MIR /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Robocopy de OriginalAssets falhou ($LASTEXITCODE)." }
            Set-Content -Path $assetTxt -Value $dstAssets -NoNewline -Encoding UTF8
            Write-Host "Ativos dedicados isolados em: $dstAssets" -ForegroundColor Green
        }
    }

    & icacls $StreamGameRoot /grant "${StreamAccount}:(OI)(CI)RX" /T /Q | Out-Null
    $bepDir = Join-Path $StreamGameRoot "BepInEx"
    if (Test-Path -LiteralPath $bepDir) {
        & icacls $bepDir /grant "${StreamAccount}:(OI)(CI)M" /T /Q | Out-Null
    }
    Write-Host "Copia dedicada pronta e isolada em $StreamGameRoot (sem backups/saves pessoais)." -ForegroundColor Green
}

Write-Host "`n=== 4. INSTALACAO DO MOONLIGHTWEB v0.5.0 ===" -ForegroundColor Cyan
if (-not $SkipInstaller) {
    Write-Host "IMPORTANTE: Clique em SKIP / PASSER na tela 'Internet Link' e DESMARQUE 'Start MoonlightWeb at logon'." -ForegroundColor Yellow
    Start-Process -FilePath $InstallerPath -Wait
}

$mwExe = @(
    "C:\Program Files\MoonlightWeb\MoonlightWeb.exe",
    "C:\Program Files (x86)\MoonlightWeb\MoonlightWeb.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\MoonlightWeb\MoonlightWeb.exe")
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $mwExe) { throw "MoonlightWeb.exe nao encontrado." }

Write-Host "`n=== 5. DESATIVACAO DE AUTOSTART NA CONTA PESSOAL ===" -ForegroundColor Cyan
Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -like "*MoonlightWeb*" } | ForEach-Object {
    Unregister-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath -Confirm:$false -ErrorAction SilentlyContinue
    Write-Host "Tarefa agendada removida: $($_.TaskName)" -ForegroundColor Yellow
}
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Get-ItemProperty -Path $runKey -Name "MoonlightWeb" -ErrorAction SilentlyContinue) {
    Remove-ItemProperty -Path $runKey -Name "MoonlightWeb" -ErrorAction SilentlyContinue
    Write-Host "Entrada HKCU Run removida." -ForegroundColor Yellow
}
Get-ChildItem (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup") -Filter "*MoonlightWeb*" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
Get-Process -Name "MoonlightWeb" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Write-Host "Autostart na conta pessoal desativado." -ForegroundColor Green

Write-Host "`n=== 6. FIREWALL EFETIVO (SOMENTE PRIVATE + LOCALSUBNET) ===" -ForegroundColor Cyan
$oldByName = Get-NetFirewallRule -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like "*MoonlightWeb*" }
$oldByApp = Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue | Where-Object {
    $_.Program -and ($_.Program -ieq $mwExe -or $_.Program -like "*MoonlightWeb.exe")
} | Get-NetFirewallRule -ErrorAction SilentlyContinue
@($oldByName) + @($oldByApp) | Sort-Object -Property Name -Unique | ForEach-Object {
    Remove-NetFirewallRule -Name $_.Name -ErrorAction SilentlyContinue
    Write-Host "Regra removida: $($_.DisplayName) (Profile=$($_.Profile))" -ForegroundColor Yellow
}

New-NetFirewallRule -DisplayName "CupheadHallownest MoonlightWeb (LAN Only)" `
    -Direction Inbound -Action Allow -Program $mwExe `
    -Profile Private -RemoteAddress LocalSubnet | Out-Null

$effective = Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue | Where-Object {
    $_.Program -and ($_.Program -ieq $mwExe -or $_.Program -like "*MoonlightWeb.exe")
} | Get-NetFirewallRule -ErrorAction SilentlyContinue | Where-Object { $_.Enabled -eq "True" -and $_.Direction -eq "Inbound" }

foreach ($er in $effective) {
    $addr = ($er | Get-NetFirewallAddressFilter).RemoteAddress
    Write-Host "REGRA EFETIVA: $($er.DisplayName) | Profile=$($er.Profile) | Remote=$($addr -join ',')" -ForegroundColor Green
    if ($er.Profile -ne "Private" -or ($addr -notcontains "LocalSubnet")) {
        throw "FALHA FIREWALL: regra permissiva detectada ($($er.DisplayName))."
    }
}
if (-not $effective) { throw "FALHA FIREWALL: nenhuma regra efetiva encontrada." }

$streamProfile = Join-Path "C:\Users" $StreamAccount
if (Test-Path -LiteralPath $streamProfile) {
    $streamSettings = Join-Path $streamProfile "AppData\Roaming\MoonlightWeb\MoonlightWeb\settings.json"
    Set-HardenedMoonlightSettings -SettingsPath $streamSettings
    & icacls (Split-Path -Parent $streamSettings) /grant "${StreamAccount}:(OI)(CI)M" /T /Q | Out-Null
    Write-Host "settings.json endurecido em: $streamSettings" -ForegroundColor Green
}

Write-Host "`nSetup concluido! Faca logon na sessao interativa de '$StreamAccount' e execute Start-CupheadStream.ps1 -StreamGameRoot '$StreamGameRoot'." -ForegroundColor Cyan
