# Session 329 — by-reference callback contexts and re-entry frame trims

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445), the
library callback frame work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), and the
CLR-to-Lua callback boundary simplicity work in the same lane. No Lua-visible
behavior, bytecode format, public facade API, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 125 across three cursor pages (50 + 50 + 25; the final
  page returned fewer than 50 items, so pagination is exhausted). No open or
  draft pull requests. `main` CI at `3d0d70db` was green for CSharpier,
  Benchmarks, Tests, and Pages; Instruction Count is schedule/manual-only and
  did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice takes the active
  Unity-style re-entry stack lane in `#445` and the CLR-to-Lua callback frame
  work in `#108`.

## Change

- **Argument-view callbacks receive the execution context by readonly
  reference.** `ScriptFunctionCallbackView` now takes
  `in ScriptExecutionContext`, and every built-in module callback, file-userdata
  callback, host interop lambda, and test callback method uses the same
  by-reference contract. `CallbackFunction.GetCallbackSignature` accepts the
  byref-`in` context for argument-view callbacks while preserving the legacy
  by-value `(ScriptExecutionContext, CallbackArguments)` registration contract.
  `ModuleArgumentValidation.RequireExecutionContext` validates through `in`, and
  call sites no longer reassign the context parameter. This removes the 32-byte
  context copy at every callback boundary and the copy in each module callback
  frame without adding an assembly dependency.
- **Plain dispatch loop frame trims.** `ProcessingLoop` keeps the common
  no-sandbox/no-yield/no-debug plain path inline and moves sandbox/budget setup
  to non-inlined `ProcessingLoopSlow` (frame 136 -> 80 bytes).
  `InternalExecCallLuaNoTail` keeps its Lua and CLR fast paths inline while
  routing only non-callable values to non-inlined
  `InternalExecCallNonFunctionNoTail`, keeping the large generic-call argument
  area out of the loop frame. `OpCode.Copy` and `Swap` dispatch through
  non-inlined `ExecCopy`/`ExecSwap` helpers, and `FastStack.Set`/`ReplaceTop`
  take `in T` so large values are not copied through inlinee frames.
- **String.format keeps the `%s` path compact.** The `StringModule.Format`
  wrapper and the `AppendConversion`/`AppendStringConversion` string-conversion
  chain inline into `LuaStringFormat.Format` (consolidating four frames into
  one), while numeric/character/literal/`%q` conversions move to non-inlined
  `AppendNonStringConversion`. The root format frame falls from 424 to 376 bytes
  after the split while preserving all conversion, width/precision, and
  `__tostring` re-entry behavior.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/StringFormatConversionsAndCallbacksMatchAcrossDispatchModes.lua`
  and C# test
  `StringFormatConversionsAndCallbacksMatchAcrossDispatchModes` covering every
  conversion family, `%q`, precision/width, colon calls (`Copy`/`Swap`),
  `__tostring` re-entry through `string.format`, `gsub` callback formatting,
  and comparator callbacks across plain, sandbox-instrumented, and
  stepping-debugger dispatch modes. Added reflection assertions that
  by-value-context view signatures are rejected and updated module signature
  checks for the by-reference context contract.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (1 MiB ceiling
remains 32; Unity Mono/IL2CPP measurements remain blocked on `#294`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 1,920 | 1,712 | **-208 (-10.8%)** |
| `string.format('%s', self)` via `__tostring` | 2,416 | 1,984 | **-432 (-17.9%)** |
| `table.sort` comparator callback | 2,560 | 2,368 | **-192 (-7.5%)** |

The shared synchronous ceiling remains 32 (`MaxRequireDepth` 31) pending Unity
Mono/IL2CPP measurements; the existing 1 MiB bounded-thread re-entry tests pass
unchanged.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py
--arms /tmp/opencode/arms-329 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-329-final --output artifacts/instruction-deltas-s329.md --enforce`;
base `3d0d70db`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,740,543 | 6,742,415 | +0.028% | -0.014% | -0.786% | 0.0000% | 0.0045% | 0.136% | equal | **PASS** |
| `OneResultCall` | 10,097,611 | 10,043,082 | -0.540% | -0.536% | -0.446% | 0.0000% | 0.0009% | 0.042% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 8,782,792 | 8,761,040 | -0.248% | -0.282% | -0.693% | 0.0000% | 0.0012% | 0.059% | equal | **PASS** |
| `TableGetSet` | 20,847,920 | 20,896,062 | +0.231% | +0.240% | +0.432% | 0.0000% | 0.0010% | 0.032% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,372 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (183), `CallbackReentry` (48),
  `StringFormat` (108), `TableSort` (22), `CoreLibArgumentView` (12),
  `ModuleRegister` (74), `CallbackFunction` (30), `BasicModule` (298),
  `Bit32Module` (88), `CoroutineModule` (451), and
  `RuntimeDependencySurface` (3) — all passed.
- Full Lua fixture comparisons (2,634 fixtures, 2,079-snippet manifest):
  - Lua 5.1 — 1,157 match / 0 mismatch / 170 both-error; ratchet passed
    (0 new/changed/missing; 2 stale baseline entries removed).
  - Lua 5.2 — 956 match / 0 mismatch / 131 both-error; ratchet passed
    (0 new/changed/missing).
  - Lua 5.3 — 1,147 match / 0 mismatch / 245 both-error; ratchet passed
    (0 new/changed/missing).
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,277 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed (0 new/changed/missing; 2 stale entries removed).
  - Lua 5.5 — 1,331 match / 0 mismatch / 267 both-error; ratchet passed
    (0 new/changed/missing).
- New fixture matched reference Lua 5.1–5.5 in the full comparisons;
  `python3 tools/test_lua_fixture_metadata.py` — 3 tests passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets, no generated manifest diff.
- `python3 tools/DocumentationAudit/documentation_audit.py --write-log
  docs/audits/documentation_audit.log` — 235 undocumented declarations
  unchanged; line numbers refreshed for the moved dispatch methods.
- `bash scripts/packaging/build-unity-package.sh` — passed; unchanged four-DLL
  runtime payload (`Unsafe`, `Infrastructure`, `Interpreter`, `ZString`) and
  debugger assemblies.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation/naming/spelling audits, fixture catalog, branding, namespace
  alignment, tooling consistency, PLAN hygiene, VM hot-path allocation lint,
  suppression/test lint, LLM skill index, and Liquid checks).

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for further synchronous re-entry reductions (fixed-arity callback helpers
  and library-callback frame work) and Unity Mono/IL2CPP stack measurements;
  Unity execution evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and coroutine
  lifecycle gates.
