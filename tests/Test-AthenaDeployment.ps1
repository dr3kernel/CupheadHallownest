$ErrorActionPreference = "Stop"
$Repo = Split-Path -Parent $PSScriptRoot
$DeployHelper = Join-Path $Repo "scripts/AthenaDeployment.ps1"
if (-not (Test-Path -LiteralPath $DeployHelper -PathType Leaf)) { throw "Deployment helper unavailable: $DeployHelper" }
. $DeployHelper
$Scratch = Join-Path ([IO.Path]::GetTempPath()) ("athena-deploy-test-" + [Guid]::NewGuid().ToString("N"))
[void][IO.Directory]::CreateDirectory($Scratch)

function Require([bool]$Condition, [string]$Check) {
    if (-not $Condition) { throw "FAIL $Check" }
    Write-Output "PASS $Check"
}

function New-FixtureFile([string]$Path, [string]$Content) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    [IO.File]::WriteAllText($Path, $Content)
}

try {
    $TestRepo = Join-Path $Scratch "project"
    $Scripts = Join-Path $TestRepo "scripts"
    [void][IO.Directory]::CreateDirectory($Scripts)
    foreach ($Name in @("Build.ps1", "Install.ps1", "AthenaDeployment.ps1")) {
        [IO.File]::Copy((Join-Path $Repo "scripts/$Name"), (Join-Path $Scripts $Name))
    }
    $Game = Join-Path $Scratch "game"
    foreach ($Name in @("Hollow Knight_Data/Managed/Assembly-CSharp.dll",
                       "Hollow Knight_Data/Managed/PlayMaker.dll", "BepInEx/core/BepInEx.dll", "BepInEx/core/0Harmony.dll")) {
        New-FixtureFile (Join-Path $Game $Name) "fixture"
    }
    $Target = Join-Path $Game "BepInEx/plugins/CupheadHallownest"
    $Live = Join-Path $Target "CupheadHallownest.dll"
    $Config = Join-Path $Target "asset-root.txt"
    $Build = Join-Path $TestRepo "bin/CupheadHallownest.dll"
    New-FixtureFile $Build "stable build"
    New-FixtureFile $Live "stable installed data"
    New-FixtureFile $Config "old config"
    New-FixtureFile (Join-Path $TestRepo "asset-root.txt") "new config"
    $Before = Get-AthenaHash $Live
    $OldConfig = Get-AthenaHash $Config
    $OldBuild = Get-AthenaHash $Build

    $LocalHelper = Join-Path $Scripts "AthenaDeployment.ps1"
    $DisabledHelper = "$LocalHelper.unavailable"
    [IO.File]::Move($LocalHelper, $DisabledHelper)
    try {
        foreach ($Name in @("Build.ps1", "Install.ps1")) {
            $Rejected = $false
            try { & (Join-Path $Scripts $Name) -GameRoot $Game }
            catch { $Rejected = $_.Exception.Message -like "*Deployment helper unavailable*" }
            Require ($Rejected -and (Get-AthenaHash $Live) -eq $Before -and
                     (Get-AthenaHash $Build) -eq $OldBuild) "$Name stops if its local helper is absent"
        }
    } finally {
        [IO.File]::Move($DisabledHelper, $LocalHelper)
    }

    $Rejected = $false
    try { & (Join-Path $Scripts "Install.ps1") -GameRoot $Game -ExpectedSha256 ("a" * 64) }
    catch { $Rejected = $_.Exception.Message -like "*hash does not match*" }
    Require ($Rejected -and (Get-AthenaHash $Live) -eq $Before) "source hash mismatch leaves live DLL untouched"

    $Lock = Enter-AthenaLock $Target
    try {
        $Rejected = $false
        try { & (Join-Path $Scripts "Install.ps1") -GameRoot $Game }
        catch { $Rejected = $_.Exception.Message -like "*lock unavailable*" }
        Require ($Rejected -and (Get-AthenaHash $Live) -eq $Before) "concurrent install is excluded"
    } finally { $Lock.Dispose() }

    function dotnet {
        $Output = $args[[Array]::IndexOf($args, "--output") + 1]
        New-FixtureFile (Join-Path $Output "CupheadHallownest.dll") "partial compiler output"
        $global:LASTEXITCODE = 17
    }
    $Rejected = $false
    try { & (Join-Path $Scripts "Build.ps1") -GameRoot $Game }
    catch { $Rejected = $_.Exception.Message -like "*exit code 17*" }
    Require ($Rejected -and (Get-AthenaHash $Build) -eq $OldBuild) "failed build cannot publish a partial DLL"

    $Staged = [ordered]@{ "asset-root.txt" = (Join-Path $TestRepo "asset-root.txt"); "CupheadHallownest.dll" = $Build }
    $RealMove = ${function:Move-AthenaFile}
    function Move-AthenaFile([string]$Stage, [string]$Target) {
        if ($Stage.EndsWith("CupheadHallownest.dll.new")) { throw "injected replace failure" }
        & $RealMove $Stage $Target
    }
    $Lock = Enter-AthenaLock $Target
    try {
        $Rejected = $false
        try { Publish-AthenaFiles $Target $Staged $OldBuild }
        catch { $Rejected = $_.Exception.Message -like "*injected replace failure*" }
        Require ($Rejected -and (Get-AthenaHash $Live) -eq $Before -and (Get-AthenaHash $Config) -eq $OldConfig) "failed atomic install rolls back configuration and DLL"
    } finally {
        ${function:Move-AthenaFile} = $RealMove
        $Lock.Dispose()
    }

    $Ready = Join-Path $Scratch "ready"
    $Child = Join-Path $Scratch "cancel.ps1"
    @'
param($Helper, $Directory, $Source, $Ready)
$ErrorActionPreference = "Stop"
. $Helper
$RealMove = ${function:Move-AthenaFile}
function Move-AthenaFile([string]$Stage, [string]$Target) {
    & $RealMove $Stage $Target
    [IO.File]::WriteAllText($Ready, "atomic replacement complete")
    Start-Sleep -Seconds 45
}
$Lock = Enter-AthenaLock $Directory
try {
    Publish-AthenaFiles $Directory ([ordered]@{ "CupheadHallownest.dll" = $Source }) (Get-AthenaHash $Source)
} finally { $Lock.Dispose() }
'@ | Set-Content -LiteralPath $Child -Encoding UTF8
    $Helper = Join-Path $Scripts "AthenaDeployment.ps1"
    $Ps = (Get-Process -Id $PID).Path
    $Args = "-NoProfile -NonInteractive -File `"$Child`" `"$Helper`" `"$Target`" `"$Build`" `"$Ready`""
    $ChildProcess = Start-Process -FilePath $Ps -ArgumentList $Args -PassThru
    try {
        $Deadline = [DateTime]::UtcNow.AddSeconds(15)
        while (-not [IO.File]::Exists($Ready) -and -not $ChildProcess.HasExited -and [DateTime]::UtcNow -lt $Deadline) {
            Start-Sleep -Milliseconds 50
        }
        Require ([IO.File]::Exists($Ready)) "subprocess reached atomic publication"
    } finally {
        if (-not $ChildProcess.HasExited) { $ChildProcess.Kill() }
        $ChildProcess.WaitForExit()
    }
    Require ((Get-AthenaHash $Live) -eq $OldBuild) "hard interruption leaves a complete DLL at the live path"
    $Lock = Enter-AthenaLock $Target
    try { Undo-AthenaPublish $Target }
    finally { $Lock.Dispose() }
    Require ((Get-AthenaHash $Live) -eq $Before) "next invocation recovers original live DLL"
    & (Join-Path $Scripts "Install.ps1") -GameRoot $Game -ExpectedSha256 $OldBuild
    Require ((Get-AthenaHash $Live) -eq $OldBuild) "complete install matches the declared source hash"
} finally {
    Remove-Item -LiteralPath $Scratch -Recurse -Force
}
