# Session 262 — The root facade becomes the interpreter's only public API

Issues: [#319](https://github.com/Ambiguous-Interactive/NovaSharp/issues/319),
[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=N'`
returned 85 issues on page 1 and none on page 2, so pagination is exhausted.
There were no open pull requests or dependency updates. Session 261's #325 had
merged, and `main` at `0ff2c839` was green for Tests, Benchmarks, CSharpier, and
Pages. The session objective ranks API surface, Unity compatibility, and
performance ahead of Lua-spec work, so this session took the B5 cutover from
PLAN.md's "Later" list.

## Finding

The runtime assembly's `PublicAPI.Shipped.txt` listed 2,645 entries. A
reachability pass over the inventory showed that the root `NovaSharp` facade (313
entries, 29 types) references no `WallstopStudios.NovaSharp.Interpreter.*` type
in any signature. Every non-friend consumer in the repository (`B0Samples`, the
Unity `Samples~`, and source-generator output) already used only the facade.
The one exception was generated interop code, which threw the implementation
type `ScriptRuntimeException` to raise Lua errors. The remaining 201 types and
2,332 entries were public only because nothing had made them internal.

## Slice

- **Facade-only runtime surface.** All 200 top-level implementation types in the
  interpreter are now `internal`. `PublicAPI.Shipped.txt` drops from 2,645 to 313
  entries, and the build's `PublicApiAnalyzers` gate holds that line. The
  Infrastructure assembly's five remaining public types (the deterministic
  providers and the clock, random, and time interfaces) are internal too. The
  facade has its own provider interfaces, and only friend assemblies used them.
  Friend assemblies (tests, CLI, benchmarks, comparison tooling, debuggers,
  Hardwire) keep access through the existing `InternalsVisibleTo` entries, and
  three friend entries were added: the CLI for both debuggers and Hardwire, and
  Hardwire and the RemoteDebugger tests for Infrastructure.
- **Host callbacks raise Lua errors through the facade.** A `LuaCallback` that
  threw `LuaRuntimeException` used to escape `pcall` as a raw CLR exception.
  `LuaEngine` now turns any `LuaException` that escapes a callback into a Lua
  error. When a nested call on the same engine failed at run time, the error
  keeps that call's Lua error value (an error table, or the location-prefixed
  message) and keeps unwinding unchanged, as it would through a Lua function. A
  value owned by another engine never crosses over; that error carries the
  message instead. The source generator
  emits `global::NovaSharp.LuaRuntimeException`, so generated code compiles
  outside friend assemblies again. The generator tests had already caught the
  regression: their fixture compilation is not a friend assembly, so 16 tests
  failed with CS0122 until the generator changed.
- **Debuggers retargeted to the facade.** `NovaSharpVsCodeDebugServer.Attach` and
  `Detach` and `RemoteDebuggerService.Attach` take a `LuaEngine`. The
  `Script`-based members are internal, and the obsolete constructor and
  `CurrentDebugger` property are gone. The DAP SDK types (`DebugSession`,
  protocol messages), `DebugServer`, the HTTP and TCP servers, and Hardwire's
  generator types are internal.
- **Debugger API inventories.** Both debugger packages now track their public
  API with `PublicApiAnalyzers` (32 and 12 entries, only the `LuaEngine` attach
  entry points and their options), and the inventory gate covers
  `src/debuggers` as well as `src/runtime`.
- **Tests.** TUnit discovers internal test classes. Every top-level TUnit and
  shared test-infrastructure type is now internal, since thousands of test
  methods take internal parameter types such as `LuaCompatibilityVersion`. Two
  fixtures stay public on purpose and say why in comments:
  `DescriptorHelpersPublicType` (the visibility test reads it) and
  `UnityEngineReflectionHarness` (the emitted `UnityEngine` stub assembly calls
  into it). CA1812 is off for the test project, because interop tests declare
  CLR targets that only reflection instantiates.
- **Docs.** The README usage example and the Unity integration guide use
  `LuaEngine`, and the guide's debugger quick start uses the new `Attach`
  overloads. The compatibility docs point hosts at `LuaEngineOptions.Version`.

## Independent review

An adversarial review of the uncommitted diff found two defects in the first
callback change, which rethrew the nested interpreter exception itself:

- The facade appends ` [compatibility: Lua X.Y]` to the exception's decorated
  message when it leaves the engine, so Lua saw that suffix in the error string.
  `pcall(relay)` dropped the location prefix. Interpreter exceptions now keep
  the Lua-visible message from before the suffix, and the callback raises a new
  error that carries it.
