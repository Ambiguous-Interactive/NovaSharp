# Unity Integration Guide

NovaSharp is developed and tested in a modern .NET environment (netstandard2.1 / net8.0) and then consumed from Unity. This guide explains how to turn a local build into Unity-ready assets without relying on legacy synchronisation scripts.

## 1. Build the Runtime for Unity

Target `netstandard2.1`, which is supported by Unity 2021+ (including IL2CPP players):

```powershell
dotnet publish src/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj `
    -c Release `
    -f netstandard2.1 `
    -o artifacts/unity/Interpreter
```

This produces:

- `WallstopStudios.NovaSharp.Interpreter.dll` – core runtime (required)
- `WallstopStudios.NovaSharp.Interpreter.pdb` – optional, include for better stack traces in development builds
- `WallstopStudios.NovaSharp.Interpreter.xml` – optional XML documentation for IDE hints inside Unity

Repeat for companion assemblies that ship with the interpreter:

```powershell
dotnet publish src/debuggers/WallstopStudios.NovaSharp.RemoteDebugger/WallstopStudios.NovaSharp.RemoteDebugger.csproj `
    -c Release -f netstandard2.1 -o artifacts/unity/RemoteDebugger

dotnet publish src/debuggers/WallstopStudios.NovaSharp.VsCodeDebugger/WallstopStudios.NovaSharp.VsCodeDebugger.csproj `
    -c Release -f netstandard2.1 -o artifacts/unity/VsCodeDebugger
```

> **Tip:** Use a staging folder such as `artifacts/unity` so the copies you drag into Unity are clearly separated from other build artefacts.

## 2. Copy into a Unity Project

Inside your Unity project, create (or reuse) the following layout:

```
Assets/
  Plugins/
    NovaSharp/
      Interpreter/
      Debugger/
```

Copy the published DLLs into the matching folders:

- `assets/Plugins/NovaSharp/Interpreter/` → `WallstopStudios.NovaSharp.Interpreter.dll` (+ optional PDB/XML)
- `assets/Plugins/NovaSharp/Debugger/` → `WallstopStudios.NovaSharp.RemoteDebugger.dll`, `WallstopStudios.NovaSharp.VsCodeDebugger.dll`

For IL2CPP builds, keep the PDBs out of the final player by leaving their `Inspector → Assembly Definition` settings unchecked, or omit them entirely once debugging is complete.

### Choose the Lua Version per Engine

Hosts use the root `NovaSharp` facade. Pick the Lua profile a mod needs through
`LuaEngineOptions.Version` when you create its engine:

```csharp
using NovaSharp;
using UnityEngine;

LuaEngineOptions options = new LuaEngineOptions(LuaEngineOptions.Default)
{
    Version = LuaVersion.Lua54,
    Print = line => Debug.Log($"[NovaSharp] {line}"),
};

using LuaEngine lua = LuaEngine.Create(options);
lua.Run(entryPointSource, "SampleMod");
```

The implementation namespaces (`WallstopStudios.NovaSharp.Interpreter.*`) are
internal, so `mod.json` manifest helpers and the legacy `Script` API are not part
of the host API.

#### Remote Debugger Quick Start

When hosting the remote debugger inside Unity (or any .NET game host), attach each
engine you want to inspect:

```csharp
using System;
using NovaSharp;
using UnityEngine;
using WallstopStudios.NovaSharp.RemoteDebugger;

RemoteDebuggerService debugger = new RemoteDebuggerService();
LuaEngine lua = LuaEngine.Create();

// Without freeRunAfterAttach, the first Run waits for a debugger client to connect.
debugger.Attach(lua, "Streaming Assets Mod", freeRunAfterAttach: true);

lua.Run(entryPointSource, "SampleMod");
Uri debuggerUrl = debugger.HttpUrlStringLocalHost;
if (debuggerUrl != null)
{
    Application.OpenURL(debuggerUrl.AbsoluteUri); // or surface the URL in your own UI
}
```

The VS Code server (`WallstopStudios.NovaSharp.VsCodeDebugger`) works the same way:
`new NovaSharpVsCodeDebugServer().Start().Attach(lua, "SampleMod")`.

## 3. Reference the Assemblies

1. In Unity, select each DLL and ensure **Any Platform** is enabled (or restrict as needed).
1. For editor-only tools (e.g., the VS Code debugger), tick **Editor** only.
1. If you are using assembly definition files (`.asmdef`), add references to the NovaSharp assemblies so your scripts can access the runtime.

## 4. Optional: Generate a Unity Package

For team distribution, wrap the copied files in a Unity package:

```powershell
nuget install unity-nuget -OutputDirectory tools # optional helper
# Or simply zip the Assets/Plugins/NovaSharp folder and share it.
```

Document the NovaSharp version/hash alongside the package so consumers know which runtime they are using.

The generated package includes an `IL2CPP Spot Check` sample. Import that sample, build the `IL2CPPSpotCheck` scene with IL2CPP, run the player, and inspect the player log for a line beginning with `NOVASHARP_IL2CPP_SPOTCHECK PASS`. A failure emits one line beginning with `NOVASHARP_IL2CPP_SPOTCHECK FAIL` and includes single-line exception type and message fields. This is a stopwatch smoke test for the Unity player path, not a replacement for the BenchmarkDotNet comparison suite.

## 5. Keep Tests in .NET, Not Unity

Interpreter tests now run exclusively via the TUnit host (`src/tests/NovaSharp.Interpreter.Tests.TUnit`). Keep Unity projects focused on runtime consumption; run the TUnit suite from the command line (CI already does this) instead of pulling the full test harness into Unity. Shared Lua fixtures remain under `src/tests/NovaSharp.Interpreter.Tests`.

______________________________________________________________________

For additional context on the build/test pipeline, see:

- `docs/Testing.md` – how to execute the consolidated TUnit suite and generate coverage.
- `docs/Modernization.md` – broader modernization milestones.
