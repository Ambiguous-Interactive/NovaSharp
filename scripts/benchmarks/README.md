# Benchmarks

Use this folder to regenerate the NovaSharp benchmark baselines documented in `docs/Performance.md`. The helper scripts automate the workflow described in the governance section (tool restore → solution build → runtime benchmarks → comparison benchmarks) so contributors run a single command before updating the docs.

## CI Integration

The `.github/workflows/benchmarks.yml` workflow runs benchmarks automatically:

- **On push to main**: Full benchmark run with results stored in `gh-pages` branch
- **On PRs**: Benchmark run plus same-run external comparisons; comments on PRs with a GC-aware delta table
- **Manual dispatch**: Configurable threshold (for example `115` or `115%`) and fail-on-alert settings

### Regression Detection

The workflow uses `benchmark-action/github-action-benchmark` to store historical performance results over time:

- **Alert threshold**: 115% by default for historical benchmark tracking; manual inputs accept either numeric or percent-suffixed values
- **Fail on alert**: Enabled only when requested for manual benchmark gates; historical PR alerts do not fail because hosted-runner microbenchmarks are noisy
- **PR comments**: Historical-action regression comments are disabled on pull requests; PR feedback comes from the aggregate delta comment and Phase A0 gates below
- **External runtime deltas**: `scripts/benchmarks/render-benchmark-deltas.py` renders a sticky PR comment and `artifacts/benchmark-deltas.md`; each scenario/operation is shown as a matrix row with NovaSharp raw results first, then same-run external runtime results and NovaSharp-vs-runtime deltas. Positive deltas mean NovaSharp is slower, collects more GC, or allocates more than the same-run comparison runtime row. Reference `lua` CLI rows are out-of-process wall-time context only, so memory and GC cells are shown as unknown. These cells are report-only and do not set `regressed=true`.
- **Phase A0 scoreboard**: the same renderer emits a compact scoreboard section with NovaSharp current, NovaSharp baseline, MoonSharp, NLua, Lua-CSharp, and reference `lua` CLI columns. Once `progress/benchmarks/phase-a0-scoreboard-baseline.json` is committed, CI enforces NovaSharp/NLua ratio regressions and NovaSharp allocated B/op regressions from that baseline.
- **Self deltas**: the same renderer can compare current NovaSharp results to checked-in BenchmarkDotNet JSON artifacts under `docs/performance-history/current-baseline` once that baseline exists. Self deltas drive the `regressed=true` signal.
- **Historical tracking**: Results stored in `gh-pages` branch under `/benchmarks`

## `run-benchmarks.ps1` (PowerShell)

Runs both the NovaSharp runtime benchmarks and the external comparison suite that exercises MoonSharp, NLua, Lua-CSharp, and optional reference `lua` CLI wall-time context on the same machine. The script restores local tools, builds `src/NovaSharp.sln`, executes the BenchmarkDotNet harnesses, and reminds you where BenchmarkDotNet artifacts land.

### Prerequisites

- PowerShell 7 (`pwsh`)
- The .NET SDK pinned by `global.json` available on `PATH`
- Local .NET tools are restored automatically by the script
- Optional: `lua5.4`, `lua54`, or `lua` on `PATH` for the reference CLI context column. Set `LUA_CMD` to override discovery.

### Usage

```powershell
pwsh ./scripts/benchmarks/run-benchmarks.ps1
```

Optional parameters:

- `-Configuration <value>`: Build/benchmark configuration (defaults to `Release`).
- `-SkipComparison`: Run only the NovaSharp runtime benchmarks (skips the external comparison suite).

After the BenchmarkDotNet runs finish, the script renders `artifacts/benchmark-deltas.md` from the current runtime artifacts, the same-run comparison artifacts, and the optional checked-in self baseline under `docs/performance-history/current-baseline`.

## `run-phase-a0-scoreboard.ps1` (PowerShell)

Runs only the Phase A0 external-runtime comparison suite and reference `lua` CLI context, then renders the scoreboard markdown. Use this when refreshing the comparison matrix or preparing the canonical Phase A0 baseline without running the broader NovaSharp runtime benchmark suite.

```powershell
pwsh ./scripts/benchmarks/run-phase-a0-scoreboard.ps1
```

