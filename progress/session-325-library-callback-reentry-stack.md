# Session 325 — library callback re-entry stack frames

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) and the
library callback frame work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 125 across cursor pages 50 + 50 + 25 + 0 (page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `00fe7bc0` was green for CSharpier, Benchmarks, Tests, and Pages;
  Instruction Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice continues the active
  Unity-style re-entry stack lane in `#445` and the library callback frame work
  in `#108`.

## Change

- **Sort comparison frames left the recursive stack.** `IndexedTableSort.Less`
  keeps the built-in comparison inline and routes comparator callbacks through
  the non-inlined `CompareWithComparator`. `CompareLibraryLessThan` takes
  `in LuaValue` operands, and `TableSequence` is passed by `in` through the
  snapshot and sort constructors. The Lua 5.1/5.2 list-pool sort path moved to
  non-inlined `SortLegacy`, keeping its cold locals out of the Lua 5.3+ indexed
  frame. `TableModule.Sort` retains one indexed driver instead of nested helper
  frames.
- **GSub argument validation left the callback loop.** `StringGSub` now parses
  and validates its arguments in non-inlined `ParseGSubArguments`, returning a
  compact `GSubArguments` value; the callback loop reads its fields without
  duplicating them in its frame.
- **Library callback API simplified.** `Script.CallLibraryCallback` has
  dedicated two-value and three-value overloads instead of a nullable optional
  third value, and its ownership validation lives in non-inlined helpers.
  `Processor.CallLibraryFunction` has typed 2/3/4-value overloads backed by
  `CallArguments2`/`3`/`4` instead of always constructing `CallArguments4` with
  a runtime count. This removes argument-count branches and unnecessary wrapper
  locals from the callback re-entry stack; internal callers were updated
  atomically.
- **Duplicate string conversion probe removed.** Lua 5.2+ `string.format('%s')`
  no longer repeats the string-metatable `__tostring` probe before
  `AsStringUsingMetaLibrary`, which performs the same check. This removes work
  from every string conversion while preserving the Lua 5.1 branch and Error
  text.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/LibraryCallbackFramePathsMatchAcrossDispatchModes.lua`
  and C# test `LibraryCallbackFramePathsMatchAcrossDispatchModes` covering
  callback and default numeric sorts, the Lua 5.3+ snapshot sort path, legacy
  Lua 5.1/5.2 sort, shared callable `__lt` table sorting on all versions, gsub
  function/table/anchored/bounded replacements, `__tostring` formatting, and
  string-metatable `__tostring` formatting across plain,
  sandbox-instrumented, and stepping-debugger dispatch modes. Added NovaSharp-only
  Lua 5.3+ fixture
  `CompilerDispatchFoldingTUnitTests/ClrNewIndexLibraryCallbackMatchesAcrossDispatchModes.lua`
  and C# test driving a `ClrFunction` `__newindex` hook through
  `table.move`/`TableIndexAccess` in all three dispatch modes.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (1 MiB thread
ceiling and Unity Mono/IL2CPP measurements remain tracked by `#294`/`#445`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 2,688 | 2,464 | **−224 (−8.3%)** |
| `string.format('%s', self)` via `__tostring` | 2,928 | 2,928 | unchanged |
| `table.sort` comparator callback | 4,656 | 3,248 | **−1,408 (−30.2%)** |

The shared synchronous ceiling remains 32 (`MaxRequireDepth` 31) pending Unity
Mono/IL2CPP measurements; the existing 1 MiB bounded-thread re-entry tests pass
unchanged.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-325-final2 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-325-final2 --output artifacts/instruction-deltas-s325-final2.md
--enforce`; base `00fe7bc0`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,843,472 | 6,843,605 | +0.002% | -0.035% | -0.023% | 0.0000% | 0.0120% | 0.150% | equal | **PASS** |
| `OneResultCall` | 10,185,146 | 10,185,279 | +0.001% | +0.003% | -0.000% | 0.0000% | 0.0011% | 0.039% | equal | **PASS** |
| `CoroutineResume` | 8,960,615 | 8,960,748 | +0.001% | +0.024% | +0.256% | 0.0000% | 0.0012% | 0.046% | equal | **PASS** |
| `TableGetSet` | 20,953,403 | 20,953,536 | +0.001% | +0.009% | +0.022% | 0.0000% | 0.0000% | 0.016% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed.

## Validation

- Reference Lua direct runs of the new fixture with local `lua5.1`–`lua5.5`
  all print and return the expected summary (the string-metatable
  `__tostring` field differs for 5.1 as reference Lua does).
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,382 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (173), `CallbackReentry` (48),
  `TableSort` (22), `TableModule` (240), `StringFormat` (108), `StringModule`
  (1,073), `StringLib` (169), `Lua54String` (27), `LuaStringOrdering` (10),
  `LuaUtf8MultiVersion` (17), `ErrorHandling` (294), `CoroutineModule` (451),
  `ProcessorCoroutineClose` (137) — all passed.
- Full Lua fixture comparisons (2,628 total):
  - Lua 5.1 — 1,153 match / 0 mismatch / 170 both-error; ratchet passed.
  - Lua 5.2 — 952 match / 0 mismatch / 131 both-error; ratchet passed.
  - Lua 5.3 — 1,143 match / 0 mismatch / 245 both-error; ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,273 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed with 0 new/changed/missing entries.
  - Lua 5.5 — 1,326 match / 0 mismatch / 267 both-error; ratchet passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,076 snippets
  (438 NovaSharp-only, 1,638 comparable), no generated fixture diff;
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; unchanged four-DLL
  runtime payload (Unsafe, Infrastructure, Interpreter, ZString) and debugger
  assemblies.
- Lint: `check-vm-hotpath-allocations.py`, `check-suppressions.py`,
  `check-plan-hygiene.py`, `check-platform-testhooks.py`,
  `check-test-finally.py`, `check-temp-path-usage.py`,
  `check-tunit-version-coverage.py` (pre-existing 52-test warning),
  `check-tooling-consistency.py`, and `git diff --check` — clean.
- `dotnet tool run csharpier check` on changed C# files — clean after format.
- `python3 scripts/benchmarks/count-instructions.py --self-test`,
  `ab-arms.py --self-test`, and `instruction-deltas.py --self-test` — passed.

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for further synchronous re-entry stack reductions and Unity Mono/IL2CPP
  re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
