# Deterministic performance noise floor

Wall-clock measurements on shared hosts vary enough to hide small optimizations,
while callgrind's simulated instruction counts repeat on the same saved binary.
This page records the measured spread, the null-arm difference, and the gate
threshold used by `scripts/benchmarks/instruction-deltas.py` and the
`Instruction Count` CI lane.

## Protocol

Measured on 2026-12-14 in the Linux x64 devcontainer (16 logical CPUs, .NET SDK
10.0.404, runtime rolled forward to .NET 10, Valgrind 3.19.0) against the
`WallstopStudios.NovaSharp.PerfScenarios` Release build.

- Build the runner once and copy the same output directory into saved arms
  `A/` and `B/` for the null arm. Arms are never rebuilt while measuring.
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
  sum; the per-method counts still attribute the four hot paths to
  `RunPlainDispatchLoop`, `ExecAdd`, `ExecForLoop`, and the coroutine or table
  helpers they call.
- Excluded noisy methods are not silently ignored: excluded methods holding more
  than 5% of baseline instructions fail the run as `NOISY`, and a second
  all-method gate rejects total candidate deltas above the regression threshold
  plus the observed baseline total spread. This catches a regression in an
  excluded method even when its quiet-sum delta is zero.
- Native instructions (coreclr/JIT/libc and other non-JIT objects) are gated
  separately above the regression threshold plus a 0.50% native noise allowance
  (measured native baseline spread was at most 0.472%); a native baseline whose
  spread exceeds 5% fails as `NOISY` instead of widening that allowance. Null-arm
  runs keep the stability gates and fail `NOISY` when the candidate differs
  beyond the allowed spread.
- Scenario result JSON is hashed with timing keys stripped; differing digests
  reject the comparison before the instruction gate is read.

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

The four-run quiet sum was identical across baseline runs for all four scenarios.
The leave-one-out null-arm spread, which re-selects quiet methods without the
held-out run, was below 0.02% everywhere.

| Scenario          | Baseline median | Null-arm candidate |   Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded share | Outputs |
| ----------------- | --------------: | -----------------: | ------: | ----------: | -----------: | --------------: | --------------: | -------------: | ------- |
| `ExecIncr`        |      12,765,043 |         12,765,043 | +0.000% |     +0.003% |      −0.000% |         0.0000% |         0.0191% |         0.174% | equal   |
| `OneResultCall`   |      21,356,976 |         21,356,976 | +0.000% |     +0.012% |      +0.474% |         0.0000% |         0.0090% |         1.173% | equal   |
| `CoroutineResume` |      17,407,344 |         17,407,344 | +0.000% |     −0.154% |      −0.013% |         0.0000% |         0.0000% |         2.837% | equal   |
| `TableGetSet`     |      42,539,675 |         42,541,506 | +0.004% |     +0.006% |      +0.443% |         0.0000% |         0.0000% |         0.052% | equal   |

The `TableGetSet` null-arm difference is 1,831 instructions in a
`System.Collections.Concurrent` / `System.Text.Json` startup reflection cache,
not a hot-path effect. The largest null-arm spread (`ExecIncr`, 0.0191%) is the
same cache-startup class of variation surfaced by the leave-one-out quiet-method
selection. The largest excluded share is 2.837% (`CoroutineResume`'s startup
`TableStorage.FindStringHashed` mode), below the 5% material-share refusal
threshold; its all-method total delta is negative and well inside the baseline
total spread of 0.305%.

The wall-clock `ab-arms.py` null arm over the same saved binary reported output
digests equal and a 2.3% pair-median difference on a four-iteration `ExecIncr`
run, which is why wall clock is not the gate for small changes. Use `ab-arms.py`
only when a timed A/B is the question; use instruction counts for regression
gating.

## MDE and gate

The scheduled CI lane builds the baseline arm from the durable
`instruction-count-baseline` branch commit and advances that branch to the
current `main` commit only after a passing scheduled run, so a later
documentation commit cannot hide an earlier regression and cache eviction
cannot turn into a silent bootstrap. Manual dispatch can build a specific
`baseline_ref` or run a null arm; manual null-arm runs never advance the accepted
baseline, and any null-arm fallback is marked explicitly in the report.

With a worst observed spread of 0.0191%, the deterministic lane gates at:

- **Noise gate:** baseline or null-arm spread must stay at or below **0.10%**
  (`--max-noise 0.001`), about five times the worst observed null-arm spread.
- **Regression gate:** candidate quiet-sum delta must stay at or below **0.50%**
  (`--max-regression 0.005`); the minimum detectable effect for adoption review
  is therefore 0.50% quiet-sum regression. The all-method gate adds the
  scenario's observed baseline total spread to that limit so a regression in an
  excluded method cannot be hidden (and `--enforce` still fails it). The native
  gate allows 0.50% regression plus the 0.50% native noise allowance (**1.00%**
  native delta limit), covering changes outside JIT-attributed methods.

## Positive control: deliberate regression

To prove the gate detects a small change, a temporary `RegressionProbe()` loop
was added to the `ExecIncr` scenario in a saved candidate binary. The probe does
not change the JSON result, so the output digest remains equal, but it adds hot
instructions. The `--enforce` run against the unchanged baseline failed as
expected:

| Scenario           | Baseline median | Candidate median |   Delta | Outputs | Gate           |
| ------------------ | --------------: | ---------------: | ------: | ------- | -------------- |
| `ExecIncr` (probe) |      12,765,043 |       13,021,937 | +2.012% | equal   | **REGRESSION** |

The temporary probe was removed before committing; the committed runner and
null arm above are the clean source of record.
