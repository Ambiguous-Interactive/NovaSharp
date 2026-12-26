# Session 330 — packed argument views and library callback boundary frames

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445), the
CLR-to-Lua callback boundary and library callback frame work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), and the
Unity-compatible callback/layout constraints in the same lane. No Lua-visible
behavior, bytecode format, public facade API, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 125 across the existing cursor pages (50 + 50 + 25;
  the final page returns fewer than 50 items, so pagination is exhausted). No
  open or draft pull requests. `main` CI at `1f1a11ec` was green for CSharpier,
  Benchmarks, Tests, Pages, and Instruction Count.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice continues the active
  Unity-style re-entry stack lane in `#445` and the library callback frame
  work in `#108`.

## Change

- **Compact argument views.** `CallbackArgumentsView` replaces its two
  separate backing references (`_list` and `_callbackArguments`) with one
  `_backing` reference selected by the source byte, and shrinks its evaluator
  footprint from 56 to 40 bytes while assigning every field explicitly instead
  of `this = default` zeroing. The context-aware `InvokeArgumentViewStack`
  frame falls from 192 to 176 bytes.
- **By-reference contexts through the fixed-arity callbacks.**
  `CallbackFunction.InvokeArgumentViewFixed`/`InvokeArgumentViewSpan`,
  `NormalizeMethodCall`, and `ScriptExecutionContext.FixedCallArguments`
  now take `in ScriptExecutionContext`, so every direct callback call and
  continuation reuses the caller's context without copying the 32-byte
  context through helper frames.
- **Library boundary calls carry their entry flag directly.**
  `Processor.CallCore` accepts private byte-encoded flags that distinguish
  instruction-budget reuse from the classic-library entry marker, so
  `Processor.CallLibraryFunction` no longer needs an `EnterLibraryCallBoundary`
  scope. The direct Lua-function fast paths in `Script.CallLibraryValues` and
  `ScriptExecutionContext.CallLibrary` route through those helpers with
  ownership validation in single non-inlined helpers. The non-Lua callable
  fallback and its boundary scope are unchanged.
- **Callback wrappers stop burning re-entry frames.** Non-Lua
  `Script.CallLibraryCallback` dispatch moves to non-inlined
  `CallLibraryCallbackChained` helpers (leaving the Lua fast path small enough
  to inline into `IndexedTableSort.CompareWithComparator`), the comparator
  result conversion moves to `IsTruthy`, and `InternalExecTailCall` keeps its
  CLR fast path inline into `RunPlainDispatchLoop` while the Lua/non-function
  branch moves to `InternalExecTailCallNonClr`.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/LibraryCallbackViewAndBoundaryPathsMatchAcrossDispatchModes.lua`
  and C# test `LibraryCallbackViewAndBoundaryPathsMatchAcrossDispatchModes`
  covering comparator/plain/default sorts, gsub function/table replacements,
  nested format callbacks, `__tostring` formatting through library re-entry,
  tail-call formatting, and `pcall` errors from library callbacks across
  plain, sandbox-instrumented, and stepping-debugger dispatch modes. Added
  `DirectCallbackCallsBindAllFixedArities` for the 0–7 and span direct
  callback overloads and a legacy-backed `CallbackArgumentsView` skip-method
  regression test.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (the shared
synchronous-entry ceiling remains 32 with `MaxRequireDepth` 31; Unity
Mono/IL2CPP measurements remain blocked on `#294`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 1,712 | 1,552 | **−160 (−9.3%)** |
| `string.format('%s', self)` via `__tostring` | 1,984 | 1,760 | **−224 (−11.3%)** |
| `table.sort` comparator callback | 2,368 | 2,128 | **−240 (−10.1%)** |

The 1 MiB bounded-thread re-entry tests pass unchanged.

## Deterministic instruction counts

Saved-arm callgrind run (four baseline runs plus one candidate profile per
scenario; base `1f1a11ec`, report `artifacts/instruction-deltas-s330.md`,
equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,742,945 | 6,743,265 | +0.005% | +0.034% | +0.014% | 0.0000% | 0.0013% | 0.051% | equal | **PASS** |
| `OneResultCall` | 10,043,600 | 10,064,687 | +0.210% | +0.262% | +0.831% | 0.0000% | 0.0000% | 0.013% | equal | **PASS** |
| `CoroutineResume` | 8,760,754 | 8,756,657 | −0.047% | −0.012% | +0.179% | 0.0000% | 0.0035% | 0.098% | equal | **PASS** |
| `TableGetSet` | 20,896,134 | 20,897,414 | +0.006% | −0.010% | −0.435% | 0.0000% | 0.0005% | 0.018% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. The small
`OneResultCall` quiet increase is the `CallCore` entry-flag dispatch that lets
library callbacks carry the boundary bit without a scoped restore frame; the
remaining scenarios are neutral or improve.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,379 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (188), `CallbackReentry` (48),
  `CallbackArguments` (70), `CallbackFunction` (including new fixed-arity
  calls), `Sandbox` (531), `ErrorHandling` (294), `TableSort` (22),
  `StringFormat` (108), `ScriptCallTUnitTests` (595), and `Coroutine` paths —
  all passed.
- Full Lua fixture comparisons: Lua 5.1 1,158 match / 0 mismatch / 170
  both-error; Lua 5.2 957 / 0 / 131; Lua 5.3 1,148 / 0 / 245; Lua 5.4 local
  reference artifacts only (1,280 + 2 known devcontainer artifacts / 255);
  Lua 5.5 1,332 / 0 / 267; ratchet 0 new/changed/missing. New fixture output
  matched reference Lua 5.1–5.5.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets, no generated manifest diff.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime payload
  and debugger assemblies unchanged.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links, brand/namespace
  audits, PLAN hygiene, VM allocation lint, suppression/test lint, fixture catalog,
  LLM skill index, and Liquid checks).

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445)
  remains open for further synchronous re-entry reductions (shared
  dispatch/call frames and the remaining library-specific frames) and Unity
  Mono/IL2CPP stack measurements blocked on `#294`.
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)
  remains open for the remaining Phase A5 call-frame, script-construction, and
  coroutine lifecycle gates.
