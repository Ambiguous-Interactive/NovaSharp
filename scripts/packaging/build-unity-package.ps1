#Requires -Version 5.1
<#
.SYNOPSIS
    Build NovaSharp Unity package
.DESCRIPTION
    Builds the NovaSharp assemblies for Unity (netstandard2.1) and creates a
    Unity-compatible package structure with proper meta files and package.json.
.PARAMETER Version
    Package version (default: 3.0.0)
.PARAMETER OutputPath
    Output directory (default: artifacts/unity)
.PARAMETER Configuration
    Build configuration (default: Release)
.EXAMPLE
    ./build-unity-package.ps1 -Version "3.0.1"
.EXAMPLE
    ./build-unity-package.ps1 -Version "3.0.0-preview.1" -OutputPath "./my-output"
#>

[CmdletBinding()]
param(
    [Parameter()]
    [string]$Version = "3.0.0",

    [Parameter()]
    [string]$OutputPath = "",

    [Parameter()]
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = Resolve-Path (Join-Path $ScriptDir "../..")

if ([string]::IsNullOrEmpty($OutputPath)) {
    $OutputPath = Join-Path $RepoRoot "artifacts/unity"
}

Write-Host "🔨 Building NovaSharp Unity package v$Version" -ForegroundColor Cyan
Write-Host "   Output: $OutputPath"
Write-Host "   Configuration: $Configuration"
Write-Host ""

$PackageTemplateRoot = Join-Path $RepoRoot "src/unity/com.wallstop-studios.novasharp"
$SamplesSource = Join-Path $PackageTemplateRoot "Samples~"
$SharedConformanceSource = Join-Path $RepoRoot "src/samples/NovaSharp.HostSamples/HostConformance.cs"
$PackageRoot = Join-Path $OutputPath "com.wallstop-studios.novasharp"
$RuntimeDir = Join-Path $PackageRoot "Runtime"
$DebuggersDir = Join-Path $RuntimeDir "Debuggers"
$EditorDir = Join-Path $PackageRoot "Editor"
$DocsDir = Join-Path $PackageRoot "Documentation~"
$SamplesRoot = Join-Path $PackageRoot "Samples~"
$PackagedConformance = Join-Path $SamplesRoot "IL2CPPSpotCheck/HostConformance.cs"
$PathTrimChars = [char[]]@([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)

function Test-PathWithinOrEqual {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Candidate,

        [Parameter(Mandatory = $true)]
        [string]$Root
    )

    $candidateFullPath = [System.IO.Path]::GetFullPath($Candidate).TrimEnd($PathTrimChars)
    $rootFullPath = [System.IO.Path]::GetFullPath($Root).TrimEnd($PathTrimChars)

    if ([string]::Equals($candidateFullPath, $rootFullPath, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }

    return $candidateFullPath.StartsWith(
        $rootFullPath + [System.IO.Path]::DirectorySeparatorChar,
        [System.StringComparison]::OrdinalIgnoreCase)
}

function Test-PathOverlap {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Left,

        [Parameter(Mandatory = $true)]
        [string]$Right
    )

    return (Test-PathWithinOrEqual -Candidate $Left -Root $Right) -or (Test-PathWithinOrEqual -Candidate $Right -Root $Left)
}

if (-not (Test-Path $SamplesSource)) {
    throw "Missing Unity package sample templates: $SamplesSource"
}

if (Test-PathOverlap -Left $PackageRoot -Right $PackageTemplateRoot) {
    throw "Unity package output must not overlap tracked package templates: $PackageRoot"
}

if (Test-PathOverlap -Left $SamplesRoot -Right $SamplesSource) {
    throw "Unity package sample output must not overlap tracked sample templates: $SamplesRoot"
}

# Create output directories
New-Item -ItemType Directory -Path $RuntimeDir -Force | Out-Null
New-Item -ItemType Directory -Path $DebuggersDir -Force | Out-Null
New-Item -ItemType Directory -Path $EditorDir -Force | Out-Null
New-Item -ItemType Directory -Path $DocsDir -Force | Out-Null

# Build and publish assemblies
Write-Host "📦 Building assemblies..." -ForegroundColor Yellow

$InterpreterProject = Join-Path $RepoRoot "src/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj"
$RemoteDebuggerProject = Join-Path $RepoRoot "src/debuggers/WallstopStudios.NovaSharp.RemoteDebugger/WallstopStudios.NovaSharp.RemoteDebugger.csproj"
$VsCodeDebuggerProject = Join-Path $RepoRoot "src/debuggers/WallstopStudios.NovaSharp.VsCodeDebugger/WallstopStudios.NovaSharp.VsCodeDebugger.csproj"

& dotnet publish $InterpreterProject -c $Configuration -f netstandard2.1 -o $RuntimeDir -p:Version=$Version /p:DebugType=portable
if ($LASTEXITCODE -ne 0) { throw "Failed to build Interpreter" }

& dotnet publish $RemoteDebuggerProject -c $Configuration -f netstandard2.1 -o $DebuggersDir -p:Version=$Version /p:DebugType=portable
if ($LASTEXITCODE -ne 0) { throw "Failed to build RemoteDebugger" }

& dotnet publish $VsCodeDebuggerProject -c $Configuration -f netstandard2.1 -o $DebuggersDir -p:Version=$Version /p:DebugType=portable
if ($LASTEXITCODE -ne 0) { throw "Failed to build VsCodeDebugger" }

# Build the [LuaObject] source generator and analyzer. Unity runs it only inside its compiler:
# the tracked .meta labels it RoslynAnalyzer and enables it on no platform, so no player build
# includes it. RuntimeDependencySurfaceTUnitTests pins its Roslyn reference to Unity 6's 4.3.
$GeneratorProject = Join-Path $RepoRoot "src/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj"
$GeneratorDll = "WallstopStudios.NovaSharp.Interop.Generator.dll"
$GeneratorBuildDir = Join-Path ([System.IO.Path]::GetTempPath()) ([System.IO.Path]::GetRandomFileName())
$AnalyzersDir = Join-Path $PackageRoot "Analyzers"
try {
    & dotnet build $GeneratorProject -c $Configuration -o $GeneratorBuildDir -p:Version=$Version
    if ($LASTEXITCODE -ne 0) { throw "Failed to build Interop.Generator" }

    if (Test-Path $AnalyzersDir) {
        Remove-Item -LiteralPath $AnalyzersDir -Recurse -Force
    }
    Copy-Item -Path (Join-Path $PackageTemplateRoot "Analyzers") -Destination $AnalyzersDir -Recurse -Force
    Copy-Item (Join-Path $PackageTemplateRoot "Analyzers.meta") (Join-Path $PackageRoot "Analyzers.meta") -Force
    Copy-Item (Join-Path $GeneratorBuildDir $GeneratorDll) (Join-Path $AnalyzersDir $GeneratorDll) -Force
}
finally {
    if (Test-Path $GeneratorBuildDir) {
        Remove-Item -LiteralPath $GeneratorBuildDir -Recurse -Force
    }
}

# Clean up unnecessary files
Write-Host "🧹 Cleaning up..." -ForegroundColor Yellow
Get-ChildItem -Path $PackageRoot -Recurse -Include "*.deps.json", "*.runtimeconfig.json" | Remove-Item -Force -ErrorAction SilentlyContinue

# Remove duplicate assemblies from Debuggers folder
$DuplicateFiles = @(
    "WallstopStudios.NovaSharp.Interpreter.dll",
    "WallstopStudios.NovaSharp.Interpreter.pdb",
    "WallstopStudios.NovaSharp.Interpreter.xml",
    "WallstopStudios.NovaSharp.Interpreter.Infrastructure.dll",
    "WallstopStudios.NovaSharp.Interpreter.Infrastructure.pdb",
    "WallstopStudios.NovaSharp.Interpreter.Infrastructure.xml",
    "CommunityToolkit.HighPerformance.dll",
    "Microsoft.Extensions.ObjectPool.dll",
    "System.Text.Json.dll",
    "ZString.dll"
)
foreach ($file in $DuplicateFiles) {
    $filePath = Join-Path $DebuggersDir $file
    if (Test-Path $filePath) {
        Remove-Item $filePath -Force
    }
}

# Copy documentation
Write-Host "📝 Copying documentation..." -ForegroundColor Yellow
Copy-Item (Join-Path $RepoRoot "README.md") (Join-Path $DocsDir "README.md")
Copy-Item (Join-Path $RepoRoot "LICENSE") (Join-Path $PackageRoot "LICENSE")
Copy-Item (Join-Path $RepoRoot "docs/UnityIntegration.md") (Join-Path $DocsDir "UnityIntegration.md")
Copy-Item (Join-Path $RepoRoot "docs/HostConformance.md") (Join-Path $DocsDir "HostConformance.md")
Copy-Item (Join-Path $RepoRoot "docs/ThirdPartyLicenses.md") (Join-Path $DocsDir "ThirdPartyLicenses.md")

# Create package.json
Write-Host "📝 Creating package.json..." -ForegroundColor Yellow
$PackageJson = @{
    name = "com.wallstop-studios.novasharp"
    version = $Version
    displayName = "NovaSharp Lua Interpreter"
    description = "Multi-version Lua interpreter (5.1, 5.2, 5.3, 5.4) for Unity. Features comprehensive Lua compatibility, debugging support, bytecode dump/load, and seamless CLR interop. Supports IL2CPP/AOT builds."
    unity = "2021.3"
    unityRelease = "0f1"
    documentationUrl = "https://github.com/wallstop/NovaSharp"
    changelogUrl = "https://github.com/wallstop/NovaSharp/releases"
    licensesUrl = "https://github.com/wallstop/NovaSharp/blob/main/LICENSE"
    license = "MIT"
    keywords = @("lua", "interpreter", "scripting", "modding", "moonsharp")
    author = @{
        name = "Wallstop Studios"
        url = "https://github.com/wallstop"
    }
    repository = @{
        type = "git"
        url = "https://github.com/wallstop/NovaSharp.git"
    }
    samples = @(
        @{
            displayName = "Basic Usage"
            description = "Basic examples of running Lua scripts from C#"
            path = "Samples~/BasicUsage"
        },
        @{
            displayName = "IL2CPP Spot Check"
            description = "Minimal stopwatch scene for smoke-testing NovaSharp in IL2CPP player builds"
            path = "Samples~/IL2CPPSpotCheck"
        }
    )
}
$PackageJson | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $PackageRoot "package.json") -Encoding UTF8

