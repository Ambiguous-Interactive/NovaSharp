# Session 306 — deterministic instruction-gate noise and PGO-safe hot-handler locals

Addresses the failing scheduled `Instruction Count` main CI lane and closes the
Phase A5 follow-up in
[#468](https://github.com/Ambiguous-Interactive/NovaSharp/issues/468). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues: 125 across three cursor pages (50 + 50 + 25; final cursor page
  reported `hasNextPage: false`). No open or draft pull requests.
- Highest gameplay-impact open issues remain the semantic divergences
  (`#415` weak tables, `#461` `package.preload` searchers, `#371` Lua 5.5
  length, `#322` backward-goto close ordering, `#457`/`#456` file I/O) and the
  Unity Mono/IL2CPP evidence in `#294`; they remain queued behind the active A5
  performance lane in `PLAN.md`.
- `main` at `51c9dde0` had green Tests, Benchmarks, and CSharpier runs, but the
  scheduled `Instruction Count` workflow failed on both 2026-12-19 and
  2026-12-20. The 2026-12-20 run failed `OneResultCall` (`NOISY`, excluded
  methods held 5.756% of instructions) and `CoroutineResume` (`NOISY`, 5.332%)
  even though every output digest matched and every quiet/total/native delta
  was an improvement.

## Root cause: material-share gate charged full method weight

`TableStorage.HashString` intentionally uses a process-random hash seed, so
`TableStorage.FindStringHashed` self counts vary with bucket-chain collisions
(about 0.35% of `CoroutineResume`). The runtime's
`InitThreadManagerPerfMapData<JIT_CopiedWriteBarriers>` stub also jitters by
tens of instructions. `noisy_methods` therefore correctly excluded both, but
`instruction-deltas.py` scored excluded weight rather than actual noise: the
InitThreadManager stub alone contributed ~2–4% weight while varying by
<0.001%, pushing the excluded share over 5% on a stable baseline. The gate
could fail any day from unrelated weight, not from a measurement-noise
regression.

The gate now sums each noisy method's observed baseline range
(`max - min` across the four baseline runs), not its entire weight, and compares
that uncertainty share to a 1% material-noise limit. Baselines whose observed
total spread exceeds the 0.5% regression-scale limit fail as `NOISY` instead of
widening the all-method allowance; the all-method gate compares the candidate
total with the observed baseline total maximum plus the 0.5% regression
threshold; an unresolved median delta above the threshold that stays inside the
baseline maximum band fails as `NOISY`, not `PASS`. The report column is
`Excluded noise`. The all-method total-delta gate still includes every excluded
method, so a real change in a noisy method is still rejected (positive controls
retained in the self-test). A new self-test fixture with two large stable methods
having tiny jitter now passes; a noisy baseline with material range still fails,
as does the 100M/104M alternating-method example whose total spread would mask a
106M candidate.

## Change: PGO-safe hot-handler stack paths (#468)

The four-core tiered-PGO failure class from #467 was audited through the
remaining hot dispatch handlers and local-store paths:

- **Inline dispatch opcodes** (`Scalar`, `Jf`, `JNil`, `ToBool`) now read the
  top slot by reference and replace/crop it in place; tuple/void scalarization
  lives in `NoInlining` slow helpers.
- **Unary/ordering/concat/bitwise helpers** (`ExecNot`, `ExecCNot`,
  `ExecShortCircuitingOperator`, `ExecLess`, `ExecLessEq`, `ExecLen`,
  `ExecConcat`, `ExecBitNot`, `ExecBitwiseBinary`) use stack references for
  built-in fast paths and delegate tuple/metamethod/parsing work to
  `NoInlining` slow methods; those slow paths re-check scalarized strings for
  `#` and retry the integer operation for bitwise operators before metamethod
  dispatch. `TryCompareBuiltInLessThan`,
  `TryCompareBuiltInLessThanOrEqual`, `UsesIntegerArithmetic`, and
  `GetBitwiseNumber` take `in LuaValue` parameters. `LuaValue.CastToBool(in
  LuaValue)` avoids by-value truthiness copies in arm64-inlined handlers, and
  `ExecLoadUpvalue` keeps the captured-value struct temporary out of the
  dispatch loop frame.
- **Return path**: `TryFastReturn` keeps the result in the stack slot instead of
  materializing a caller local, using the new
  `FastStack<T>.CropAtCountKeepingTop(int)` (with a focused unit test).
