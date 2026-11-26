param (
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [Parameter(Mandatory = $true)][string]$AssetRoot,
    [Parameter(Mandatory = $true)][string]$PortablePython,
    [Parameter(Mandatory = $true)][string]$VerificationDll,
    [Parameter(Mandatory = $true)][string]$EvidenceDir,
    [Parameter(Mandatory = $true)][string]$Barrier,
    [int]$Timeout = 900,
    [switch]$Extended,
    [switch]$OriginTrace,
    [switch]$OriginGravity
)

$ErrorActionPreference = "Stop"
$Runner = Join-Path $PSScriptRoot "run_athena_verification.py"
$Arguments = @(
    "launch", "--game", $GameRoot, "--assets", $AssetRoot, "--python", $PortablePython,
    "--dll", $VerificationDll, "--output", $EvidenceDir, "--barrier", $Barrier, "--timeout", $Timeout
)
if ($Extended) { $Arguments += "--extended" }
if ($OriginTrace) { $Arguments += "--origin-trace" }
if ($OriginGravity) { $Arguments += "--origin-gravity" }
& (Join-Path $PortablePython "python.exe") $Runner @Arguments
exit $LASTEXITCODE
