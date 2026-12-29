# Deterministic performance noise floor

Wall-clock measurements on shared hosts vary enough to hide small optimizations,
while callgrind's simulated instruction counts repeat on the same saved binary.
This page records the measured spread, the null-arm difference, and the gate
threshold used by `scripts/benchmarks/instruction-deltas.py` and the
`Instruction Count` CI lane.

## Protocol

Measured on 2026-12-14 and refreshed on 2026-12-20 after the excluded-noise gate update in the Linux x64 devcontainer (16 logical CPUs, .NET SDK
10.0.404, runtime rolled forward to .NET 10, Valgrind 3.19.0) against the
`WallstopStudios.NovaSharp.PerfScenarios` Release build.

- Build the runner once and copy the same output directory into saved arms
  `A/` and `B/` for the null arm. Arms are never rebuilt while measuring.
- The runner pins the string-hash seed for its own process (`TableStorage`
  still generates a random seed per production process) so repeated baseline
  samples do not drift between hash-collision modes ([#475](https://github.com/Ambiguous-Interactive/NovaSharp/issues/475)).
- Run four baseline `A` profiles and one null-arm `B` profile per scenario,
  interleaved, with `--runs 4 --candidate-runs 1`.
- Every profile runs under callgrind with tiering off, PGO off, perf map and
  jitdump enabled, `DOTNET_JitEnableOptionalRelocs=0`, and fails on a bare
  `MinOpts` JIT-summary fallback. The runner uses a bounded GC heap hard limit
  (`0x20000000` by default) so older valgrind builds can reserve the runtime's
  address space.
- The decision metric is the quiet sum of JIT method self instructions, which
  drops methods whose count varies by more than 0.01% across the four baseline
  runs. Native runtime and JIT-compiler instructions are excluded from the quiet
  sum; the per-method counts still attribute each hot path to
  `RunPlainDispatchLoop`, the arithmetic and frame helpers, and the workload
  specific table, math, coroutine, or interop helpers they call. The
  `TableIntFillIter`, `EightQueens`, `TowerOfHanoi`, `NBody`, `SpectralNorm`,
  `FibonacciRecursive`, `TableChurn`, and `ClrInterop` scenarios extend the gate
  to the comparison suite table-fill/read, backtracking, recursive-call, math, table-churn,
  and host-boundary workloads; when the accepted baseline predates a scenario,
  the new scenarios run a marked null-arm stability check while the shared
  scenarios remain gated, and the accepted baseline advances after the passing
  run.
- Excluded noisy methods are not silently ignored: excluded methods whose
  combined baseline instruction range exceeds 1% of baseline instructions fail
  the run as `NOISY`. Baseline total spread above the 0.5% regression-scale limit
  fails as `NOISY` rather than widening the all-method allowance, and the
  all-method gate compares the candidate total with the baseline total maximum
  plus the 0.5% regression threshold; when the median delta crosses the
  threshold but baseline variation prevents a confident regression decision, the
  run fails as `NOISY` instead of passing.
  This catches a regression in an excluded method even when its quiet-sum delta
  is zero. Charging only the observed range keeps a large stable method with a
  tiny startup-count jitter or a seeded string-hash collision mode from failing
  the gate by virtue of its total weight alone.
- Native instructions (coreclr/JIT/libc and other non-JIT objects) are gated
  separately above the regression threshold plus the native noise allowance,
  which is `max(0.50%, native baseline spread)` (measured native baseline spread
  was at most 0.8002%); a native baseline whose spread exceeds 1% fails as
  `NOISY` instead of widening that allowance. Null-arm
  runs keep the stability gates and fail `NOISY` when the candidate differs
  beyond the allowed spread.
- Scenario result JSON is hashed with timing keys stripped; differing digests
  reject the comparison before the instruction gate is read. The same result
  carries `allocatedBytes`, a deterministic `GC.GetAllocatedBytesForCurrentThread()`
  delta around the timed loop: candidates above the baseline by more than
  `max(64 B, 0.1%)` fail as `REGRESSION`, while runs whose accepted baseline
  predates the field report `n/a` until the baseline advances. This allocation
  ratchet is independent of hosted-runner VM speed and load.

```bash
dotnet build src/tooling/WallstopStudios.NovaSharp.PerfScenarios/WallstopStudios.NovaSharp.PerfScenarios.csproj -c Release
mkdir -p artifacts/instruction-count/arms/A artifacts/instruction-count/arms/B
cp -R src/tooling/WallstopStudios.NovaSharp.PerfScenarios/bin/Release/net8.0/. artifacts/instruction-count/arms/A/
cp -R src/tooling/WallstopStudios.NovaSharp.PerfScenarios/bin/Release/net8.0/. artifacts/instruction-count/arms/B/
python3 scripts/benchmarks/instruction-deltas.py \
  --arms artifacts/instruction-count/arms \
  --runs 4 --candidate-runs 1 \
  --output artifacts/instruction-deltas.md --enforce
```

## Measured spread and null arm

The four-run quiet sum was identical across baseline runs for the original four
scenarios. The leave-one-out null-arm spread, which re-selects quiet methods
without the held-out run, was at most 0.0014% everywhere. The later
`TableIntFillIter`, `EightQueens`, `TowerOfHanoi`, `NBody`, `SpectralNorm`,
`FibonacciRecursive`, and `ClrInterop` scenarios use the same four-run gate; the
table below records the original capture.

| Scenario          | Baseline median | Null-arm candidate |   Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs |
| ----------------- | --------------: | -----------------: | ------: | ----------: | -----------: | --------------: | --------------: | -------------: | ------- |
| `ExecIncr`        |       8,468,295 |          8,468,295 | +0.000% |     −0.003% |      −0.226% |         0.0000% |         0.0013% |         0.051% | equal   |
| `OneResultCall`   |      13,539,033 |         13,539,205 | +0.001% |     −0.001% |      −0.000% |         0.0000% |         0.0014% |         0.020% | equal   |
| `CoroutineResume` |      13,812,444 |         13,812,444 | +0.000% |     +0.006% |      +0.402% |         0.0000% |         0.0000% |         0.421% | equal   |
| `TableGetSet`     |      26,305,595 |         26,305,595 | +0.000% |     +0.006% |      +0.072% |         0.0000% |         0.0000% |         0.024% | equal   |

The largest null-arm spread (`OneResultCall`, 0.0014%) is a
`System.Collections.Concurrent` startup cache value, not a hot-path effect. The
historical excluded noise range was dominated by `CoroutineResume`'s startup
`TableStorage.FindStringHashed` hash-seed mode and stayed below the 1%
material-noise refusal threshold; its all-method total delta was well inside
the 0.3815% baseline total spread, which is itself below the 0.5%
regression-scale spread limit. The pin added for #475 removes that hash-seed
mode from future runs. The largest baseline total spread in this historical
capture was 0.3815% (`CoroutineResume`) and the largest baseline native spread
was 0.8002% (`CoroutineResume`, below the 1% native spread limit).

The wall-clock `ab-arms.py` null arm over the same saved binary reported output
digests equal and a 2.3% pair-median difference on a four-iteration `ExecIncr`
run, which is why wall clock is not the gate for small changes. `ab-arms.py`
disables tiering/PGO, warms each scenario with `--warmup`, verifies `FullOpts`
JIT summaries, and scores the runner's scenario elapsed time rather than process
startup; use it only when a timed A/B is the question, and use instruction
counts for regression gating.

## MDE and gate

The scheduled CI lane builds the baseline arm from the durable
`instruction-count-baseline` branch commit and advances that branch to the
current `main` commit only after a passing scheduled run, so a later
documentation commit cannot hide an earlier regression. A missing branch runs a
marked bootstrap null arm and creates the branch only after that run passes;
query/fetch errors fail closed, and manual dispatch can build a specific
`baseline_ref` or run a marked null arm without advancing the accepted
baseline. A manual dispatch on `main` may pass `accept_baseline=true` together
with the reviewed `baseline_ref` comparison to advance the accepted baseline when
the durable branch has gone stale.

With a worst observed quiet spread of 0.0014%, the deterministic lane gates at:

- **Noise gate:** baseline or null-arm spread must stay at or below **0.10%**
  (`--max-noise 0.001`), well above the worst observed null-arm spread.
- **Regression gate:** candidate quiet-sum delta must stay at or below **0.50%**
  (`--max-regression 0.005`); the minimum detectable effect for adoption review
  is therefore 0.50% quiet-sum regression. A quiet-sum rise is treated as a
  regression only when the all-method total delta also exceeds that threshold,
  so moving instructions between excluded and quiet methods (for example JIT
  inlining) does not trigger a false regression. The all-method gate compares the
  candidate total against the observed baseline total maximum plus the 0.50%
  regression threshold, so baseline variation does not create false regressions
  while a real increase above the observed high mode is still caught; an
  unresolved median delta that exceeds the threshold but stays inside the
  baseline maximum band fails as `NOISY` rather than passing. Baselines
  whose total instruction spread exceeds the 0.50% regression-scale limit fail
  as `NOISY` instead of widening that allowance, so noisy baselines cannot mask a
  material regression in an excluded method. The native gate allows 0.50%
  regression plus the native noise allowance, which is `max(0.50%, native baseline spread)` (a 1.00% native delta limit only when the spread is 0.50%
  or less; 1.3002% at the documented 0.8002% spread), covering changes outside
  JIT-attributed methods, and refuses native baselines whose spread exceeds
  1.00%.
- **Allocation gate:** candidate `allocatedBytes` may exceed the baseline by at
  most `max(64 B, 0.1%)`. Hosted-runner wall-clock NovaSharp/NLua ratios varied
  by up to 37% across identical-code captures from different runners, so the
  durable self-ratchet is the deterministic instruction and allocation pair
  rather than historical wall-clock ratios.

## Positive control: deliberate regression

To prove the gate detects a small change, a temporary `RegressionProbe()` loop
was added to the `ExecIncr` scenario in a saved candidate binary. The probe does
not change the JSON result, so the output digest remains equal, but it adds hot
instructions. The `--enforce` run against the unchanged baseline failed as
expected:

| Scenario           | Baseline median | Candidate median |   Delta | Outputs | Gate           |
| ------------------ | --------------: | ---------------: | ------: | ------- | -------------- |
| `ExecIncr` (probe) |      12,763,918 |       13,020,169 | +2.008% | equal   | **REGRESSION** |

The temporary probe was removed before committing; the committed runner and
null arm above are the clean source of record.