- **Store and iterator helpers**: `ExecStoreLcl`/`ExecStoreUpv` read the source
  slot by reference; `ValueSlot.Assign`, `ValueSlot`/`UpvalueCell` constructors,
  and `UpvalueCell.SetValue` pass `LuaValue` by `in` reference so an inlined
  by-value parameter copy cannot retain a dead table. `ExecIterCall` reads its
  iterator tuple by reference.
- **Table constructors**: `ExecTblInitI`/`ExecTblInitN` read stack operands by
  reference, and `ExecNewTable` is `NoInlining` so the struct-return temporary
  for `LuaValue.NewTable` stays out of the dispatch loop frame. This was exposed
  by the extended GC fixture when a constructed table retained a tracked value
  after the function returned.
- **Fixture coverage**: extended
  `HostCallbackReleasesDeferredValueStackSlots.lua` to force GC through host
  callbacks after `not`, direct fast return, `#`, concatenation, ordering
  metamethods, short-circuiting, swap, local store, upvalue load/store, table
  index, table constructor, generic-for, and 5.3+ bitwise handlers; all 20
  checks assert the tracked table was collected across Lua 5.1–5.5. Added
  reference-backed multi-return scalarization cases (`#pairString()`,
  `~pair()`, `pair() & 3`, `3 & pair()`) to the all-version dispatch fixtures.
  The test passes with default tiering, `DOTNET_TieredCompilation=0`, and
  four-core `DOTNET_TieredPGO=1`.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms /tmp/opencode/ic-arms-s306 --work-dir /tmp/opencode/ic-profiles-s306-final --output artifacts/instruction-deltas-s306.md --runs 4 --candidate-runs 1 --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `51c9dde0`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 8,653,936 | 8,468,512 | **−2.143%** | −2.139% | −0.407% | 0.0000% | 0.0230% | 0.070% | equal | **IMPROVEMENT** |
| `OneResultCall` | 13,792,195 | 13,538,215 | **−1.841%** | −1.806% | −0.354% | 0.0000% | 0.0031% | 0.060% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 14,041,887 | 13,812,444 | **−1.634%** | −1.592% | −0.061% | 0.0000% | 0.0000% | 0.417% | equal | **IMPROVEMENT** |
| `TableGetSet` | 26,696,779 | 26,305,595 | **−1.465%** | −1.464% | −0.164% | 0.0000% | 0.0008% | 0.025% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed.

Null-arm stability run on the same saved binary
(`--null-arm --enforce`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 8,468,295 | 8,468,295 | +0.000% | −0.003% | −0.226% | 0.0000% | 0.0013% | 0.051% | equal | **PASS** |
| `OneResultCall` | 13,539,033 | 13,539,205 | +0.001% | −0.001% | −0.000% | 0.0000% | 0.0014% | 0.020% | equal | **PASS** |
| `CoroutineResume` | 13,812,444 | 13,812,444 | +0.000% | +0.006% | +0.402% | 0.0000% | 0.0000% | 0.421% | equal | **PASS** |
| `TableGetSet` | 26,305,595 | 26,305,595 | +0.000% | +0.006% | +0.072% | 0.0000% | 0.0000% | 0.024% | equal | **PASS** |

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,142 passed, 0 failed, 0 skipped.
- `DOTNET_TieredPGO=1 taskset -c 0-3 ./scripts/test/quick.sh --no-build` —
  16,142 passed, 0 failed, 0 skipped, re-run after final formatting.
- `DOTNET_TieredCompilation=0 ./scripts/test/quick.sh --no-build -c DeferredValueStackClear`
  — 23 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- Lua fixture comparison (`run-lua-fixtures-fast.sh` + `compare-lua-outputs.py
  --enforce`): reference matches passed enforce for Lua 5.1 (1,128 match / 0
  mismatch / 168 both-error), 5.2 (927 match / 130 both-error), 5.3 (1,118
  match / 244 both-error), and 5.5 (1,300 match / 266 both-error). For Lua 5.4,
  1,247 fixtures matched and 254 both-errored, reproducing only the two known
  devcontainer reference artifacts (local Lua 5.4.4 vs CI 5.4.7):
  `TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,065
  snippets with curated metadata preserved; `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the same
  4-DLL runtime payload dependency set.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown, naming,
  spelling, fixture catalog, plan hygiene, suppressions, test lint, skill index,
  Liquid).
- Scheduled `Instruction Count` replay against the actual failing artifact's
  per-run method counters (`51c9dde0` candidate against baseline `4e3dbec2`)
  now classifies all four scenarios as improvements with excluded noise
  0.03%/0.02%/0.36%/0.00% under the new gate.

## Residual

- None for this slice; the remaining open backlog stays in the issues and
  `PLAN.md`.
