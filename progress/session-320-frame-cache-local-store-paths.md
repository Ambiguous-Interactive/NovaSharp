# Session 320 — cached current frame across local, loop, and call-entry handlers

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining hot-helper frame work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 126 across three cursor pages (50 + 50 + 26; the final
  page returned fewer than 50 items, so pagination is exhausted). No open or
  draft pull requests. `main` CI at `00dfc772` was green for CSharpier,
  Benchmarks, Tests, and Pages; Instruction Count is schedule/manual-only and
  did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences
  (`#415` weak tables, `#322` backward-`goto` close ordering, `#365`–`#381`
  io/string edge cases) and the blocked Unity Mono/IL2CPP execution evidence
  in `#294`. This slice takes the active A5 hot-dispatch/frame-cache lane.

## Change

- `RunPlainDispatchLoop` caches the current execution frame locally instead of
  calling `_executionStack.Peek()` on every `Local`, `StoreLcl`, `StoreUpv`,
  `ForLoop`, `Args`, and `Ret` handler. The cache refreshes at `Meta`/`BeginFn`
  entries and clears on returns, with lazy refresh for resumed coroutine or
  mid-frame loop entries. The instrumented/debugger loop keeps its per-case
  `_executionStack.Peek()`.
- `ExecStoreLcl`, `ExecStoreUpv`, `ExecForLoop`, `ExecArgs`,
  `ExecBeginFnAndFusedArgs`, `ExecBeginFn`, `TryFastReturn`, and `ExecRet`
  receive the validated frame instead of re-reading the top of the execution
  stack; `ExecBeginFn` is static because it no longer touches instance state.
- Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/FrameCacheLocalAndCallTransitionMatchesAcrossDispatchModes.lua`
  and C# test `FrameCacheLocalAndCallTransitionMatchesAcrossDispatchModes`
  covering local reads/writes across calls, real tail calls, upvalue stores,
  `__call`, generic-for iterators, metamethod pushes, coroutine yield/resume,
  error unwinding, Lua 5.4+ `__close` handlers, and host callback re-entry
  across plain, sandbox-instrumented, and debugger dispatch modes. Reference Lua
  5.1–5.5 prints and returns
  `11|18|3|10|5|3|11|60|2|6|12|20|20|10|true|22`, with `|4` appended on
  5.4/5.5; the host probe appends `|123`.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-320 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-320-final2 --output artifacts/instruction-deltas-s320.md
--enforce`; base `00dfc772`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,091,060 | 6,877,556 | −3.011% | −3.013% | +0.334% | 0.0000% | 0.0015% | 0.046% | equal | **IMPROVEMENT** |
| `OneResultCall` | 10,287,544 | 10,283,449 | −0.040% | −0.030% | +0.138% | 0.0000% | 0.0002% | 0.031% | equal | **PASS** |
| `CoroutineResume` | 9,035,617 | 9,031,527 | −0.045% | −0.059% | −0.124% | 0.0000% | 0.0004% | 0.030% | equal | **PASS** |
| `TableGetSet` | 21,610,852 | 21,052,516 | −2.584% | −2.583% | +0.102% | 0.0000% | 0.0005% | 0.027% | equal | **IMPROVEMENT** |

All quiet, total, native, and output-digest gates passed. The two loop-heavy
scenarios improve by more than 2.5% because local, upvalue-store, loop, and
argument handlers stop re-reading the execution stack; the host-call and
coroutine scenarios are neutral-to-improved after `GetExecutionSpan` trims the
per-loop span setup.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,335 passed, 0 failed, 0 skipped.
- Focused suite: `FrameCacheLocalAndCallTransitionMatchesAcrossDispatchModes` — 5 passed.
- New fixture executed directly with reference `lua5.1`–`lua5.5` — all printed and
  returned the expected scalar summary (with the 5.4/5.5 close-handler section).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,075
  snippets (438 NovaSharp-only, 1,637 comparable); `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged (Unsafe, Infrastructure, Interpreter, ZString), with the
  debugger assemblies in their existing folder.
- `dotnet tool run csharpier format` on touched C# files — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed (formatting, Markdown links,
  documentation/naming/spelling audits, branding, namespace alignment, VM
  hot-path allocation lint, suppression, test lint, skill index, and Liquid
  checks).
- Full Lua fixture comparisons after adding the fixture:
  - Lua 5.1 — 1,149 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 948 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,139 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,269 match / 2 known
    devcontainer reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,322 match / 0 mismatch / 267 both-error.
- All five comparison reports show no both-error ratchet changes (0 new, 0
  changed, 0 missing; 2 stale baseline removals remained).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for the opcode-switch probe and remaining generic `InternalExecCall`
  frame probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements and a shared ceiling
  decision.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
