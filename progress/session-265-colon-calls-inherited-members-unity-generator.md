# Session 265 — Generated interop: colon calls, inherited members, Unity generator

Issues: [#345](https://github.com/Ambiguous-Interactive/NovaSharp/issues/345),
[#347](https://github.com/Ambiguous-Interactive/NovaSharp/issues/347),
[#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344).
Follow-up: [#349](https://github.com/Ambiguous-Interactive/NovaSharp/issues/349).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=1'`
returned 95 entries (94 issues and one pull request), fewer than 100, so
pagination was exhausted. The only open pull request was the bot's draft
autofix #348 for #346. Its single change (HostApi table widths) targeted an
intermediate #346 revision, and main's own lint was green, so it was closed as
obsolete. `main` at `07f7395d` (#346) was green for Tests, Benchmarks,
CSharpier, and Pages. There were no dependency updates.

The session objective ranks API surface, Unity compatibility, and performance
ahead of Lua-spec work. Ranked by gameplay impact, the open generated-interop
gaps were: Lua's method syntax (`obj:m()`) failed on every bound method (#345);
Unity hosts had no supported way to bind CLR types (#344); and hierarchical
gameplay types (`Unit` → `Enemy` → `Boss`) could not be bound (#347).

## Slices

- **Colon calls (#345).** Generated methods take the bound value as argument 1,
  so `obj:m(x)` and `obj.m(obj, x)` are the same call, as for any Lua object.
  Static methods follow the same rule because they are reached through the
  value. Dispatch checks `self` once by raw identity (`LuaValue ==`, reference
  equality for tables), slices it off, and the existing arity, overload, and
  optional-parameter logic counts the rest. Any other argument 1 raises
  `bad argument #1 to 'move' (player expected, got number)`, worded as
  `luaL_checkudata` words it, with `no value`, `nil`, and every Lua type name.
  A type without methods no longer emits an empty dispatch method. Accepting
  both forms by skipping a leading `self` was rejected: `obj.m(obj, x)` must
  equal `obj:m(x)`, and the VM's method-call flag must not change what a
  function receives.
- **Unity generator (#344).** The generator builds against
  `Microsoft.CodeAnalysis.CSharp` 4.3.1 (`VersionOverride`), the Roslyn that
  Unity 6 requires and the first with `ForAttributeWithMetadataName`. It
  compiled unchanged. Both package scripts ship it as
  `Analyzers/WallstopStudios.NovaSharp.Interop.Generator.dll` with a tracked
  `.meta` (label `RoslynAnalyzer`, every platform disabled) and fail when the
  DLL, label, or disabled platforms regress, or when anything else lands beside
  it. `RuntimeDependencySurfaceTUnitTests.InteropGeneratorReferencesUnityRoslyn`
  pins the reference at or below 4.3.0.0. The IL2CPP spot check binds a
  `[LuaObject] SpotCheckCounter` and reports `generated=42` on its pass line.
  Generated interop therefore needs Unity 6; 2022.3 would need a separate
  Roslyn 3.8 `ISourceGenerator` pipeline.
- **Inherited members (#347).** A `[LuaObject]` type binds the Lua members of
  every base type. The most derived type that declares a Lua name owns it, so
  overrides and `new` members under the same name replace the base binding.
  Inherited instance members are called through a cast to their declaring type
  (`((global::Fixtures.EnemyApi)instance).Describe()`), so a derived `new`
  member or overload cannot capture the call, while virtual calls still reach
  the most derived override. Protected members, which C# reaches only through
  the derived type, use `instance` when no derived non-override member shadows
  their name. The analyzer calls the generator's `GetInheritedReceiver`, so the
  two cannot disagree. It reports `NS0003` for an unreachable inherited member
  and `NS0004` for an unrelated base member under an owned name. A
  `[LuaObject]` base is no longer rejected; a hand-written `ILuaObject` base
  still is. Receivers are resolved only for members with Lua names, because
  bases such as `MonoBehaviour` declare hundreds of others.

## Independent review

An adversarial sub-agent reviewed the three feature commits in its own worktree
with scratch C# 9 consumers (same assembly, a library built with the
generator, and one built without it) and requested changes:

- A derived `[LuaMember]` under a base method's Lua name dropped every base
  overload (`x:hit(1)` failed with `expects 2 argument(s)` while C# `x.Hit(1)`
  worked). Fixed: a base method joins the owning overloads when it shares an
  owner's C# name and no owner declares its parameter list. The generator and
  analyzer share `JoinsInheritedOverloads`, and overlapping argument counts
  report `NS0004`.
- A getter-only property override made the member read-only in Lua. Fixed: the
  accessor search follows `OverriddenProperty`.
- A private member of an intermediate class counted as shadowing a protected
  base member (false `NS0003`), and a base that implements `ILuaObject` through
  a derived interface was missed. Both are fixed.
- The IL2CPP spot check failed to compile on editors before Unity 6. It is now
  guarded by `UNITY_6000_0_OR_NEWER` and reports `generated=unsupported` there.
  The package's `"unity": "2021.3"` minimum, possible CS8032 warnings on older
  editors, and the analyzer's scope for assemblies with their own `.asmdef` need
  a Unity editor; they are recorded on
  [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344).
- PR bots (CodeRabbit and the OpenAI review) also flagged that members of a
  base from an assembly built without the analyzer were dropped silently when
  their shape is unsupported. Fixed: the analyzer reports `NS0003` at the bound
  type, using the generator's own member model (`CanBindMember`). Two
  documentation fixes followed: the Unity guide's Host API link now resolves
  from the UPM package, and the manual steps keep the generator off every
  platform.
- A second bot round found more gaps, all fixed with red checks against the
  previous commit:
  - A `[LuaIgnore]` override left the base binding live, so virtual dispatch
    ran the ignored override. It now removes the inherited binding it overrides
    or hides.
  - A derived overload with a different argument count made a protected base
    overload unreachable. The shadow check now skips methods that cannot take
    the generated call's arguments.
  - A referenced base could expose two overloads Lua cannot tell apart, or an
    `async void` method, without a diagnostic. These now report `NS0004` and
    `NS0003`.
- A third CodeRabbit round noted that the signature comparison ignored
  generic arity, so a derived `[LuaIgnore] Rally<T>(int)` removed the base
  `Rally(int)` binding. Fixed and red-checked (`boss:rally` was `nil`).
- Filed [#351](https://github.com/Ambiguous-Interactive/NovaSharp/issues/351):
  plain bases in source vs metadata. The call-convention notes
  (`a.move(b)` on another bound value, `calling 'm' on bad self` wording,
  binary metamethod operands) went to #349.

Red checks: restoring the previous generator and analyzer failed the new
assertions (`GeneratedBindingsIncludeInheritedMembers` on 5.1–5.5,
`AnalyzerJoinsInheritedOverloadsAndIgnoresInaccessibleShadows`,
`AnalyzerReportsStaticAndDerivedLuaObjectTypes`). Reverting only the setter
lookup failed with `Lua member 'shield' is read-only.`

## Findings filed

- Generated `[LuaMetamethod]` members are stored as plain fields of the bound
  table, not in its metatable, so `tostring(obj)`, operators, `__call`, and
  `__close` never reach them. Per-instance closures cannot fix binary operators
  with the bound value on the right or 5.1/5.2 `__eq`/`__lt`/`__le`, which need
  a shared handler. A shared per-(engine, type) metatable needs a way to
  recover the instance from a value:
  [#349](https://github.com/Ambiguous-Interactive/NovaSharp/issues/349), with
  the measurements below.

## Measurements

A scratch console (one property, 11 methods) timed 2,000,000-iteration Lua
loops, best of 7 after a 1.5 s warm-up, pinned to two cores. An empty loop
measured 47 ns per iteration, a plain `CreateCallback` call 108 ns,
`u:zz()` 134 ns, and `u:move(1, 1)` 150 ns. Every path allocated 0 B per call.
`CreateObject` allocated 4,536 B per object, about 350 B per callback.
Replacing the generated `switch (memberName)` with one static caller per
method measured within noise over three interleaved A/B runs (`move` 144–158
vs 149–155 ns, `zz` 129–134 vs 131–132 ns) and was dropped. No performance
change shipped: the per-object cost needs the #349 redesign, and the 61 ns
host-callback overhead lives in the VM call-frame path (A5, #108).

## Verification

- Red checks: `GeneratedMethodsTakeTheBoundValueAsSelf` and the colon-call
  fixtures fail by construction on the previous generator (arity errors).
  `InteropGeneratorReferencesUnityRoslyn` failed on a clean 4.12 build with
  `Microsoft.CodeAnalysis 4.12.0.0, Microsoft.CodeAnalysis.CSharp 4.12.0.0`
  and passed on 4.3.1. `GeneratedBindingsIncludeInheritedMembers` fails on the
  previous generator (base members unbound), and
  `AnalyzerReportsUnreachableAndCollidingInheritedMembers` on the previous
  analyzer (one base-type NS0003, no NS0004).
- Focused suites: `-c LuaInterop` 99 passed (5.1–5.5 for every emitted-assembly
  test); `-c RuntimeDependencySurface` 3 passed.
- Packaging: the Bash and PowerShell scripts produced identical file sets; the
  shipped DLL references `Microsoft.CodeAnalysis` 4.3.0.0. Tampered copies
  (platform enabled, label removed, extra DLL, missing DLL) each failed the
  verification step with exit 1. A C# 9 scratch consumer compiled
  `SpotCheckCounter` against the packaged netstandard2.1 runtime with the
  packaged generator and printed `result=84 total=42 writeRejected=True`.
- `B0Samples`: `generated: name=champion; remaining=75; healed=85; health=85`.
- A scratch build of the inheritance fixture with the analyzer active reported
  no diagnostics (no false positives for overrides, hiding, or the protected
  member).
- The corpus extractor reported no drift; the new fixtures are NovaSharp-only
  (they need a host binding), so no reference-Lua comparison applies.

## Reflection

- `.gitignore` ignored every `*.meta` (a Visual Studio C++ pattern), so new
  Unity templates were silently left out of Git; the existing sample metas had
  been force-added. A negation now tracks `src/unity/**/*.meta`, and the
  packaging verification would have failed CI without them.
- MSBuild's incremental build skipped recompiling the generator after its
  Roslyn reference changed, because the 4.12 reference DLLs predate the
  output. The red check needed `--no-incremental`.
- The naming audit scans C# inside test string literals; a fixture's public,
  then internal, field `Alias` failed it until named `_alias`.
- One `./scripts/test/quick.sh --full -c LuaInterop` run printed transient
  `CS2021`/`CS2001` errors for a literal `**/*.cs` glob in the interpreter
  project, then passed. The script retries a failed `--no-restore` build with
  restore under `set -e`, so the tests ran on the retry's fresh binaries; a
  rerun was clean. The printed errors come from the first attempt.
- Pre-commit's PLAN hygiene check reads the working tree, so an unstaged
  PLAN.md edit over the 120-line budget failed a commit that did not touch it.
