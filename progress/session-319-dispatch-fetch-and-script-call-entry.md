# Session 319 — single-check dispatch fetch and lean script-call entry

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
the dispatch fetch/bounds work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), and the
synchronous re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 126 across two cursor pages (100 + 26; the second page
  reported `hasNextPage=false`, so pagination is exhausted). No open or draft
  pull requests. `main` CI at `56b1408a` was green for CSharpier, Benchmarks,
  Tests, and Pages; Instruction Count is schedule/manual-only and did not run
  for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-`goto` close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice takes the active A5 hot-dispatch and Unity-safe re-entry stack lane.

## Change

- **One dispatch bounds check.** `FetchExecutable` now returns the fast-path
  instruction reference through `MemoryMarshal.GetReference(flatSpan.Slice(index))`
  after its existing unsigned bounds check. The previous `flatSpan[index]`
  emitted a second compare/branch on every dispatch; JIT disassembly confirmed
  the fast path now has one `cmp`/`jb` pair while `FetchExecutableSlow` keeps the
  dynamic-append refresh, paged fallback, and malformed-index behavior unchanged
  in both plain and instrumented dispatch loops.
- **Lean script-call entry frames.** `Script.CallValuesValidated(LuaValue,
  ReadOnlySpan<LuaValue>)` now routes the common `DataType.Function` case
  directly to `_mainProcessor.Call` and moves metamethod/CLR resolution to a
  non-inlined helper with identical loop, error, and boundary semantics.
  `Script.CallLibraryValues(LuaValue, LuaValue)` similarly skips the
  `CallableResolvesToLuaFunction` scan for plain Lua functions and moves non-Lua
  resolution to a non-inlined helper that retains `EnterLibraryCallBoundary`
  semantics. Removes large inlined metamethod-resolution state from the
  per-level stack frame on library callback re-entry.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/InstructionFetchAndLibraryCallbackReentryMatchAcrossDispatchModes.lua`
  and C# test `InstructionFetchAndLibraryCallbackReentryMatchAcrossDispatchModes`:
  runtime `load` appends and recompactions after an executed flat prefix,
  `string.gsub` Lua replacement re-entry, `string.format('%s')` `__tostring`
  library re-entry (with Lua 5.1 `tostring` parity), a callable table via the
  host span call path, across plain, sandbox-instrumented, and stepping-debugger
  dispatch modes. Reference `lua5.1`–`lua5.5` all print and return
  `1224|1320|1224|1a 2b 3c|v=17|12`.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-319 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-profiles-s319-final --output artifacts/instruction-deltas-s319.md
--enforce`; base `56b1408a`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,289,476 | 7,091,060 | −2.722% | −2.719% | +0.033% | 0.0000% | 0.0025% | 0.036% | equal | **IMPROVEMENT** |
| `OneResultCall` | 10,402,481 | 10,287,761 | −1.103% | −1.099% | −0.201% | 0.0000% | 0.0010% | 0.035% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 9,107,890 | 9,034,130 | −0.810% | −0.817% | −0.194% | 0.0000% | 0.0012% | 0.038% | equal | **IMPROVEMENT** |
| `TableGetSet` | 22,207,860 | 21,610,852 | −2.688% | −2.692% | −0.420% | 0.0000% | 0.0004% | 0.015% | equal | **IMPROVEMENT** |

All quiet, total, native, and output-digest gates passed. Every scenario's
entire quiet delta is `RunPlainDispatchLoop`: −198,416 in `ExecIncr`, −114,720
in `OneResultCall`, −73,760 in `CoroutineResume`, and −597,008 in `TableGetSet`
(two removed instructions per dispatch across the measured instruction streams).

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (1 MiB ceiling
remains 32; Unity Mono/IL2CPP measurements remain blocked on `#294`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 3,104 | 2,816 | **−288 (−9.3%)** |
| `string.format('%s', self)` via `__tostring` | 3,104 | 3,056 | **−48 (−1.5%)** |
| `table.sort` comparator callback | 4,784 | 4,784 | unchanged |

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,330 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` — 150 passed;
  `ScriptCall` — 595 passed.
- New fixture executed directly with reference `lua5.1`–`lua5.5` — all printed
  and returned `1224|1320|1224|1a 2b 3c|v=17|12`.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,075
  snippets (438 NovaSharp-only, 1,637 comparable); `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged (Unsafe, Infrastructure, Interpreter, ZString), with the
  debugger assemblies in their existing folder.
- Full Lua fixture comparisons after adding the fixture:
  - Lua 5.1 — 1,148 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 947 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,138 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,268 match / 2 known
    devcontainer reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,321 match / 0 mismatch / 267 both-error.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  0 new, 0 changed, 0 missing (10 removed stale baseline entries allowed).
- `dotnet tool run csharpier check .` — 752 files checked, clean.
- Lint: `check-plan-hygiene.py`, `test_plan_hygiene.py` (24 tests),
  `check-vm-hotpath-allocations.py`, `check-suppressions.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, `check-tunit-version-coverage.py`,
  `check-tooling-consistency.py`, skill indexer `--check`, Markdown links,
  and `git diff --check` — clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier format,
  Markdown formatting/links, documentation/naming/spelling audit logs,
  branding, namespace, tooling, PLAN hygiene, VM hot-path allocation lint,
  suppression, test lint, LLM skill index, and Liquid checks).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for the opcode-switch probe and remaining generic `InternalExecCall`
  frame probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements and a shared ceiling
  decision; x86-64 callback stack cost dropped by 48–288 B/level in this slice.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
