# Windows PowerShell 5.1 host helper. Bash supplies only the validated Docker
# env-file bytes and the OpenCode overlay bytes, each NUL-terminated, on stdin.
# NTFS security is applied before any bytes are written.
param(
    [Parameter(Mandatory)][string] $Workspace,
    [Parameter(Mandatory)][ValidateSet('Protect', 'PublishSnapshot', 'CompleteSnapshot', 'RollbackSnapshot', 'SnapshotSource')][string] $Action,
    [string] $ManifestFile
)
$ErrorActionPreference = 'Stop'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$userSid = $identity.User
function New-PrivateAcl([bool] $SetOwner) {
    $acl = [Security.AccessControl.FileSecurity]::new()
    if ($SetOwner) { $acl.SetOwner($userSid) }
    $acl.SetAccessRuleProtection($true, $false)
    $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
        $userSid, 'FullControl', 'Allow'))
    return $acl
}

function Test-RegularPath([string] $Path, [bool] $Directory) {
    try {
        $attributes = [IO.File]::GetAttributes($Path)
    } catch [IO.FileNotFoundException] {
        return $false
    }
    if (($attributes -band [IO.FileAttributes]::ReparsePoint) -or
        ([bool]($attributes -band [IO.FileAttributes]::Directory) -ne $Directory)) {
        throw "Refusing redirected or unexpected MCP credential path: $Path"
    }
    if (-not $Directory -and (Get-Item -LiteralPath $Path -Force).LinkType -eq 'HardLink') {
        throw "Refusing a multiply-linked credential file: $Path"
    }
    return $true
}

function Assert-PrivateAcl([Security.AccessControl.FileSecurity] $Acl) {
    $rules = $Acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])
    if ($Acl.GetOwner([Security.Principal.SecurityIdentifier]) -ne $userSid -or
        -not $Acl.AreAccessRulesProtected -or $rules.Count -ne 1 -or
        $rules[0].IdentityReference -ne $userSid -or
        $rules[0].AccessControlType -ne 'Allow' -or
        $rules[0].FileSystemRights -ne 'FullControl') {
        throw 'NTFS did not enforce a private, current-user-only credential ACL.'
    }
}

function Protect-ExistingFile([string] $Path) {
    if (Test-RegularPath $Path $false) {
        $owner = [IO.File]::GetAccessControl($Path).GetOwner([Security.Principal.SecurityIdentifier])
        if ($owner -ne $userSid -and $owner -ne $identity.Owner) {
            throw "Credential file must belong to the current host user: $Path"
        }
        [IO.File]::SetAccessControl($Path, (New-PrivateAcl ($owner -ne $userSid)))
        Assert-PrivateAcl ([IO.File]::GetAccessControl($Path))
    }
}

