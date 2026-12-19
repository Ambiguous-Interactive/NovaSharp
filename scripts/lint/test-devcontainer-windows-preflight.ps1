# Exercise the host command with the Windows path expansion performed by the CLI.
$ErrorActionPreference = 'Stop'
$repo = Get-Item (Join-Path $PSScriptRoot '../..')
$config = Get-Content -LiteralPath (Join-Path $repo '.devcontainer/devcontainer.json') -Raw | ConvertFrom-Json
$fixture = [IO.Directory]::CreateTempSubdirectory('NovaSharp preflight ')
$workspace = $fixture.CreateSubdirectory('checkout with spaces')
$helpers = $workspace.CreateSubdirectory('.devcontainer')
$opencode = $workspace.CreateSubdirectory('.opencode')
$sourceFile = Join-Path $workspace '.env.local'
$envFile = Join-Path $helpers '.mcp.env'
$opencodeConfig = Join-Path $opencode 'opencode.json'
$currentSid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value

function Assert-PrivateAcl($path) {
    $acl = Get-Acl -LiteralPath $path
    if (!$acl.AreAccessRulesProtected) { throw "Inherited permissions on $path" }
    if ($acl.GetOwner([Security.Principal.SecurityIdentifier]).Value -ne $currentSid) {
        throw "Wrong owner on $path"
    }
    $rules = $acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])
    if ($rules.Count -ne 1 -or $rules[0].IdentityReference.Value -ne $currentSid -or
        $rules[0].AccessControlType -ne 'Allow' -or $rules[0].FileSystemRights -ne 'FullControl') {
        throw "Expected a single access rule granting the current user full control of $path"
    }
}

function Assert-OpenCodeOverride($expectedModel, $expectedApiKey) {
    $override = Get-Content -LiteralPath $opencodeConfig -Raw | ConvertFrom-Json
    if ($null -ne $expectedModel) {
        if ($override.model -cne $expectedModel) { throw "OpenCode override has the wrong model" }
    } elseif ($null -ne $override.model) {
        throw "OpenCode override unexpectedly set a default model"
    }
    $settings = $null
    if ($override.providers -and $override.providers.'deepseek-coding-plan') {
        $settings = $override.providers.'deepseek-coding-plan'.settings
    }
    if ($null -ne $expectedApiKey) {
        if (-not $settings -or $settings.apiKey -cne $expectedApiKey) {
            throw 'OpenCode override has the wrong DeepSeek key'
        }
    } elseif ($settings -and $null -ne $settings.apiKey) {
        throw 'OpenCode override unexpectedly kept a DeepSeek key'
    }
}

function Invoke-Preflight([switch]$ShouldFail) {
    $command, [string[]] $arguments = $config.initializeCommand | ForEach-Object {
        $_.Replace('${localWorkspaceFolder}', $workspace.FullName)
    }
    $output = & $command @arguments 2>&1
    $result = $LASTEXITCODE
    if (($output -join "`n") -match 'synthetic-(zai|github|deepseek|unrelated)') {
        throw 'Host preflight logged a credential'
    }
    if (($result -ne 0) -ne $ShouldFail.IsPresent) {
        throw "Unexpected preflight exit $result. $output"
    }
    return ($output -join "`n")
}