Optional parameters:

- `-Configuration <value>`: Build/benchmark configuration (defaults to `Release`).
- `-Output <path>`: Markdown output path (defaults to `artifacts/phase-a0-scoreboard.md`).
- `-PhaseBaseline <path>`: Baseline JSON path (defaults to `progress/benchmarks/phase-a0-scoreboard-baseline.json`).
- `-WritePhaseBaseline <path>`: Writes normalized comparison metrics for a representative run.
- `-EnforcePhaseGates`: Fails when current rows drift from the phase baseline.
- `-SkipLuaCli`: Skips reference `lua` CLI context.

## `run-benchmarks.sh` (Bash)

Equivalent bash script for Linux/macOS environments and CI runners.

### Prerequisites

- Bash 4.0+
- The .NET SDK pinned by `global.json` available on `PATH`
- Local .NET tools are restored automatically by the script
- Optional: `lua5.4`, `lua54`, or `lua` on `PATH` for the reference CLI context column. Set `LUA_CMD` to override discovery.

### Usage

```bash
./scripts/benchmarks/run-benchmarks.sh
```

Optional parameters:

- `--configuration <value>` or `-c <value>`: Build/benchmark configuration (defaults to `Release`).
- `--skip-comparison`: Run only the NovaSharp runtime benchmarks (skips the external comparison suite).

After the BenchmarkDotNet runs finish, the script renders `artifacts/benchmark-deltas.md` from the current runtime artifacts, the same-run comparison artifacts, and the optional checked-in self baseline under `docs/performance-history/current-baseline`.

## `run-phase-a0-scoreboard.sh` (Bash)

Equivalent Bash command for the Phase A0 scoreboard.

```bash
./scripts/benchmarks/run-phase-a0-scoreboard.sh
```

Optional parameters:

- `--configuration <value>` or `-c <value>`: Build/benchmark configuration (defaults to `Release`).
- `--output <path>`: Markdown output path (defaults to `artifacts/phase-a0-scoreboard.md`).
- `--phase-baseline <path>`: Baseline JSON path (defaults to `progress/benchmarks/phase-a0-scoreboard-baseline.json`).
- `--write-phase-baseline <path>`: Writes normalized comparison metrics for a representative run.
- `--enforce-phase-gates`: Fails when current rows drift from the phase baseline.
- `--skip-lua-cli`: Skips reference `lua` CLI context.

## `measure-a6-exit.py`

Measures the A6/A7 string-performance and cold-load exit gates against reference
Lua 5.1–5.5. The script builds the comparison project, exports the shared
`StringPatternOps`/`StringFormat`/`StringConcatChains`/`StringMixed` workloads
and the `LuaScriptCorpus` cold-load chunks, then runs both engines with a
calibrated warm-up and five measured rounds. Cold-load samples create, measure,
and dispose one engine per batch so retained source/bytecode stays bounded;
engine construction is outside the timed region. The batch starts at 64 compiles,
the iteration count is rounded up to whole batches, and the batch doubles up to
16,384 until the process CPU clock can resolve it. Every measured batch is full
size, a zero-duration batch is retried at a larger size, and the actual compile
count is recorded, so a coarse-clock host adapts instead of failing or biasing a
gate. Each string workload's result is compared between engines and a mismatch
aborts the run. NovaSharp uses
`Process.TotalProcessorTime`; reference Lua uses `os.clock()` inside the
workload process, so process startup is excluded.

```bash
python3 scripts/benchmarks/measure-a6-exit.py
python3 scripts/benchmarks/measure-a6-exit.py --target-seconds 2.0 --output artifacts/a6-exit/report.md
python3 scripts/benchmarks/measure-a6-exit.py --no-pgo --enforce
```

- String gate: at most 3x reference Lua per workload.
- Cold-load gate: at most 10x reference `load` for the `Large` corpus.
- Cold-load allocation gate: at least 5x below the archived
  `docs/performance-history/container-baseline-2025-12-06` `CompileOnly`
  Large allocation.

Tests for the aggregation and report helpers run with
`python3 scripts/benchmarks/test_measure_a6_exit.py`.

