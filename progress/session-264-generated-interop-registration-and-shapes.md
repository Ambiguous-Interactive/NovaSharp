# Session 264 — Generated interop: registration API and bindable shapes

Issues: [#338](https://github.com/Ambiguous-Interactive/NovaSharp/issues/338),
[#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336).
PR: [#346](https://github.com/Ambiguous-Interactive/NovaSharp/pull/346).
Follow-ups: [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344),
[#345](https://github.com/Ambiguous-Interactive/NovaSharp/issues/345),
[#347](https://github.com/Ambiguous-Interactive/NovaSharp/issues/347).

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

An independent sub-agent reviewed the first two slices in a separate worktree. It
compiled scratch consumers at C# 9 and confirmed every default round-trips:
signed zeros, infinities, NaN, the extremes of every integer type, escaped
strings, and enums with `sbyte`, `byte`, `long`, and `ulong` backing. It also
confirmed that mixed static and instance overloads dispatch correctly and that
the analyzer and generator use the same overlap rule. It found no blockers.
The review-round commit fixes:

- **A static `[LuaObject]` class broke the build inside generated code**
  (CS0714 and related errors), and the analyzer stayed silent. The analyzer now
  reports `NS0003` and the generator skips the type.
- **A `[LuaObject]` deriving from another one hid the base members silently.**
  Its explicit re-implementation of `ILuaObject` wins even for
  `CreateObject<Base>(derived)`. This now reports `NS0003`. Binding inherited
  members is [#347](https://github.com/Ambiguous-Interactive/NovaSharp/issues/347).
- **Lua could write a property through its `private set`.** This predates the
  branch, but static support widened it. An accessor with its own narrower
  modifier is no longer bound. The analyzer reports a property left with no
  usable accessor (for example, `{ private get; set; }` on a value type), which
  the generator would otherwise drop silently, as it already did for write-only
  value-type properties.
- **A `-0.0` default became `+0.0`** when the generator ran on .NET Framework,
  where `"R"` formats negative zero as `"0"` and the round-trip check cannot
  see the sign. Negative zero is now emitted explicitly. The golden locks
  `-0D`.
- **Docs:** arrays report `NS0002`, not `NS0003`. Overload dispatch counts
  trailing `nil` arguments, as `lua_gettop` does. A `bool` that defaults to
  `true` reads `nil` as `true`. Inherited members are not bound.

Not verified: whether IL2CPP removes the box from `instance == null` on an
unconstrained generic `T` in `CreateObject`. RyuJIT removes it for value types.

A second, fresh sub-agent verified the review-round commit. It probed every
accessor shape across classes, structs, readonly structs, records, and record
structs, and found that the analyzer reports exactly what the generator drops.
It also confirmed the derived-type check through generic bases, plain
intermediates, and metadata-only bases, and checked both signed zeros. It
requested one fix, and CodeRabbit independently reported its method half:

- **Explicit interface implementations got no diagnostic.** A method was
  dropped silently, because the generator binds only `MethodKind.Ordinary`.
  A property made the generator emit `instance.Fixtures.IHas.X`, which fails
  to compile. The analyzer now reports `NS0003` for every non-ordinary
  `[LuaMember]` method (explicit implementations, operators, conversions, and
  accessors, all of which were silently dropped inside a `[LuaObject]`) and for
  explicit interface properties, and the generator omits those properties. The
  new analyzer test failed on the previous analyzer with four diagnostics, not
  the expected NS0003s.
- **A base that implements `ILuaObject` by hand** is now treated like a
  `[LuaObject]` base.
- **Docs and fixture:** the table names the shapes that report no usable
  accessor, and the overload fixture shows `move(1, nil)` selecting the two- to
  three-argument overload.

Re-verifying `6506a029`, the reviewer returned `APPROVE` with zero actionable
findings. It ran a real-build probe, the analyzer over generator output, and
saw no false positives for metamethods, implicit interface implementations,
plain or generic bases, or a type's own generated `ILuaObject`. Its optional
wording nit, that event accessors read "a method of kind EventAdd", was
applied afterwards.

The PR's automated OpenAI review then found that a `[LuaObject]` type already
implementing `ILuaObject` got a duplicate `CreateLuaValue` in generated code
(explicit case) or silently lost its own (implicit case). The analyzer now
reports a hand-written instance `CreateLuaValue` as `NS0003`; it ignores the
generator's own, which lives in `*.NovaSharpLuaInterop.g.cs`, and `B0Samples`
proves that in a real build. The generator skips a type with an explicit one.
A follow-up review round narrowed the implicit case to the exact implementing
signature (public, non-generic, `LuaValue CreateLuaValue(LuaEngine)`), so
private or differently shaped helpers stay valid. It also corrected two docs:
colon calls can run with shifted arguments instead of failing, and an
`init`-only property is not a no-accessor example.

The `-0` golden cannot fail on .NET 8, whose `"R"` already prints `-0`. It
locks the output, while the .NET Framework path is covered only by the explicit
branch. A non-partial static `[LuaObject]` reports both `NS0001` and `NS0003`;
both are true.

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
  unbound static members).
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
- Local pre-commit passed while CI's `lint` job failed on the same spelling
  finding: pre-commit ran `spelling_audit.py --write-log`, which succeeds with
  findings, while CI runs the enforcing mode. Pre-commit now fails when the
  refreshed log lists any finding (probed with a scratch typo: exit 1, then 0
  once removed), and the ci-workflow skill no longer calls the audit
  auto-fixing.
- Running the full suite, a reviewer build, and pre-commit together exhausted
  memory (ENOMEM while reading files). Run heavyweight gates one at a time.
- `origin` is an SSH fork with no key in this container; the upstream remote is
  `github`, and the pre-push hook needs the pinned SDK on `PATH` (about eight
  minutes).
