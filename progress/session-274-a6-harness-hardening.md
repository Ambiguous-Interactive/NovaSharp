# Session 274 — A6 harness hardening

Follow-up to the merged A6 exit suite
([#402](https://github.com/Ambiguous-Interactive/NovaSharp/pull/402)). The prior
session overshot the four-hour target (roughly nine hours) and the final
independent reviews remained `NOT APPROVE` on three minor gaps: coarse-clock
cold-load failures, missing `build_report`/coverage assertions, and undocumented
raw measurement fields. This session closes those without changing the published
gate verdicts.

## Changes

- **Coarse-clock cold-load fallback.** `A6ExitRunner` now selects the cold batch
  size by doubling 64 until the process CPU clock resolves a batch, capped at
  16,384 compiles. On this Linux host it selects 64, so the recorded evidence
  path is unchanged; on a coarse-clock host the suite grows the batch instead of
  failing outright. The selected size is emitted as `batchSize` for diagnostics.
- **Report and coverage tests.** `test_measure_a6_exit.py` now also builds a
  synthetic manifest and asserts that `build_report` labels partial coverage with
  its reason, reports a full five-version pass, and labels explicit filters and
  the no-PGO protocol. Six tests run in CI.
- **Diagnostic fields documented.** Cold `AllocatedBytes` and
  `HostMicroseconds` are now documented as raw JSON/passes sidecar diagnostics;
  the Markdown allocation gate uses `HostAllocatedBytes`. No behavior change.
- **Overrun recorded.** This file records the four-hour overrun and the residual
  review findings; no new PLAN item is needed because the hardening is completed
  in the same change.

## Verification

- `python3 scripts/benchmarks/test_measure_a6_exit.py` — 6 passed.
- `./scripts/build/quick.sh --all` — succeeded with 0 warnings.
- `./scripts/test/quick.sh` — 17,048 passed, 0 failed.
- `pre-commit.sh`, CSharpier, PLAN hygiene, and Markdown link checks — passed.
- A Linux `--a6-exit run 5.4 0.2` smoke reports `batchSize=64` for all cold
  corpora, proving the fallback does not alter the recorded protocol here.

## Residual

- The cold-load compile gap remains in
  [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401); the
  first-run execution gap remains in
  [#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404).
- The `StringMixed` 5.4 ratio remains borderline around the 3x string gate, as
  documented in `docs/Performance.md`.