The published A6 tables in `docs/Performance.md` are the pre-hardening
2026-12-10 base capture; the adaptive batch accounting is validated by code
review and the smoke run until the suite is re-run.

`--enforce` returns a non-zero exit code when a gate misses and requires all five
reference versions; a partial run cannot satisfy it. Reference executables
default to `lua5.1` through `lua5.5` on `PATH`; an explicit
`--native-versions` or `--lua-cmd` selection reports partial coverage and must
resolve every requested version. The default tiered/PGO runtime is the production
protocol and the harness sets `DOTNET_TieredCompilation`/`DOTNET_TieredPGO`
explicitly so inherited settings cannot change the claimed protocol; `--no-pgo`
repeats the run with both disabled for the deterministic CPU A/B comparison.

## `render-benchmark-deltas.py`

Renders the same comparison delta report used by CI without rerunning benchmarks.

```bash
python3 scripts/benchmarks/render-benchmark-deltas.py \
  --current-root BenchmarkDotNet.Artifacts \
  --comparison-root artifacts/benchmarkdotnet/comparison \
  --self-baseline-root docs/performance-history/current-baseline \
  --output artifacts/benchmark-deltas.md
```

The script writes `changed=true|false`, `regressed=true|false`, external/self row counts, missing expected external runtime cell counts, `missing_lua_cli_rows`, and the output path to stdout so GitHub Actions and local tooling can consume it consistently. The generated markdown groups same-run comparison output by scenario and operation so NovaSharp, MoonSharp, NLua, Lua-CSharp, optional reference `lua` CLI context, and future implementers are readable side-by-side. Rows marked `ShowDeltaPercent=false` or `RuntimeKind=LuaCliWallTime`, such as reference `lua` process wall-time context, render raw deltas but do not contribute to `changed=true`. CI passes `--expect-lua-cli` because the benchmark runner installs `lua5.4`; local runs can omit it when no reference executable is available.

The renderer also supports Phase A0 baseline handling:

```bash
python3 scripts/benchmarks/render-benchmark-deltas.py \
  --current-root artifacts/benchmarkdotnet/phase-a0-comparison \
  --comparison-root artifacts/benchmarkdotnet/phase-a0-comparison \
  --phase-baseline progress/benchmarks/phase-a0-scoreboard-baseline.json \
  --write-phase-baseline progress/benchmarks/phase-a0-scoreboard-baseline.json \
  --output artifacts/phase-a0-scoreboard.md
```

Use `--enforce-phase-gates` only after the baseline was produced from a representative run and reviewed. The checked-in Phase A0 baseline should come from GitHub Actions benchmark artifacts, or a runner that intentionally matches the CI environment, because the hard gate checks same-run NovaSharp/NLua mean and P95 catastrophic regression with a 100% default tolerance only when NovaSharp's own timing metric also crosses that tolerance, and checks NovaSharp allocated B/op regression with a small runner-noise tolerance against the checked-in phase baseline. BenchmarkDotNet reports memory once per iteration window divided by `Memory.TotalOperations`, so samples with few operations (such as the ~200 ms `FibonacciRecursive` Execute row sampled with three operations) receive a bounded per-window background-allocation allowance divided by that operation count alongside the short-op tolerance; fast operations get only a proportionally small share of that window budget, and reports without operation counts keep the previous one-second long-operation allowance. Precise ratio changes remain visible in the scoreboard for review. Reference `lua` CLI rows remain wall-time-only context and are excluded from allocation gates.

When a passing main-branch benchmark run improves rows on a hosted runner, download that run's `benchmark-results` artifact and refresh the checked-in baseline from its extracted `artifacts/benchmarkdotnet/comparison-download` tree with the same `--write-phase-baseline` invocation; rerun with `--enforce-phase-gates` against the refreshed file and review the delta before committing. `--enforce-phase-gates` enforces NovaSharp allocated B/op regressions; cross-run NovaSharp/NLua timing ratios are rendered as informational signals because hosted runner VM speed and load vary. `--enforce-phase-timing-gates` is available for manual forensic runs and also enforces the phase allocation/shape gates, but CI uses the paired same-runner timing ratchet instead. Deterministic hot-path instructions and allocations are ratcheted separately by the callgrind lane and its durable `instruction-count-baseline` and `performance-budget-baseline` branches. When that lane gains a scenario the accepted baseline predates, the workflow keeps shared scenarios gated, runs the new scenarios through a marked null-arm stability check, and advances the accepted baseline after the passing run so the next run gates the full scenario set.

