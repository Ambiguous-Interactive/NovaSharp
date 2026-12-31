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

Unity uses the limited platform accessor, which removes `io` and `os` file-system
and process access. Supplying `LuaEngineOptions.StandardInput`,
`StandardOutput`, or `StandardError` with host streams enables a stdio-only `io`
table (`io.read`, `io.write`, `io.stdin`/`stdout`/`stderr`, default-stream
`io.lines`/`io.input`/`io.output`, `io.flush`, `io.close`, and `io.type`).
`io.open`, `io.popen`, and `io.tmpfile` stay absent, and filename arguments to
`io.input`/`io.output`/`io.lines` raise a catchable Lua platform error. See
[Standard streams](https://github.com/Ambiguous-Interactive/NovaSharp/blob/main/docs/HostApi.md#standard-streams)
for the exact table shape and lifetime rules.

### Precompile Mod Chunks

To avoid parsing and compiling large mods on the Unity main thread, compile
them once and ship the versioned binary chunk alongside the mod:

```csharp
using LuaEngine compiler = LuaEngine.Create(new LuaEngineOptions
{
    Version = LuaVersion.Lua54,
});
LuaChunk chunk = compiler.Compile(entryPointSource, "mod.lua");
using (FileStream file = File.Create(Path.Combine(modPath, "mod.nsc")))
{
    chunk.Dump(file);
}

// At runtime in Unity:
byte[] bytes = File.ReadAllBytes(Path.Combine(modPath, "mod.nsc"));
LuaChunk loaded = lua.Load(bytes, "mod.lua");
loaded.Run();
```

The format records its format version and Lua compatibility version, so a
chunk compiled for another Lua version or a corrupted file raises
`LuaSyntaxException`. `LuaEngine.Load` is reflection-free for IL2CPP/AOT. If the
engine's sandbox sets `AllowBinaryChunks = false` (as `HardSandbox` does), both
`LuaEngine.Load` and Lua `load` reject binary chunks.

### Bind C# Types with `[LuaObject]`

Hosts expose C# objects to Lua through the `[LuaObject]` source generator
([Host API](https://github.com/Ambiguous-Interactive/NovaSharp/blob/main/docs/HostApi.md#binding-clr-types)). The UPM package ships it as
`Analyzers/WallstopStudios.NovaSharp.Interop.Generator.dll`, labeled
`RoslynAnalyzer` and enabled on no platform, so it runs inside Unity's compiler
and no player build includes it. It is built against Microsoft.CodeAnalysis 4.3,
the Roslyn version Unity 6 requires for source generators, so generated interop
needs Unity 6 or later. Earlier editors do not load it, and their `[LuaObject]`
types do not implement `ILuaObject`; the IL2CPP spot-check sample skips its
generated-interop check there. Editor and player evidence, including how far the
analyzer's scope reaches into assemblies with their own `.asmdef`, is tracked in
[#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344).

```csharp
using NovaSharp;

[LuaObject("enemy")]
public sealed partial class EnemyApi
{
    [LuaMember("health")]
    public int Health { get; set; }

    [LuaMember("damage")]
    public int Damage(int amount) => Health -= amount;
}

lua.Globals.Set("enemy", lua.CreateObject(new EnemyApi { Health = 100 }));
lua.Run("enemy:damage(25)");
```

When copying DLLs by hand (section 2), build the generator with
`dotnet build src/interop/WallstopStudios.NovaSharp.Interop.Generator -c Release`,
copy `WallstopStudios.NovaSharp.Interop.Generator.dll` into
`Assets/Plugins/NovaSharp/Analyzers/`, and in its Inspector disable every
platform and add the `RoslynAnalyzer` asset label.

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

1. In Unity, select each runtime and debugger DLL and ensure **Any Platform** is enabled (or restrict as needed). Leave the generator DLL in `Analyzers/` with every platform disabled.
1. For editor-only tools (e.g., the VS Code debugger), tick **Editor** only.
1. If you are using assembly definition files (`.asmdef`), add references to the NovaSharp assemblies so your scripts can access the runtime.

## 4. Optional: Generate a Unity Package

For team distribution, wrap the copied files in a Unity package:

```powershell
nuget install unity-nuget -OutputDirectory tools # optional helper
# Or simply zip the Assets/Plugins/NovaSharp folder and share it.
```

Document the NovaSharp version/hash alongside the package so consumers know which runtime they are using.

The generated package includes an `IL2CPP Spot Check` sample. Import that sample, build the `IL2CPPSpotCheck` scene with IL2CPP, run the player, and inspect the player log for a line beginning with `NOVASHARP_IL2CPP_SPOTCHECK PASS`. Its `conformance=8/8` field shows that the shared host-conformance scenarios from `HostConformance.cs` passed across Lua 5.1–5.5, its `generated=42` field shows that the package's source generator bound a `[LuaObject]` type in the player, and its `stdio=ok` field shows the stdio-only `io` path ran against host-supplied standard streams. A failure emits one line beginning with `NOVASHARP_IL2CPP_SPOTCHECK FAIL` and includes single-line exception type and message fields. This is a stopwatch smoke test for the Unity player path, not a replacement for the BenchmarkDotNet comparison suite.

The core runtime checks match the shared [host conformance](HostConformance.md)
scenarios used by the .NET and Godot hosts. Unity Mono, IL2CPP, and WebGL
execution evidence is tracked in
[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294); a
compiled UPM package or a .NET sample pass does not replace a player-log result.
The supported Unity matrix is Unity 2021.3+ Mono with the runtime sample, and
Unity 6+ when using the `[LuaObject]` source generator.

## 5. Keep Tests in .NET, Not Unity

Interpreter tests now run exclusively via the TUnit host (`src/tests/NovaSharp.Interpreter.Tests.TUnit`). Keep Unity projects focused on runtime consumption; run the TUnit suite from the command line (CI already does this) instead of pulling the full test harness into Unity. Shared Lua fixtures remain under `src/tests/NovaSharp.Interpreter.Tests`.

______________________________________________________________________

For additional context on the build/test pipeline, see:

- `docs/Testing.md` – how to execute the consolidated TUnit suite and generate coverage.
- `docs/Modernization.md` – broader modernization milestones.
