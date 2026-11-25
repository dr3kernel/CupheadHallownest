<#
.SYNOPSIS
    Compila e identifica por SHA-256 a DLL de produção ou a de verificação Athena.
#>
param (
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [string]$Configuration = "Release",
    [switch]$AthenaVerification
)

$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $RootDir "src\CupheadHallownest.csproj"
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$Check = @(
    "Hollow Knight_Data\Managed\Assembly-CSharp.dll",
    "Hollow Knight_Data\Managed\PlayMaker.dll",
    "BepInEx\core\BepInEx.dll",
    "BepInEx\core\0Harmony.dll"
)
foreach ($Reference in $Check) {
    if (-not (Test-Path -LiteralPath (Join-Path $GameRoot $Reference) -PathType Leaf)) {
        throw "Dependência ausente em GameRoot: $Reference"
    }
}

$Mode = if ($AthenaVerification) { "verification" } else { "production" }
$Verify = if ($AthenaVerification) { "true" } else { "false" }
$RunDir = Join-Path (Join-Path $RootDir "bin\$Mode") ([Guid]::NewGuid().ToString("N"))
$DllDir = Join-Path $RunDir "dll"
New-Item -ItemType Directory -Path $RunDir -Force | Out-Null
$BuildLog = Join-Path $RunDir "build.log"

& dotnet build $Project -c $Configuration --output $DllDir "-p:GameRoot=$GameRoot" "-p:AthenaVerification=$Verify" "-p:BaseIntermediateOutputPath=$RunDir/obj/" 2>&1 |
    Tee-Object -FilePath $BuildLog
if ($LASTEXITCODE -ne 0) { throw "Falha de compilação ($LASTEXITCODE): $BuildLog" }

$Dll = Join-Path $DllDir "CupheadHallownest.dll"
$Hash = (Get-FileHash -LiteralPath $Dll -Algorithm SHA256).Hash
"$Hash *CupheadHallownest.dll" | Set-Content -LiteralPath (Join-Path $DllDir "SHA256SUMS.txt") -Encoding Ascii
if (-not $AthenaVerification) {
    Copy-Item -LiteralPath $Dll -Destination (Join-Path $RootDir "bin\CupheadHallownest.dll") -Force
}

Write-Host "DLL ($Mode): $Dll"
Write-Host "SHA-256: $Hash"
Write-Host "Log: $BuildLog"
