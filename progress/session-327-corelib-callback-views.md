# Session 327 — remaining CoreLib argument-view callback registrations

Completes the Phase A5 CoreLib callback registration migration in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and removes
the per-callback legacy `CallbackArguments` allocation from the remaining
metatable, JSON, dynamic, UTF-8, OS, load, string-pack, and error-handling
entry points. No Lua-visible behavior, bytecode format, public facade API, or
Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 125 across paginated API pages 50 + 50 + 25 + 0, so
  pagination is exhausted. No open or draft pull requests. `main` CI at
  `7fb3d940` was green for CSharpier, Benchmarks, Tests, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice finishes the active A5
  CoreLib registration lane in `#108` by moving the last nine legacy module
  callback sets to the stack-only argument view.

## Change

- **All remaining CoreLib module callbacks now register stack-only views.**
  `MetaTableModule`, `JsonModule`, `DynamicModule`, `Utf8Module`,
  `OsTimeModule`, `OsSystemModule`, `LoadModule`, `StringPackModule`, and
  `ErrorHandlingModule` register private/internal `in CallbackArgumentsView`
  entry points instead of materializing a `CallbackArguments` object per call.
  Context-free callbacks (`rawget`, `rawset`, `rawlen`, `json.serialize`,
  `json.isnull`, `json.null`, `os.exit`, `os.setlocale`, `os.tmpname`) use the
  no-context view delegate and avoid even constructing a
  `ScriptExecutionContext`; callbacks that need the script version, time
  provider, or ownership use the contextful view delegate.
- **Legacy wrappers removed from the migrated modules.** The old public
  `CallbackArguments` methods were deleted rather than retained as forwarding
  shims; `ErrorHandlingModule.Pcall`/`Xpcall` remain internal for the existing
  direct tests. `Utf8Module`'s `codes` iterators use `NewCallbackView`, and
  `ErrorHandlingModule`'s cached pcall/xpcall continuations, error handlers, and
  composed unwind handler use view callbacks instead of legacy adapters.
- **Unity linker rooting.** Every reflection-discovered callback in the nine
  migrated modules (and each `NovaSharpInit`) carries the existing `Preserve`
  attribute. The same rooting pass covers the previously migrated `BasicModule`,
  `MathModule`, `CoroutineModule`, `DebugModule`, `IoModule`, `StringModule`,
  `Bit32Module`, and `TableIteratorsModule` entries; the reflection test now
  enumerates all 20 CoreLib module types registered by `RegisterCoreModules`
  and asserts every selected callback/init (over 100 entry points) is rooted
  for IL2CPP.
- **Coverage.** Added
  `CoreLibArgumentViewTUnitTests` with a cross-version registration check that
  all migrated callbacks (including version-gated `rawlen`, `loadstring`,
  `string.pack*`, and `utf8.*`) use argument views, a Unity linker `Preserve`
  check, a Lua 5.5 metatable allocation gate (counting all seven callbacks per
  iteration), and the hand-authored NovaSharp-only dispatch-mode fixture
  `CoreLibArgumentViewsMatchAcrossDispatchModes.lua` exercising every migrated
  module under plain, sandboxed, and stepping-debugger dispatch and using an
  owned `os.tmpname` path (removed first) for its missing-file checks. The
  extractor generated the comparable
  `MetaTableCallsUseStackOnlyArgumentsWithoutWrapperAllocations.lua` fixture
  and manifest entry from the allocation test snippet; the fixture executes
  and prints `probe(3)` so its reference comparison checks output.

## Allocation result

`scratch/AllocProbe` running a 100,000-iteration loop with seven metatable
callback calls per iteration (700,000 calls per run, 400 runs):

| Build | Bytes per run | Bytes per call |
| --- | ---: | ---: |
| Base `7fb3d940` | 145,600,512 | ~208.0 |
| Candidate | 512 | ~0.0007 |

