#!/usr/bin/env bash
#
# build-unity-package.sh - Build NovaSharp Unity package
#
# Usage: ./scripts/packaging/build-unity-package.sh [--version VERSION] [--output DIR]
#
# Builds the NovaSharp assemblies for Unity (netstandard2.1) and creates a
# Unity-compatible package structure with proper meta files and package.json.
#

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

# Default values
VERSION="3.0.0"
OUTPUT_DIR="$REPO_ROOT/artifacts/unity"
CONFIGURATION="Release"

# Parse arguments
while [[ $# -gt 0 ]]; do
    case $1 in
        --version)
            VERSION="$2"
            shift 2
            ;;
        --output)
            OUTPUT_DIR="$2"
            shift 2
            ;;
        --configuration)
            CONFIGURATION="$2"
            shift 2
            ;;
        -h|--help)
            echo "Usage: $0 [--version VERSION] [--output DIR] [--configuration CONFIG]"
            echo ""
            echo "Options:"
            echo "  --version VERSION      Package version (default: 3.0.0)"
            echo "  --output DIR           Output directory (default: artifacts/unity)"
            echo "  --configuration CONFIG Build configuration (default: Release)"
            exit 0
            ;;
        *)
            echo "Unknown option: $1"
            exit 1
            ;;
    esac
done

if ! command -v python3 >/dev/null 2>&1; then
    echo "build-unity-package.sh requires python3 for portable path canonicalization." >&2
    echo "Install Python 3 or add python3 to PATH before running this script." >&2
    exit 1
fi

echo "🔨 Building NovaSharp Unity package v$VERSION"
echo "   Output: $OUTPUT_DIR"
echo "   Configuration: $CONFIGURATION"
echo ""

path_is_within_or_equal() {
    local candidate="$1"
    local root="$2"

    python3 - "$candidate" "$root" <<'PY'
import pathlib
import sys

candidate = pathlib.Path(sys.argv[1]).resolve(strict=False)
root = pathlib.Path(sys.argv[2]).resolve(strict=False)

try:
    candidate.relative_to(root)
except ValueError:
    sys.exit(1)

sys.exit(0)
PY
}

canonical_path() {
    python3 -c 'import pathlib, sys; print(pathlib.Path(sys.argv[1]).resolve(strict=False))' "$1"
}

paths_overlap() {
    local left="$1"
    local right="$2"

    path_is_within_or_equal "$left" "$right" || path_is_within_or_equal "$right" "$left"
}

PACKAGE_TEMPLATE_ROOT="$REPO_ROOT/src/unity/com.wallstop-studios.novasharp"
SAMPLES_SOURCE="$PACKAGE_TEMPLATE_ROOT/Samples~"
PACKAGE_ROOT="$OUTPUT_DIR/com.wallstop-studios.novasharp"
SAMPLES_TARGET="$PACKAGE_ROOT/Samples~"
SHARED_CONFORMANCE_SOURCE="$REPO_ROOT/src/samples/NovaSharp.HostSamples/HostConformance.cs"
PACKAGED_CONFORMANCE="$SAMPLES_TARGET/IL2CPPSpotCheck/HostConformance.cs"

if [[ ! -d "$SAMPLES_SOURCE" ]]; then
    echo "Missing Unity package sample templates: $SAMPLES_SOURCE" >&2
    exit 1
fi

if paths_overlap "$PACKAGE_ROOT" "$PACKAGE_TEMPLATE_ROOT"; then
    echo "Unity package output must not overlap tracked package templates: $PACKAGE_ROOT" >&2
    exit 1
fi

if paths_overlap "$SAMPLES_TARGET" "$SAMPLES_SOURCE"; then
    echo "Unity package sample output must not overlap tracked sample templates: $SAMPLES_TARGET" >&2
    exit 1
fi

# Create output directories
mkdir -p "$PACKAGE_ROOT/Runtime"
mkdir -p "$PACKAGE_ROOT/Runtime/Debuggers"
mkdir -p "$PACKAGE_ROOT/Editor"
mkdir -p "$PACKAGE_ROOT/Documentation~"

# Build and publish assemblies
echo "📦 Building assemblies..."

dotnet publish "$REPO_ROOT/src/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj" \
    -c "$CONFIGURATION" \
    -f netstandard2.1 \
    -o "$PACKAGE_ROOT/Runtime" \
    -p:Version="$VERSION" \
    /p:DebugType=portable

dotnet publish "$REPO_ROOT/src/debuggers/WallstopStudios.NovaSharp.RemoteDebugger/WallstopStudios.NovaSharp.RemoteDebugger.csproj" \
    -c "$CONFIGURATION" \
    -f netstandard2.1 \
    -o "$PACKAGE_ROOT/Runtime/Debuggers" \
    -p:Version="$VERSION" \
    /p:DebugType=portable

