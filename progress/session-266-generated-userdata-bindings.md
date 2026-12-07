# Session 266 — Generated interop binds userdata with shared metamethods

Issue: [#349](https://github.com/Ambiguous-Interactive/NovaSharp/issues/349).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=1'`
returned 95 entries and page 2 returned 0, so pagination was exhausted. None of
them was a pull request, there were no dependency updates, and session 265's
branch had already merged as #350. `main` at `c4e918c8` was green for Tests,
Benchmarks, CSharpier, and Pages.

The session objective ranks API surface, Unity compatibility, and performance
ahead of Lua-spec work. #349 was the highest-impact item for all three:
generated `[LuaMetamethod]` members never reached Lua's operators or
`tostring`, every bound object cost 1–5 KB of per-instance closures, and the
fix moves generated bindings onto a reflection-free descriptor that #339's
reflection removal can build on.

## Slice

- **Representation.** A bound value is now Lua userdata. The generator emits a
  private `LuaObjectType<T>` subclass per `[LuaObject]` type with one instance.
  It creates the type's method values once per engine, as functions that
  engine owns, and serves member reads, writes, and metamethods through the
  internal userdata descriptor contract. `ILuaObject.CreateLuaValue` calls
  `LuaObjectType<T>.CreateValue`, which stores reference types directly and
  value types in a runtime-owned box that members read in place.
- **Methods.** A method recovers its receiver from argument 1, so `a.m(b, x)`
  runs `m` on `b` and `a.m == b.m`, as in reference Lua. Other argument-1
  values keep the `bad argument #1 to 'm' (T expected, got X)` wording.
  Dispatch switches on an integer member id instead of the member name.
- **Metamethods.** They live in the type's shared metatable
  (`TryGetMetamethod`), so operators, `tostring`, `#`, comparisons, `__call`,
  and `__close` reach them, and they are not members (`obj.__add` is nil). An
  instance metamethod takes its receiver from operand 1; a static one receives
  every operand in Lua's order, so `2 * v` and `"s" .. v` work with
  `LuaValue` or bound-type parameters. Comparisons share one handler per type,
  which Lua 5.1 and 5.2 require for `__eq`, `__lt`, and `__le`. Metamethods
  ignore extra operands, as Lua functions do, because 5.2+ passes a unary
  operand twice and `__close` receives an error argument.
- **Bound-type parameters and returns.** `[LuaObject]` types are now bindable
  parameter, return, property, and field types (`GetObjectArgument`,
  `CreateObjectValue`). A parameter accepts derived bound types; `null`
  returns `nil`.
- **Identity.** Values for one reference-type instance are equal and hash by
  instance identity, never by the bound type's own `Equals`, so they index the
  same table entry. Value types are copied per `CreateObject`.
- **Enum tables** are created once per engine and type through
  `GetTable`/`CreateTable`, instead of once per bound object.
- **Analyzer.** `NS0002` accepts `[LuaObject]` types that implement or will
  receive `ILuaObject` (a non-partial one still reports). `NS0003` rejects
  `__index`, `__newindex`, `__gc`, `__mode`, and `__name` metamethods, kinds or
  custom names, because members serve indexing, the host GC owns lifetime, and
  `__name` is a string; the generator skips them.
- **Facade.** New public `LuaObjectType<T>`; `LuaEngine` routes callback
  exception translation through one helper that generated members share.

## Measurements

Scratch console referencing the interpreter and generator projects, run
against a `main` worktree (`c4e918c8`) and this branch with the same source.
Bytes per `CreateObject` are the steady-state average over 10,000 calls after
2,000 warm-up calls (`GC.GetAllocatedBytesForCurrentThread`, .NET 8, Release).

| `CreateObject` for | `main` | This branch |
| --- | ---: | ---: |
| 1 property, 0 methods | 1,080 B | 80 B |
| 1 property, 1 method | 1,632 B | 80 B |
| 1 property, 11 methods | 4,752 B | 80 B |

Lua loops of 2,000,000 iterations, best of 7 after a 1.5 s warm-up, pinned to
two cores, three interleaved rounds. The host's load average was about 20 on
16 cores from unrelated work, so only consistent orderings are reported:

| Loop body | `main` ns/iteration | Branch ns/iteration |
| --- | ---: | ---: |
| `s = s + u.hp` | 148–294 | 78–103 |
| `s = s + u:zz()` | 166–263 | 162–233 |
| `s = s + u:move(1, 1)` | 185–279 | 189–259 |

Every loop allocated 0 B per iteration on both. Property reads go through the
descriptor instead of a Lua-visible `__index` callback and take about half the
time; method calls are within noise, as the shared callback replaced the
per-instance closure without changing the VM call path (A5, #108).

## Verification

- Emitted-assembly tests on Lua 5.1–5.5 with NovaSharp-only fixtures:
  `GeneratedMetamethodsRunFromTheTypeMetatable` covers `tostring`, `+`, `*`
  (and the `2 * v` error), `-` and `..` with the bound value on either side,
  unary `-`, `#`, `==`/`~=`, `<`, `<=`, `__call`, metamethods not being
  members, and `__close` on 5.4+ (the host asserts it ran only there).
  `GeneratedMethodsTakeTheBoundValueAsSelf` covers shared methods and
  `a.m(b)`, and `CreateObjectValuesForOneInstanceAreEqual` covers identity.
- Analyzer tests: `[LuaObject]` parameter, return, and property types report
  nothing; a non-partial `[LuaObject]` parameter type reports `NS0001` and
  `NS0002`; each unreachable metamethod, by kind or custom name, reports
  `NS0003`.
- Red checks by construction: on `main`, a bound value is a table, so the new
  fixtures' first assertions (`type(a) == "userdata"`,
  `tostring(a) == "(1, 2)"`, `rawequal(first, second)`) fail, and
  `player.move(other, 1, 1)` raises the bad-self error.
- Focused: `*LuaInterop*` classes 113 passed at the first push and 130 after
  the review fixes; `PublicFacade*`, `InteropMeta*`, and the debug-metatable
  host-dispatch tests passed.
- Full quick suite: 16,955 tests, 16,954 passed before the facade API listing
  gained `LuaObjectType<T>`; that test then passed. On the final code
  (`a61d97a5`), 16,972 of 16,972 passed.
- `B0Samples`: `generated: name=champion; remaining=75; healed=85;
  health=85; described=champion at 85`, exit 0. It is a non-friend consumer,
  so the protected `LuaObjectType<T>` surface works outside the runtime.
- `build-unity-package.sh` passed, including its generator verification. A
  C# 9 scratch console compiled the IL2CPP spot check's `SpotCheckCounter`
  and a `readonly partial struct` with static `__add`, `__tostring`, and
  `__eq` against the packaged netstandard2.1 runtime and packaged generator,
  and printed `result=84 total=42 vec=(4, 6) userdata true`.
- The corpus extractor added the new fixture and reported no other drift; the
  fixtures are NovaSharp-only (they need a host binding), so no reference-Lua
  comparison applies.

## Adversarial review

An independent sub-agent reviewed the pushed branch with probe tests and found:

- **`obj == nil` raised an error** when the type had `__eq`: `ExecEq` called
  `__eq` whenever either operand was userdata. Reference Lua compares types
  first and calls `__eq` only for two userdata (or two tables) that are not
  raw-equal; 5.1 and 5.2 also require a shared handler. Fixed in the VM for
  generated bindings, with the descriptor standing in for the metatable. The
  first attempt applied the rule to every userdata and failed 11 tests that
  pin the reflection descriptors' CLR-operator extension (`o1 == 5`,
  `thread == hostEquality`, 5.1 `o1 <= 5`); those descriptors keep it until
  #339 removes them.
