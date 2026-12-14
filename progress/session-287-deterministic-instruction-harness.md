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
  dispatch, builds arm A from the durable `instruction-count-baseline` branch
  commit with its own pinned SDK when needed (marked bootstrap null arm only
  when the branch does not yet exist; query/build errors fail closed), can build
  a supplied `baseline_ref` as arm A, advances the baseline branch only after a
  passing scheduled run, and uploads the delta report and pruned profile caches.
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
- The scheduled workflow builds the baseline from the durable
  `instruction-count-baseline` branch commit and advances that branch only after
  a passing scheduled run; it cannot skip an earlier regression via `HEAD^`.
  Explicit `baseline_ref` values must build (or fail), a same-HEAD ref is
  rejected, and bootstrap/manual null arms are explicitly marked in the report
  with regression gates report-only.
- `ab-arms.py` now samples `/proc/stat` over each child interval and subtracts
  the child's own CPU share, rather than sampling before startup, and the
  unsupported folder comparison mode and `train` example were removed. It sets
  `DOTNET_ROLL_FORWARD=Major` for the net8.0 runner, guards `fcntl` behind a
  platform import fallback, opens the system-temp lock only when locking is
  enabled, disables tiering/PGO, warms scenarios with `--warmup`, verifies
  `FullOpts` JIT summaries, and self-tests 33 cases.
- `count-instructions.py` keeps the jitdump ELF machine type and selects
  x86-64 or AArch64 objdump options instead of always decoding x86-64, guards
  the x86 self-test bytes by host architecture, and rejects an empty JIT
  summary with no `FullOpts` compile rows.
- The workflow restores candidate and baseline projects with
  `--locked-mode` only, `--runs` must be at least the four-run quiet baseline
  floor, and the scheduled lane uses a durable `instruction-count-baseline`
  branch commit as arm A and advances it only after a passing scheduled run;
  manual null-arm runs never advance the baseline, a missing branch runs a
  marked bootstrap null arm and creates the branch only after passing, and
  query/fetch/build errors fail closed. The baseline build runs from its
  worktree using its own pinned SDK, installed from the baseline `global.json`
  when it differs from the candidate, and each copied arm's runtimeconfig is
  pinned to the exact runtime version from its own SDK with roll-forward
  disabled so both arms execute on their intended runtimes.
  The recorded Markdown gate command names the actual `--files` arguments used,
  and the scenario runner roll-forward override treats an empty environment
  value as unset.
- Native instructions have a separate regression gate (0.50% regression plus
  0.50% measured native allowance; observed baseline native spread ≤0.4711%) and
  native baselines above 5% spread are refused. A quiet-sum rise only triggers
  the regression gate when the all-method total delta also exceeds the shared
  regression threshold, so instruction transfers between excluded and quiet
  methods (such as JIT inlining) do not cause false regressions. Null-arm mode
  gates candidate stability instead of skipping checks, empty held-out quiet
  sums return infinite spread and render as noisy without dividing by zero,
  profile cleanup rejects work directories overlapping saved arms, and
  `ab-arms.py` scores the runner's scenario elapsed time while retaining process
  wall time for diagnostics, disables tiering/PGO, passes the runner's
  `--warmup` flag, and verifies FullOpts summaries (33/33 self-test cases).

## Evidence

### Noise floor

Protocol: four baseline runs plus one null-arm candidate run per scenario under
callgrind on identical saved binaries, Linux x64 devcontainer, Valgrind 3.19.0,
.NET 10 runtime rolled forward from net8.0 target, 2026-12-14.

| Scenario | Baseline median | Null-arm candidate | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded share | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,763,918 | 12,763,918 | +0.000% | +0.011% | +0.235% | 0.0000% | 0.0000% | 0.194% | equal | PASS |
| `OneResultCall` | 21,356,992 | 21,357,207 | +0.001% | +0.015% | +0.100% | 0.0000% | 0.0005% | 1.173% | equal | PASS |
| `CoroutineResume` | 17,406,099 | 17,406,099 | +0.000% | −0.145% | −0.001% | 0.0000% | 0.0111% | 2.847% | equal | PASS |
| `TableGetSet` | 42,538,556 | 42,538,556 | +0.000% | −0.005% | −0.208% | 0.0000% | 0.0003% | 0.060% | equal | PASS |

Worst observed null-arm spread: 0.0111%; worst native baseline spread:
0.4711%. Noise gate 0.10%; regression gate 0.50% quiet-sum delta.
`ab-arms.py` null arm on the same binary reported equal digests and a 2.3%
wall-clock pair-median difference, which is why instruction counts, not wall
clock, are the gate.

### Deliberate regression positive control

A temporary `RegressionProbe()` loop added to `ExecIncr` in candidate arm B
keeps the result JSON identical (output digests equal) and adds hot
instructions. Running the same command with `--enforce` produced:

| Scenario | Baseline median | Candidate median | Delta | Outputs | Gate |
| --- | ---: | ---: | ---: | --- | --- |
| `ExecIncr` (probe) | 12,763,918 | 13,020,169 | +2.008% | equal | **REGRESSION** |

The `--enforce` command exited 1 with the gate failure
`ExecIncr: candidate is 2.0076% above baseline, over the 0.5000% gate`; the
probe was removed before committing.

### Script self-tests

- `python3 scripts/benchmarks/count-instructions.py --self-test` — passed
  (attribution, call edges, quiet-sum noise filtering, jitdump annotation,
  MinOpts fallback detection, method-table address normalization).
- `python3 scripts/benchmarks/ab-arms.py --self-test` — 33 of 33 cases passed.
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
  `python3 scripts/benchmarks/ab-arms.py --self-test` (33/33), and
  `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed after
  the review follow-ups.
- Re-ran the four-scenario four-baseline/null-arm measurement with the final
  runner: all four scenarios `PASS`, worst null spread 0.0111%, total deltas
  −0.145% to +0.015%, excluded share 0.060%–2.847%, and the re-run deliberate
  probe measured +2.008% quiet-sum / +2.053% total delta and reported
  `REGRESSION` with `--enforce` exiting 1.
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
