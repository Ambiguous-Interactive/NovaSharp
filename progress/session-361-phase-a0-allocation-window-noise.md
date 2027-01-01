# Session 361 — Phase A0 allocation gate sample-window noise

Base revision: `e6738467`. Fixed the failing `Benchmarks` run `53187520665`
on `main`.

## Root cause

The benchmark aggregate report failed only the Phase A0 allocation gate on
`FibonacciRecursive` `Execute`:

- `NovaSharp allocation increased from 168 B to 8.18 KB (+8.02 KB; allowed 0 B).`

The same run's deterministic allocation ratchet passed `FibonacciRecursive` at
`32464 B -> 32464 B (+0)`, and a local BenchmarkDotNet run of the same
comparison row reported `168 B/op`. The uploaded Fibonacci `Execute` JSON
reported `Memory.TotalOperations = 3`, and its benchmark log reported:

`// GC: 0 0 0 25128 3`

That is `3 * 168 = 504 B` of steady-state allocation plus `24,624 B` of
background allocation in the 500 ms memory sample window, divided by three
operations to produce `8376 B/op`. The same ~24.6 KB background window noise was
already documented in `render-benchmark-deltas.py` for long operations, but the
old tolerance was keyed on a baseline mean of at least one second. Optimizations
subsequently reduced `fib(30)` `Execute` from ~2.3 s to ~212 ms, and the
refreshed baseline moved below that threshold even though BenchmarkDotNet still
samples only two to three operations per memory window. The gate therefore fell
back to a byte-exact tolerance of zero and attributed the window noise to
NovaSharp.

## Change

- Parse BenchmarkDotNet's `Memory.TotalOperations` into `Metrics` and compute
  the Phase A0 allocation tolerance as the short-op tolerance or the
  per-sample background-noise budget (`32768 B`) divided by the sample's
  operation count, whichever is larger. Reports without operation counts keep
  the previous one-second long-operation allowance.
- Removed the absolute one-second mean threshold that misclassified the
  ~212 ms `FibonacciRecursive` row; fast operations with large samples receive
  only a proportionally small share of the window budget.
- Added unit tests for the observed `168 B -> 8376 B` three-operation noise
  case passing, a delta above the `10.7 KB` sample allowance failing, smooth
  scaling across the 64/65-operation boundary, a large sample (`1024`
  operations) limited to its `32 B` noise share, and the long-operation
  fallback for reports without operation counts.
- Updated [`scripts/benchmarks/README.md`](../scripts/benchmarks/README.md) to
  document the sample-window allowance.

## Validation

- Red-to-green replay of the exact failed CI artifacts against
  `progress/benchmarks/phase-a0-scoreboard-baseline.json`:
  - Before: exit `1`, `phase_gate_failures=1`, `error=phase gate failures: 1`.
  - After: exit `0`, `phase_gate_failures=0`, `Phase A0 enforced gate failures: 0`.
- `python3 tools/test_render_benchmark_deltas.py` — 27 tests passed.
- `python3 scripts/benchmarks/performance-budget.py --self-test` — 0 failures.
- `python3 scripts/benchmarks/check-allocation-budget.py --self-test` — 0
  failures.
- `./scripts/build/quick.sh` — passed, 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 16,760 passed, 0 failed, 0 skipped (8m 19s).
- `bash ./scripts/dev/pre-commit.sh` — passed, including CSharpier, Markdown
  formatting/links, documentation/naming/spelling audits, and lint checks.
- PR CI — verified on the pull request before merge.
