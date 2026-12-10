# Session 274 — A6 harness hardening

Follow-up to the merged A6 exit suite
([#402](https://github.com/Ambiguous-Interactive/NovaSharp/pull/402)). The prior
session overshot the four-hour target (roughly nine hours) and the final
independent reviews remained `NOT APPROVE` on three minor gaps: coarse-clock
cold-load failures, missing `build_report`/coverage assertions, and undocumented
raw measurement fields. This session closes those without changing the published
gate verdicts.

## Changes

- **Coarse-clock cold-load fallback.** `A6ExitRunner` probes three consecutive
  batches while doubling 64→16,384 until the process CPU clock resolves, rounds
  the iteration count to complete batches (so the final batch is never short),
  and retries any zero-duration measured batch at a larger size instead of
  aborting. Recorded iterations are the actual compiles performed. On this Linux
  host it selects 64 (`batchSize=64` in the smoke run). The published 00:55
  evidence remains the pre-change base capture; this hardening changes cold-load
  batch accounting but was not re-run as a full three-pass evidence capture. The
  coarse-clock path is code-reviewed but unrun on this Linux host.
- **Report and coverage tests.** `test_measure_a6_exit.py` now also builds a
  synthetic manifest and asserts that `build_report` labels partial coverage with
  its reason, reports a full five-version pass, labels explicit filters and the
  no-PGO protocol, and reports string/allocation gate failures. Seven tests run
  in CI.
- **Diagnostic fields documented.** Cold `AllocatedBytes` and
  `HostMicroseconds` are now documented as raw JSON/passes sidecar diagnostics;
  the Markdown allocation gate uses `HostAllocatedBytes`. No behavior change.
- **Overrun recorded.** This file records the four-hour overrun and the residual
  review findings; no new PLAN item is needed because the hardening is completed
  in the same change.

## Verification

- `python3 scripts/benchmarks/test_measure_a6_exit.py` — 7 passed.
- `./scripts/build/quick.sh --all` — succeeded with 0 warnings.
- `./scripts/test/quick.sh` — 17,048 passed, 0 failed.
- `pre-commit.sh`, CSharpier, PLAN hygiene, and Markdown link checks — passed.
- A Linux `--a6-exit run 5.4 0.2` smoke reports `batchSize=64` for all cold
  corpora, confirming the Linux batch size and whole-batch iteration counts. The
  published A6 numbers remain the base 2026-12-10 00:55 capture; this PR does not
  re-run the full three-pass evidence, and its cold-load accounting changes are
  therefore validated by code review plus the smoke run, not by new gate values.

## Residual

- The cold-load compile gap remains in
  [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401); the
  first-run execution gap remains in
  [#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404).
- The `StringMixed` 5.4 ratio remains borderline around the 3x string gate, as
  documented in `docs/Performance.md`.
