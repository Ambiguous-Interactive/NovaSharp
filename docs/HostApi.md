# Host API

The root `NovaSharp` namespace is the runtime's only public API. Hosts create a
`LuaEngine` from `LuaEngineOptions`, run or compile Lua, exchange `LuaValue`,
`LuaTable`, `LuaFunction`, and `LuaCoroutine` handles, and register
`LuaCallback`s. `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` in the
runtime project list every public member, and the build fails on any change
that is not recorded there.

Everything under `WallstopStudios.NovaSharp.Interpreter.*` is internal.
Repository tooling, tests, and the debuggers reach it as friend assemblies.

## Binding CLR types

Mark a partial type with `[LuaObject]` and its members with `[LuaMember]` or
`[LuaMetamethod]`. The `WallstopStudios.NovaSharp.Interop.Generator` analyzer
emits direct, reflection-free dispatch and implements `ILuaObject` explicitly,
so the bound type gains no public members. `LuaEngine.CreateObject` turns an
instance into a `LuaValue` that the host stores like any other value: as a
global, in a table it builds, as a callback result, or as a `Call` argument.

```csharp
using LuaEngine lua = LuaEngine.Create();
lua.Globals.Set("player", lua.CreateObject(new Player { Health = 100 }));
lua.Run("return player.damage(25)");

[LuaObject("player")]
internal sealed partial class Player
{
    [LuaMember("health")]
    public int Health { get; set; }

    [LuaMember("damage")]
    public int Damage(int amount) => Health -= amount;
}
```

Each `CreateObject` call creates a new value, so two values for one instance
are not equal in Lua, but both read and write the same instance. A value type
is bound as a copy, and the generic method does not box it. The `[LuaObject]`
name only prefixes the generated callback names (`player.damage`); it is not a
global name, so a host can bind any number of instances under names it chooses.
[`GeneratedInteropSample.cs`](../src/samples/WallstopStudios.NovaSharp.B0Samples/GeneratedInteropSample.cs)
is a complete consumer.
Static members, overloads, optional parameters, and indexers are not bindable
yet: the analyzer rejects them at build time (`NS0003`, `NS0004`), and
`[LuaMember]` cannot be applied to constructors
([#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336)).

## Host capability decisions

The facade-only cutover (session 262) left several legacy host capabilities
without a public entry point. Each has a decision
([#331](https://github.com/Ambiguous-Interactive/NovaSharp/issues/331)). A
dropped capability has no public API; its implementation stays internal only
where the runtime or repository tooling still uses it. Nothing is kept as a
compatibility shim.

| Capability                                                                           | Decision                                                                                                                                                                                                                     | Host route                                                                                                          |
| ------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| Reflection-based CLR interop (`UserData`, descriptors, converters, proxies)          | Dropped. Reflection does not survive IL2CPP stripping, and per-access reflection is slower than generated dispatch. [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339) removes the unreachable machinery. | `[LuaObject]` generated bindings. Hardwire, the previous code generator, was removed in session 263.                |
| Standard input, output, and error streams                                            | Adopted in session 263.                                                                                                                                                                                                      | `LuaEngineOptions.StandardInput`, `StandardOutput`, and `StandardError`; see [Standard streams](#standard-streams). |
| Platform accessor, file system, and environment hooks (`IPlatformAccessor`)          | Dropped.                                                                                                                                                                                                                     | `LuaEngineOptions.Loader` for script files, `Sandbox` and `Modules` to deny `io` and `os` access.                   |
| Precompiled chunks (`Script.Dump`, binary load)                                      | Adopted after A2 versions the chunk format ([#337](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337)). Exposing today's unversioned format would freeze it.                                                     | Until then, compile source with `LuaEngine.Compile`. Scripts keep `string.dump` and binary `load`.                  |
| Mod hosting (`ModManager`, `ModContainer`, `mod.json` compatibility helpers)         | Dropped. B3/B4 designs capability-based mod isolation on the facade instead.                                                                                                                                                 | One `LuaEngine` per mod, with `Version`, `Sandbox`, and `Loader` set from the host's own manifest.                  |
| JSON conversion (`JsonTableConverter`)                                               | Dropped.                                                                                                                                                                                                                     | The Lua `json` module (`LuaCoreModules.Json`), or a host serializer that walks `LuaTable.TryGetNext`.               |
| REPL helpers (`ReplInterpreter`)                                                     | Dropped.                                                                                                                                                                                                                     | The `nova` CLI.                                                                                                     |
| Custom module registration (`ModuleRegister.RegisterModuleType`)                     | Dropped.                                                                                                                                                                                                                     | Build module tables with `CreateTable` and `CreateCallback`, or register `[LuaObject]` bindings.                    |
| Deterministic providers (`DeterministicRandomProvider`, `DeterministicTimeProvider`) | Dropped.                                                                                                                                                                                                                     | Implement `ILuaRandomProvider` and `ILuaTimeProvider` and set `LuaEngineOptions.Random` and `Time`.                 |
| Debugger internals (`IDebugger`, `DebugService`, watch types)                        | Dropped.                                                                                                                                                                                                                     | `NovaSharpVsCodeDebugServer.Attach(LuaEngine, ...)` and `RemoteDebuggerService.Attach(LuaEngine, ...)`.             |

## Standard streams

`LuaEngineOptions.StandardInput`, `StandardOutput`, and `StandardError` replace
the platform streams for one engine. `null` keeps the platform stream, a
non-null stream must be readable (input) or writable (output and error), and
the engine never disposes a host stream.

- `io.stdin`, `io.read`, and `loadfile` or `dofile` without a file name read
  `StandardInput`.
- `io.stdout` and `io.write` write `StandardOutput`. When `Print` is `null`,
  `print` writes there too, through the `io.stdout` handle, so it stays in
  order with writes to `io.stdout`. As in reference Lua, `print` writes to
  stdout even after `io.output` changes the default output, flushes after each
  line in Lua 5.2+ (not in 5.1), and ignores write failures.
- `io.stderr` and Lua 5.4+ `warn` output (after `warn("@on")`, with no `_WARN`
  handler) write `StandardError`.
- `LuaEngine.Dispose` flushes text buffered in `io.stdout`, `io.stderr`, and
  the default output file, so output a script buffered with `setvbuf("full")`
  reaches the host stream. A failing or already disposed host stream does not
  stop the other outputs, and its failure is ignored, as reference Lua ignores
  flush failures at exit. Scripts that must observe failures call `io.flush()`
  first.

Without the `io` library (a `Modules` set without `Io`, or Unity, whose
platform accessor strips `io` and `os`), only `print`, `warn`, and `loadfile`
or `dofile` use these streams. [#341](https://github.com/Ambiguous-Interactive/NovaSharp/issues/341)
tracks a standard-handle-only `io` for limited platforms.
