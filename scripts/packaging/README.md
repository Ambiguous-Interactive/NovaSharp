# Packaging Scripts

Scripts for building and distributing NovaSharp packages.

## Scripts

### `build-unity-package.sh` / `build-unity-package.ps1`

Builds a Unity Package Manager (UPM) compatible package from the NovaSharp assemblies.

**Usage (Bash):**

```bash
./scripts/packaging/build-unity-package.sh --version 3.0.0 --output artifacts/unity
```

**Usage (PowerShell):**

```powershell
./scripts/packaging/build-unity-package.ps1 -Version "3.0.0" -OutputPath "artifacts/unity"
```

**Options:**

| Option                               | Description         | Default           |
| ------------------------------------ | ------------------- | ----------------- |
| `--version` / `-Version`             | Package version     | `3.0.0`           |
| `--output` / `-OutputPath`           | Output directory    | `artifacts/unity` |
| `--configuration` / `-Configuration` | Build configuration | `Release`         |

**Output Structure:**

```
artifacts/unity/com.wallstop-studios.novasharp/
├── package.json                    # UPM manifest
├── LICENSE.md
├── CHANGELOG.md
├── Analyzers/                      # [LuaObject] source generator (Unity 6+)
│   ├── WallstopStudios.NovaSharp.Interop.Generator.dll
│   └── WallstopStudios.NovaSharp.Interop.Generator.dll.meta  # RoslynAnalyzer, no platforms
├── Runtime/
│   ├── WallstopStudios.NovaSharp.Interpreter.dll
│   ├── WallstopStudios.NovaSharp.Interpreter.Infrastructure.dll
│   ├── WallstopStudios.NovaSharp.Runtime.asmdef
│   ├── System.Runtime.CompilerServices.Unsafe.dll
│   ├── ZString.dll
│   └── Debuggers/
│       ├── WallstopStudios.NovaSharp.RemoteDebugger.dll
│       ├── WallstopStudios.NovaSharp.VsCodeDebugger.dll
│       └── WallstopStudios.NovaSharp.Debuggers.asmdef
├── Documentation~/
│   ├── README.md
│   ├── UnityIntegration.md
│   ├── HostConformance.md
│   └── ThirdPartyLicenses.md
└── Samples~/
    ├── BasicUsage/
    │   └── NovaSharpBasicUsage.cs
    └── IL2CPPSpotCheck/
        ├── IL2CPPSpotCheck.unity
        ├── IL2CPPSpotCheckRunner.cs
        ├── HostConformance.cs      # Canonical shared scenarios injected at package time
        ├── HostConformance.cs.meta
        ├── SpotCheckCounter.cs     # [LuaObject] type bound by the generator
        └── README.md
```

Tracked Unity sample sources live under `src/unity/com.wallstop-studios.novasharp/Samples~`,
the canonical host scenarios live under `src/samples/NovaSharp.HostSamples`, and the
generator's `.meta` templates under `src/unity/com.wallstop-studios.novasharp/Analyzers`.
Both package scripts inject the canonical conformance source into `IL2CPPSpotCheck` and
verify the packaged copy and its `.meta`; they also fail when the generator, its
`RoslynAnalyzer` label, or its all-platforms-disabled import settings are missing.

## NuGet Publishing

NuGet packages are published via the `.github/workflows/nuget-publish.yml` workflow.

### Automatic Publishing (Releases)

When a GitHub Release is published:

1. The workflow extracts the version from the release tag (e.g., `v3.0.0` → `3.0.0`)
1. Builds and tests the solution
1. Packs NuGet packages with SourceLink enabled
1. Pushes to NuGet.org (requires `NUGET_API_KEY` secret)
1. Pushes to GitHub Packages

### Manual Publishing

1. Go to Actions → "NuGet Publish" workflow
1. Click "Run workflow"
1. Enter the version (e.g., `3.0.0`, `3.0.1-preview.1`)
1. Optionally enable "Dry run" to build without publishing

### Published Packages

| Package                                                | Description                                   |
| ------------------------------------------------------ | --------------------------------------------- |
| `WallstopStudios.NovaSharp.Interpreter`                | Core Lua interpreter                          |
| `WallstopStudios.NovaSharp.Interpreter.Infrastructure` | Shared infrastructure                         |
| `WallstopStudios.NovaSharp.VsCodeDebugger`             | VS Code Debug Adapter Protocol implementation |
| `WallstopStudios.NovaSharp.RemoteDebugger`             | Web-based remote debugger                     |

### Local Pack

To build NuGet packages locally:

```bash
# Build solution
dotnet build src/NovaSharp.sln -c Release

# Pack all publishable projects
dotnet pack src/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj \
    -c Release -o artifacts/packages

dotnet pack src/runtime/WallstopStudios.NovaSharp.Interpreter.Infrastructure/WallstopStudios.NovaSharp.Interpreter.Infrastructure.csproj \
    -c Release -o artifacts/packages

dotnet pack src/debuggers/WallstopStudios.NovaSharp.VsCodeDebugger/WallstopStudios.NovaSharp.VsCodeDebugger.csproj \
    -c Release -o artifacts/packages

dotnet pack src/debuggers/WallstopStudios.NovaSharp.RemoteDebugger/WallstopStudios.NovaSharp.RemoteDebugger.csproj \
    -c Release -o artifacts/packages
```

## Configuration

### NuGet Metadata

Shared NuGet metadata is defined in `Directory.Build.props`:

- Authors, Company, Product
- License (MIT)
- Repository URLs
- Package tags
- SourceLink configuration
- Symbol package generation

Project-specific metadata (Description, PackageId) is in each `.csproj` file.

### Secrets Required

| Secret          | Purpose                                    |
| --------------- | ------------------------------------------ |
| `NUGET_API_KEY` | API key for publishing to NuGet.org        |
| `GITHUB_TOKEN`  | Automatically provided for GitHub Packages |

## IL2CPP/AOT Considerations

When using NovaSharp in IL2CPP builds:

1. **Reflection-free interop**: Bind CLR types with the `[LuaObject]` source generator rather than runtime reflection descriptors. The generator emits direct dispatch, so no reflection metadata or `[Preserve]` attributes are required for bound types.

   ```csharp
   [LuaObject]
   internal sealed partial class MyGameClass
   {
       [LuaMember]
       public int Value { get; set; }
   }
   ```

1. **Sandboxing**: The sandbox features (instruction limits, memory tracking) work in IL2CPP builds.

1. **Spot-check scene**: Import the `IL2CPP Spot Check` sample, build it with IL2CPP, run the player, and inspect the player log for a line beginning with `NOVASHARP_IL2CPP_SPOTCHECK PASS`. Failures emit one line beginning with `NOVASHARP_IL2CPP_SPOTCHECK FAIL`.

See `docs/UnityIntegration.md` for detailed Unity integration guidance.
