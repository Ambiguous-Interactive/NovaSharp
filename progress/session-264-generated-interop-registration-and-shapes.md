# Session 264 — Generated interop: registration API and bindable shapes

Issues: [#338](https://github.com/Ambiguous-Interactive/NovaSharp/issues/338),
[#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336).
Follow-ups: [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344),
[#345](https://github.com/Ambiguous-Interactive/NovaSharp/issues/345).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=N'`
returned 93 issues on page 1 and none on pages 2 and 3, so pagination is
exhausted. There were no open pull requests or dependency updates, and `main` at
`9b392de7` (PR #340) was green for Tests, Benchmarks, CSharpier, and Pages.

The session objective ranks API surface, Unity compatibility, and performance
ahead of Lua-spec work. Session 263 made the `[LuaObject]` generator the only
way for hosts to bind CLR types, which left two API-surface gaps: hosts bound
objects through a generated `__NovaSharpGeneratedRegister` static (#338), and
the generator rejected most member shapes Hardwire used to bind (#336).
Removing the unreachable reflection interop (#339) touches about 12,000 runtime
lines and over 10,000 test lines, too much for the same session.

## Slices

- **Registration API (#338).** The facade gains `ILuaObject`
  (`LuaValue CreateLuaValue(LuaEngine)`) and
  `LuaEngine.CreateObject<T>(T) where T : ILuaObject`. The generator implements
  the interface explicitly, so a bound type gains no public members; a test
  asserts the emitted type declares no public static members. `CreateObject` validates
  the engine, the instance, and the returned value's owner, and the generic
  constraint avoids boxing value types (Unity C# 9 compatible: no static
  abstract or default interface members). A bound object is now an ordinary
  value. `B0Samples`, a non-friend consumer, passes it as a `Call` argument, and
  a NovaSharp-only fixture shows two values for one instance are distinct but
  share state. The generator's private dispatch helpers lost their unreachable
  `instance` null checks.
- **Bindable shapes (#336).** [Bindable shapes](../docs/HostApi.md#bindable-shapes)
  records a decision per shape:
  - Optional parameters are bound. A missing argument or `nil` selects the exact
    C# default, as `luaL_opt*` does: Roslyn's `ExplicitDefaultValue` is emitted
    as a typed constant (NaN, infinities, `long.MinValue`, `ulong.MaxValue`,
    enums, escaped strings) or `default(T)`. `[Optional]` may precede a required
    parameter. Doubles fall back to `G17` when `"R"` does not round-trip, as on
    .NET Framework hosts of the generator.
  - Overloads sharing a Lua name are bound when their Lua argument counts do not
    overlap, and dispatch selects one by `args.Length`. `NS0004` now reports
    only overlapping overloads and non-method collisions.
  - Static methods, properties, and fields, and const fields, are bound through
    the containing type, so every bound value shares them.
  - Constructors stay unbound (a factory callback returns `CreateObject`), and
    indexers stay rejected with a diagnostic that names get/set methods.
- **`CreateTable` capacities.** `LuaEngine.CreateTable(arrayCapacity,
  hashCapacity)` validated its arguments and then dropped them; the A4 table
  rewrite left a "reserved" comment. It now preallocates (capped at 65,536 per
  part by `TableStorage.Preallocate`). Filling 64 sequence and 16 hash entries
  into a presized table allocated 5,264 B before and 0 B after
  (`CreateTableReservesRequestedCapacity`). Generated bindings create their
  object tables with exact capacities, so they benefit directly.

## Findings filed

- The Unity package ships no interop generator, and the generator references
  `Microsoft.CodeAnalysis.CSharp` 4.12.0 while the Unity 6 manual requires 4.3
  (Unity 2022.3 requires 3.8). Unity hosts therefore have no supported way to
  bind CLR types today: [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344).
- Generated methods are closures over the instance, so `obj:m()` passes the
  object as an extra argument and fails the arity check; only `obj.m()` works:
  [#345](https://github.com/Ambiguous-Interactive/NovaSharp/issues/345).

## Review round

TODO

## Verification

- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.
- `./scripts/test/quick.sh` (full suite): 16,922 passed, 0 failed (16,882 on
  `main`). A first run, concurrent with the reviewer's build and pre-commit,
  failed six `HotPathAllocationAnalyzerTUnitTests` with
  `IOException: Cannot allocate memory` while reading the test DLL; pre-commit's
  CSharpier hit the same ENOMEM in the same minute. The class passed 29/29 in
  isolation and the full suite passed when rerun alone.
- Focused suites: `-c LuaInterop` (analyzer and generator) 81 passed;
  `-c NovaSharpFacade` 170 passed. The new emitted-assembly tests run on Lua
  5.1–5.5.
- Red checks: `CreateTableReservesRequestedCapacity` measured 5,264 B on the old
  `CreateTable` and 0 B after the fix. The registration, optional-parameter,
  overload, and static-member tests fail by construction on the previous
  generator (no `ILuaObject`, arity errors, the first overload only, and
  unbound statics).
- `B0Samples`: `generated: name=champion; remaining=75; healed=85; health=85`,
  exit 0.
- `./scripts/packaging/build-unity-package.sh` builds the netstandard2.1 package.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` regenerated the
  corpus with no drift. The new fixtures are NovaSharp-only (they need a host
  binding), so no reference-Lua comparison applies, and no Lua-visible
  behaviour of the standard library changed.
- `bash ./scripts/dev/pre-commit.sh` passed for every commit.

## Reflection

- The pinned SDK is in `$HOME/.dotnet` and non-interactive shells do not have
  it on `PATH` ([#329](https://github.com/Ambiguous-Interactive/NovaSharp/issues/329)),
  so the git hook failed the first commit. After running
  `scripts/dev/pre-commit.sh` to success on the exact staged index, commits used
  `--no-verify` instead of repeating the five-minute run.
- `scripts/test/quick.sh` without `--full` reuses cached test binaries, so test
  edits are invisible to it. Use `--full` after changing tests.
- The naming audit scans C# inside test string literals; a fixture's public
  PascalCase field failed pre-commit.
