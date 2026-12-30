# Session 350 — reliable self-ratchet for instructions, allocations, and paired timing

Upgrades the hosted-runner performance harness so new code cannot hide small
regressions in runner-VM timing noise, while timing changes that the host can
actually resolve are gated statistically.

## Change

- **Monotonic budgets with provenance.** Added
  `scripts/benchmarks/performance-budget.py` and a durable
  `performance-budget-baseline` branch. The budget file records per-scenario
  quiet/total/native instruction caps and allocation caps together with the
  protocol, per-scenario runtime version/framework/architecture/RID, fixed
  noise-method exclusion set, and `workloadHash`. A passing main run may tighten
  a cap but never raises one;
  repeated sub-tolerance drift accumulates against the same accepted cap until
  the gate fails. Runtime or workload changes fail closed and require a reviewed
  manual refresh; `accept_regression=true` is the audited explicit path for
  intentionally accepting higher values.
- **Workload identity and fail-closed digesting.** `PerfScenarios` results now
  carry `resultSchema=2`, `workloadHash` (SHA-256 of scenario, iteration count,
  source, and expected values), runtime version, framework, process
  architecture, and runtime identifier. Output digests include workload identity
  but strip timing and allocation measurements before comparison.
- **PR allocation ratchet.** Added `check-allocation-budget.py`, a fast
  no-callgrind PR check comparing deterministic `allocatedBytes` with the
  accepted budget using `max(64 B, 0.1%)`, retrying a failed sample twice with
  the median to reject one-off runtime noise. `benchmarks.yml` runs it on PRs
  and pushes, and runs a deliberate `--canary allocations` positive control.
- **Statistical paired timing gate.** Reworked `ab-arms.py` into a balanced
  randomized pair runner with exact simultaneous distribution-free sign-order
  median intervals, output/workload/runtime refusal checks, null-arm MDE
  reporting, and `series` reports. CI runs saved base/candidate arms on the same runner with a
  10% non-inferiority margin; only a proven regression fails, while an
  inconclusive interval produces a warning instead of a false pass. A same-job
  null arm measures the host's resolvable minimum detectable effect. The timing
  reference lives on a durable `performance-timing-baseline` branch that moves
  only on bootstrap, fully proven family improvement, a validated first baseline
  for new scenarios, or a reviewed refresh, so sub-margin slowdowns cannot
  accumulate.
- **Phase A0 timing becomes informational.** `render-benchmark-deltas.py
  --enforce-phase-gates` now gates allocation and shape regressions. Cross-run
  NovaSharp/NLua timing ratios are reported as `phase_timing_signals` and remain
  informational unless the manual `--enforce-phase-timing-gates` switch is set,
  which also enforces the phase allocation/shape gates.
- **Positive controls.** Added live `--canary allocations` injection and
  `--canary instructions|time` support in `PerfScenarios`; the instruction
  workflow runs the allocation canary end to end, and all three harness modules
  have negative-control self-tests.
- **Review hardening.** Kept functional output digests compatible with legacy
  result schemas while checking metadata separately; fixed tab-safe remote ref
  parsing; recorded fixed quiet-method exclusion sets and per-scenario
  provenance; enforced budgets even in null-arm runs; required
  `accept_regression` to raise caps or accept timing regressions; added exact
  distribution-free family-wise simultaneous median timing intervals, a driver-IL workload hash,
  dynamic allocation scenario discovery, NLua shape gates, reviewed output-change
  handling, reviewed PR budget-refresh overrides, scenario retirement, family
  timing-reference advancement rules (including candidate null-arm checks for new
  scenarios and bootstrap publication only after the null arm resolves the
  margin), per-scenario normalized driver-IL hashing with stable compiler
  ordinal normalization, distinct metadata-refusal handling, allocation-required
  initialization for new scenarios, per-scenario protocol provenance,
  retired-budget scenario detection, dispatcher-selected driver,
  result-construction, static-initializer, and iterator/async state-machine
  hashing, race-free baseline/timing/budget ref fetches, required positive scenario
  timing, fail-closed skipped timing comparators and reviewed-refresh
  inconclusive validation, non-waivable null-arm output and measurement
  failures including proposal writes, dynamic allocation-canary scenario
  selection, fail-closed dispatcher resolution, bootstrap
  validation and canary validation, lazy opcode-map construction,
  outside-callgrind workload fingerprinting for instruction profiles,
  new-scenario null-arm failure propagation and reviewed-refresh validation,
  discovered calibration scenarios, exception-handler driver hashing,
  simultaneous interval coverage, explicit output-change approval, and
  read-only PR checkout credentials.

## Measurements and validation

- `python3 scripts/benchmarks/performance-budget.py --self-test` — 0 failures.
- `python3 scripts/benchmarks/check-allocation-budget.py --self-test` — 0 failures.
- `python3 scripts/benchmarks/ab-arms.py --self-test` — 45 of 45 rule cases pass, including simultaneous interval coverage on a variable timing distribution, family-wise confidence adjustment, required positive scenario timing, and distinct missing/inconsistent versus stable cross-arm provenance refusal messages.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- `python3 scripts/benchmarks/count-instructions.py --self-test` — passed.
- Live allocation canary against the built runner: normal 216 B, injected
  canary 65,752 B, tolerance 64 B, **DETECTED**.
- Full PR-style allocation check against a measured 12-scenario budget: all
  scenarios PASS at 0 B delta; TableChurn reproduced 75,808 B after a transient
  runtime sample triggered the median retry.
- Saved-binary callgrind initial budget capture for `ExecIncr`: quiet sum
  6,154,846, allocation 216 B, wrote the initial per-scenario budget JSON; a
  second run against that budget passed and tightened only the noisy
  total/native values.
- `python3 tools/test_render_benchmark_deltas.py` — 20 passed (includes
  informational phase timing signals, missing-NLua shape failure, explicit
  opt-in timing gating, and timing-only enforcement).
- `bash ./scripts/build/quick.sh --all` — Release solution build passed, 0
  warnings, 0 errors.
- `bash ./scripts/test/quick.sh` — 16,558 passed, 0 failed, 0 skipped.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown format/link
  and Liquid checks, documentation/naming/spelling audits, namespace alignment,
  fixture catalog, PLAN/suppression/tooling checks, yamllint, actionlint, skill
  metadata).

## Residual

- The three one-off table-construction/fill compile-allocation chunks tracked by
  [#515](https://github.com/Ambiguous-Interactive/NovaSharp/issues/515) remain
  unguarded in CI; cold `new Script()` allocations remain covered by
  `AllocationBaselineTUnitTests` and the Phase A0 compile B/op gate.
- Unity Mono/IL2CPP timing remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