try {
    Copy-Item (Join-Path $repo '.devcontainer/check-mcp-env.sh') $helpers.FullName
    Copy-Item (Join-Path $repo '.devcontainer/mcp-env-windows.ps1') $helpers.FullName
    Push-Location -LiteralPath $workspace.FullName
    try {
        Invoke-Preflight
        if ((Get-Item -LiteralPath $envFile).Length -ne 0) { throw 'Expected an empty runtime credential file' }
        Assert-OpenCodeOverride $null $null
        if (Get-ChildItem -LiteralPath $helpers.FullName -Filter '.mcp.env.publish-manifest.*' -Force) {
            throw 'A snapshot manifest survived a completed preflight'
        }
        Assert-PrivateAcl $envFile
        Assert-PrivateAcl $opencodeConfig

        $expected = @('GITHUB_PERSONAL_ACCESS_TOKEN=synthetic-github', 'ZAI_API_KEY=synthetic-zai')
        [IO.File]::WriteAllLines($sourceFile, $expected + @('DEEPSEEK_CODING_PLAN_API_KEY=synthetic-deepseek', 'OTHER=synthetic-unrelated'))
        $acl = Get-Acl -LiteralPath $sourceFile
        $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
            [Security.Principal.SecurityIdentifier]::new('S-1-5-32-545'), 'Read', 'Allow'))
        Set-Acl -LiteralPath $sourceFile -AclObject $acl
        Invoke-Preflight
        Assert-PrivateAcl $sourceFile
        Assert-PrivateAcl $envFile
        Assert-PrivateAcl $opencodeConfig
        if ((Get-Content -LiteralPath $envFile) -join "`n" -cne ($expected -join "`n")) {
            throw 'Docker env file contains the wrong assignments'
        }
        Assert-OpenCodeOverride 'deepseek-coding-plan/deepseek-flash' 'synthetic-deepseek'
        if (Get-ChildItem -LiteralPath $helpers.FullName -Filter '.mcp.env.publish-manifest.*' -Force) {
            throw 'A snapshot manifest survived the credential publish'
        }

        [IO.File]::AppendAllText($sourceFile, "ZAI_API_KEY=duplicate`n")
        Invoke-Preflight -ShouldFail
        if ((Get-Content -LiteralPath $envFile) -join "`n" -cne ($expected -join "`n")) {
            throw 'Invalid input changed the last published file'
        }
        Assert-OpenCodeOverride 'deepseek-coding-plan/deepseek-flash' 'synthetic-deepseek'
        Remove-Item -LiteralPath $sourceFile
        Invoke-Preflight
        if ((Get-Item -LiteralPath $envFile).Length -ne 0) { throw 'Removed credentials survived' }
        Assert-OpenCodeOverride $null $null

        $outsideFile = Join-Path $fixture 'outside'
        [IO.File]::WriteAllText($outsideFile, 'sentinel')
        $managedOverlayFile = Join-Path $fixture 'managed-overlay'
        $managedOverlay = @'
{
  "x-novasharp-preflight": true,
  "model": "deepseek-coding-plan/deepseek-flash",
  "providers": {
    "deepseek-coding-plan": {
      "settings": {
        "baseURL": "https://api.deepseekv4pro.com/v1",
        "headerTimeout": 600000,
        "apiKey": "synthetic-deepseek"
      }
    }
  }
}
'@
        [IO.File]::WriteAllText($managedOverlayFile, $managedOverlay)
        $originalAcl = (Get-Acl -LiteralPath $outsideFile).Sddl
        foreach ($linkedPath in @($sourceFile, $envFile, $opencodeConfig)) {
            if ($linkedPath -eq $opencodeConfig) {
                # The overlay must look managed so the preflight reaches the
                # publisher's multiply-linked guard instead of the ownership
                # rejection; the link target is that managed overlay.
                $targetFile = $managedOverlayFile
                $targetContent = $managedOverlay
            } else {
                $targetFile = $outsideFile
                $targetContent = 'sentinel'
            }
            if ([IO.File]::Exists($linkedPath)) { [IO.File]::Delete($linkedPath) }
            New-Item -ItemType HardLink -Path $linkedPath -Target $targetFile | Out-Null
            $targetOriginalSddl = (Get-Acl -LiteralPath $targetFile).Sddl
            Invoke-Preflight -ShouldFail
            if ((Get-Acl -LiteralPath $targetFile).Sddl -ne $targetOriginalSddl -or
                [IO.File]::ReadAllText($targetFile) -cne $targetContent) {
                throw "Preflight modified a hardlink target: $targetFile"
            }
            [IO.File]::Delete($linkedPath)
        }

        # A junction does not require Windows developer mode or symlink privileges.
        # Restore each real directory before the next case so the later guard is
        # actually exercised against its own junction.
        $devcontainerJunctionTarget = Join-Path $fixture 'redirected-devcontainer'
        Move-Item -LiteralPath $helpers.FullName -Destination $devcontainerJunctionTarget
        New-Item -ItemType Junction -Path $helpers.FullName -Target $devcontainerJunctionTarget | Out-Null
        try {
            [IO.File]::WriteAllText($envFile, 'sentinel')
            $preflightOutput = Invoke-Preflight -ShouldFail
            if ($preflightOutput -notmatch '\.devcontainer must be a real directory') {
                throw "The .devcontainer junction was not rejected by its own guard. $preflightOutput"
            }
            if ([IO.File]::ReadAllText($envFile) -cne 'sentinel') { throw 'Preflight followed a junction' }
        } finally {
            [IO.Directory]::Delete($helpers.FullName)
            Move-Item -LiteralPath $devcontainerJunctionTarget -Destination $helpers.FullName
        }
        $opencodeJunctionTarget = Join-Path $fixture 'redirected-opencode'
        Move-Item -LiteralPath $opencode.FullName -Destination $opencodeJunctionTarget
        New-Item -ItemType Junction -Path $opencode.FullName -Target $opencodeJunctionTarget | Out-Null
        try {
            [IO.File]::WriteAllText($opencodeConfig, 'sentinel')
            $preflightOutput = Invoke-Preflight -ShouldFail
            if ($preflightOutput -notmatch '\.opencode must be a real directory') {
                throw "The .opencode junction was not rejected by its own guard. $preflightOutput"
            }
            if ([IO.File]::ReadAllText($opencodeConfig) -cne 'sentinel') {
                throw 'Preflight followed an .opencode junction'
            }
        } finally {
            [IO.Directory]::Delete($opencode.FullName)
            Move-Item -LiteralPath $opencodeJunctionTarget -Destination $opencode.FullName
        }
    } finally {
        Pop-Location
    }
} finally {
    if ($fixture.Parent.FullName -ne (Get-Item ([IO.Path]::GetTempPath())).FullName.TrimEnd('\') -or
        !$fixture.Name.StartsWith('NovaSharp preflight ')) { throw 'Unexpected fixture location' }
    Remove-Item -Recurse -Force -LiteralPath $fixture.FullName
}
Write-Output 'Windows host command, credential filtering and native ACL checks passed.'