dotnet publish "$REPO_ROOT/src/debuggers/WallstopStudios.NovaSharp.VsCodeDebugger/WallstopStudios.NovaSharp.VsCodeDebugger.csproj" \
    -c "$CONFIGURATION" \
    -f netstandard2.1 \
    -o "$PACKAGE_ROOT/Runtime/Debuggers" \
    -p:Version="$VERSION" \
    /p:DebugType=portable

# Build the [LuaObject] source generator and analyzer. Unity runs it only inside its compiler:
# the tracked .meta labels it RoslynAnalyzer and enables it on no platform, so no player build
# includes it. RuntimeDependencySurfaceTUnitTests pins its Roslyn reference to Unity 6's 4.3.
GENERATOR_DLL="WallstopStudios.NovaSharp.Interop.Generator.dll"
GENERATOR_BUILD_DIR="$(mktemp -d)"
trap 'rm -rf "$GENERATOR_BUILD_DIR"' EXIT

dotnet build "$REPO_ROOT/src/interop/WallstopStudios.NovaSharp.Interop.Generator/WallstopStudios.NovaSharp.Interop.Generator.csproj" \
    -c "$CONFIGURATION" \
    -o "$GENERATOR_BUILD_DIR" \
    -p:Version="$VERSION"

rm -rf "$PACKAGE_ROOT/Analyzers"
cp -R "$PACKAGE_TEMPLATE_ROOT/Analyzers" "$PACKAGE_ROOT/Analyzers"
cp "$PACKAGE_TEMPLATE_ROOT/Analyzers.meta" "$PACKAGE_ROOT/Analyzers.meta"
cp "$GENERATOR_BUILD_DIR/$GENERATOR_DLL" "$PACKAGE_ROOT/Analyzers/$GENERATOR_DLL"

# Clean up unnecessary files from publish output
echo "🧹 Cleaning up..."
find "$PACKAGE_ROOT" -name "*.deps.json" -delete 2>/dev/null || true
find "$PACKAGE_ROOT" -name "*.runtimeconfig.json" -delete 2>/dev/null || true

# Move dependencies to avoid duplication in Debuggers folder
# (They're already in Runtime from the Interpreter publish)
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Interpreter.dll" 2>/dev/null || true
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Interpreter.pdb" 2>/dev/null || true
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Interpreter.xml" 2>/dev/null || true
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Interpreter.Infrastructure.dll" 2>/dev/null || true
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Interpreter.Infrastructure.pdb" 2>/dev/null || true
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Interpreter.Infrastructure.xml" 2>/dev/null || true
# Remove duplicate third-party dependencies from Debuggers
rm -f "$PACKAGE_ROOT/Runtime/Debuggers/ZString.dll" 2>/dev/null || true

# Copy documentation
cp "$REPO_ROOT/README.md" "$PACKAGE_ROOT/Documentation~/README.md"
cp "$REPO_ROOT/LICENSE" "$PACKAGE_ROOT/LICENSE"
cp "$REPO_ROOT/docs/UnityIntegration.md" "$PACKAGE_ROOT/Documentation~/UnityIntegration.md"
cp "$REPO_ROOT/docs/HostConformance.md" "$PACKAGE_ROOT/Documentation~/HostConformance.md"
cp "$REPO_ROOT/docs/ThirdPartyLicenses.md" "$PACKAGE_ROOT/Documentation~/ThirdPartyLicenses.md"

# Create package.json for Unity Package Manager
echo "📝 Creating package.json..."
cat > "$PACKAGE_ROOT/package.json" << EOF
{
  "name": "com.wallstop-studios.novasharp",
  "version": "$VERSION",
  "displayName": "NovaSharp Lua Interpreter",
  "description": "Multi-version Lua interpreter (5.1, 5.2, 5.3, 5.4) for Unity. Features comprehensive Lua compatibility, debugging support, bytecode dump/load, and seamless CLR interop. Supports IL2CPP/AOT builds.",
  "unity": "2021.3",
  "unityRelease": "0f1",
  "documentationUrl": "https://github.com/wallstop/NovaSharp",
  "changelogUrl": "https://github.com/wallstop/NovaSharp/releases",
  "licensesUrl": "https://github.com/wallstop/NovaSharp/blob/main/LICENSE",
  "license": "MIT",
  "keywords": [
    "lua",
    "interpreter",
    "scripting",
    "modding",
    "moonsharp"
  ],
  "author": {
    "name": "Wallstop Studios",
    "url": "https://github.com/wallstop"
  },
  "repository": {
    "type": "git",
    "url": "https://github.com/wallstop/NovaSharp.git"
  },
  "samples": [
    {
      "displayName": "Basic Usage",
      "description": "Basic examples of running Lua scripts from C#",
      "path": "Samples~/BasicUsage"
    },
    {
      "displayName": "IL2CPP Spot Check",
      "description": "Minimal stopwatch scene for smoke-testing NovaSharp in IL2CPP player builds",
      "path": "Samples~/IL2CPPSpotCheck"
    }
  ]
}
EOF

