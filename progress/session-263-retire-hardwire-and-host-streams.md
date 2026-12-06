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
reports `NS0003`), overloads sharing a Lua name (`NS0004`), optional parameters
(bound as required: the generated dispatch checks `args.Length != N`),
constructors, and constant members. All fail at build time rather than at run
time. [#336](https://github.com/Ambiguous-Interactive/NovaSharp/issues/336)
tracks a decision for each.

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

## Verification

- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` after the Hardwire removal: 16,832 passed,
  0 failed (17,018 on `main`; the difference is the deleted Hardwire tests).
- Facade suites (`-c NovaSharpFacade`): 115 passed after the stream options
  landed.
- RemoteDebugger TUnit suite: 74 passed, 0 failed.
- `B0Samples` run: `generated: name=champion; remaining=75; health=75`, exit 0.
- `./scripts/packaging/build-unity-package.sh` builds the netstandard2.1 package.
- Lint gates run locally: branding, namespace, naming and spelling audits and
  their logs (the naming and documentation audit logs were regenerated), README
  coverage, the fixture catalog, actionlint, fixture metadata, corpus
  regeneration, and `bash ./scripts/dev/pre-commit.sh`.

## Performance

This session made no performance change. #307's next step is bounding or
deferring frame clearing. Its likely win is a few percent, and this host's
run-to-run spread is up to about 7%, so the session spent its time on the API
slice instead of an experiment it could not have resolved.