# Create assembly definitions
$RuntimeAsmdef = @{
    name = "WallstopStudios.NovaSharp.Runtime"
    rootNamespace = "WallstopStudios.NovaSharp"
    references = @()
    includePlatforms = @()
    excludePlatforms = @()
    allowUnsafeCode = $false
    overrideReferences = $true
    precompiledReferences = @(
        "WallstopStudios.NovaSharp.Interpreter.dll",
        "WallstopStudios.NovaSharp.Interpreter.Infrastructure.dll",
        "CommunityToolkit.HighPerformance.dll",
        "Microsoft.Extensions.ObjectPool.dll",
        "System.Text.Json.dll",
        "ZString.dll"
    )
    autoReferenced = $true
    defineConstraints = @()
    versionDefines = @()
    noEngineReferences = $true
}
$RuntimeAsmdef | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $RuntimeDir "WallstopStudios.NovaSharp.Runtime.asmdef") -Encoding UTF8

$DebuggersAsmdef = @{
    name = "WallstopStudios.NovaSharp.Debuggers"
    rootNamespace = "WallstopStudios.NovaSharp"
    references = @("WallstopStudios.NovaSharp.Runtime")
    includePlatforms = @()
    excludePlatforms = @()
    allowUnsafeCode = $false
    overrideReferences = $true
    precompiledReferences = @(
        "WallstopStudios.NovaSharp.RemoteDebugger.dll",
        "WallstopStudios.NovaSharp.VsCodeDebugger.dll"
    )
    autoReferenced = $true
    defineConstraints = @()
    versionDefines = @()
    noEngineReferences = $true
}
$DebuggersAsmdef | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $DebuggersDir "WallstopStudios.NovaSharp.Debuggers.asmdef") -Encoding UTF8

