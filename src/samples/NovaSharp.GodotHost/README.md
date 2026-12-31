# NovaSharp Godot host sample

This project is the runnable Godot 4.8 .NET 10 desktop host from
[`docs/GodotIntegration.md`](../../../docs/GodotIntegration.md). It references the
runtime project directly so it tests the same public `NovaSharp` facade and
`[LuaObject]` generator that a Godot C# consumer uses.

## Run

1. Install Godot 4.8 with .NET 10 support.
1. Open `src/samples/NovaSharp.GodotHost/project.godot`.
1. Build the C# project, then run `HostConformance.tscn` (F6), or run headless
   from the repository root after building the Debug assembly:

```bash
dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Debug
godot --headless --path src/samples/NovaSharp.GodotHost --quit-after 30
```

The console must contain `NOVASHARP_GODOT_HOST PASS checks=8 generated=84` (and the
per-scenario `CHECK ... PASS` lines). Failure prints `NOVASHARP_GODOT_HOST FAIL`
and exits non-zero, including in headless editor runs.

`dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Release`
compiles the sample in CI without requiring the editor or an export template.