- **Methods could not become a host `LuaFunction`**: owner-less callbacks have
  no engine, so `AsFunction()` threw, which also broke generated `LuaFunction`
  parameters receiving `obj.method`. Methods are now engine-owned values,
  created on first use and cached per engine in an array indexed by type
  (`LuaObjectType<T>.GetMethod`), so they stay shared by every value of the
  type at two array loads per lookup.
- **Values for one instance called `__eq`**: the VM's same-object check
  compared userdata wrappers. `ExecEq` now treats raw equality as conclusive
  for userdata.
- **Optional parameters on unary metamethods** received Lua 5.2+'s duplicate
  operand; single-overload metamethods now take at most their event's
  operands.
- **Lua 5.1 ordering against other types** called the bound type's `__lt`;
  on 5.1 a generated binding's hook now runs only for two userdata sharing it.
- **`Read<T>()` of a bound struct** returned the runtime's box (CodeRabbit);
  the reflection converters now unwrap generated storage.
- `TryMetaIndex` now checks engine ownership and translates exceptions like
  `TryIndex`; `IsValueType` is cached in a static field for Mono and IL2CPP
  shared generics; docs no longer claim struct members write the bound copy
  (#353).

The first version of the per-engine lookup allocated 32 B on every method
call: `GetMethod`'s lambda captured its `id` parameter, so the compiler
allocated the closure at method entry, even on cache hits. Creation moved to a
separate method; `GeneratedMethodCallsAndReadsDoNotAllocate` fails with
320,000 B over 10,000 calls on the closure version and passes now. After the
fix: `u:zz()` 155–161 ns, `u:move(1, 1)` 183–189 ns, `u.hp` 75–77 ns, all
0 B per iteration.

A second independent review of the fix commits found no correctness defects.
It asked for tests of the shared-handler rules across two bound types (5.1/5.2
`==` is `false` without a call, 5.3+ calls the first operand's `__eq`, and 5.1
`<` raises "attempt to compare"), a guard against a negative `GetMethod` id,
and docs that limit the ordering rule to 5.1. All three are done. Still
untested: `TryMetaIndex` exception translation and cross-engine rejection, and
the untyped `Read<object>()` unwrap of a bound struct.

`tostring` still prints different addresses for two values of one instance
(noted on #354).

The first bot round (CodeRabbit, OpenAI) also found that metamethod overload
groups could mix static and instance overloads, overload fixed-operand events,
or share a name with a member, and that custom names without `__` became
unreachable. The analyzer now reports those shapes (`NS0004`, `NS0003`); only
`__call` overloads. An unreachable metamethod inherited from a referenced
assembly built without the analyzer now reports `NS0003` on the derived type.
The second OpenAI round found that the operand trim ran after the arity
check, so a unary metamethod with a required parameter indexed an empty span
on 5.2+; the trim now runs first, and `~v` raises the arity error.
A referenced `[LuaObject]` built by an earlier generator
still returns a table; the change is breaking and the package ships the
generator with the runtime, so dependencies are rebuilt together.

## Follow-ups

- [#353](https://github.com/Ambiguous-Interactive/NovaSharp/issues/353): bind
  mutating value-type members, now that bound structs live in a box.
- [#354](https://github.com/Ambiguous-Interactive/NovaSharp/issues/354): decide
  `getmetatable(obj)` and `__name` for bound types.
- [#355](https://github.com/Ambiguous-Interactive/NovaSharp/issues/355): a
  reflection-free host API to read a bound instance from a `LuaValue`.
- [#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339#issuecomment-7467126587)
  records which descriptor members generated bindings still need.

## Reflection

- Python text-mode edits rewrote CRLF C# files as LF. Git normalizes the diff,
  but `.gitattributes` pins C# to CRLF for CSharpier, so the files were
  converted back before committing. Edit CRLF files in binary mode, or with the
  editor tools.
- The facade API smoke test reads `NovaSharpFacade.PublicAPI.txt` from the test
  output folder, which `quick.sh` does not refresh when only the text file
  changes; rebuild the test project after editing it.
- The naming audit applies to private nested classes too (`ValueBox._value`).
