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
lua.Run("return player:damage(25)");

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

Lua calls bound methods with method syntax, `player:damage(25)`, as it calls
methods on any Lua object. The
[call convention](#bindable-shapes) row records the decision.

The Unity package ships the generator built against Microsoft.CodeAnalysis 4.3,
the Roslyn version Unity 6 loads, so generated interop needs Unity 6 or later
([#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344); see
[Unity integration](UnityIntegration.md#bind-c-types-with-luaobject)).

### Bindable shapes

Generated dispatch is direct and allocation-free: no reflection and no
descriptor scan. Each member shape has a decision
([#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336)); the
analyzer rejects the others at build time.

| Shape                                                    | Decision                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |
| -------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Call convention                                          | Methods, static ones included, take the bound value as argument 1, so `obj:m(x)` and `obj.m(obj, x)` are the same call, as in any Lua object model ([#345](https://github.com/Ambiguous-Interactive/NovaSharp/issues/345)). Argument counts for overloads and optional parameters exclude it. Any other argument 1, such as in `obj.m(x)` or another bound value, raises `bad argument #1 to 'm' (T expected, got X)`, worded as `luaL_checkudata` words it.                                                                                                                                                                                                                                                                                                                                       |
| Instance methods, properties, fields                     | Bound. On value types, only `readonly` methods and reads are bound, because the bound value holds a copy. An accessor with its own narrower modifier, such as `private set`, is not bound. A property left with no usable accessor, such as a setter-only property on a value type, is rejected (`NS0003`); an `init` accessor is never bound.                                                                                                                                                                                                                                                                                                                                                                                                                                                     |
| Optional parameters                                      | Bound. A missing argument or `nil` selects the exact C# default, including `null`, enum, `default(T)`, and `[Optional]` defaults, as `luaL_opt*` does in reference Lua. A `bool` defaulting to `true` therefore reads `nil` as `true`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| Overloads sharing one Lua name                           | Bound when their Lua argument counts do not overlap; dispatch selects one by count. The count includes trailing `nil` arguments, as `lua_gettop` does. Overlapping overloads report `NS0004`: give them distinct Lua names.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| Static methods, properties, fields                       | Bound. Every bound value of the type reaches them, as Lua class tables share class members, and writes go to the static member. A static class is rejected (`NS0003`); bind an instance of a type that declares the static members.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                |
| Constant members                                         | Bound as read-only values.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| Inherited members                                        | Bound from every base type ([#347](https://github.com/Ambiguous-Interactive/NovaSharp/issues/347)). The most derived type that declares a Lua name owns it, so an override or a `new` member under the same name replaces the base binding; an unrelated base member under that name reports `NS0004`. Inherited members are called on their declaring type, so a derived `new` member without `[LuaMember]` does not capture the binding, while virtual calls still reach the most derived override. `CreateObject<Base>(derived)` binds the runtime type's members. A base member the bound type cannot reach (private, internal to another assembly, or protected and shadowed by a derived member of the same name), and a base that implements `ILuaObject` by hand, are rejected (`NS0003`). |
| Constructors                                             | Not bound: the facade binds instances, not types. Let Lua create objects through a factory, such as `lua.CreateCallback((ctx, args) => ctx.Engine.CreateObject(new Player()))`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| Indexers                                                 | Rejected (`NS0003`). Lua's 1-based keys have no single correct mapping to C# indexes; bind explicit get and set methods.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |
| Explicit interface implementations, operators, accessors | Rejected (`NS0003`). Mark an ordinary method or property that they call.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |
| Arrays and collections                                   | Rejected (`NS0002`) as parameter, return, property, and field types; pass a `LuaTable`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| `ref`/`out`/`in`, pointers, generics                     | Rejected (`NS0003`).                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| `Task` and `ValueTask` returns                           | Rejected (`NS0005`) until the async adapter contract exists.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       |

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