# Windows link/ACL queries and the publish commit are mutually exclusive for
# simultaneous preflights of this checkout. The named mutex is OS-backed and is
# released by the kernel when this process exits, so a killed preflight can
# never leave a stale lock behind.
function Invoke-WithCredentialLock([scriptblock] $Operation) {
    $hasher = [Security.Cryptography.SHA256]::Create()
    try {
        $pathBytes = [Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($Workspace).TrimEnd('\').ToUpperInvariant())
        $name = 'Local\NovaSharp.McpEnv.' + [BitConverter]::ToString($hasher.ComputeHash($pathBytes))
    } finally {
        $hasher.Dispose()
    }
    $mutex = [Threading.Mutex]::new($false, $name)
    try {
        try { $null = $mutex.WaitOne() } catch [Threading.AbandonedMutexException] {
            # The previous owner exited. WaitOne granted us ownership.
        }
        try { & $Operation } finally { $mutex.ReleaseMutex() }
    } finally {
        $mutex.Dispose()
    }
}

Add-Type -Namespace NovaSharp -Name NativeFile -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
public static extern bool MoveFileEx(string existing, string replacement, uint flags);
'@

$directory = [IO.Path]::Combine($Workspace, '.devcontainer')
$opencodeDirectory = [IO.Path]::Combine($Workspace, '.opencode')
if (-not (Test-RegularPath $Workspace $true) -or
    -not (Test-RegularPath $directory $true) -or
    -not (Test-RegularPath $opencodeDirectory $true)) {
    throw 'Workspace, .devcontainer, and .opencode must be real directories.'
}
$envDestination = [IO.Path]::Combine($directory, '.mcp.env')
$opencodeDestination = [IO.Path]::Combine($opencodeDirectory, 'opencode.json')
$generationFile = [IO.Path]::Combine($directory, '.mcp.env.publish-generation')

function New-PrivatePayloadFile([byte[]] $Bytes, [string] $Directory, [string] $Prefix) {
    $path = [IO.Path]::Combine($Directory, "$Prefix.$([Guid]::NewGuid().ToString('N'))")
    $stream = $null
    try {
        $stream = [IO.FileStream]::new($path, [IO.FileMode]::CreateNew,
            [Security.AccessControl.FileSystemRights]::FullControl, [IO.FileShare]::None,
            4096, [IO.FileOptions]::None, (New-PrivateAcl $true))
        Assert-PrivateAcl ($stream.GetAccessControl())
        $stream.Write($Bytes, 0, $Bytes.Length)
        $stream.Flush()
        $stream.Dispose()
        $stream = $null
        Assert-PrivateAcl ([IO.File]::GetAccessControl($path))
        return $path
    } catch {
        # Never leak a half-written private file that the caller never recorded,
        # and never mask the original failure with a cleanup error.
        $originalError = $_
        if ($null -ne $stream) {
            try { $stream.Dispose() } catch { }
            $stream = $null
        }
        try {
            if ([IO.File]::Exists($path)) { [IO.File]::Delete($path) }
        } catch {
            [Console]::Error.WriteLine("Could not remove the incomplete private file at $path")
        }
        throw $originalError
    }
}

function Rename-PrivateFile([string] $Existing, [string] $Destination) {
    if (-not [NovaSharp.NativeFile]::MoveFileEx($Existing, $Destination, 1)) {
        throw [ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error())
    }
}

function Assert-PublishedPrivateFile([string] $Destination) {
    if (-not (Test-RegularPath $Destination $false)) { throw "The published credential file is missing: $Destination" }
    Assert-PrivateAcl ([IO.File]::GetAccessControl($Destination))
}

if ($Action -eq 'Protect') {
    # The OpenCode overlay may be a user-authored file this preflight will
    # reject; never change its ACL before the ownership check in Bash decides.
    Invoke-WithCredentialLock {
        Protect-ExistingFile $envDestination
        Protect-ExistingFile ([IO.Path]::Combine($Workspace, '.env.local'))
    }
    return
}

if ($Action -eq 'SnapshotSource') {
    # Stage a private-ACL copy of .env.local so Bash can parse one consistent
    # snapshot without exposing secrets through an inherited directory ACL.
    $sourceFile = [IO.Path]::Combine($Workspace, '.env.local')
    if (-not (Test-RegularPath $sourceFile $false)) {
        throw "The credential source is missing or not a regular file: $sourceFile"
    }
    $script:snapshotPath = ''
    Invoke-WithCredentialLock {
        $script:snapshotPath = New-PrivatePayloadFile `
            ([IO.File]::ReadAllBytes($sourceFile)) $directory '.mcp.env.src'
    }
    [Console]::Out.WriteLine($script:snapshotPath)
    return
}

if ($Action -ne 'PublishSnapshot') {
    # Two-phase completion: Bash either commits the staged backups (normal
    # path) or rolls them back (canceled launch, a newer source won the
    # read-verify race, or an interrupted preflight left the manifest). The
    # named mutex serializes both against other preflights, and the generation
    # chain keeps a stale rollback from undoing a newer publication while
    # still cascading when every newer publication also rolled back.
    if (-not $ManifestFile) { throw 'ManifestFile is required for snapshot completion.' }
    $rollback = $Action -eq 'RollbackSnapshot'
    $script:retainedSnapshots = @()

    # A committed publication makes every deferred ancestor manifest obsolete.
    # Follow the recorded chain recursively (bounded) and drop each ancestor's
    # backups and manifest; anything undeletable is reported as retained.
    function Prune-AncestorManifest([string] $AncestorManifestFile, [int] $Depth) {
        if ($Depth -gt 10 -or -not [IO.File]::Exists($AncestorManifestFile)) { return }
        try {
            $lines = [IO.File]::ReadAllLines($AncestorManifestFile)
            foreach ($line in $lines[1..($lines.Count - 1)]) {
                $parts = $line -split '\|'
                if ($parts[0] -eq 'previousManifest' -and $parts.Count -eq 2 -and $parts[1]) {
                    Prune-AncestorManifest $parts[1] ($Depth + 1)
                } elseif (($parts[0] -eq 'backup' -or $parts[0] -eq 'legacy') -and
                    $parts.Count -eq 3 -and $parts[1] -and [IO.File]::Exists($parts[1])) {
                    try {
                        [IO.File]::Delete($parts[1])
                    } catch {
                        $script:retainedSnapshots += "$($parts[0]) backup $([IO.Path]::GetFileName($parts[1]))"
                    }
                }
            }
            [IO.File]::Delete($AncestorManifestFile)
        } catch {
            $script:retainedSnapshots += "ancestor manifest $AncestorManifestFile"
        }
    }

    function Invoke-ManifestRollback([string] $ChainManifestFile) {
        $lines = [IO.File]::ReadAllLines($ChainManifestFile)
        if ($lines.Count -lt 3 -or -not $lines[0].StartsWith('generation|')) {
            throw "Unexpected snapshot manifest: $ChainManifestFile"
        }
        $manifestGeneration = $lines[0].Substring('generation|'.Length)
        $currentGeneration = ''
        if ([IO.File]::Exists($generationFile)) {
            $currentGeneration = [IO.File]::ReadAllText($generationFile).Trim()
        }
        if ($currentGeneration -ne $manifestGeneration) {
            # A newer publication owns the destinations; this superseded
            # manifest must never overwrite them. Drop its staged backups and
            # report the manifest as retained.
            foreach ($line in $lines[1..($lines.Count - 1)]) {
                $parts = $line -split '\|'
                if (($parts[0] -eq 'backup' -or $parts[0] -eq 'legacy') -and
                    $parts.Count -eq 3 -and $parts[1] -and [IO.File]::Exists($parts[1])) {
                    try { [IO.File]::Delete($parts[1]) } catch {
                        $script:retainedSnapshots += "stale backup $([IO.Path]::GetFileName($parts[1]))"
                    }
                }
            }
            try { [IO.File]::Delete($ChainManifestFile) } catch {
                $script:retainedSnapshots += "stale manifest $ChainManifestFile"
            }
            return ''
        }
        $previousGeneration = ''
        $previousManifestFile = ''
        $entries = @()
        foreach ($line in $lines[1..($lines.Count - 1)]) {
            $parts = $line -split '\|'
            switch ($parts[0]) {
                'previous' {
                    if ($parts.Count -ne 2) { throw "Unexpected snapshot manifest line: $line" }
                    $previousGeneration = $parts[1]
                }
                'previousManifest' {
                    if ($parts.Count -ne 2) { throw "Unexpected snapshot manifest line: $line" }
                    $previousManifestFile = $parts[1]
                }
                'backup' {
                    if ($parts.Count -ne 3) { throw "Unexpected snapshot manifest line: $line" }
                    $entries += @{ Kind = 'backup'; Backup = $parts[1]; Destination = $parts[2] }
                }
                'absent' {
                    if ($parts.Count -ne 3) { throw "Unexpected snapshot manifest line: $line" }
                    $entries += @{ Kind = 'absent'; Backup = ''; Destination = $parts[2] }
                }
                'legacy' {
                    if ($parts.Count -ne 3) { throw "Unexpected snapshot manifest line: $line" }
                    $entries += @{ Kind = 'legacy'; Backup = $parts[1]; Destination = $parts[2] }
                }
                default { throw "Unexpected snapshot manifest line: $line" }
            }
        }
        foreach ($entry in $entries) {
            if ($entry.Kind -eq 'absent') {
                # The canceled generation created this file; remove it so
                # rollback restores file absence too.
                if ([IO.File]::Exists($entry.Destination)) {
                    try { [IO.File]::Delete($entry.Destination) } catch {
                        $script:retainedSnapshots += "published $([IO.Path]::GetFileName($entry.Destination))"
                    }
                }
                continue
            }
            if (-not $entry.Backup -or -not [IO.File]::Exists($entry.Backup)) { continue }
            try {
                Rename-PrivateFile $entry.Backup $entry.Destination
                Assert-PublishedPrivateFile $entry.Destination
            } catch {
                $script:retainedSnapshots += "$($entry.Kind) backup $([IO.Path]::GetFileName($entry.Backup)) for $([IO.Path]::GetFileName($entry.Destination))"
            }
        }
        if ($previousGeneration) {
            $generationRestore = New-PrivatePayloadFile `
                ([Text.Encoding]::UTF8.GetBytes($previousGeneration)) $directory '.mcp.env.publish-generation'
            Rename-PrivateFile $generationRestore $generationFile
        } elseif ([IO.File]::Exists($generationFile)) {
            [IO.File]::Delete($generationFile)
        }
        try { [IO.File]::Delete($ChainManifestFile) } catch {
            $script:retainedSnapshots += "manifest $ChainManifestFile"
        }
        return $previousManifestFile
    }

    Invoke-WithCredentialLock {
        if (-not (Test-RegularPath $ManifestFile $false)) { throw "Snapshot manifest is missing: $ManifestFile" }
        $lines = [IO.File]::ReadAllLines($ManifestFile)
        if ($lines.Count -lt 2 -or -not $lines[0].StartsWith('generation|')) {
            throw "Unexpected snapshot manifest: $ManifestFile"
        }
        $manifestGeneration = $lines[0].Substring('generation|'.Length)
        $currentGeneration = ''
        if ([IO.File]::Exists($generationFile)) {
            $currentGeneration = [IO.File]::ReadAllText($generationFile).Trim()
        }
        if ($rollback -and $currentGeneration -ne $manifestGeneration) {
            # A newer publication owns the destinations. Its rollback will
            # cascade through this generation's chain, so keep this manifest
            # and its backups and report the deferral.
            $script:retainedSnapshots += "superseded generation $manifestGeneration manifest $ManifestFile"
            return
        }
        if (-not $rollback) {
            # Commit: deleting the manifest makes this generation the
            # published one and makes rollback impossible from here on. Backup
            # cleanup afterwards is best-effort; a backup that cannot be
            # deleted is reported as a retained file, never as a failure of
            # the committed publication.
            try { [IO.File]::Delete($ManifestFile) } catch {
                $script:retainedSnapshots += "manifest $ManifestFile"
            }
            foreach ($line in $lines[1..($lines.Count - 1)]) {
                $parts = $line -split '\|'
                if (($parts[0] -eq 'backup' -or $parts[0] -eq 'legacy') -and $parts.Count -eq 3) {
                    if (-not $parts[1] -or -not [IO.File]::Exists($parts[1])) { continue }
                    try {
                        [IO.File]::Delete($parts[1])
                    } catch {
                        $script:retainedSnapshots += "$($parts[0]) backup $([IO.Path]::GetFileName($parts[1]))"
                    }
                }
                if ($parts[0] -eq 'previousManifest' -and $parts.Count -eq 2 -and $parts[1]) {
                    # A committed publication makes every deferred ancestor
                    # manifest obsolete; follow the chain recursively and drop
                    # each ancestor's backups and manifest.
                    Prune-AncestorManifest $parts[1]
                }
            }
            return
        }
        # Rollback this generation, then cascade only through the recorded
        # previous-manifest chain while each restored generation matches the
        # recorded chain — a leftover manifest from an unrelated generation
        # must never overwrite a committed snapshot.
        $chainFile = $ManifestFile
        $chainDepth = 0
        while ($chainFile -and $chainDepth -lt 10) {
            $chainDepth++
            $markerBefore = ''
            if ([IO.File]::Exists($generationFile)) {
                $markerBefore = [IO.File]::ReadAllText($generationFile).Trim()
            }
            $nextChainFile = Invoke-ManifestRollback $chainFile
            $markerAfter = ''
            if ([IO.File]::Exists($generationFile)) {
                $markerAfter = [IO.File]::ReadAllText($generationFile).Trim()
            }
            if ($markerAfter -ne $markerBefore) {
                # The chain's restored generation is now current; only follow
                # the recorded previous manifest.
                $chainFile = if ($nextChainFile -and (Test-RegularPath $nextChainFile $false)) { $nextChainFile } else { '' }
            } else {
                # Rolling back changed nothing (already restored); stop.
                $chainFile = ''
            }
        }
    }
    foreach ($retained in $script:retainedSnapshots) {
        [Console]::Error.WriteLine(
            "Could not finish the MCP credential snapshot; it remains as $retained")
    }
    if ($script:retainedSnapshots.Count -gt 0 -and $rollback) { exit 1 }
    return
}

# A same-volume Windows rename preserves the verified ACL of the new file and
# works for both first publish and concurrent replacement. File.Replace would
# instead inherit the old destination ACL.
$inputStream = [Console]::OpenStandardInput()
$memory = [IO.MemoryStream]::new()
try { $inputStream.CopyTo($memory) } finally { $memory.Dispose() }
$bytes = $memory.ToArray()
if ($bytes.Length -lt 2 -or $bytes[-1] -ne 0) { throw 'Incomplete credential input.' }
$envEnd = [Array]::IndexOf($bytes, [byte]0)
if ($envEnd -lt 0 -or $envEnd -ge ($bytes.Length - 1)) { throw 'Incomplete credential snapshot input.' }
for ($i = $envEnd + 1; $i -lt ($bytes.Length - 1); $i++) {
    if ($bytes[$i] -eq 0) { throw 'Unexpected embedded NUL in the credential snapshot.' }
}
if ($envEnd -gt 0) {
    $envPayload = $bytes[0..($envEnd - 1)]
} else {
    $envPayload = [byte[]]@()
}
$opencodeStart = $envEnd + 1
$opencodeEnd = $bytes.Length - 2
if ($opencodeEnd -ge $opencodeStart) {
    $opencodePayload = $bytes[$opencodeStart..$opencodeEnd]
} else {
    $opencodePayload = [byte[]]@()
}

$script:manifestPath = ''
Invoke-WithCredentialLock {
    # Read the previous generation under the mutex so a concurrent publish
    # cannot make this preflight restore a marker that belongs to someone else.
    $script:previousGeneration = ''
    if ([IO.File]::Exists($generationFile)) {
        $script:previousGeneration = [IO.File]::ReadAllText($generationFile).Trim()
    }
    # Re-check overlay ownership under the mutex: a user file created while
    # this preflight waited must be rejected before anything is replaced. The
    # existing overlay is owned when it is the empty object or when it equals
    # the generated template with any key value.
    if ([IO.File]::Exists($opencodeDestination)) {
        $existingOverlay = [IO.File]::ReadAllText($opencodeDestination)
        if ($existingOverlay.Trim() -ne '{}') {
            $existingKey = [regex]::Match(
                $existingOverlay,
                '(?m)^[ \t]*"apiKey": "([^"]*)"\r?$').Groups[1].Value
            # Compare line sequences so a CRLF checkout of this helper and the
            # LF overlay bytes compare equal; only the key value may vary.
            $existingLines = @($existingOverlay.Replace("`r", '') -split "`n")
            if ($existingLines.Count -gt 0 -and $existingLines[-1] -eq '') {
                $existingLines = $existingLines[0..($existingLines.Count - 2)]
            }
            $expectedLines = @(
                '{',
                '  "x-novasharp-preflight": true,',
                '  "model": "deepseek-coding-plan/deepseek-flash",',
                '  "providers": {',
                '    "deepseek-coding-plan": {',
                '      "settings": {',
                '        "baseURL": "https://api.deepseekv4pro.com/v1",',
                '        "headerTimeout": 600000,',
                '        "apiKey": @KEY@',
                '      }',
                '    }',
                '  }',
                '}'
            )
            $isOwned = $existingLines.Count -eq $expectedLines.Count
            if ($isOwned) {
                for ($lineIndex = 0; $lineIndex -lt $expectedLines.Count; $lineIndex++) {
                    $expectedLine = $expectedLines[$lineIndex]
                    $actualLine = $existingLines[$lineIndex]
                    if ($expectedLine -eq '        "apiKey": @KEY@') {
                        if ($actualLine -notmatch '^        "apiKey": "[^"]*"$') {
                            $isOwned = $false
                            break
                        }
                    } elseif ($actualLine -cne $expectedLine) {
                        $isOwned = $false
                        break
                    }
                }
            }
            if (-not $isOwned) {
                throw "Existing .opencode/opencode.json is not generated by this preflight; move or remove it so the credential overlay can be published."
            }
        }
    }
    $legacyPaths = @(
        [IO.Path]::Combine($directory, '.mcp.env.deepseek'),
        [IO.Path]::Combine($directory, '.mcp.env.deepseek-model')
    )
    $targets = @(
        @{
            Destination = $envDestination
            Payload = $envPayload
            Directory = $directory
            TempPrefix = '.mcp.env.tmp'
            BackupPrefix = '.mcp.env.backup'
            Temporary = $null
            Backup = $null
            HadExisting = $false
            Published = $false
        },
        @{
            Destination = $opencodeDestination
            Payload = $opencodePayload
            Directory = $opencodeDirectory
            TempPrefix = 'opencode.json.tmp'
            BackupPrefix = 'opencode.json.backup'
            Temporary = $null
            Backup = $null
            HadExisting = $false
            Published = $false
        }
    )
    try {
        foreach ($target in $targets) {
            $null = Test-RegularPath $target.Destination $false
        }
        # Remove the superseded legacy files with staged copies, so a publish
        # failure restores them and the documented after-success removal holds.
        $legacyTargets = @()
        foreach ($legacyPath in $legacyPaths) {
            if ([IO.Directory]::Exists($legacyPath)) {
                throw "Unexpected directory at the legacy credential path: $legacyPath"
            }
            if ([IO.File]::Exists($legacyPath)) {
                $null = Test-RegularPath $legacyPath $false
                $legacyEntry = @{
                    Original = $legacyPath
                    Backup = New-PrivatePayloadFile ([IO.File]::ReadAllBytes($legacyPath)) $directory '.mcp.env.legacy'
                    Retained = $false
                    Removed = $false
                }
                $legacyTargets += $legacyEntry
                # Register the backup before deleting the original so an
                # interrupted removal cannot leak the private copy.
                [IO.File]::Delete($legacyPath)
                $legacyEntry.Removed = $true
            }
        }
        foreach ($target in $targets) {
            $target.Temporary = New-PrivatePayloadFile $target.Payload $target.Directory $target.TempPrefix
            if (Test-RegularPath $target.Destination $false) {
                $target.HadExisting = $true
                $target.Backup = New-PrivatePayloadFile ([IO.File]::ReadAllBytes($target.Destination)) $target.Directory $target.BackupPrefix
            }
        }
        for ($index = 0; $index -lt $targets.Count; $index++) {
            $target = $targets[$index]
            # Mark published immediately after the rename succeeds so a later
            # verification failure still rolls the replacement back.
            Rename-PrivateFile $target.Temporary $target.Destination
            $target.Published = $true
            Assert-PublishedPrivateFile $target.Destination
        }
        # Record this publication's generation only after both renames and
        # their verification succeeded, so a failed staging by another
        # preflight cannot invalidate an older publication's rollback. The
        # previous generation is remembered so a failure here can restore the
        # marker that belongs to the files this failure hands back.
        $generationId = [Guid]::NewGuid().ToString('N')
        $previousManifest = ''
        $staleManifest = Get-ChildItem -LiteralPath $directory -Filter '.mcp.env.publish-manifest.*' -Force |
            Select-Object -First 1
        if ($null -ne $staleManifest) {
            # Only a manifest whose generation matches the current marker can
            # belong to the actual previous generation; anything else is stale.
            $staleGeneration = ''
            $staleLines = [IO.File]::ReadAllLines($staleManifest.FullName)
            if ($staleLines.Count -gt 0 -and $staleLines[0].StartsWith('generation|')) {
                $staleGeneration = $staleLines[0].Substring('generation|'.Length).Trim()
            }
            $currentMarker = ''
            if ([IO.File]::Exists($generationFile)) {
                $currentMarker = [IO.File]::ReadAllText($generationFile).Trim()
            }
            if ($staleGeneration -and $staleGeneration -eq $currentMarker) {
                $previousManifest = $staleManifest.FullName
            }
            # A manifest whose generation no longer matches the marker may
            # belong to another pending preflight's rollback chain; leave it in
            # place for that preflight (or the operator) to resolve instead of
            # deleting a possible predecessor.
        }
        $generationBackup = New-PrivatePayloadFile `
            ([Text.Encoding]::UTF8.GetBytes($generationId)) $directory '.mcp.env.publish-generation'
        Rename-PrivateFile $generationBackup $generationFile

        # Two-phase commit: hand every destination to Bash through a private
        # manifest. Backups stay registered until the manifest is written and
        # verified so a failure here still rolls the renames back.
        $manifestLines = @(
            "generation|$generationId",
            "previous|$script:previousGeneration",
            "previousManifest|$previousManifest"
        )
        foreach ($target in $targets) {
            if ($target.Backup) {
                $manifestLines += "backup|$($target.Backup)|$($target.Destination)"
            } else {
                $manifestLines += "absent||$($target.Destination)"
            }
        }
        foreach ($legacy in $legacyTargets) {
            $manifestLines += "legacy|$($legacy.Backup)|$($legacy.Original)"
        }
        $manifestBytes = [Text.Encoding]::UTF8.GetBytes(($manifestLines -join "`n"))
        $manifestPath = New-PrivatePayloadFile $manifestBytes $directory '.mcp.env.publish-manifest'
        # Ownership transfers to the manifest; the finally block no longer owns
        # these files. CompleteSnapshot deletes them and RollbackSnapshot
        # restores them under the same mutex.
        foreach ($target in $targets) { $target.Backup = $null }
        foreach ($legacy in $legacyTargets) { $legacy.Backup = $null }
        $script:manifestPath = $manifestPath
    } catch {
        # A failed publish must not leave one new file beside the previous
        # snapshot; restore every replacement this helper already made. A
        # restore that fails keeps its private backup on disk (or, without a
        # backup, leaves the destination in place) and is reported, so the
        # operator can still recover.
        $originalError = $_
        $retainedPaths = @()
        foreach ($legacy in $legacyTargets) {
            if ($legacy.Retained -or -not $legacy.Removed) { continue }
            if (-not [IO.File]::Exists($legacy.Backup)) { continue }
            try {
                Rename-PrivateFile $legacy.Backup $legacy.Original
            } catch {
                # Keep the recovery copy; the finally block skips retained paths.
                $legacy.Retained = $true
                $retainedPaths += "legacy backup $([IO.Path]::GetFileName($legacy.Backup)) for $([IO.Path]::GetFileName($legacy.Original))"
            }
        }
        foreach ($target in $targets) {
            if (-not $target.Published) { continue }
            try {
                if ($target.HadExisting -and $target.Backup -and [IO.File]::Exists($target.Backup)) {
                    Rename-PrivateFile $target.Backup $target.Destination
                    Assert-PublishedPrivateFile $target.Destination
                    $target.Backup = $null
                } elseif ([IO.File]::Exists($target.Destination)) {
                    [IO.File]::Delete($target.Destination)
                }
                $target.Published = $false
            } catch {
                if ($target.Backup -and [IO.File]::Exists($target.Backup)) {
                    # Keep the recovery copy on disk; the finally block only
                    # removes backups that this loop did not retain. Name the
                    # file before the cleanup field is cleared.
                    $retainedPaths += "backup $([IO.Path]::GetFileName($target.Backup)) for $([IO.Path]::GetFileName($target.Destination))"
                    $target.Backup = $null
                } else {
                    $retainedPaths += "published $([IO.Path]::GetFileName($target.Destination))"
                }
            }
        }
        # The destinations are back to the previous generation's files
        # (or empty on first publication). Restore the marker only if this
        # publication still owns it — a newer preflight may have taken over —
        # so an older preflight's rollback is not treated as stale.
        try {
            $currentGeneration = ''
            if ([IO.File]::Exists($generationFile)) {
                $currentGeneration = [IO.File]::ReadAllText($generationFile).Trim()
            }
            if ($currentGeneration -eq $generationId) {
                if ($script:previousGeneration) {
                    $generationRestore = New-PrivatePayloadFile `
                        ([Text.Encoding]::UTF8.GetBytes($script:previousGeneration)) $directory '.mcp.env.publish-generation'
                    Rename-PrivateFile $generationRestore $generationFile
                } elseif ([IO.File]::Exists($generationFile)) {
                    [IO.File]::Delete($generationFile)
                }
            }
        } catch {
            [Console]::Error.WriteLine(
                "Could not restore the previous publish generation marker at $generationFile")
        }
        foreach ($retainedPath in $retainedPaths) {
            [Console]::Error.WriteLine(
                "Could not roll back the previous credential snapshot; it remains as $retainedPath")
        }
        throw $originalError
    } finally {
        foreach ($legacy in $legacyTargets) {
            if ($legacy.Retained -or $null -eq $legacy.Backup -or
                -not [IO.File]::Exists($legacy.Backup)) { continue }
            try {
                [IO.File]::Delete($legacy.Backup)
            } catch {
                [Console]::Error.WriteLine(
                    "Could not remove the staged legacy copy at $($legacy.Backup)")
            }
        }
        foreach ($target in $targets) {
            foreach ($path in @($target.Temporary, $target.Backup)) {
                if ($null -eq $path -or -not [IO.File]::Exists($path)) { continue }
                try {
                    [IO.File]::Delete($path)
                } catch {
                    [Console]::Error.WriteLine(
                        "Could not remove the staged credential file at $path")
                }
            }
        }
    }
}
if ($script:manifestPath) {
    [Console]::Out.WriteLine($script:manifestPath)
}
