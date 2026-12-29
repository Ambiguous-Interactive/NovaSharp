# Session 349 — inline arithmetic fast paths, named-cache key simplification, and deterministic allocation ratchet

Continues the math/table/CLR-boundary NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) and
hardens the self-ratchet against hosted GitHub runner VM variance.

## Change

- **Inline arithmetic fast paths.** `ExecMul`, `AddLiteral`, and `SubLiteral`
  use compact `AggressiveInlining` number fast paths while their
  coercion/metamethod slow paths remain `NoInlining`. Each fast path checks
  `DataType.Number` once and folds the integer/float and float-only decisions
  into one branch, removing duplicated checks and the out-of-line call
  prologue/epilogue on the highest-volume numeric operations. `ExecAdd`,
  `ExecSub`, `ExecDiv`, `MulLiteral`, and `DivLiteral` keep the same combined
  check out of line; the full deterministic gate showed inlining six handlers
  pushed native JIT-compile delta to +1.0–1.8%, so only `ExecMul` and
  `AddLiteral` remain inline while `SubLiteral` moves back out of line (keeping
  dispatch-loop code growth at 482 bytes and native deltas below 0.7%).
- **Leaner named-field cache hits.** `NamedIndexCache` no longer stores or
  compares the per-instruction literal index; instruction indices are unique in
  a script's append-only instruction store, so the literal tag only mixes the
  set hash while the entry shrinks to 24 bytes. Cached node reads and writes use
  validated `TableStorage` helpers that rely on the already-checked
  `StructureVersion` for node bounds/liveness and only re-check the stored value
  and nil bookkeeping. `Table.TrySetExistingStringNode` is inlined into its VM
  write callers. The direct-copy read variant rejected in session 347 was not
  reintroduced.
- **CLR boundary math/callback trims.** `LuaNumber.TryConvertToInteger` inlines
  into facade `FromNumber`/callback conversion, and `LuaEngine` callback result
  validation short-circuits scalar results (nil/boolean/number/string) before
  the script-owner scan while still checking engine disposal.
- **Deterministic allocation ratchet.** `PerfScenarios` records
  `allocatedBytes` from `GC.GetAllocatedBytesForCurrentThread()` around each
  timed loop. `instruction-deltas.py` hashes results with timing and allocation
  keys stripped, reports the allocation delta, and gates candidate growth above
  `max(64 B, 0.1%)`; missing baseline allocation fields (older accepted
  baselines) report `n/a` and activate once the durable baseline advances.
  Hosted-runner benchmark artifacts from three consecutive main runs showed
  NovaSharp/NLua wall-clock ratios moving up to 37% relative on identical code,
  so the deterministic instruction+allocation pair is the durable self-ratchet
  ([#526](https://github.com/Ambiguous-Interactive/NovaSharp/issues/526)).
- **Tests and fixture.** Added `ProcessorArithmeticFastPathTUnitTests` with a
  cross-version fixture covering variable/literal integer, float, and mixed
  arithmetic, integer overflow wrapping, infinity/NaN, and metamethod slow paths
  across plain, sandboxed, and debugger dispatch modes. Extended
  `NamedIndexCacheTUnitTests` for table-clear structure-version invalidation and
  updated its key/hash helper for the simplified cache contract.

## Measurements

Full deterministic saved-binary callgrind gate against `b1b1579c` (12 scenarios,
same runner, equal output digests, A=4 runs, B=1 run):

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,150,179 | 6,150,303 | +0.002% | +0.015% | +0.029% | **PASS** |
| `OneResultCall` | 8,740,298 | 8,650,538 | **−1.027%** | −1.008% | +0.366% | **IMPROVEMENT** |
| `CoroutineResume` | 7,966,499 | 7,913,362 | **−0.667%** | −0.637% | +0.466% | **IMPROVEMENT** |
| `TableGetSet` | 17,115,322 | 16,853,379 | **−1.530%** | −1.537% | +0.344% | **IMPROVEMENT** |
| `TableIntFillIter` | 12,124,275 | 12,122,651 | −0.013% | −0.020% | +0.745% | **PASS** |
| `EightQueens` | 7,103,488 | 7,092,774 | −0.151% | −0.105% | +0.854% | **PASS** |
| `TowerOfHanoi` | 50,938,215 | 50,464,104 | **−0.931%** | −0.921% | +0.831% | **IMPROVEMENT** |
| `NBody` | 12,091,494 | 11,397,765 | **−5.737%** | −5.724% | +0.219% | **IMPROVEMENT** |
| `SpectralNorm` | 96,825,419 | 94,049,004 | **−2.867%** | −2.860% | +0.571% | **IMPROVEMENT** |
| `FibonacciRecursive` | 53,472,603 | 53,472,569 | −0.000% | +0.006% | +0.804% | **PASS** |
| `TableChurn` | 26,065,811 | 25,957,309 | −0.416% | −0.411% | +0.591% | **PASS** |
| `ClrInterop` | 12,774,195 | 12,544,850 | **−1.795%** | −1.785% | +0.505% | **IMPROVEMENT** |

The deterministic allocation column reports `n/a` for this first run because the
accepted baseline runner predates `allocatedBytes`; accepted-baseline
advancement activates the per-scenario allocation gate on the next scheduled
run. Candidate evidence captured in `mir-ic-final4`: `ExecIncr` 216 B,
`OneResultCall` 13,376 B, `CoroutineResume` 0 B, `TableGetSet` 624 B,
`TableIntFillIter` 112,168 B, `EightQueens` 34,752 B, `TowerOfHanoi` 30,656 B,
`NBody` 51,752 B, `SpectralNorm` 42,600 B, `FibonacciRecursive` 32,456 B,
`TableChurn` 75,808 B, `ClrInterop` 13,120 B. Repeated local runs produced
identical allocation bytes.


## Validation

- New fixture matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  byte-for-byte.
- Focused: `ProcessorArithmeticFastPath` (5 passed), `NamedIndexCache`
  (7 passed), `ProcessorIndexDirectCopy` passed across all Lua versions and
  plain/sandboxed/debugger dispatch modes.
- `bash ./scripts/test/quick.sh --full` — 16,558 passed, 0 failed, 0 skipped.
- `bash ./scripts/build/quick.sh --all` — full solution Release build passed.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- `python3 scripts/benchmarks/instruction-deltas.py --arms /tmp/opencode/mir-arms
  --work-dir /tmp/opencode/mir-ic-final4 --output
  /tmp/opencode/mir-instruction-deltas4.md --runs 4 --candidate-runs 1
  --enforce` — all 12 scenarios passed.
- `bash scripts/packaging/build-unity-package.sh` — passed (four-DLL payload
  unchanged).
- `not run`: full Lua comparison corpus was delegated to PR CI; new fixture was
  verified directly against all five reference interpreters.

## Residual

- Hosted table/math/call-heavy rows still trail NLua and show large runner-VM
  wall-clock jitter; deterministic instruction and allocation counts are the
  regression gates, and [#526](https://github.com/Ambiguous-Interactive/NovaSharp/issues/526)
  tracks a paired same-runner timing lane if a tighter timing ratchet is needed
  later.
- Unity Mono/IL2CPP/WebGL execution evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- More CLR-to-Lua interop comparison scenarios remain tracked in
  [#433](https://github.com/Ambiguous-Interactive/NovaSharp/issues/433).