- An error table from a different engine reached this engine's `pcall` and
  skipped the facade's ownership check.

`CallbackPropagatesNestedRuntimeErrorUnchanged` and
`CallbackDoesNotPassAnotherEnginesErrorValue` fail on the first version (10
failures across the five Lua versions; `pcall(relay)` returned `attempt to
index a nil value` without `chunk_0:(1,27-37):`) and pass with the fix. The
review also found a `public` `StandardPlatformAccessor` in the
`PCL || UNITY_5 || NETFX_CORE` branch, which would not compile there (now
internal). A sweep found no other public type outside the facade and the
debuggers' entry points. Finally, it found a Unity debugger sample that would
block on the first `Run` without `freeRunAfterAttach: true`, and two
compatibility docs that still named `Script` options as host entry points.

A second review of the pushed branch found two more defects in the callback
error path, both fixed in this PR:

- A nested sandbox violation became a plain runtime error. Hosts lost
  `LuaSandboxException` and its kind, limit, and denied name. The callback now
  re-raises it as a sandbox violation with the same details. Lua `pcall` treats
  it like a direct violation. Nested VM entries keep their independent
  instruction budgets, as before.
- Errors that are not same-engine runtime errors still carried the host-facing
  ` [compatibility: …]` suffix into Lua. Examples are a nested syntax error, or a
  value owned by another engine. Every callback error now uses the message from
  before the suffix. Reassigning `DecoratedMessage` also clears that saved copy,
  so it cannot go stale.