The comparison suite's `Compile` rows create a fresh runtime state for each engine before loading the scenario. `Execute` rows use each engine's prepared public execution surface to reflect the host API NovaSharp is trying to compete with; add a separate normalized-result-read suite before treating return-materialization cost as isolated interpreter cost.

Current comparison scenarios cover pure-Lua compute (`fib(30)`, hanoi, n-body, binary-trees, spectral-norm), table-heavy work (integer fill/iterate, string-key lookup, `next` traversal, insert/remove churn), string-heavy work (concat chains, `gsub`/`find`, `string.format`), coroutine ping-pong, and the earlier numeric/table/backtracking smoke cases. Cross-runtime host interop rows are intentionally separate because each engine needs its own host binding path and reference `lua` cannot execute those rows.

`scripts/benchmarks/run-lua-cli-context.py` measures exported comparison scenarios by spawning the reference `lua` executable once per iteration and emits BenchmarkDotNet-shaped JSON under `artifacts/benchmarkdotnet/comparison/`. This is intentionally wall-clock process context, not a managed allocation measurement.

## Deterministic instruction counts and saved-binary A/B

These tools provide a deterministic measurement floor when hosted-runner wall
clock is too noisy to resolve a small optimization. The measured spread and
minimum detectable effect are recorded in
[`docs/performance/noise-floor.md`](../../docs/performance/noise-floor.md).

### `WallstopStudios.NovaSharp.PerfScenarios`

The small `src/tooling/WallstopStudios.NovaSharp.PerfScenarios` console project
is the deterministic scenario runner. It exercises twelve hot paths fixed on Lua
5.4 with the public `LuaEngine` facade:

- `ExecIncr`: compiled numeric `for` loop, 256 increments per outer call.
- `OneResultCall`: non-tail Lua-to-Lua call returning one number.
- `CoroutineResume`: resume a coroutine paused at `coroutine.yield`.
- `TableGetSet`: 64 integer-key reads and writes per outer call.
- `TableIntFillIter`: 512 integer-key table writes followed by twelve full read passes.
- `EightQueens`: the comparison suite's N=8 backtracking solver with nested table lookups and numeric `for` loops.
- `TowerOfHanoi`: 1,000 recursive four-argument disk-move traversals.
- `NBody`: the comparison suite's 100-step five-body simulation with named fields and `math.sqrt`.
- `SpectralNorm`: the comparison suite's n=30 multiplier pass with ten outer alternating sweeps.
- `FibonacciRecursive`: the recursive Fibonacci call workload at input 22, scaled for deterministic counting.
- `TableChurn`: the comparison suite's `table.insert`/`table.remove` sequence churn workload.
- `ClrInterop`: CLR-to-Lua two-argument calls plus Lua-to-CLR callback calls through the public facade.

The runner writes a stable result JSON through a source-generated
`JsonSerializerContext` (avoiding reflection metadata-cache JIT compilation that
made native instruction counts bimodal), used for output-digest checks, including
a `workloadHash` that covers the scenario source, constants, iteration count, and
compiled scenario-driver IL. Its `elapsedMilliseconds`, `allocatedBytes`, and
provenance metadata are stripped before comparing functional result digests. `allocatedBytes` is the deterministic
`GC.GetAllocatedBytesForCurrentThread()` delta over the timed loop, so the
harness can ratchet allocations across hosts without depending on wall clock.

```bash
dotnet build src/tooling/WallstopStudios.NovaSharp.PerfScenarios/WallstopStudios.NovaSharp.PerfScenarios.csproj -c Release
dotnet src/tooling/WallstopStudios.NovaSharp.PerfScenarios/bin/Release/net8.0/WallstopStudios.NovaSharp.PerfScenarios.dll --list
dotnet src/tooling/WallstopStudios.NovaSharp.PerfScenarios/bin/Release/net8.0/WallstopStudios.NovaSharp.PerfScenarios.dll --scenario ExecIncr --out artifacts/instruction-count/ExecIncr.json
```

