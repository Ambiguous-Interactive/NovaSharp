# Session 308 — hot index and add helper prologues

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the remaining hot-helper prologue work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues: 123 across three cursor pages (50 + 50 + 23; final cursor page
  reported `hasNextPage: false`). No open or draft pull requests.
- `main` at `f5792628` had green Tests, Benchmarks, CSharpier, and all 48
  completed main-branch check runs success or skipped, including the 15
  cross-platform Lua comparisons.
- The active performance queue in `PLAN.md` names the remaining `#438`
  comparison/bitwise slow-path and flat-fetch/opcode-switch probes and the
  Unity Mono/IL2CPP re-entry stack measurements in `#445`. This slice trims the
  hot named-index and arithmetic helper prologues that those scenarios exercise
  without expanding into those follow-ups.

## Change

- **Named literal index reads avoid local copies.** `InstructionStore.GetValueReferenceAt`
  exposes a read-only reference to a literal operand. `ExecIndexBasicNamed` and
  `ExecIndexNamed` read the table base and literal key by reference, replace the
  stack top in place on a hit (including the previously pop/push `IndexN` path),
  retry a stale-hash miss through `Table.GetValue`, and only enter the
  non-inlined fallback helpers for non-table or non-string literal cases.
- **Integer index helpers use stack references.** `ExecIndexBasic` and
  `ExecIndexSetBasic` peek the base and index slots through
  `FastStack<LuaValue>.PeekReference` instead of copying two 24-byte values into
  locals on every table read/write.
- **Small arithmetic fast path inlines.** Marking the pure integer `ExecAdd`
  fast path `AggressiveInlining` removes its per-operation call/frame overhead;
  its number/metamethod fallbacks stay in non-inlined slow helpers.
- **CI documentation diff base fetch stays unshallowed.** The Tests workflow's
  "Determine documentation diff base" step shallow-fetched `main`, so a PR
  branch based on an earlier `main` tip lost the merge base whenever `main`
  advanced (encountered when dependency PR #472 merged during PR CI). Fetching
  the full base ref keeps `git merge-base` resolvable.
- Rejected experiments measured with callgrind on the affected scenarios:
  - `sealed Table` changed hot `as Table` codegen and regressed `TableGetSet`
    (`ExecIndexBasic` +0.8%, `ExecIndexSetBasic` +5.8%); reverted.
  - Casting `LuaValue.Table` to `(Table)_object` globally regressed
    `TableGetSet` (`ExecIndexBasic` +2.5%, `ExecIndexSetBasic` +3.8%); reverted.
  - Passing `in LuaValue` through `TrySetExistingIntegerValue` and
    `TableStorage.TrySetIntExisting` shifted work into the callee
    (`TrySetExistingIntegerValue` +8.6%, net worse); reverted.
  - An unchecked payload accessor using `System.Runtime.CompilerServices.Unsafe`
    saved another ~0.4–0.8% per scenario but added an interpreter assembly
    reference outside the Unity `netstandard`/Infrastructure/ZString budget,
    failing `RuntimeDependencySurfaceTUnitTests`; removed and not adopted.
- Added the all-version fixture
  `CompilerDispatchFoldingTUnitTests/IndexLiteralHelpersMatchAcrossDispatchModes.lua`
  and its C# test running plain, sandbox-instrumented, and stepping-debugger
  dispatch loops. It covers named and bracket-string literal reads, missing/nil
  fields, literal nil and numeric/boolean keys, `__index`/`__newindex` fallbacks,
  method fields and updates, non-table errors, and repeated hits. Added a
  five-version C# stale-hash test that corrupts compiled literal key hashes and
  proves the `Table.GetValue` retry, and extended the deferred-stack GC fixture
  with an `ExecAdd` metamethod probe. Corpus extraction remains 2,074 snippets
  (the fixture is hand-authored/standalone) and metadata validation passed.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms /tmp/opencode/ic-arms-s308 --output /tmp/opencode/instruction-deltas-s308.md --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `f5792628`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 8,464,953 | 8,267,828 | **−2.329%** | −2.317% | −0.114% | equal | **IMPROVEMENT** |
| `OneResultCall` | 13,535,608 | 13,347,182 | **−1.392%** | −1.394% | −0.556% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 13,810,577 | 13,511,490 | **−2.166%** | −2.286% | −0.208% | equal | **IMPROVEMENT** |
| `TableGetSet` | 26,303,506 | 25,826,317 | **−1.814%** | −1.819% | −0.198% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed with 0.0000% baseline
spread and at most 0.0226% leave-one-out baseline spread. `ExecAdd` inlining
traded +720,379 `RunPlainDispatchLoop` instructions for −917,504 `ExecAdd` in
`ExecIncr`, +126,966 for −229,376 in `OneResultCall`, and +1,439,739 for
−1,835,008 in `TableGetSet`. `ExecIndexBasicNamed` dropped 86,016 instructions
in `OneResultCall` and 86,037 in `CoroutineResume`; `ExecIndexNamed` dropped
217,141 in `CoroutineResume`; `ExecIndexBasic` dropped 32,768 and
`ExecIndexSetBasic` dropped 49,152 in `TableGetSet`.

## Validation

- `./scripts/test/quick.sh --full` — 16,214 passed, 0 failed, 0 skipped.
- `./scripts/test/quick.sh --full -c CompilerDispatchFolding` — 85 passed
  (including the new all-version index literal and stale-hash tests).
- `./scripts/test/quick.sh --no-build -c DeferredValueStackClear` — 23 passed
  (including the new `ExecAdd` callback GC probe across all Lua versions).
- `DOTNET_TieredPGO=1 taskset -c 0-3 ./scripts/test/quick.sh --no-build` —
  16,214 passed, 0 failed, 0 skipped (four-core tiered-PGO GC-retention gate).
- `DOTNET_TieredCompilation=0 ./scripts/test/quick.sh --no-build -c DeferredValueStackClear`
  — 23 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  runtime payload dependency set (no interpreter assembly reference added).
- Full Lua fixture comparison after the final fixture changes:
  - Lua 5.1 — 1,135 match / 0 mismatch / 170 both-error, enforce passed.
  - Lua 5.2 — 934 match / 0 mismatch / 131 both-error, enforce passed.
  - Lua 5.3 — 1,125 match / 0 mismatch / 245 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,254 match / 255 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
  - Lua 5.5 — 1,307 match / 0 mismatch / 267 both-error, enforce passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  passed (0 new, 0 changed).
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` and
  `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation/naming/spelling audits, plan hygiene, VM hot-path allocations,
  suppression justifications, test infrastructure lint, skill metadata,
  Liquid).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for comparison/bitwise slow-path tuning, `ExecForLoop`/`ExecArgs`/
  `InternalExecCall` frame probes, and the flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements.
