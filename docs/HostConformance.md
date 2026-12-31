# Host Conformance

NovaSharp is embedded in hosts with different runtimes, compilers, and export
constraints. This document defines the shared bar for calling the public
`NovaSharp` facade from a host, and records which host lanes have observed
evidence.

## Support boundary

| Host          | Status                    | Runtime and Lua coverage                                                                                                                                                                                                         |
| ------------- | ------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| .NET          | Verified in CI            | `net8.0` facade samples run the shared conformance scenarios against Lua 5.1–5.5.                                                                                                                                                |
| Unity 2021.3+ | Target, execution pending | Mono editor and IL2CPP players use the `netstandard2.1` UPM package. Generated interop requires Unity 6 (Roslyn 4.3). WebGL player evidence is tracked by [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294). |
| Godot 4.8     | Target, execution pending | Godot's C#/.NET 10 desktop runtime consumes the NuGet/package facade. GDScript and alternative engines, web, and mobile exports are not supported until they have recorded evidence.                                             |

A host is supported only for a matrix cell whose scenario evidence has been
recorded in `progress/` with the host version, backend, commit, command, and
the machine-readable result line. CI compilation alone proves build
compatibility, not execution on an engine player.

## Shared scenarios

The canonical implementation is
[`src/samples/NovaSharp.HostSamples/HostConformance.cs`](../src/samples/NovaSharp.HostSamples/HostConformance.cs).
`B0Samples` and the Godot host sample link the same source file. The Unity
package build copies the same canonical file into the `IL2CPPSpotCheck` sample
and rejects a packaged copy that differs or lacks its `.meta`; future host
samples reuse it instead of duplicating behavior checks.

| Scenario            | Required observation                                                                                                       |
| ------------------- | -------------------------------------------------------------------------------------------------------------------------- |
| `engine.execute`    | `LuaEngine.Create`, `Run`, and the public `Lua` operations return the expected result on every supported Lua version.      |
| `host.callback`     | A C# callback receives the owning `LuaContext`, reads arguments, and returns a `LuaValue`; Lua sees the returned value.    |
| `lua.call`          | A `LuaFunction` loaded from Lua can be called from C# with explicit `LuaValue` arguments and returns a `LuaValue`.         |
| `sandbox.isolation` | `LuaEngineOptions.HardSandbox` denies `io` and `load` while keeping host-provided globals available.                       |
| `chunk.roundtrip`   | `Compile`, `LuaChunk.Dump`, and `LuaEngine.Load` carry a chunk across engines for the same Lua version without reflection. |
| `error.translation` | A Lua runtime error surfaces as `LuaRuntimeException` with the original payload in `Message`.                              |
| `coroutine.yield`   | Lua coroutine yield and resume produce the expected result on every supported Lua version.                                 |
| `stdio.capture`     | Host-supplied `StandardOutput` captures both `print` and `io.write`, including the limited-platform stdio path.            |

Host-specific samples add checks for capabilities they exercise:

- `[LuaObject]` generated interop is checked by `B0Samples`, the Unity IL2CPP
  spot check (Unity 6+), and the Godot host sample.
- Unity's limited platform verifies that `io.open`, `io.popen`, and
  `io.tmpfile` stay absent while the supplied stdio table works.
- Godot uses the ordinary .NET platform by default. Applications that load
  untrusted content should use `LuaEngineOptions.HardSandbox` rather than rely on
  the engine's host platform to remove filesystem access.

## Running the evidence

The .NET and compilation gates run in CI:

```bash
dotnet run --project src/samples/WallstopStudios.NovaSharp.B0Samples/WallstopStudios.NovaSharp.B0Samples.csproj -c Release
dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Release -p:RestoreLockedMode=true
```

The .NET sample prints one `conformance: <scenario>; passed=True` line per
scenario and exits non-zero when any check fails.

The engine execution commands and expected `PASS` lines live in the
[Unity integration guide](UnityIntegration.md) and
[Godot integration guide](GodotIntegration.md). A failure must be recorded with
the full host/backend pair and must not be waived by a passing .NET sample.