### `count-instructions.py`

Adapted from the sibling DoxReloaded harness. It runs a command under callgrind
with tiering and PGO off, perf map + jitdump on,
`DOTNET_JitEnableOptionalRelocs=0`, and fails when the JIT summary shows a bare
`MinOpts` fallback. It uses a bounded GC heap hard limit (`0x20000000` by
default) so older valgrind builds can reserve the runtime's address space.

Requires `valgrind` and `objdump` (from `binutils`) on `PATH`; the devcontainer
and the instruction-count workflow install them. Verbs are `profile`,
`attribute`, `callers`, `quiet-sum`, `diff`, and `annotate` (with `--blocks` for
basic-block execution counts). Run `python3 scripts/benchmarks/count-instructions.py --self-test`
to check parsing, quiet-sum noise filtering, jitdump annotation with x86-64 or
AArch64 objdump selection from the jitdump ELF machine type, and the
relocation/min-opt/FullOpts checks.

```bash
python3 scripts/benchmarks/count-instructions.py profile \
  --out artifacts/instruction-count/ExecIncr \
  -- dotnet src/tooling/WallstopStudios.NovaSharp.PerfScenarios/bin/Release/net8.0/WallstopStudios.NovaSharp.PerfScenarios.dll \
  --scenario ExecIncr --out artifacts/instruction-count/ExecIncr-result.json
python3 scripts/benchmarks/count-instructions.py attribute \
  artifacts/instruction-count/ExecIncr/callgrind.out artifacts/instruction-count/ExecIncr/perf-*.map \
  --top 20
python3 scripts/benchmarks/count-instructions.py quiet-sum \
  --baseline artifacts/instruction-count/A-1 artifacts/instruction-count/A-2 \
  artifacts/instruction-count/A-3 artifacts/instruction-count/A-4 \
  --arm artifacts/instruction-count/B-1
```

### `ab-arms.py`

Paired, randomized wall-clock saved-binary A/B harness. Put arm A and arm B
build output folders containing `WallstopStudios.NovaSharp.PerfScenarios.dll`
under `<arms>/A/` and `<arms>/B/` before measuring; copy the same build into both
for a null arm. Each pair runs A and B adjacent in time; `--pairs` with a seed
shuffles balanced AB/BA orientations when `--order` is omitted. It holds an
advisory lock in the system temp directory (`/tmp/novasharp-heavy.lock` on
Linux), samples host busy share over each child run net of the child's own CPU,
guards per-arm CPU outliers, disables tiering and PGO, passes `--warmup`,
verifies each run's JIT summary has `FullOpts` rows and no bare `MinOpts`
fallback, and scores the runner's scenario `elapsedMilliseconds` while stripping
functional-output metadata (`workloadHash`, runtime/framework fields, and result
schema) from the digest comparison; workload and runtime identity are checked
separately.

It refuses comparisons when output digests, workload hashes, or runtime versions
differ (unless `--changing` is declared for output changes). It computes paired
B/A ratio median, computes exact simultaneous distribution-free sign-order
confidence intervals with tail error split across both bounds (95% by default;
`series` applies 99% family-wise confidence across its scenario list with a
Bonferroni adjustment and twelve pairs in CI), and reports
`regression` only when the lower bound proves a slowdown
above `--max-regression` (default 10%), `pass` when the upper bound proves
non-inferiority inside that margin, `improvement` when the upper bound is below
parity, and `inconclusive` when the host cannot resolve the margin. A null arm
reports the resolved margin and warns when the host cannot resolve it. `series`
runs the timing profile (`--timing-iterations`, roughly 25-55 ms of scenario work
per run), writes markdown and JSON reports, and supports `--fail-inconclusive`
for hosts that have demonstrated the needed resolution. Run
`python3 scripts/benchmarks/ab-arms.py --self-test` for the statistical and
provenance rules.