# Create assembly definition for Runtime
echo "📝 Creating assembly definitions..."
cat > "$PACKAGE_ROOT/Runtime/WallstopStudios.NovaSharp.Runtime.asmdef" << 'EOF'
{
    "name": "WallstopStudios.NovaSharp.Runtime",
    "rootNamespace": "WallstopStudios.NovaSharp",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "WallstopStudios.NovaSharp.Interpreter.dll",
        "WallstopStudios.NovaSharp.Interpreter.Infrastructure.dll",
        "ZString.dll"
    ],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": true
}
EOF

cat > "$PACKAGE_ROOT/Runtime/Debuggers/WallstopStudios.NovaSharp.Debuggers.asmdef" << 'EOF'
{
    "name": "WallstopStudios.NovaSharp.Debuggers",
    "rootNamespace": "WallstopStudios.NovaSharp",
    "references": [
        "WallstopStudios.NovaSharp.Runtime"
    ],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "WallstopStudios.NovaSharp.RemoteDebugger.dll",
        "WallstopStudios.NovaSharp.VsCodeDebugger.dll"
    ],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": true
}
EOF

# Copy package samples from tracked templates and inject the canonical shared
# host-conformance scenarios into the Unity smoke-test sample.
rm -rf "$SAMPLES_TARGET"
cp -R "$SAMPLES_SOURCE" "$PACKAGE_ROOT/"
cp "$SHARED_CONFORMANCE_SOURCE" "$PACKAGED_CONFORMANCE"
if ! cmp -s "$SHARED_CONFORMANCE_SOURCE" "$PACKAGED_CONFORMANCE"; then
    echo "Unity package conformance check failed: packaged scenarios differ from the canonical source." >&2
    exit 1
fi
if [[ ! -f "$PACKAGED_CONFORMANCE.meta" ]]; then
    echo "Unity package conformance check failed: missing HostConformance.cs.meta." >&2
    exit 1
fi

# Create CHANGELOG
cat > "$PACKAGE_ROOT/CHANGELOG.md" << EOF
# Changelog

## [$VERSION] - $(date +%Y-%m-%d)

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
EOF

# Create LICENSE.md (Unity prefers .md extension in packages)
cp "$REPO_ROOT/LICENSE" "$PACKAGE_ROOT/LICENSE.md"

echo "🔍 Verifying the interop generator..."
python3 - "$PACKAGE_ROOT" "$GENERATOR_DLL" <<'PY'
import pathlib
import sys

root = pathlib.Path(sys.argv[1])
analyzers = root / "Analyzers"
dll = analyzers / sys.argv[2]
meta = analyzers / (sys.argv[2] + ".meta")
errors = []
if not dll.is_file():
    errors.append(f"missing {dll}")
if not (root / "Analyzers.meta").is_file():
    errors.append("missing Analyzers.meta")
if not meta.is_file():
    errors.append(f"missing {meta}")
else:
    lines = [line.strip() for line in meta.read_text(encoding="utf-8").splitlines()]
    if "- RoslynAnalyzer" not in lines:
        errors.append(f"{meta.name} lacks the RoslynAnalyzer label")
    enabled = [line for line in lines if line.startswith("enabled:")]
    if not enabled or any(line != "enabled: 0" for line in enabled):
        errors.append(f"{meta.name} must enable the generator on no platform")
if analyzers.is_dir():
    extra = sorted(p.name for p in analyzers.iterdir() if p.name not in {dll.name, meta.name})
    if extra:
        errors.append("unexpected files beside the generator: " + ", ".join(extra))
for error in errors:
    print(f"Unity package generator check failed: {error}", file=sys.stderr)
sys.exit(1 if errors else 0)
PY

echo ""
echo "✅ Unity package built successfully!"
echo ""
echo "Package contents:"
find "$PACKAGE_ROOT" -type f | sort | sed "s|$PACKAGE_ROOT/|  |"
echo ""
echo "To use in Unity:"
echo "  1. Open Unity Package Manager (Window > Package Manager)"
echo "  2. Click '+' > Add package from disk..."
echo "  3. Navigate to: $PACKAGE_ROOT/package.json"
echo ""
echo "Or add to your project's manifest.json:"
echo "  \"com.wallstop-studios.novasharp\": \"file:$(canonical_path "$PACKAGE_ROOT")\""