The legacy `CallbackArguments` wrapper accounted for 99.4% of allocated bytes
before the change; the remaining 512 B/run is the probe's table setup overhead.
The new regression test fails on the base path and passes below its 8 B/call
threshold on the candidate; a single legacy wrapper per iteration would add
about 29.7 B/call and fail the gate.

## Deterministic instruction counts

Saved-arm callgrind run (`python3 scripts/benchmarks/instruction-deltas.py
--arms /tmp/opencode/arms-327 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-327 --output artifacts/instruction-deltas-s327.md --enforce`;
base `7fb3d940`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,843,903 | 6,841,235 | -0.039% | -0.024% | +0.232% | 0.0000% | 0.0000% | 0.046% | equal | **PASS** |
| `OneResultCall` | 10,200,959 | 10,198,291 | -0.026% | -0.036% | +0.207% | 0.0000% | 0.0002% | 0.036% | equal | **PASS** |
| `CoroutineResume` | 8,886,080 | 8,883,412 | -0.030% | -0.030% | -0.238% | 0.0000% | 0.0014% | 0.038% | equal | **PASS** |
| `TableGetSet` | 20,951,280 | 20,948,612 | -0.013% | -0.005% | +0.023% | 0.0000% | 0.0005% | 0.015% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed; the small quiet
reductions come from module registration now selecting views without legacy
method pairing work.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,399 passed, 0 failed, 0 skipped.
- Focused `./scripts/test/quick.sh --no-build -c CoreLibArgumentView` — 12
  passed, 0 failed.
- Full Lua fixture comparisons (2,631 fixtures including the two new fixtures):
  - Lua 5.1 — 1,154 match / 0 mismatch / 170 both-error; ratchet passed
    (0 new/changed/missing; 2 removed stale entries).
  - Lua 5.2 — 953 match / 0 mismatch / 131 both-error; ratchet passed
    (0 new/changed/missing; 2 removed).
  - Lua 5.3 — 1,144 match / 0 mismatch / 245 both-error; ratchet passed
    (0 new/changed/missing; 2 removed).
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,274 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed (0 new/changed/missing; 2 removed).
  - Lua 5.5 — 1,328 match / 0 mismatch / 267 both-error; ratchet passed
    (0 new/changed/missing; 2 removed).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,077
  snippets (`CoreLibArgumentViewTUnitTests/MetaTableCallsUseStackOnlyArgumentsWithoutWrapperAllocations.lua`
  added to the manifest); `python3 tools/test_lua_fixture_metadata.py` — 3
  passed.
- `python3 tools/DocumentationAudit/documentation_audit.py --write-log
  docs/audits/documentation_audit.log` — 235 undocumented declarations
  unchanged; line numbers refreshed for existing entries after `[Preserve]`
  insertions. Lua 5.5 fixture comparison was rerun after the generated fixture
  update: 1,328 match / 0 mismatch / 267 both-error, ratchet 0 new/changed/missing.
- `bash scripts/packaging/build-unity-package.sh` — passed; unchanged four-DLL
  runtime payload (`Unsafe`, `Infrastructure`, `Interpreter`, `ZString`) and
  debugger assemblies.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation/naming/spelling audits, fixture catalog, branding, namespace
  alignment, tooling consistency, PLAN hygiene, VM hot-path allocations,
  suppressions, test infrastructure lint, skill index, Liquid).

## Residual

- Earlier migrated CoreLib modules (`BasicModule`, `MathModule`,
  `CoroutineModule`, `DebugModule`, `IoModule`, `StringModule`,
  `Bit32Module`, and `TableIteratorsModule`) still retain legacy
  `CallbackArguments` public shims that are no longer registered; their view
  entry points are now linker-rooted. The shim cleanup is tracked in
  [#500](https://github.com/Ambiguous-Interactive/NovaSharp/issues/500).
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for further synchronous re-entry stack reductions and Unity
  Mono/IL2CPP stack measurements; Unity execution evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and
  coroutine lifecycle gates.