```bash
python3 scripts/benchmarks/ab-arms.py run \
  --arms artifacts/instruction-count/arms --pairs 8 --seed 42 --tag r1 \
  -- --scenario ExecIncr --iterations 16384
python3 scripts/benchmarks/ab-arms.py series \
  --arms artifacts/instruction-count/arms --scenarios ExecIncr NBody \
  --pairs 8 --timing-iterations --output artifacts/timing-ratchet.md
python3 scripts/benchmarks/ab-arms.py verdict artifacts/ab/r1.json \
  --max-regression 0.10 --enforce
```

### `instruction-deltas.py`

Deterministic saved-binary A/B report built on `count-instructions.py`. It runs
the deterministic scenarios in alternating saved arms, verifies result digests match with
timing keys stripped, computes the quiet instruction sum and leave-one-out null
spread over the baseline runs, and writes `artifacts/instruction-deltas.md`.
`--enforce` fails above the regression gate, the baseline/null noise gate, or
when excluded noisy methods' baseline instruction range exceeds the 1% material-noise limit; baselines whose observed total spread
exceeds the 0.5% regression-scale limit fail as `NOISY` rather than widening the
all-method allowance; the all-method gate compares the candidate total with
the baseline total maximum plus the regression threshold, and fails NOISY
when the median delta crosses the threshold but baseline variation prevents a
confident regression decision. A separate native-instruction gate covers
coreclr/JIT/libc code while refusing native baselines with more than 1% spread. A
deterministic allocation gate fails when candidate `allocatedBytes` exceeds the
baseline by more than `max(64 B, 0.1%)`, and missing or invalid candidate
allocations fail even under reviewed regression acceptance; when the accepted
baseline runner predates the allocation field, the report shows `n/a` and the
gate activates after the baseline advances. Null-arm runs keep stability gates and reject unstable
candidates. Scenario names are validated before any profile path is touched. A
runner that supports `--print-workload-hash` has its fingerprint computed once
outside callgrind and passed back through `--workload-hash`, so reflection, IL
traversal, and hashing instructions do not enter the gated counts. Raw callgrind
files are pruned after extracting method caches unless `--keep-profiles` is
passed.

```bash
python3 scripts/benchmarks/instruction-deltas.py \
  --arms artifacts/instruction-count/arms \
  --runs 4 --candidate-runs 1 \
  --output artifacts/instruction-deltas.md --enforce
python3 scripts/benchmarks/instruction-deltas.py --self-test
```

### `performance-budget.py`

Monotonic, provenance-checked budgets shared by the deterministic instruction
lane and the PR allocation lane. Each scenario entry records its own runtime
provenance and workload hash, a fixed quiet-method exclusion set, quiet/total/
native instruction caps, and an allocation cap. Passing main runs only tighten
caps; a changed runtime or workload requires a reviewed refresh, raising a cap
or retiring a scenario requires `accept_regression=true`, a consistent output
change requires `accept_output_change=true`, a protocol refresh must observe
every budgeted scenario before the global protocol advances, and every accepted
entry must include a nonnegative allocation cap. The absolute native cap allows
5% host-to-host drift because runtime/JIT-compiler startup work outside JIT
methods varies with runner CPU and fleet state; the same-run A/B native gate
keeps the ~1% JIT-compile-growth threshold while repeated smaller growth still
accumulates against the budget cap. The durable
`performance-budget-baseline` branch stores this JSON and is published only
from a passing main run.

```bash
python3 scripts/benchmarks/performance-budget.py --self-test
```

### `check-allocation-budget.py`

Fast PR allocation ratchet that discovers every scenario from the runner,
measures deterministic `allocatedBytes` without callgrind, and evaluates each
against the accepted budget using `max(64 B, 0.1%)`. New scenarios must report
a valid allocation measurement before they can initialize a budget cap. Provenance changes,
allocation regressions, and missing budgeted scenarios fail closed, with a
retry median for one-off runtime noise. The reviewed
`performance-budget-refresh` label passed to `--approved-refresh` converts
reviewed allocation/provenance/scenario-removal findings into explicit override
warnings; missing or invalid measurements remain hard failures, and the
post-merge manual budget refresh then updates the durable budget. `--canary-test` runs a real GC allocation
injection through the same budget evaluator and fails if the rule misses it.
The `Benchmarks` workflow runs this job on PRs, pushes, and manual dispatch; the
`Instruction Count` workflow repeats the canary as an end-to-end positive
control.

