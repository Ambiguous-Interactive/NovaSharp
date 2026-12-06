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
emits direct, reflection-free dispatch and a registration method:

```csharp
[LuaObject("player")]
internal sealed partial class Player
{
    [LuaMember("health")]
    public int Health { get; set; }

    [LuaMember("damage")]
    public int Damage(int amount) => Health -= amount;
}

using LuaEngine lua = LuaEngine.Create();
Player.__NovaSharpGeneratedRegister(lua, lua.Globals, new Player { Health = 100 });
lua.Run("return player.damage(25)");
```

[`GeneratedInteropSample.cs`](../src/samples/WallstopStudios.NovaSharp.B0Samples/GeneratedInteropSample.cs)
is a complete consumer. [#338](https://github.com/Ambiguous-Interactive/NovaSharp/issues/338)
replaces `__NovaSharpGeneratedRegister` with a designed registration API. Static members, overloads, optional parameters,
constructors, and indexers are not bindable yet; the analyzer rejects them at
build time ([#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336)).

## Host capability decisions

The facade-only cutover (session 262) left several legacy host capabilities
without a public entry point. Each has a decision
([#331](https://github.com/Ambiguous-Interactive/NovaSharp/issues/331)). A
dropped capability has no public API; its implementation stays internal only
where the runtime or repository tooling still uses it. Nothing is kept as a
compatibility shim.

| Capability                                                                           | Decision                                                                                                                                                                                                                     | Host route                                                                                                 |
| ------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------- |
| Reflection-based CLR interop (`UserData`, descriptors, converters, proxies)          | Dropped. Reflection does not survive IL2CPP stripping, and per-access reflection is slower than generated dispatch. [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339) removes the unreachable machinery. | `[LuaObject]` generated bindings. Hardwire, the previous code generator, was removed in session 263.       |
| Standard input, output, and error streams                                            | Adopted in session 263.                                                                                                                                                                                                      | `LuaEngineOptions.StandardInput`, `StandardOutput`, and `StandardError`. `null` keeps the platform stream. |
| Platform accessor, file system, and environment hooks (`IPlatformAccessor`)          | Dropped.                                                                                                                                                                                                                     | `LuaEngineOptions.Loader` for script files, `Sandbox` and `Modules` to deny `io` and `os` access.          |
| Precompiled chunks (`Script.Dump`, binary load)                                      | Adopted after A2 versions the chunk format ([#337](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337)). Exposing today's unversioned format would freeze it.                                                     | Until then, compile source with `LuaEngine.Compile`. Scripts keep `string.dump` and binary `load`.         |
| Mod hosting (`ModManager`, `ModContainer`, `mod.json` compatibility helpers)         | Dropped. B3/B4 designs capability-based mod isolation on the facade instead.                                                                                                                                                 | One `LuaEngine` per mod, with `Version`, `Sandbox`, and `Loader` set from the host's own manifest.         |
| JSON conversion (`JsonTableConverter`)                                               | Dropped.                                                                                                                                                                                                                     | The Lua `json` module (`LuaCoreModules.Json`), or a host serializer that walks `LuaTable.TryGetNext`.      |
| REPL helpers (`ReplInterpreter`)                                                     | Dropped.                                                                                                                                                                                                                     | The `nova` CLI.                                                                                            |
| Custom module registration (`ModuleRegister.RegisterModuleType`)                     | Dropped.                                                                                                                                                                                                                     | Build module tables with `CreateTable` and `CreateCallback`, or register `[LuaObject]` bindings.           |
| Deterministic providers (`DeterministicRandomProvider`, `DeterministicTimeProvider`) | Dropped.                                                                                                                                                                                                                     | Implement `ILuaRandomProvider` and `ILuaTimeProvider` and set `LuaEngineOptions.Random` and `Time`.        |
| Debugger internals (`IDebugger`, `DebugService`, watch types)                        | Dropped.                                                                                                                                                                                                                     | `NovaSharpVsCodeDebugServer.Attach(LuaEngine, ...)` and `RemoteDebuggerService.Attach(LuaEngine, ...)`.    |
