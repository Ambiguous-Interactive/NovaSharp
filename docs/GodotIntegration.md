# Godot Integration Guide

NovaSharp is a C#/.NET library, so Godot 4 C# projects consume it through the
ordinary root `NovaSharp` facade. There is no Godot plugin, GDExtension, or
reflection bridge to install.

## Support boundary

- **Initial target:** Godot 4.8 with the .NET 10 desktop runtime, using C# scripts
  in the same project as the package. The sample pins `Godot.NET.Sdk/4.8.0` and
  compiles in CI; editor/export execution evidence is still pending. Older Godot
  .NET lines share the public API but are not a verified matrix cell until their
  sample result is recorded.
- **Lua and host boundary:** Lua runs inside a `LuaEngine`. Godot C# scripts
  call the facade directly; GDScript calls a thin C# `Node` method or signal if a
  GDScript scene needs access. Passing `LuaValue` or callback delegates directly
  through GDScript bindings is outside the supported contract.
- **Platform boundary:** desktop editor and desktop release builds are the
  supported target. Web, Android, and iOS exports are unverified until they
  have host conformance evidence, because they can restrict threads, reflection,
  native file access, or AOT compilation.
- **Sandboxing:** a Godot desktop process has the normal .NET filesystem and
  process access. Use `LuaEngineOptions.HardSandbox` (or a customized
  `LuaSandboxOptions`) for untrusted mods and scripts; do not assume Godot
  removes `io` or `os` automatically.

## Add NovaSharp to a Godot C# project

Reference the runtime in the project's `.csproj`:

```xml
<ItemGroup>
    <PackageReference Include="WallstopStudios.NovaSharp.Interpreter" Version="3.0.0" />
</ItemGroup>
```

For a repository checkout, use a `ProjectReference` to
`src/runtime/WallstopStudios.NovaSharp.Interpreter/WallstopStudios.NovaSharp.Interpreter.csproj`
instead. To bind C# types with `[LuaObject]`, add the source generator as an
analyzer reference:

```xml
<ItemGroup>
    <PackageReference Include="WallstopStudios.NovaSharp.Interop.Generator"
                      Version="3.0.0"
                      OutputItemType="Analyzer"
                      ReferenceOutputAssembly="false" />
</ItemGroup>
```

Keep the generator analyzer-only; it must not be copied into the exported game.

Create a `Node` that owns one `LuaEngine` per Lua context and dispose it with
the node:

```csharp
using Godot;
using NovaSharp;

public partial class ModHost : Node
{
    private LuaEngine _lua;

    public override void _Ready()
    {
        LuaEngineOptions options = new LuaEngineOptions(LuaEngineOptions.HardSandbox)
        {
            Version = LuaVersion.Lua54,
            Print = line => GD.Print($"[Lua] {line}"),
        };
        _lua = LuaEngine.Create(options);
        _lua.Globals["host_name"] = Name.ToString();
        _lua.Run("return host_name", "ready");
    }

    public override void _ExitTree()
    {
        _lua?.Dispose();
        _lua = null;
    }
}
```

The engine is not thread-safe. Keep creation, calls, and disposal on the Godot
main thread; run long scripts in small steps or behind your own worker boundary
rather than sharing one engine across threads.

## Runnable host sample

[`src/samples/NovaSharp.GodotHost`](../src/samples/NovaSharp.GodotHost) is a minimal Godot 4.8
project. It links the shared
[host conformance scenarios](HostConformance.md), binds a `[LuaObject]` type
through the generator, and prints one machine-readable line:

```bash
dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Debug
godot --headless --path src/samples/NovaSharp.GodotHost --quit-after 30
```

The Debug build produces the assembly Godot loads from a clean checkout.
Expected console output includes `NOVASHARP_GODOT_HOST PASS checks=8 generated=84`
and per-scenario `CHECK ... PASS` lines. Failures emit
`NOVASHARP_GODOT_HOST FAIL` and exit non-zero, including in headless editor runs.

CI compiles the sample with the pinned Godot SDK without needing the editor or
export templates:

```bash
dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Release
```

Record an editor/export execution result in `progress/` with the Godot version,
export platform, commit, command, and PASS line. Compilation is not execution
evidence.
