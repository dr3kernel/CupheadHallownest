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
$DeployScript = Join-Path $PSScriptRoot "AthenaDeployment.ps1"
if (-not (Test-Path -LiteralPath $DeployScript -PathType Leaf)) {
    throw "Deployment helper unavailable: $DeployScript. Inspect the security alert or restore the reviewed file through your normal security workflow."
}
. $DeployScript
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
New-Item -ItemType Directory -Path $DllDir -Force | Out-Null
$BuildLog = Join-Path $RunDir "build.log"

$Bin = Join-Path $RootDir "bin"
$Lock = Enter-AthenaLock $Bin
try {
    Undo-AthenaPublish $Bin
    $Intermediate = (Join-Path $RunDir "obj").Replace('\', '/') + "/"
    & dotnet build $Project -c $Configuration --output $DllDir "-p:GameRoot=$GameRoot" "-p:AthenaVerification=$Verify" "-p:BaseIntermediateOutputPath=$Intermediate" "-p:MSBuildProjectExtensionsPath=$Intermediate" "-flp:logfile=$BuildLog"
    $BuildResult = $LASTEXITCODE
    if ($BuildResult -ne 0) { throw "Build failed with exit code $BuildResult. Log: $BuildLog" }

    $Dll = Join-Path $DllDir "CupheadHallownest.dll"
    if (-not [IO.File]::Exists($Dll)) { throw "Build did not produce its isolated DLL: $Dll" }
    $Hash = Get-AthenaHash $Dll
    "$Hash *CupheadHallownest.dll" | Set-Content -LiteralPath (Join-Path $DllDir "SHA256SUMS.txt") -Encoding Ascii
    if (-not $AthenaVerification) {
        Publish-AthenaFiles $Bin ([ordered]@{ "CupheadHallownest.dll" = $Dll }) $Hash
    }

    Write-Host "DLL ($Mode): $Dll"
    Write-Host "SHA-256: $Hash"
    Write-Host "Log: $BuildLog"
} finally {
    $Lock.Dispose()
}