`CallbackKeepsNestedSandboxViolation`,
`CallbackNestedSyntaxErrorOmitsCompatibilitySuffix`, and the strengthened
`CallbackDoesNotPassAnotherEnginesErrorValue` fail on the previous commit (15
failures across the five versions) and pass with the fix. The callback
scenarios now live in NovaSharp-only fixtures under
`LuaFixtures/NovaSharpFacadeSmokeTUnitTests/`, and the C# tests register their
host callbacks. The PR's OpenAI review asked for these fixtures. The same review
flagged generated userdata setters as escaping `pcall`. They do not: generated
`__index` and `__newindex` are `LuaCallback`s, and
`LuaInteropGeneratorTUnitTests` asserts that `pcall` catches the read-only
setter. The review also found three error-text differences from reference Lua
that were already on `main`. They are filed as
[#334](https://github.com/Ambiguous-Interactive/NovaSharp/issues/334).

A third review, scoped to that fix, found no change to sandbox guarantees. It
ran every limit kind and access denial directly and nested once and twice.
It did find three small defects and one suspicion, all fixed:

- A host that threw `new LuaRuntimeException("config invalid", ex.InnerException)`
  lost its own message to the inner error's message. Facade exceptions now
  record whether an engine translated them (`TranslatedFrom`), so only
  translated exceptions are unwrapped.
- A sandbox violation from another engine reached this engine as its own
  violation, with the other engine's limit. Only this engine's violations should
  stay violations; another engine's violation, like its other errors, should
  carry only the message. The first fix for this is superseded below.
- The new `SandboxViolationException` constructor had split another
  constructor's XML docs.
- The cross-engine fixture passed even without its host callbacks. It now
  checks that they are registered, and it also covers a foreign string error and
  a foreign sandbox violation.

`CallbackHostExceptionKeepsHostMessage` and the extended
`CallbackDoesNotPassAnotherEnginesErrorValue` fail on the previous commit (10
failures) and pass with the fix.

A fourth review found that the first engine-boundary fix was incomplete. The
interpreter exception recorded its script only at four `Script` entry guards.
Coroutine resume, `CreateCoroutine`, and direct calls to CLR functions skip
those guards, so the same engine's violation became a runtime error there. The
facade now records the translating engine instead: `LuaException.Wrap` takes
the engine's script and stores it as `TranslatedBy`, and `EntryScript` is gone.
`CallbackKeepsNestedSandboxViolation` now runs its fixture through
`LuaEngine.Call`, a coroutine resume, and a second callback. It fails on the
previous commit ("Expected LuaSandboxException but got LuaRuntimeException") and
passes with the fix. The same review reconciled the `--no-build` guidance with
`docs/build-optimization-report.md` and moved the reviewer file-limit fact into
the GitHub interaction workflow.

## Verification

- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full`: 17,018 passed, 0 failed, on the final
  runtime code (after the fourth review's fixes; 17,003 before any review
  fixes). The last commit changed only tests, a doc comment, and this log; its
  focused run is below. The RemoteDebugger TUnit suite: 74
  passed, 0 failed.
- The first full run had 28 failures: 16 generator tests (the CS0122 regression
  above), 8 Unity loader and platform-detection tests plus 1 visibility test
  (fixtures that must stay public, now fixed), and 2 analyzer tests that failed
  with `IOException: Cannot allocate memory` while reading the test assembly as
  a metadata reference. Those two passed on every later run, so this was host
  memory pressure during the parallel run, not a code failure.
- The corpus extractor regenerated no fixture changes, so the visibility flips
  did not move any fixture attribution.
- `python3 scripts/quality/test_build_gates.py` (16 tests),
  `python3 tools/test_lua_fixture_metadata.py`, and
  `./scripts/ci/check-suppressions.sh` pass. The TUnit version-coverage lint
  reports the same 46 tests as `main`.
- New tests (all Lua versions, each with a NovaSharp-only fixture):
  `CallbackLuaRuntimeExceptionRaisesCatchableLuaError`,
  `CallbackPropagatesNestedCallErrorValue`,
  `CallbackPropagatesNestedRuntimeErrorUnchanged` (`pcall`, a Lua wrapper,
  `xpcall`, and `coroutine.resume`), `CallbackDoesNotPassAnotherEnginesErrorValue`,
  `CallbackNestedSyntaxErrorOmitsCompatibilitySuffix`,
  `CallbackKeepsNestedSandboxViolation`, and
  `CallbackHostExceptionKeepsHostMessage`. Regenerating the corpus changed
  nothing else.

## Review tooling

At review time the PR changed 577 files. CodeRabbit skipped it because that is
over its 150-file limit, and Cursor Bugbot is not enabled for the team. Neither
left a review to address. The OpenAI review and five adversarial sub-agent
reviews covered the diff instead. The fifth approved.

## After the merge: #307 experiment 3

PR #333 merged as `dd43c449`, and `main` CI passed on it. With the remaining
session time I measured #307's experiment 3 on `main` and dropped it, as the
issue requires. The experiment skips clearing a frame's rarely used fields
(continuation, error handlers, unwind state) on return unless they were set.
The setup was a same-session base/branch alternation with `scratch/CpuProbe`
pinned to two cores. With tiered compilation, the branch looked 1–2.5% faster
(fib 329.5 vs 337.8 ms, Hanoi 5,341 vs 5,394 µs). With
`DOTNET_TieredCompilation=0`, the winner flipped in two of three pairs. Every
delta was inside the host's run-to-run spread of up to about 7%.

A `dotnet-trace` sample ranked `Array.Clear` (`SpanHelpers.ClearWithReferences`)
first among named frames. Its callers are `CallStackItem.Reset`'s `LocalScope`
clearing and `FastStack<LuaValue>.RemoveLast`, while the cold-field writes are
negligible. The full table and profile caveats are in
[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307#issuecomment-7448122312).
`main` measures fib at about 330–340 ms and Hanoi at about 5.3–5.4 ms. That is
close to PLAN.md's pre-cutover 332 ms and 5.24 ms, but these runs compare
experiment 3 with post-cutover `main`, not the cutover with its predecessor.
So no clear change from the cutover was observed, which is weaker than showing
there was none. The PR's Phase A0 gate reported 0 failures across 50 rows.

`scratch/CpuProbe` now runs through the facade (`LuaEngine.Compile`), because
the legacy `Script` API it used is internal.

## Remaining

- [#331](https://github.com/Ambiguous-Interactive/NovaSharp/issues/331): decide
  a facade API or removal for each host capability that lost its public entry
  point (reflection interop, mod hosting, dump/load, JSON, REPL, custom modules,
  platform accessors, deterministic providers).
- [#332](https://github.com/Ambiguous-Interactive/NovaSharp/issues/332): retire
  Hardwire. Its output now compiles only in friend assemblies.
- [#334](https://github.com/Ambiguous-Interactive/NovaSharp/issues/334): error
  text that differs from reference Lua (the suffix in `load` errors, `=` chunk
  names, and `[clr]` level-2 prefixes). `LoadModule` can use the new
  `LuaDecoratedMessage`.
- [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307): experiment 3
  was measured and dropped. Next, profile the VM thread only, and bound or defer
  frame clearing. Unity execution evidence ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294))
  was not gathered. The
  rest of PLAN.md's performance queue were not started this session.
