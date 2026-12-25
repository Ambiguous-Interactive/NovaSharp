# Session 322 — generic call frames, named-index misses, and callback trims

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
the remaining hot-helper frame work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), and the
same-host synchronous re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 126 across cursor pages 50 + 50 + 26 + 0 (page 4 empty),
  so pagination is exhausted. No open or draft pull requests. `main` CI at
  `4ebcda4d` was green for CSharpier, Benchmarks, Tests, and Pages; Instruction
  Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-`goto` close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice completes the remaining opcode-switch and generic call-frame work
  tracked by `#438` and advances the same-host stack work in `#445`.

## Change

- **Generic call dispatch split by target type.** `InternalExecCall` is now a
  152-byte router that dispatches to non-inlined `InternalExecCallLua` (216 B),
  `InternalExecCallClr` (264 B), or `InternalExecCallNonFunction` (376 B)
  instead of carrying the combined 1,448-byte frame. Tail calls to Lua functions
  route directly to `InternalExecCallLua`, and `__call` resolution routes known
  Lua/CLR metamethod targets directly to their helpers while preserving
  callable-table chains and error wording.
- **Generic CLR completion split.** Continuation/tail-request completion moves
  to non-inlined `CompleteClrCallWithContinuation` and `CompleteClrCallSlow`,
  while ordinary non-discarded results complete inline without a
  tail-request check frame. Result adjustment, discard semantics, pending
  resume abort, yield validation, and sandbox depth checks remain in the same
  order.
- **Named-index miss paths left the hot handlers.** `ExecIndexBasicNamed` and
  `ExecIndexNamed` route hashed misses through non-inlined
  `ExecIndexBasicNamedMiss` and `ExecIndexNamedMiss`, shrinking each handler
  frame from 152 to 72 bytes while preserving stale-hash fallback, nil handling,
  and `__index` slow-path order.
- **Host callback span fast path.** `LuaEngine.InvokeCallback` handles span
  arguments inline and moves the pooled non-span copy into
  `InvokeCallbackNonSpan`, shrinking its frame from 280 to 104 bytes.
  `CallbackFunction.InvokeArgumentViewStack` moves method-call normalization to
  non-inlined `NormalizeStackMethodCall`.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/CallDispatchAndNamedIndexMissesMatchAcrossDispatchModes.lua`
  and C# test `CallDispatchAndNamedIndexMissesMatchAcrossDispatchModes` covering
  named literal misses, nil fields, `__index`/`__newindex` fallbacks, CLR
  `__index`/`__call`/`__add`/`__tostring` metamethods, Lua `__call`/`__add`,
  tail calls, callable tables under `pcall`/`xpcall`, and continuation
  composition across plain, sandbox-instrumented, and stepping-debugger
  dispatch modes. Added facade test
  `CreateCallbackReceivesExpandedTupleArguments` for the non-span host callback
  path.

## Opcode-switch probe

The standalone switch codegen probe shows the int-backed `OpCode` switch is
already compiled to one unsigned bounds check plus a jump table; a byte-backed
enum adds a `movzx` before the same range check, and the 48-byte instruction
layout does not shrink because the field is aligned with the three adjacent
`int` operands. Renumbering the sparse opcode slots would also change persisted
chunk bytes. The probe is rejected with no code change.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-322 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-322-final --output artifacts/instruction-deltas-s322.md
--enforce`; base `4ebcda4d`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,844,513 | 6,844,685 | +0.003% | +0.016% | +0.018% | 0.0000% | 0.0002% | 0.066% | equal | **PASS** |
| `OneResultCall` | 10,198,924 | 10,186,636 | −0.120% | −0.120% | −0.040% | 0.0000% | 0.0021% | 0.005% | equal | **PASS** |
| `CoroutineResume` | 8,989,062 | 8,960,383 | −0.319% | −0.325% | −0.108% | 0.0000% | 0.0034% | 0.045% | equal | **PASS** |
| `TableGetSet` | 20,951,901 | 20,951,901 | +0.000% | −0.009% | −0.461% | 0.0000% | 0.0014% | 0.016% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. The named-index miss
helper saves 12,288 instructions in `ExecIndexBasicNamed` in `OneResultCall`
and 12,291 in each of `ExecIndexBasicNamed` and `ExecIndexNamed` in
`CoroutineResume`; method-call normalization extraction removes another 4,097
instructions from `CallbackFunction.InvokeArgumentViewStack`. `ExecIncr` and
`TableGetSet` stay within noise (`+0.003%` / `+0.000%` quiet) with lower
total/native counts on `TableGetSet` from the smaller helper bodies.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (1 MiB ceiling
remains 32; Unity Mono/IL2CPP measurements remain blocked by `#294`):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 2,720 | 2,688 | **−32 (−1.2%)** |
| `string.format('%s', self)` via `__tostring` | 2,960 | 2,928 | **−32 (−1.1%)** |
| `table.sort` comparator callback | 4,688 | 4,656 | **−32 (−0.7%)** |

Disassembly frame sizes confirm the generic call reduction:
`InternalExecCall` 1,448 → router + helper 368/416/528 B, tail calls direct
336 B, callable-table Lua `__call` 744 B, `ExecIndexBasicNamed`/`ExecIndexNamed`
152 → 72 B, and `LuaEngine.InvokeCallback` 280 → 104 B.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,350 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` — 165 passed;
  `NovaSharpFacadeSmoke` — 195 passed; `ColonOperatorBehaviour` — 25 passed;
  `CallbackArgumentsSpan` — 69 passed; `ErrorHandlingModule` — 274 passed;
  `TailCall` — 132 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,075
  snippets (438 NovaSharp-only, 1,637 comparable); `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged (Unsafe, Infrastructure, Interpreter, ZString), with the
  debugger assemblies in their existing folder.
- `python3 scripts/benchmarks/count-instructions.py --self-test`,
  `ab-arms.py --self-test`, and `instruction-deltas.py --self-test` — passed.
- Lint: `check-vm-hotpath-allocations.py`, `check-suppressions.py`,
  `check-plan-hygiene.py`, `check-platform-testhooks.py`,
  `check-test-finally.py`, `check-temp-path-usage.py`,
  `check-tunit-version-coverage.py`, `check-tooling-consistency.py`, and
  `git diff --check` — clean (the version-coverage report retains its existing
  52-test warning).
- `dotnet tool run csharpier check .` — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed.

Full Lua fixture comparisons after adding the fixture:

- Lua 5.1 — 1,151 match / 0 mismatch / 170 both-error.
- Lua 5.2 — 950 match / 0 mismatch / 131 both-error.
- Lua 5.3 — 1,141 match / 0 mismatch / 245 both-error.
- Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,271 match / 2 known
  devcontainer reference artifacts / 255 both-error
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
- Lua 5.5 — 1,324 match / 0 mismatch / 267 both-error.
- All five reports show no both-error ratchet changes (0 new, 0 changed, 0
  missing; 2 stale baseline removals).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) is
  complete and closed by this slice.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for further synchronous re-entry stack reductions and Unity Mono/IL2CPP
  re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
