# Host API

The root `NovaSharp` namespace is the runtime's only public API. Hosts create a
`LuaEngine` from `LuaEngineOptions`, run or compile Lua, exchange `LuaValue`,
`LuaTable`, `LuaFunction`, and `LuaCoroutine` handles, and register
`LuaCallback`s. `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` in the
runtime project list every public member, and the build fails on any change
that is not recorded there.

Everything under `WallstopStudios.NovaSharp.Interpreter.*` is internal.
Repository tooling, tests, and the debuggers reach it as friend assemblies.

## API authority

`PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` are the machine-readable
inventory of the runtime facade, and this document is its human-readable
contract. The build gate described in
[build safety gates](quality/build-gates.md#public-api) fails when a public
member is added, removed, or reshaped without updating that inventory.

NovaSharp is pre-adoption. Change the facade when a real host scenario requires
it, update every repository-owned sample, test, and document in the same
change, and delete superseded members instead of adding aliases or compatibility
shims. The .NET and engine host samples consume only the root `NovaSharp`
namespace; see [Host conformance](HostConformance.md).

Do not generate public stubs, Lua language-server metadata, or reference docs
from binding attributes or a private manifest. Generate them from the same
facade baseline and only after the host samples that exercise the surface pass.
`scripts/quality/test_build_gates.py` (`FacadeContractTests`) fails when a public
facade type or member is missing from this document, when a documented reference
is not in the baseline, when a type's reference names a signature type outside
that type's baseline signatures, or when a host sample leaves the root
`NovaSharp` namespace.

## Facade map

The public surface is intentionally small and lives only in the root namespace:

- **Engine and values:** `LuaEngine`, `LuaEngineOptions`, `LuaVersion`,
  `LuaCoreModules`, `LuaChunk`, `LuaTable`, `LuaValue`, `LuaKind`,
  `LuaFunction`, `LuaCoroutine`, `LuaCoroutineState`, `LuaContext`, and
  `LuaCallback`.
- **Host hooks and limits:** `ILuaScriptLoader`, `ILuaTimeProvider`,
  `ILuaRandomProvider`, `LuaSandboxOptions`, `LuaSandboxException`, and
  `LuaSandboxViolationKind`.
- **Generated interop:** `LuaObjectAttribute`, `LuaMemberAttribute`,
  `LuaMetamethodAttribute`, `LuaIgnoreAttribute`, `LuaMetamethodKind`,
  `ILuaObject`, and `LuaObjectType<T>`.
- **Errors and diagnostics:** `LuaException`, `LuaRuntimeException`,
  `LuaSyntaxException`, `LuaMemoryStatistics`, and `LuaMemoryTrimLevel`.

## Facade member reference

The baseline files are authoritative for exact signatures, defaults, and
attributes. Every public type and member is named here so a host can review the
contract without opening the inventory.

### Engine and values

- `LuaEngine` — `Create` (with default or supplied `LuaEngineOptions`),
  `Globals`, `Run`, `RunAsync`, `Compile`, `Load`, `Call`, `CreateTable`,
  `CreateCallback`, `CreateObject`, `CreateCoroutine`, `TrimMemory`,
  `GetMemoryStatistics`, and `Dispose`. `Run`, `Compile`, `Load`, and `Call`
  translate Lua failures into the facade exception hierarchy; callbacks
  registered through `CreateCallback` translate escaping `LuaException`s when
  Lua calls them. `RunAsync` checks cancellation and runs synchronously until a
  host async suspension contract exists. `CreateTable` reserves sequence and hash capacity
  up to 65,536 entries each. `CreateObject` binds an `[LuaObject]` instance as
  generated userdata. `Dispose` closes script-opened files, flushes standard
  and default output, leaves host streams open, and invalidates engine handles.
- `LuaEngineOptions` — default and copy constructors, `Default`, `HardSandbox`,
  `Version`, `Modules`, `Sandbox`, `Loader`, `Time`, `Random`, `Print`,
  `StandardInput`, `StandardOutput`, `StandardError`, `EnableScriptCaching`,
  and `ScriptCacheMaxEntries`. `HardSandbox` selects a restrictive module set and
  sandbox preset.
- `LuaVersion` — `Latest`, `Lua51`, `Lua52`, `Lua53`, `Lua54`, and `Lua55`;
  `Latest` selects the newest supported mode.
- `LuaCoreModules` — bit flags selecting registered standard libraries: `None`,
  `GlobalConsts`, `TableIterators`, `Metatables`, `StringLib`, `LoadMethods`,
  `Table`, `Basic`, `ErrorHandling`, `Math`, `Coroutine`, `Bit32`, `OsTime`,
  `OsSystem`, `Io`, `Debug`, `Dynamic`, and `Json`.
- `LuaChunk` — `Run` with no arguments, one to three `LuaValue` arguments, or a
  `ReadOnlySpan<LuaValue>`, and `Dump` to a caller-owned stream.
- `LuaTable` — string and integer indexers, `Get`, `Set`, `Remove`, `Length`,
  `SetMetatable`, `TryGetNext`, and `ToValue`. `TryGetNext` advances a Lua
  `next` traversal cursor without an iteration snapshot; `SetMetatable` is the
  host-side operation and bypasses `__metatable` protection.
- `LuaValue` — default constructor, `Nil`, `Kind`, `IsNil`, `IsNumber`,
  `IsString`, `IsFunction`, `IsTable`, `AsBoolean`, `AsInteger`, `AsNumber`,
  `AsString`, `AsTable`, `AsFunction`, `AsCoroutine`, `AsTuple`, `FromBoolean`,
  `FromInteger`, `FromNumber`, `FromString`, implicit conversions from bool,
  int, long, double, and string, `Read<T>`, `TryRead<T>`, `TryGetObject<T>`,
  `Equals`, `GetHashCode`, `ToString`, and equality operators. `AsInteger`
  accepts exactly representable numbers and negative zero. `Read<T>` and
  `TryRead<T>` use the converter pipeline; `TryGetObject<T>` reads generated
  userdata without reflection. `AsTuple` returns a copy of a Lua tuple's values.
- `LuaKind` — `Nil`, `Boolean`, `Integer`, `Float`, `String`, `Function`,
  `Table`, `Tuple`, `UserData`, and `Thread`. `Integer` and `Float` distinguish
  Lua 5.3+ numeric subtypes.
- `LuaFunction` — `Call` with no arguments, one to three arguments, or a
  `ReadOnlySpan<LuaValue>`, and `ToValue`.
- `LuaCoroutine` — `State`, `Resume` with no arguments, one to two arguments,
  or a `ReadOnlySpan<LuaValue>`, `Close`, and `ToValue`.
- `LuaCoroutineState` — `Unknown`, `Main`, `NotStarted`, `Suspended`,
  `ForceSuspended`, `Running`, and `Dead`.
- `LuaContext` — default constructor, `Engine`, `Equals`, `GetHashCode`, and
  equality operators.
- `LuaCallback` — the `Invoke(LuaContext, ReadOnlySpan<LuaValue>)` host callback
  delegate registered through `LuaEngine.CreateCallback`.

### Host hooks and limits

- `ILuaScriptLoader` — `LoadFile`, `ResolveFileName`, and `ResolveModuleName`.
  `LoadFile` returns Lua source as a string, precompiled bytes, or a stream.
- `ILuaTimeProvider` — `GetUtcNow`.
- `ILuaRandomProvider` — `SeedX`, `SeedY`, `NextInt64`, `NextLong`,
  `NextInteger` (non-negative, bounded, and range overloads), `NextDouble`,
  `SetSeed` (single-seed and 128-bit overloads), and `SetSeedFromSystemRandom`.
- `LuaSandboxOptions` — default and copy constructors, `Unrestricted`,
  `CreateModerate`, `CreateRestrictive`, `MaxInstructions`, `MaxCallStackDepth`,
  `MaxMemoryBytes`, `MaxCoroutines`, `AllowBinaryChunks`, `HasInstructionLimit`,
  `HasCallStackDepthLimit`, `HasMemoryLimit`, `HasCoroutineLimit`,
  `HasModuleRestrictions`, `HasFunctionRestrictions`, `RestrictedModules`,
  `RestrictedFunctions`, `RestrictModule`, `RestrictModules`, `AllowModule`,
  `IsModuleRestricted`, `RestrictFunction`, `RestrictFunctions`, `AllowFunction`,
  and `IsFunctionRestricted`. The two `Restricted*` collections are snapshots.
- `LuaSandboxException` — constructors, `ViolationKind`, `ConfiguredLimit`,
  `ActualValue`, `DeniedAccessName`, `IsLimitViolation`, and `IsAccessDenied`.
- `LuaSandboxViolationKind` — `Unknown`, `InstructionLimitExceeded`,
  `RecursionLimitExceeded`, `ModuleAccessDenied`, `FunctionAccessDenied`,
  `MemoryLimitExceeded`, and `CoroutineLimitExceeded`.

### Generated interop contract

- `LuaObjectAttribute` — constructors and `Name`.
- `LuaMemberAttribute` — constructors and `Name`.
- `LuaMetamethodAttribute` — constructors, `Kind`, and `Name`.
- `LuaIgnoreAttribute` — default constructor; excludes a type or member from
  generated bindings.
- `LuaMetamethodKind` — `Custom`, `Add`, `Subtract`, `Multiply`, `Modulo`,
  `Power`, `Divide`, `FloorDivide`, `BitwiseAnd`, `BitwiseOr`, `BitwiseXor`,
  `BitwiseNot`, `ShiftLeft`, `ShiftRight`, `UnaryMinus`, `Concat`, `Length`,
  `Equal`, `LessThan`, `LessThanOrEqual`, `Index`, `NewIndex`, `Call`, `Close`,
  `GarbageCollect`, `Mode`, `Name`, `Pairs`, and `ToString`.
- `ILuaObject` — `CreateLuaValue`, implemented explicitly by generated bindings.
- `LuaObjectType<T>` — constructors, `Name`, `CreateValue`, and the protected generation hooks
  `GetMethod`, `TryGetMember`, `TrySetMember`, `TryGetMetamethod`, `Invoke`,
  `CreateTable`, `GetTable`, `GetSelf`, `GetInstance`, `GetInstanceReference`,
  `GetObjectArgument`, and `CreateObjectValue`. The generator emits one subclass
  per bound type; hosts use `LuaEngine.CreateObject`.

### Errors and diagnostics

- `LuaException` — constructors, `DecoratedMessage`, `InstructionPointer`, and
  `CallStack`. `InstructionPointer` is `-1` when unavailable; `CallStack` is a
  text snapshot and is empty when no Lua frame was captured.
- `LuaRuntimeException` — Lua runtime failure constructors.
- `LuaSyntaxException` — constructors and `IsIncompleteInput`.
- `LuaMemoryStatistics` — default constructor, `RetainedPoolCount`,
  `EstimatedRetainedBytes`, `PeakRetainedBytes`, `TrimCount`, `DroppedCount`,
  `CompilationCacheEntryCount`, `Equals`, `GetHashCode`, and equality operators.
- `LuaMemoryTrimLevel` — `Idle`, `MemoryPressure`, and `Critical`.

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

A bound value is Lua userdata (`type(player) == "userdata"`). The generator
emits one `LuaObjectType<T>` per bound type. It creates the type's methods and
metamethods once per engine, as ordinary function values of that engine, so
every value of the type shares them, as a C library shares one metatable per
type, and a value costs one userdata (80 B, whatever the member count). Values
for one reference-type instance are raw-equal in Lua and index the same table
entry. A value type is bound as a boxed copy that its members read and change in
place, so each `CreateObject` call creates a distinct value and mutations stay on
that copy. Host callbacks read a bound instance without reflection through
`LuaValue.TryGetObject<T>(out T instance)`, which accepts generated userdata for
`T` or a derived bound type and returns a copy for a value type. The
`[LuaObject]` name only prefixes the generated callback names
(`player.damage`); it is not a global name, so a host can bind any number of
instances under names it chooses.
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

| Shape                                                    | Decision                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| -------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Call convention                                          | Methods, static ones included, take the bound value as argument 1, so `obj:m(x)` and `obj.m(obj, x)` are the same call, as in any Lua object model ([#345](https://github.com/Ambiguous-Interactive/NovaSharp/issues/345)). Argument counts for overloads and optional parameters exclude it. Methods are shared by the type, so `a.m(b, x)` calls `m` on `b`, as in reference Lua. An argument 1 that is not a value of the type, as in `obj.m(x)`, raises `bad argument #1 to 'm' (T expected, got X)`, worded as `luaL_checkudata` words it.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     |
| Instance methods, properties, fields                     | Bound. Value types are bound as a boxed copy, so instance methods, setters, and writable fields change only that bound copy, leaving the host's original unchanged. An accessor with its own narrower modifier, such as `private set`, is not bound. A property left with no usable accessor is rejected (`NS0003`); an `init` accessor is never bound.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| Optional parameters                                      | Bound. A missing argument or `nil` selects the exact C# default, including `null`, enum, `default(T)`, and `[Optional]` defaults, as `luaL_opt*` does in reference Lua. A `bool` defaulting to `true` therefore reads `nil` as `true`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| Overloads sharing one Lua name                           | Bound when their Lua argument counts do not overlap; dispatch selects one by count. The count includes trailing `nil` arguments, as `lua_gettop` does. Overlapping overloads report `NS0004`: give them distinct Lua names.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| Static methods, properties, fields                       | Bound. Every bound value of the type reaches them, as Lua class tables share class members, and writes go to the static member. A static class is rejected (`NS0003`); bind an instance of a type that declares the static members.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                 |
| Constant members                                         | Bound as read-only values.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                          |
| Metamethods                                              | Bound in the type's shared metatable ([#349](https://github.com/Ambiguous-Interactive/NovaSharp/issues/349)), so `tostring`, arithmetic, bitwise, `..`, `#`, comparisons, calls, and `__close` (5.4+) reach them; they are not members (`obj.__add` is `nil`). An instance metamethod takes its receiver from operand 1, and a static one receives every operand in Lua's order, so a binary operator can find the bound value on either side (`2 * v`): declare `LuaValue` or bound-type parameters. Comparisons share one handler per type, which Lua 5.1 and 5.2 require for `__eq` and 5.1 for `__lt` and `__le`; two bound types are therefore unequal there without a call. `==` calls `__eq` only when both operands are userdata and not raw-equal, so `v == nil` is `false`. A metamethod takes at most its event's operands, so optional parameters keep their defaults when Lua passes extras (5.2+ passes a unary operand twice). Only `__call` may overload, by disjoint argument counts with every overload static or every overload instance, and a member and a metamethod never share a name (`NS0004`). `__index`, `__newindex`, `__gc`, `__mode`, `__name`, and names without the `__` prefix are rejected (`NS0003`): members serve indexing, the host GC owns lifetime, and Lua requests only `__` events.                                                     |
| Bound-type parameters and returns                        | Bound for `[LuaObject]` types. A parameter accepts a value of that type or of a derived bound type, and otherwise raises `bad argument #n to 'm' (T expected, got X)`; a return creates the value on the calling engine, and `null` returns `nil`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  |
| Inherited members                                        | Bound from every base type ([#347](https://github.com/Ambiguous-Interactive/NovaSharp/issues/347)). A base type in source must be `[LuaObject]` itself (`[LuaMember]` elsewhere reports `NS0006`); an unmarked base from a referenced assembly binds its supported members. The most derived type that declares a Lua name owns it, so an override or a `new` member with the same parameters replaces the base binding, while a base overload of the same C# method joins the derived overloads (`NS0004` when argument counts overlap); an unrelated base member under that name reports `NS0004`. An override that declares one property accessor keeps the inherited one, and a `[LuaIgnore]` override or hiding member removes the inherited binding. Inherited members are called on their declaring type, so a derived `new` member without `[LuaMember]` does not capture the binding, while virtual calls still reach the most derived override. When the runtime type is itself `[LuaObject]`, `CreateObject<Base>(derived)` binds its members. A base member the bound type cannot reach (private, internal to another assembly, or protected and shadowed by a derived member of the same name), a member of a referenced assembly's base type whose signature generated interop cannot bind, and a base that implements `ILuaObject` by hand, are rejected (`NS0003`). |
| Constructors                                             | Not bound: the facade binds instances, not types. Let Lua create objects through a factory, such as `lua.CreateCallback((ctx, args) => ctx.Engine.CreateObject(new Player()))`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     |
| Indexers                                                 | Rejected (`NS0003`). Lua's 1-based keys have no single correct mapping to C# indexes; bind explicit get and set methods.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| Explicit interface implementations, operators, accessors | Rejected (`NS0003`). Mark an ordinary method or property that they call.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| Arrays and collections                                   | Rejected (`NS0002`) as parameter, return, property, and field types; pass a `LuaTable`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| `ref`/`out`/`in`, pointers, generics                     | Rejected (`NS0003`).                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                |
| `Task` and `ValueTask` returns                           | Rejected (`NS0005`) until the async adapter contract exists.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |

## Value lifetime

The VM defers clearing dead value-stack slots between ordinary Lua-to-Lua
returns. Before it transfers control to host code—a Lua callback, a sandbox
limit or access callback, an error handler, a continuation, a metamethod, a
generated descriptor member, a debugger event, or a host print,
loader, random, or time hook—it releases those slots, and nested CLR-to-Lua
calls release them on return to the host caller. A host callback that forces a
full GC therefore cannot observe a discarded Lua temporary as still reachable
through the VM stack. Suspended and finished coroutines release their dead
slots at suspension or death.

## Precompiled chunks

Hosts can compile a chunk once and load the binary form at startup instead of
parsing and compiling source each time:

```csharp
using LuaEngine compiler = LuaEngine.Create();
LuaChunk chunk = compiler.Compile("return 40 + 2", "mod.lua");
using (Stream file = File.Create("mod.nsc"))
{
    chunk.Dump(file);
}

byte[] bytes = File.ReadAllBytes("mod.nsc");
using LuaEngine host = LuaEngine.Create();
LuaChunk loaded = host.Load(bytes, "mod.lua");
LuaValue result = loaded.Run();
```

The format carries its own format version and the resolved Lua compatibility
version, so loading against another Lua version or corrupted, truncated, or
foreign data raises `LuaSyntaxException` naming the reason. `Dump` writes to a
caller-owned stream without closing it. Loading is reflection-free and safe for
Unity IL2CPP/AOT hosts.

`LuaSandboxOptions.AllowBinaryChunks` defaults to `true`. Setting it to `false`
denies both `LuaEngine.Load` and Lua `load`/`loadfile` binary chunks with a
sandbox violation; `LuaSandboxOptions.CreateRestrictive` and
`LuaEngineOptions.HardSandbox` disable it. Lua's `string.dump` and binary `load`
continue to work on unrestricted engines.

## Host capability decisions

The facade-only cutover (session 262) left several legacy host capabilities
without a public entry point. Each has a decision
([#331](https://github.com/Ambiguous-Interactive/NovaSharp/issues/331)). A
dropped capability has no public API; its implementation stays internal only
where the runtime or repository tooling still uses it. Nothing is kept as a
compatibility shim.

| Capability                                                                           | Decision                                                                                                                                                                                                                     | Host route                                                                                                                   |
| ------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| Reflection-based CLR interop (`UserData`, descriptors, converters, proxies)          | Dropped. Reflection does not survive IL2CPP stripping, and per-access reflection is slower than generated dispatch. [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339) removes the unreachable machinery. | `[LuaObject]` generated bindings. Hardwire, the previous code generator, was removed in session 263.                         |
| Standard input, output, and error streams                                            | Adopted in session 263.                                                                                                                                                                                                      | `LuaEngineOptions.StandardInput`, `StandardOutput`, and `StandardError`; see [Standard streams](#standard-streams).          |
| Platform accessor, file system, and environment hooks (`IPlatformAccessor`)          | Dropped.                                                                                                                                                                                                                     | `LuaEngineOptions.Loader` for script files, `Sandbox` and `Modules` to deny `io` and `os` access.                            |
| Precompiled chunks (`Script.Dump`, binary load)                                      | Adopted with the versioned format ([#337](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337)); rejects mismatched format or Lua versions, corruption, and sandbox binary-chunk denial.                           | `LuaChunk.Dump`, `LuaEngine.Load`, and `LuaSandboxOptions.AllowBinaryChunks`; see [Precompiled chunks](#precompiled-chunks). |
| Mod hosting (`ModManager`, `ModContainer`, `mod.json` compatibility helpers)         | Dropped. B3/B4 designs capability-based mod isolation on the facade instead.                                                                                                                                                 | One `LuaEngine` per mod, with `Version`, `Sandbox`, and `Loader` set from the host's own manifest.                           |
| JSON conversion (`JsonTableConverter`)                                               | Dropped.                                                                                                                                                                                                                     | The Lua `json` module (`LuaCoreModules.Json`), or a host serializer that walks `LuaTable.TryGetNext`.                        |
| REPL helpers (`ReplInterpreter`)                                                     | Dropped.                                                                                                                                                                                                                     | The `nova` CLI.                                                                                                              |
| Custom module registration (`ModuleRegister.RegisterModuleType`)                     | Dropped.                                                                                                                                                                                                                     | Build module tables with `CreateTable` and `CreateCallback`, or register `[LuaObject]` bindings.                             |
| Deterministic providers (`DeterministicRandomProvider`, `DeterministicTimeProvider`) | Dropped.                                                                                                                                                                                                                     | Implement `ILuaRandomProvider` and `ILuaTimeProvider` and set `LuaEngineOptions.Random` and `Time`.                          |
| Debugger internals (`IDebugger`, `DebugService`, watch types)                        | Dropped.                                                                                                                                                                                                                     | `NovaSharpVsCodeDebugServer.Attach(LuaEngine, ...)` and `RemoteDebuggerService.Attach(LuaEngine, ...)`.                      |

## Standard streams

`LuaEngineOptions.StandardInput`, `StandardOutput`, and `StandardError` replace
the platform streams for one engine. `null` keeps the platform stream, a
non-null stream must be readable (input) or writable (output and error), and
the engine never disposes a host stream.

- `io.stdin`, `io.read`, `loadfile` or `dofile` without a file name, and
  `debug.debug` read `StandardInput`.
- `io.stdout` and `io.write` write `StandardOutput`. When `Print` is `null`,
  `print` writes there too, through the `io.stdout` handle, so it stays in
  order with writes to `io.stdout`. As in reference Lua, `print` writes to
  stdout even after `io.output` changes the default output, flushes after each
  line in Lua 5.2+ (not in 5.1), and ignores write failures.
- `io.stderr`, Lua 5.4+ `warn` output (after `warn("@on")`, with no `_WARN`
  handler), NovaSharp compatibility diagnostics, and `debug.debug` prompt and
  error output write `StandardError`. Diagnostics share the `io.stderr` handle
  when `io` is loaded, so buffered writes keep their order.
- `LuaEngine.Dispose` closes every file a script opened (`io.open`,
  `io.tmpfile`, `io.input(path)`, `io.output(path)`, `io.lines(path)`),
  flushing buffered output before releasing the handle, as reference Lua closes
  open files when it closes its state. It also flushes text buffered in
  `io.stdout`, `io.stderr`, and the default output file, so output a script
  buffered with `setvbuf("full")` reaches the host stream. A failing or already
  disposed host stream does not stop the other handles, and its failure is
  ignored, as reference Lua ignores close and flush failures at exit. Scripts
  that must observe failures call `file:close()`, `io.flush()`, or
  `file:flush()` first. A script-opened handle that becomes unreachable is
  finalized and flushed by the host GC, like reference Lua's `__gc` close; the
  engine does not retain abandoned handles until disposal.

On a limited platform (Unity and other platforms whose accessor strips the full
`io` and `os` modules and explicitly allows the stdio-only capability), supplying
any of `StandardInput`, `StandardOutput`, or `StandardError` enables a stdio-only
`io` table. A custom accessor that filters `Io` without that capability keeps
`io` absent even when streams are supplied. It exposes the three standard
handles (`io.stdin`, `io.stdout`, `io.stderr`), `io.read`, `io.write`,
`io.flush`, `io.close`, `io.type`, `io.input`, `io.output`, and `io.lines` over
the default stream. File-system and process entry points are absent
(`io.open`, `io.popen`, and `io.tmpfile` are `nil`); filename arguments to
`io.input`, `io.output`, and `io.lines` raise
`io.<name> cannot open files on this platform.` In the stdio-only table, a
standard stream the host did not supply reads end-of-file or discards writes
instead of querying the limited platform accessor. `loadfile()` or `dofile()`
without a filename uses `StandardInput`; on a limited platform without a supplied
input stream they raise the catchable Lua error
`stdin stream is not available.` Without host-supplied
streams, `io` stays absent, and a `Modules` set without `Io` never loads it.
`os` file and process functions stay stripped while `os.time` and `os.date`
remain available. This keeps Unity, WebGL, and console hosts able to support mod
logging and line input without granting file-system access.

When `io` is not loaded, only `print`, `warn`, and `loadfile` or `dofile` use
these streams.