# Copy package samples from tracked templates and inject the canonical shared
# host-conformance scenarios into the Unity smoke-test sample.
if (Test-Path $SamplesRoot) {
    Remove-Item -LiteralPath $SamplesRoot -Recurse -Force
}
New-Item -ItemType Directory -Path $SamplesRoot -Force | Out-Null
Copy-Item -Path (Join-Path $SamplesSource "*") -Destination $SamplesRoot -Recurse -Force
Copy-Item $SharedConformanceSource $PackagedConformance -Force
if ((Get-FileHash $SharedConformanceSource).Hash -ne (Get-FileHash $PackagedConformance).Hash) {
    throw "Unity package conformance check failed: packaged scenarios differ from the canonical source."
}
if (-not (Test-Path "$PackagedConformance.meta")) {
    throw "Unity package conformance check failed: missing HostConformance.cs.meta."
}

# Create CHANGELOG
$Changelog = @"
# Changelog

## [$Version] - $(Get-Date -Format "yyyy-MM-dd")

### Added
- Initial Unity Package Manager release
- NovaSharp Lua interpreter with multi-version support (5.1, 5.2, 5.3, 5.4)
- Remote debugger for browser-based debugging
- VS Code debugger adapter for IDE integration
- Comprehensive CLR interop support
- [LuaObject] source generator and analyzer (Unity 6 or later)
- Sandbox infrastructure with instruction/memory limits

