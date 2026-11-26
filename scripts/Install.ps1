param (
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedSha256
)

$ErrorActionPreference = "Stop"
$DeployScript = Join-Path $PSScriptRoot "AthenaDeployment.ps1"
if (-not (Test-Path -LiteralPath $DeployScript -PathType Leaf)) {
    throw "Deployment helper unavailable: $DeployScript. Inspect the security alert or restore the reviewed file through your normal security workflow."
}
. $DeployScript
$RootDir = Split-Path -Parent $PSScriptRoot
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$Bin = Join-Path $RootDir "bin"
$Target = Join-Path $GameRoot "BepInEx\plugins\CupheadHallownest"
$SourceDll = Join-Path $Bin "CupheadHallownest.dll"

$BuildLock = Enter-AthenaLock $Bin
try {
    Undo-AthenaPublish $Bin
    if (-not [IO.File]::Exists($SourceDll)) { throw "Production DLL absent. Run Build.ps1 first." }
    $Hash = Get-AthenaHash $SourceDll
    if ($ExpectedSha256 -and $Hash -ne $ExpectedSha256) { throw "Production DLL hash does not match the requested build." }
    $Sources = [ordered]@{}
    $Asset = Join-Path $RootDir "asset-root.txt"
    if ([IO.File]::Exists($Asset)) { $Sources["asset-root.txt"] = $Asset }
    $Sources["CupheadHallownest.dll"] = $SourceDll

    $InstallLock = Enter-AthenaLock $Target
    try {
        Publish-AthenaFiles $Target $Sources $Hash
        Write-Host "Installed DLL SHA-256: $Hash"
    } finally {
        $InstallLock.Dispose()
    }
} finally {
    $BuildLock.Dispose()
}
