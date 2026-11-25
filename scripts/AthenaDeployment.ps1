# All replacements use a staged file in the destination directory. Windows atomically
# replaces an existing file without first deleting it, even when the caller is killed.
function Enter-AthenaLock([string]$Directory) {
    [void][IO.Directory]::CreateDirectory($Directory)
    $Path = Join-Path $Directory ".athena-deploy.lock"
    try {
        return [IO.File]::Open($Path, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    } catch [IO.IOException] {
        throw "Deploy lock unavailable at $Path. Finish the other build or install before retrying."
    }
}

function Get-AthenaHash([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256 -ErrorAction Stop).Hash
}

function Move-AthenaFile([string]$Stage, [string]$Target) {
    if ([IO.File]::Exists($Target)) {
        [IO.File]::Replace($Stage, $Target, [NullString]::Value)
    } else {
        [IO.File]::Move($Stage, $Target)
    }
}

function Undo-AthenaPublish([string]$Directory) {
    $Pending = Join-Path $Directory ".athena-pending"
    $Journal = Join-Path $Pending "journal.json"
    if (-not [IO.Directory]::Exists($Pending)) { return }
    if ([IO.File]::Exists($Journal)) {
        $Decoded = Get-Content -LiteralPath $Journal -Raw | ConvertFrom-Json
        $Records = @($Decoded)
        [Array]::Reverse($Records)
        foreach ($Record in $Records) {
            if ($Record.Name -notin @("CupheadHallownest.dll", "asset-root.txt")) {
                throw "Unknown file in deployment journal."
            }
            $Target = Join-Path $Directory $Record.Name
            $Current = if ([IO.File]::Exists($Target)) { Get-AthenaHash $Target } else { $null }
            if ($Current -eq $Record.Before) { continue }
            if ($Current -ne $Record.After) {
                throw "Deployment recovery found an unexpected hash at $Target. Backups remain in $Pending."
            }
            if ($null -eq $Record.Before) {
                [IO.File]::Delete($Target)
                continue
            }
            $Backup = Join-Path $Pending ($Record.Name + ".old")
            if ((Get-AthenaHash $Backup) -ne $Record.Before) { throw "Corrupt deployment backup: $Backup" }
            $Restore = Join-Path $Pending ($Record.Name + ".restore")
            [IO.File]::Copy($Backup, $Restore, $true)
            Move-AthenaFile $Restore $Target
            if ((Get-AthenaHash $Target) -ne $Record.Before) { throw "Rollback hash mismatch: $Target" }
        }
    }
    # A folder without a journal was interrupted before publication or after commit.
    Remove-Item -LiteralPath $Pending -Recurse -Force -ErrorAction Stop
}

function Publish-AthenaFiles([string]$Directory, [System.Collections.IDictionary]$Sources, [string]$ExpectedDllHash) {
    Undo-AthenaPublish $Directory
    $Pending = Join-Path $Directory ".athena-pending"
    [void][IO.Directory]::CreateDirectory($Pending)
    $Journal = Join-Path $Pending "journal.json"
    try {
        $Records = @()
        foreach ($Name in $Sources.Keys) {
            if ($Name -notin @("CupheadHallownest.dll", "asset-root.txt")) { throw "Invalid deployment file: $Name" }
            $Source = $Sources[$Name]
            $Target = Join-Path $Directory $Name
            $Stage = Join-Path $Pending ($Name + ".new")
            $After = Get-AthenaHash $Source
            if ($Name -eq "CupheadHallownest.dll" -and $After -ne $ExpectedDllHash) { throw "Source DLL hash mismatch." }
            [IO.File]::Copy($Source, $Stage)
            if ((Get-AthenaHash $Stage) -ne $After) { throw "Staged hash mismatch: $Name" }

            $Before = $null
            if ([IO.File]::Exists($Target)) {
                $Before = Get-AthenaHash $Target
                $Backup = Join-Path $Pending ($Name + ".old")
                [IO.File]::Copy($Target, $Backup)
                if ((Get-AthenaHash $Backup) -ne $Before) { throw "Backup hash mismatch: $Name" }
            }
            $Records += [PSCustomObject]@{ Name = $Name; Before = $Before; After = $After }
        }
        $JournalStage = Join-Path $Pending "journal.new"
        [IO.File]::WriteAllText($JournalStage, (ConvertTo-Json -InputObject $Records -Compress))
        [IO.File]::Move($JournalStage, $Journal)

        foreach ($Record in $Records) {
            $Target = Join-Path $Directory $Record.Name
            $Current = if ([IO.File]::Exists($Target)) { Get-AthenaHash $Target } else { $null }
            if ($Current -ne $Record.Before) { throw "Destination changed during deployment: $Target" }
            Move-AthenaFile (Join-Path $Pending ($Record.Name + ".new")) $Target
            if ((Get-AthenaHash $Target) -ne $Record.After) { throw "Installed hash mismatch: $Target" }
        }
        [IO.File]::Delete($Journal) # Commit point. Subsequent recovery leaves verified files installed.
    } finally {
        Undo-AthenaPublish $Directory
    }
}