### Notes
- Requires Unity 2021.3 or later
- Supports IL2CPP/AOT builds
- See documentation for detailed usage instructions
"@
Set-Content (Join-Path $PackageRoot "CHANGELOG.md") $Changelog -Encoding UTF8

# Copy LICENSE as LICENSE.md for Unity
Copy-Item (Join-Path $RepoRoot "LICENSE") (Join-Path $PackageRoot "LICENSE.md")

Write-Host "🔍 Verifying the interop generator..." -ForegroundColor Yellow
$GeneratorMeta = Join-Path $AnalyzersDir "$GeneratorDll.meta"
$GeneratorErrors = @()
if (-not (Test-Path (Join-Path $AnalyzersDir $GeneratorDll))) {
    $GeneratorErrors += "missing $GeneratorDll"
}
if (-not (Test-Path (Join-Path $PackageRoot "Analyzers.meta"))) {
    $GeneratorErrors += "missing Analyzers.meta"
}
if (-not (Test-Path $GeneratorMeta)) {
    $GeneratorErrors += "missing $GeneratorDll.meta"
}
else {
    $MetaLines = @(Get-Content $GeneratorMeta | ForEach-Object { $_.Trim() })
    if ($MetaLines -notcontains "- RoslynAnalyzer") {
        $GeneratorErrors += "$GeneratorDll.meta lacks the RoslynAnalyzer label"
    }
    $Enabled = @($MetaLines | Where-Object { $_.StartsWith("enabled:") })
    if ($Enabled.Count -eq 0 -or @($Enabled | Where-Object { $_ -ne "enabled: 0" }).Count -gt 0) {
        $GeneratorErrors += "$GeneratorDll.meta must enable the generator on no platform"
    }
}
if (Test-Path $AnalyzersDir) {
    $Extra = @(Get-ChildItem -Path $AnalyzersDir -File | Where-Object { $_.Name -ne $GeneratorDll -and $_.Name -ne "$GeneratorDll.meta" } | ForEach-Object { $_.Name })
    if ($Extra.Count -gt 0) {
        $GeneratorErrors += "unexpected files beside the generator: $($Extra -join ', ')"
    }
}
if ($GeneratorErrors.Count -gt 0) {
    throw "Unity package generator check failed: $($GeneratorErrors -join '; ')"
}

Write-Host ""
Write-Host "✅ Unity package built successfully!" -ForegroundColor Green
Write-Host ""
Write-Host "Package contents:" -ForegroundColor Cyan
Get-ChildItem -Path $PackageRoot -Recurse -File | ForEach-Object {
    Write-Host "  $($_.FullName.Replace($PackageRoot, ''))"
}
Write-Host ""
Write-Host "To use in Unity:" -ForegroundColor Yellow
Write-Host "  1. Open Unity Package Manager (Window > Package Manager)"
Write-Host "  2. Click '+' > Add package from disk..."
Write-Host "  3. Navigate to: $PackageRoot\package.json"
Write-Host ""
Write-Host "Or add to your project's manifest.json:" -ForegroundColor Yellow
Write-Host "  `"com.wallstop-studios.novasharp`": `"file:$PackageRoot`""
