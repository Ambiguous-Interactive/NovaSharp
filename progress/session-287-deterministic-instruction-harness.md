# Session 287 — deterministic instruction-count and saved-binary A/B harness

Closes [#248](https://github.com/Ambiguous-Interactive/NovaSharp/issues/248) and
advances the quality-platform Wave 1
([#242](https://github.com/Ambiguous-Interactive/NovaSharp/issues/242)) plus the
phase-A5 measurement prerequisite. There is no runtime, Lua behavior, host API,
or Unity payload change.

## Backlog and CI review

- Open issues: 127 across two pages (100 + 27; page 3 returned 0, `hasNextPage`
  false). No open pull requests. `main` CI was green at `f7c58477` (CSharpier,
  Tests, Benchmarks, Pages, Dependabot).
- Highest gameplay-impact issues remain the host-process crashes and semantic
  divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), the
  CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They stay queued behind the active quality/perf lanes.

## Change

- New `src/tooling/WallstopStudios.NovaSharp.PerfScenarios` console runner has
  four deterministic hot paths (`ExecIncr`, `OneResultCall`, `CoroutineResume`,
  `TableGetSet`) on the public `LuaEngine` facade, writes stable result JSON for
  output-digest checks, and is added to the solution and analyzer manifest.
- `scripts/benchmarks/count-instructions.py` adapts the DoxReloaded callgrind
  harness: tiering/PGO off, perf map + jitdump, optional relocations off,
  MinOpts fallback failure, bounded GC heap limit for older valgrind, and
  `profile`, `attribute`, `callers`, `quiet-sum`, `diff`, `annotate` verbs.
- `scripts/benchmarks/ab-arms.py` adapts the saved-binary wall-clock A/B
  harness to the NovaSharp scenario DLL with output-digest checks, busy-share
  and CPU outlier guards, minimum/median agreement, reversal, and null-arm
  support.
- `scripts/benchmarks/instruction-deltas.py` runs alternating saved arms under
  callgrind, verifies timing-stripped output digests, computes quiet sums and
  leave-one-out null spread, writes `artifacts/instruction-deltas.md`, and
  gates on regressions above the measured noise floor. It validates scenario
  names before touching profile paths, refuses comparisons whose excluded noisy
  methods exceed the 5% material-share limit, and gates an all-method total
  delta (including excluded methods) against the regression threshold plus the
  observed baseline total spread.
- New `.github/workflows/instruction-count.yml` runs nightly and on manual
  dispatch, restores the last successfully measured `main` build from Actions
  cache as arm A (falling back to a null arm until one exists), can build a
  supplied `baseline_ref` as arm A, only saves a new baseline after a passing
  run, and uploads the delta report and pruned profile caches.
- Added valgrind to the devcontainer, documented the harness in
  `scripts/benchmarks/README.md`, added measured spread/MDE/positive-control
  evidence in `docs/performance/noise-floor.md`, updated `docs/README.md`,
  `docs/Performance.md`, `scripts/README.md`, and removed the completed #248
  queue item from `PLAN.md`.

## Review follow-ups

- Excluded noisy methods can no longer hide a regression: the report shows
  their instruction share, more than 5% fails as `NOISY`, and a separate
  all-method total-delta gate includes excluded methods with the observed
  baseline total spread added to the regression limit. The self-test covers a
  doubled excluded method whose quiet-sum delta is zero.
- Scenario names are validated against the four supported names before any
  profile path is resolved or deleted; path-like and absolute names fail before
  touching the arms directory. Self-test and a direct `../arms` invocation
  confirm the arms stay intact.
- The scheduled workflow compares against the last successfully measured `main`
  build restored from Actions cache and only saves the new baseline after a
  passing run; it cannot skip an earlier regression via `HEAD^`. Explicit
  `baseline_ref` values must build (or fail), a same-HEAD ref is rejected, and
  null-arm fallbacks are explicitly marked in the report with regression gates
  report-only.
- `ab-arms.py` now samples `/proc/stat` over each child interval and subtracts
  the child's own CPU share, rather than sampling before startup, and the
  unsupported folder-verb `train` example was removed. It sets
  `DOTNET_ROLL_FORWARD=Major` for the net8.0 runner, guards `fcntl` behind a
  platform import fallback, opens the system-temp lock only when locking is
  enabled, and self-tests 35 cases.
- `count-instructions.py` keeps the jitdump ELF machine type and selects
  x86-64 or AArch64 objdump options instead of always decoding x86-64, guards
  the x86 self-test bytes by host architecture, and rejects an empty JIT
  summary with no `FullOpts` compile rows.
- The workflow restores candidate and baseline projects with
  `--locked-mode` only, `--runs` must be at least the four-run quiet baseline
  floor, and the scheduled lane uses a durable `instruction-count-baseline`
  branch commit as arm A and advances it only after a passing scheduled run;
  manual null-arm runs never advance the baseline, and missing/evicted baseline
  state fails closed instead of silently bootstrap-passing. The recorded
  Markdown gate command names the actual `--files` arguments used, and the
  scenario runner roll-forward override treats an empty environment value as
  unset.
- Native instructions have a separate regression gate (0.50% regression plus
  0.50% measured native allowance; observed baseline native spread ≤0.472%) and
  native baselines above 5% spread are refused. Null-arm mode gates candidate
  stability instead of skipping checks, empty held-out quiet sums return
  infinite spread and render as noisy without dividing by zero, and `ab-arms.py`
  scores the runner's scenario elapsed time while retaining process wall time
  for diagnostics (35/35 self-test cases).

## Evidence

### Noise floor

Protocol: four baseline runs plus one null-arm candidate run per scenario under
callgrind on identical saved binaries, Linux x64 devcontainer, Valgrind 3.19.0,
.NET 10 runtime rolled forward from net8.0 target, 2026-12-14.

| Scenario | Baseline median | Null-arm candidate | Delta | Baseline spread | Null-arm spread | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,765,043 | 12,765,043 | +0.000% | 0.0000% | 0.0191% | equal | PASS |
| `OneResultCall` | 21,356,976 | 21,356,976 | +0.000% | 0.0000% | 0.0090% | equal | PASS |
| `CoroutineResume` | 17,407,344 | 17,407,344 | +0.000% | 0.0000% | 0.0000% | equal | PASS |
| `TableGetSet` | 42,539,675 | 42,541,506 | +0.004% | 0.0000% | 0.0000% | equal | PASS |

Worst observed null-arm spread: 0.0191%. Noise gate 0.10%; regression gate
0.50% quiet-sum delta. `ab-arms.py` null arm on the same binary reported equal
digests and a 2.3% wall-clock pair-median difference, which is why instruction
counts, not wall clock, are the gate.

### Deliberate regression positive control

A temporary `RegressionProbe()` loop added to `ExecIncr` in candidate arm B
keeps the result JSON identical (output digests equal) and adds hot
instructions. Running the same command with `--enforce` produced:

| Scenario | Baseline median | Candidate median | Delta | Outputs | Gate |
| --- | ---: | ---: | ---: | --- | --- |
| `ExecIncr` (probe) | 12,765,043 | 13,021,937 | +2.012% | equal | **REGRESSION** |

The `--enforce` command exited 1 with the gate failure
`ExecIncr: candidate is 2.0125% above baseline, over the 0.5000% gate`; the
probe was removed before committing.

### Script self-tests

- `python3 scripts/benchmarks/count-instructions.py --self-test` — passed
  (attribution, call edges, quiet-sum noise filtering, jitdump annotation,
  MinOpts fallback detection, method-table address normalization).
- `python3 scripts/benchmarks/ab-arms.py --self-test` — 35 of 35 cases passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.

## Validation

- `dotnet restore src/NovaSharp.sln --locked-mode` — passed with the new
  project's lock file.
- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 17,162 passed, 0 failed, 0 skipped.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  built with the unchanged runtime payload.
- `python3 scripts/quality/test_build_gates.py` — 16 tests passed.
- `./scripts/quality/analyzer-report.sh` — analyzer manifest passed with all 14
  projects (17 analyzers, 49.1s analyzer time, 177.3s build, 28% share).
- `python3 scripts/benchmarks/count-instructions.py --self-test`,
  `python3 scripts/benchmarks/ab-arms.py --self-test` (35/35), and
  `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed after
  the review follow-ups.
- Re-evaluated the stored four-run/noise profile caches after the noise-gate
  changes: all four scenarios `PASS`, total deltas −0.154% to +0.012%, excluded
  share 0.052%–2.837%, and the stored +2.012% regression still reports
  `REGRESSION`.
- `python3 scripts/ci/format_markdown.py --check --files docs/performance/noise-floor.md docs/Performance.md docs/README.md scripts/README.md scripts/benchmarks/README.md`
  and `python3 scripts/ci/check_markdown_links.py --files docs/performance/noise-floor.md docs/Performance.md docs/README.md scripts/README.md scripts/benchmarks/README.md`
  — passed; `actionlint`/`yamllint` on the new workflow — passed; plan
  hygiene, spelling, naming, namespace, and VM hot-path allocation guards —
  passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown format/links,
  doc/naming/spelling audits, tooling consistency, plan hygiene, suppressions,
  YAML lint, actionlint, skill index, Liquid check).
- Lua comparison corpus — not run: no Lua, runtime, or interop behavior changed.

## Residual

- Each callgrind profile takes about 20 seconds locally because managed runtime
  startup dominates simulated native instructions; the nightly lane runs 20
  profiles (~7 minutes local, faster on GitHub runners).
- `ab-arms.py` remains available for wall-clock questions, but its host-noise
  floor cannot resolve small changes; use instruction counts for the regression
  gate.
- Deep quality lane ([#250](https://github.com/Ambiguous-Interactive/NovaSharp/issues/250))
  and official-suite extraction ([#251](https://github.com/Ambiguous-Interactive/NovaSharp/issues/251))
  remain next in the Wave 1 queue.