```bash
python3 scripts/benchmarks/check-allocation-budget.py \
  --dll src/tooling/WallstopStudios.NovaSharp.PerfScenarios/bin/Release/net8.0/WallstopStudios.NovaSharp.PerfScenarios.dll \
  --budget-file artifacts/instruction-count/performance-budget.json \
  --output artifacts/allocation-ratchet.md
python3 scripts/benchmarks/check-allocation-budget.py --self-test
```

When arm A was built before a scenario was added to the runner, pass the shared
set explicitly, for example
`--scenarios ExecIncr OneResultCall CoroutineResume TableGetSet`; once both arms
support all deterministic scenarios, keep the default full set.

The `.github/workflows/instruction-count.yml` lane runs nightly and on manual
dispatch, uploads the instruction/timing reports and pruned profile caches, and
can build a supplied `baseline_ref` as arm A; an empty manual input runs a marked
null arm without updating the accepted baseline, while an explicit ref that
cannot be built fails instead of being replaced by the candidate. The scheduled
lane builds arm A from the durable `instruction-count-baseline` branch commit
(marking a bootstrap null arm in the report only when that branch does not yet
exist; query/fetch/build errors fail closed), installs the baseline's own pinned
SDK when its `global.json` differs from the candidate, restores each arm with
`--locked-mode`, pins each copied arm's runtimeconfig to the exact runtime
version shipped with its own SDK with roll-forward disabled so the baseline and
candidate execute on their intended runtimes, and advances the baseline branch
to the current `main` commit only after a passing scheduled run. It also loads
the `performance-budget-baseline` branch, enforces its monotonic budgets
(provenance and workload hashes included), and publishes the tightened budget
only from a passing main run.

The same job builds a pinned timing reference from the durable
`performance-timing-baseline` branch and runs the paired timing ratchet over the
shared scenarios with twelve randomized AB/BA pairs (auto-scaled if the
family-wise confidence needs more), a 10% non-inferiority margin, and exact 99%
family-wise simultaneous distribution-free median intervals (Bonferroni-adjusted
per scenario); only a proven regression fails, while an inconclusive interval maps to
a warning. It also runs a null arm in the same environment to measure the host's
resolvable MDE. The reference advances only on bootstrap, a fully proven
improvement across the shared family, a validated first baseline for newly added
scenarios when every shared scenario is no slower, or an explicit reviewed
`accept_baseline` refresh. When the pinned timing reference requires a different
SDK or predates result schema 2, the scheduled timing gate fails closed until an
explicit reviewed baseline refresh validates new scenarios and replaces it.

A manual dispatch on `main` may advance the accepted baseline and budget with an
explicit `baseline_ref` and `accept_baseline=true` after reviewing the uploaded
delta report. `accept_regression=true` is the audited path for intentionally
accepting reviewed regressions or removing a retired scenario; it replaces the
budget with current measurements instead of silently loosening a scheduled
ratchet. `accept_output_change=true` additionally permits a reviewed,
arm-consistent output change while keeping existing caps enforced. Refresh the
accepted baseline and budget on `main` right after merging a PR that changes the
scenario runner workload, before the next scheduled run; the runner's changed
JIT-compile cost normally needs `accept_regression=true`, and the workload-hash
provenance check otherwise fails closed.

## Output

- BenchmarkDotNet artifacts land under `BenchmarkDotNet.Artifacts/` (git-ignored).
- `docs/Performance.md` is updated automatically by the benchmark harnesses; review the diff before committing.
- `artifacts/benchmarkdotnet/comparison/` contains same-run comparison artifacts for MoonSharp, NLua, Lua-CSharp, optional reference `lua` CLI context, and future external runtimes.
- `artifacts/benchmark-deltas.md` compares current NovaSharp artifacts to same-run external runtime matrix cells and, when present, checked-in self baseline artifacts.
- `artifacts/phase-a0-scoreboard.md` is the default local output for the dedicated Phase A0 scoreboard command.
- The scripts print paths to the BenchmarkDotNet artifact folders so you can attach them to PRs when results change.
- CI workflow uploads artifacts as `benchmark-results` for inspection.
