# Session 263 — Hardwire retired, generated interop proven, host streams on the facade

Issues: [#332](https://github.com/Ambiguous-Interactive/NovaSharp/issues/332),
[#331](https://github.com/Ambiguous-Interactive/NovaSharp/issues/331).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=N'`
returned 88 issues on page 1 and none on pages 2 and 3, so pagination is
exhausted. There were no open pull requests or dependency updates. Session 262's
handoff PR #335 had merged, and `main` at `25089cca` was green for Tests,
Benchmarks, CSharpier, and Pages. The session objective ranks API surface, Unity
compatibility, and performance ahead of Lua-spec work. After the session 262
facade cutover, the API-surface items were Hardwire retirement (#332) and the
per-capability facade decisions (#331).

## Finding

Hardwire's generated code derives from `HardwiredUserDataDescriptor` and the
other hardwired descriptor types, which session 262 made internal. Its output
therefore compiled only inside friend assemblies, so no external host could use
it. Its runtime support (`IWireableDescriptor` and nine `PrepareForWiring`
implementations, `UserData.GetDescriptionOfRegisteredTypes`,
`InteropAccessMode.Hardwired`, the serialized-table `DynValueMemberDescriptor`
constructors, and the `GetClrVisibility` helpers) existed only to feed it.

Comparing the removed tests with the generator showed what Hardwire bound that
the `[LuaObject]` generator does not: static members and indexers (the analyzer
reports `NS0003`), overloads sharing a Lua name (`NS0004`), optional parameters,
constructors, and constant members.
[#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336) tracks a
decision for each. Optional parameters were the one silent gap: the analyzer
accepted them, but generated dispatch requires the exact argument count, so a
C# default was ignored and Lua callers got an arity error at run time. The
analyzer now reports `NS0003` for them.

## Slice

- **Hardwire retired (#332).** Deleted the Hardwire project, the CLI `-W` mode
  and `hardwire` command, `_Hardwired.cs`, the hardwired descriptor types, and
  their tests and fixtures, together with the runtime wiring listed above. The
  CLI now rejects `-W` as an unknown option
  (`ParseWithRetiredHardwireFlagReturnsUnknownOptionError`). The argument
  registry test used to assert at least 8 definitions; it now asserts the exact
  set. Dropped the stale ratchet entries (the ratchet fails on unobserved
  baseline keys), the analyzer-manifest entry, the tool and editor allowlists,
  and the documentation references. The lock files lose Hardwire and
  `System.CodeDom`. The central `System.CodeDom` pin stays, because removing it
  moved Benchmarks and Comparison to a transitive 9.0.5. The runtime DLL shrinks
  from 881,664 to 873,984 bytes.
- **Generated interop in an ordinary consumer.** `B0Samples` is not a friend
  assembly of the runtime. It now references the interop generator as an
  analyzer and runs a generated binding through `LuaEngine` (a property write and
  a method call). The Tests workflow runs the samples on all three OSes, so a
  facade or generator change that breaks a consumer at run time fails CI.
- **Host standard streams (#331).** `LuaEngineOptions` gains `StandardInput`,
  `StandardOutput`, and `StandardError`. Null keeps the platform stream, and the
  engine never disposes a host stream. `StandardStreamsRouteIoLibrary` runs a
  NovaSharp-only fixture on all five Lua versions. With the option mapping
  removed it fails on all five; with the mapping it passes.
- **Host capability decisions (#331).** [docs/HostApi.md](../docs/HostApi.md)
  records a decision for each capability the cutover internalized. Standard
  streams are adopted. Precompiled chunks are adopted once A2 versions the
  format ([#337](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337)).
  The rest are dropped, each with the facade route a host uses instead.
  Follow-ups: a designed registration API for generated bindings
  ([#338](https://github.com/Ambiguous-Interactive/NovaSharp/issues/338)), and
  removing reflection interop machinery hosts can no longer reach
  ([#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339)).

## Review round

An independent adversarial review of the branch found no blockers. It found
seven should-fix items, all addressed in this PR:

- The optional-parameter gap above (docs claimed the analyzer rejected them).
  `AnalyzerReportsOptionalParameters` covers default values and `[Optional]`.
- `print` bypassed `StandardOutput`. It now writes through `io.stdout`'s handle
  when `Print` is null, so `print` and `io.write` stay ordered as in reference
  Lua; without `io`, a dedicated handle is used.
- Buffered `io.write` output was lost on dispose. `LuaEngine.Dispose` now
  flushes `io.stdout`, `io.stderr`, and the default output once.
- Unusable streams failed inside `IoModule` with an error that did not name the
  option. `LuaEngine.Create` now validates `CanRead`/`CanWrite` and names the
  option.
- The Unity limitation (the limited platform accessor strips `io`) is
  documented in `docs/HostApi.md`, and
  [#341](https://github.com/Ambiguous-Interactive/NovaSharp/issues/341) tracks
  a standard-handle-only `io` for limited platforms.
- New NovaSharp-only fixtures cover `print` capture and ordering, `print`
  without `io`, the dispose flush (asserting the stream is empty before
  dispose), Lua 5.4+ `warn`, and `loadfile()` from `StandardInput`. With the
  previous `LuaEngine` the print and flush tests fail on all five versions.
- Agent guidance and forward-looking docs that still named removed APIs were
  corrected. Dated coverage and migration snapshots were left as history.

A second independent review of those fixes found one blocker and three
should-fix items, all fixed:

- `Dispose` could throw the internal `ScriptRuntimeException` when the host had
  already disposed its stream, even if the script never wrote (it flushed
  untouched host streams). It now flushes only writers Lua created and skips a
  disposed host stream.
- Reference Lua 5.2+ `print` flushes stdout after each line (`lua_writeline`);
  5.1's does not. NovaSharp's `print` now matches per version.
- Reference `print` ignores stdout write failures; NovaSharp's `print` now does
  too instead of throwing a raw .NET exception.
- `StandardOutputCapturesPrintInOrder` could not tell a shared handle from a
  separate one. `PrintSharesStandardOutputHandle` uses full buffering, asserts
  per-version output before dispose, and checks that `print` ignores
  `io.output`. With the previous runtime it fails on 5.2–5.5, and the dispose
  and print-failure tests fail on all five versions.

The review also found that the `bit32` compatibility warning and `debug.debug`
errors share the print sink and now reach captured standard output;
[#342](https://github.com/Ambiguous-Interactive/NovaSharp/issues/342) tracks
sending them to stderr.

CodeRabbit's re-reviews found that one failing flush stopped `Dispose` before
the other outputs, and that a stream failure `print` had ignored could resurface
from `Dispose` after a successful run. `Dispose` now flushes every output and
ignores stream failures, as the C runtime does when reference Lua exits; scripts
that must observe failures call `io.flush()` first. `DisposeIgnoresStandardOutputFailures`
covers both, and an auto-flushing `print` no longer flushes twice. The second
reviewer approved the committed state before this change; its remaining nit
(`Dispose` throwing with nothing buffered) is resolved by it. The last
CodeRabbit round added `UnauthorizedAccessException` to the failures `print`
ignores (`PrintIgnoresStandardOutputAccessFailures`; not separately red-checked,
since without the filter the exception escapes `print` by construction) and
asked to flush every open file at dispose. That predates this PR, because
NovaSharp has no file `__gc` or handle tracking;
[#343](https://github.com/Ambiguous-Interactive/NovaSharp/issues/343) tracks
it. Its other point, that `print` should share
`io.stdout` when `StandardOutput` is null, predates this PR and would change
`Console.SetOut` and Unity log capture, so it joins #342.

CI's `analyzer-report` job failed on the first push. B0Samples now loads the
interop generator as an analyzer, and `docs/quality/analyzer-manifest.json`
still recorded it as not loaded; the manifest now requires it for B0Samples.

## Verification

- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` after the Hardwire removal: 16,832 passed,
  0 failed (17,018 on `main`; the difference is the deleted Hardwire tests).
- Facade suites (`-c NovaSharpFacade`): 115 passed after the stream options
  landed.
- After the first review round: `./scripts/test/quick.sh --full` passed 16,862
  with 0 failures, `./scripts/quality/analyzer-report.sh` passed the manifest
  check, and PR CI passed every check.
- After the second review round: `./scripts/test/quick.sh --full` passed 16,877
  with 0 failures; facade suites passed 139. After the CodeRabbit fixes, facade
  suites passed 144 and `./scripts/test/quick.sh --full` passed 16,882 with 0
  failures.
- RemoteDebugger TUnit suite: 74 passed, 0 failed.
- `B0Samples` run: `generated: name=champion; remaining=75; health=75`, exit 0.
- `./scripts/packaging/build-unity-package.sh` builds the netstandard2.1 package.
- Lint gates run locally: branding, namespace, naming and spelling audits and
  their logs (the naming and documentation audit logs were regenerated), README
  coverage, the fixture catalog, actionlint, fixture metadata, corpus
  regeneration, and `bash ./scripts/dev/pre-commit.sh`.

## Reflection

- The first focused "green" run after the stream red check reused binaries
  built with the fault, and the reviewer saw five failures from the same stale
  build. `change-path-verification` now says to rebuild after removing a fault
  injection.
- Pre-commit does not run the analyzer report, so adding the generator as an
  analyzer to `B0Samples` failed only in CI. `ci-workflow` now names the
  analyzer report for analyzer-reference changes.
- The first draft of the docs asserted that the analyzer rejected optional
  parameters without checking. The review's scratch consumer disproved it, so
  the analyzer was fixed rather than the docs weakened.

## Performance

This session made no performance change. #307's next step is bounding or
deferring frame clearing. Its likely win is a few percent, and this host's
run-to-run spread is up to about 7%, so the session spent its time on the API
slice instead of an experiment it could not have resolved.
