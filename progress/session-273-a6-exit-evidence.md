# Session 273 — A6 exit measurement and cold-load bottleneck

PLAN item: A6/A7 string and cold-load exit gates. Closes
[#399](https://github.com/Ambiguous-Interactive/NovaSharp/issues/399); the
cold-load gap is tracked in
[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).

Pull request: [#402](https://github.com/Ambiguous-Interactive/NovaSharp/pull/402).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues and 22 on the second
page, whose `hasNextPage` was false: 122 in all. There were no open pull
requests. `main` at `1fb8af35` was green: Tests, Benchmarks, CSharpier, and pages
passed on push.

Session 272 left the A6/A7 line at "string gates measured ad hoc; cold-load and
allocation gates not repeatable" ([#399](https://github.com/Ambiguous-Interactive/NovaSharp/issues/399)).
Before changing code, the existing probes were reproduced. The first cold-load
numbers were about 1.5 ms and 19–24x native, but those probes warmed up for only
20 loads; the tiered JIT had not promoted the compiler helpers. Warming for
1.5–2 s dropped the same compile to about 0.65 ms and cut the string ratios from
6–17x to 1.7–2.9x. That is the same trap documented in
[CPU A/B Probes](../docs/Performance.md#cpu-a-b-probes); the new suite warms the
reused-engine NovaSharp path for 2 s, runs an unmeasured settling round at the
calibrated iteration count, and takes the best of five rounds. Reference Lua also
takes the best of five rounds; the fresh-engine allocation sample is one
200-iteration round without settling.

## Slice

- **Shared workloads.** `ScriptScenario.StringMixed` adds a mixed
  `gmatch`/`format`/`table.concat`/`gsub` script to the comparison corpus. The
  existing `StringPatternOps`, `StringFormat`, and `StringConcatChains` scenarios
  stay the other three A6 workloads, and cold-load chunks come from the shared
  `LuaScriptCorpus` used by `ScriptLoadingBenchmarks`.
- **C# runner.** `A6ExitRunner` exports the workloads and measures NovaSharp with
  `Process.TotalProcessorTime` after calibration, settling, and five rounds.
  String runs reuse one compiled chunk. Cold-load runs rotate a fresh engine every
  64 compiles so retained sources and bytecode stay bounded; engine construction
  is outside the timed region. Fresh-engine allocations are recorded separately
  for the historical 5x gate. Results are emitted as camel-case JSON for the
  driver.
- **Python driver.** `scripts/benchmarks/measure-a6-exit.py` discovers reference
  Lua 5.1–5.5, builds and exports once, measures both engines with the same
  workload files, and reports pass/fail for the 3x string, 10x cold-load, and 5x
  allocation gates. Export writes a workload manifest, and the driver records
  first-run wall time for the Medium/Large corpora as report-only evidence. `--passes` alternates version and engine order and reports
  the median of paired per-pass ratios, which matters on this bursty WSL2 host.
  `--enforce` requires all five reference versions for an unfiltered run.
  `--no-pgo`
  repeats with `DOTNET_TieredCompilation=0`; `--enforce` makes misses fail.
- **Docs and guidance.** `docs/Performance.md` records the evidence and the one
  remaining bottleneck; `scripts/README.md` and
  `scripts/benchmarks/README.md` document the new entry point.

## Measurements

Host: Intel Core Ultra 9 285K, WSL2 Linux 6.18.58.1, 16 logical CPUs, net8.0.
Three full-suite passes at 0.5 s per round, alternating version/engine order,
median of paired per-pass ratios, pinned to two CPUs, default tiered/PGO runtime.
The `os.clock()` reference driver measures inside the Lua process; NovaSharp uses
`Process.TotalProcessorTime`. Host load was bursty, so the paired medians are
reported and the ranges below are approximate.

### String-heavy workloads (gate ≤3x)

| Workload             | 5.1  | 5.2  | 5.3  | 5.4  | 5.5  |
| -------------------- | ---: | ---: | ---: | ---: | ---: |
| `StringPatternOps`   | 1.73 | 1.57 | 1.14 | 1.65 | 1.65 |
| `StringFormat`       | 2.20 | 2.07 | 2.16 | 1.97 | 2.01 |
| `StringConcatChains` | 1.12 | 1.56 | 2.47 | 2.41 | 2.03 |
| `StringMixed`        | 2.55 | 2.47 | 2.55 | 2.78 | 2.87 |

All 20 cells pass; the worst is `StringMixed` at 2.87x.

### Cold load (gate ≤10x, `Large` gated)

| Version | Reference Lua us/load | NovaSharp us/load | Ratio | Gate  |
| ------- | --------------------: | ----------------: | ----: | ----- |
| 5.1     |                 61.70 |            692.68 | 11.16x | MISS |
| 5.2     |                 65.02 |            689.85 | 10.42x | MISS |
| 5.3     |                 41.61 |            688.90 | 16.47x | MISS |
| 5.4     |                 54.33 |            712.40 | 13.31x | MISS |
| 5.5     |                 49.51 |            693.57 | 14.01x | MISS |

Context rows: Tiny 12.0–17.5x, Small 9.9–12.5x, Medium 11.2–14.8x. The host noise
shows up most clearly in Tiny, where a 0.4 µs reference load makes the ratio
sensitive to a few tenths of a microsecond.

### Cold-load allocations (gate ≥5x below baseline)

Fresh engine + cache-disabled compile, compared with the 2025-12-06 container
`CompileOnly` Large row (3,179,074 B/op):

| Version | NovaSharp B/op | Reduction | Gate |
| ------- | -------------: | --------: | ---- |
| 5.1     |        441,360 |     7.20x | PASS |
| 5.2     |        440,931 |     7.21x | PASS |
| 5.3     |        441,277 |     7.20x | PASS |
| 5.4     |        443,828 |     7.16x | PASS |
| 5.5     |        443,584 |     7.17x | PASS |

### Cold-load first run (report only)

| Version | Medium native us | Medium NovaSharp us | Medium ratio | Large native us | Large NovaSharp us | Large ratio |
| ------- | ---------------: | ------------------: | -----------: | --------------: | -----------------: | ----------: |
| 5.1     |             4474 |               53147 |       11.88x |           99787 |             948761 |       9.52x |
| 5.2     |             5300 |               52873 |        9.92x |          115119 |             950511 |       8.26x |
| 5.3     |             4495 |               51641 |       11.61x |           99236 |             967449 |       9.81x |
| 5.4     |             3851 |               51231 |       13.30x |           82219 |             985612 |      11.99x |
| 5.5     |             3782 |               55686 |       14.73x |           84637 |            1038993 |      12.28x |

First-run wall time after a fresh compile; engine construction and compilation
are outside the timed region. The ratios are dominated by execution cost, not
compilation, and are report-only for the A6/A7 gate.

### No-PGO spot check (5.4)

`DOTNET_TieredCompilation=0` reproduced the cold-load miss (14.69x) but widened
the string ratios to 3.62x (`StringFormat`) and 4.08x (`StringMixed`); the
production tiered run passes both. Per the exit-gate rule this is recorded as a
measurement-protocol difference, not a production regression.

## Bottleneck

The Large compile allocates 339 KB/op. Sampling attributes 88.5 KB (26%) to about
900 `Instruction` class instances, 29.75 KB (8.8%) to `SymbolRefExpression`,
15.25 KB to strings, 11.5 KB to operator-chain `Node` objects, 10 KB to
`AssignmentTarget`, and 8 KB to `SourceRef`. Removing the expression-list pool
in favor of capacity-4 plain lists measured about 7% (within run noise) and
allocated 1% more, so it was reverted instead of landed as churn. The next
measured slice is ref-returning instruction storage plus a struct `Instruction`;
the detail and acceptance criteria are in
[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).

## Review hardening

The first OpenAI review found three actionable harness issues; all are fixed and
the evidence was recaptured with the corrected protocol:

- **Fewer native rounds.** The reference drivers took the best of three rounds
  while NovaSharp took five, which biased ratios toward NovaSharp. Both engines
  now take the best of five rounds.
- **Partial enforced coverage.** `--enforce` could pass when only one reference
  version was installed. An unfiltered enforced run now requires Lua 5.1–5.5;
  an explicit `--native-versions` or `--lua-cmd` selection reports partial
  coverage instead.
- **Stale workload files.** Export writes a manifest and the driver reads only
  those names, so an older file in the output directory cannot be measured as a
  workload with no NovaSharp counterpart. Export no longer deletes directories.
- **Bounded cold-load state.** Each cache-disabled compile retains its source and
  bytecode in the engine. Cold samples now rotate a fresh engine every 64 compiles
  (construction outside the timed region) instead of growing one heap across the
  whole run, which had inflated later samples and GC pressure.
- **Clock resolution.** `--target-seconds` must be at least 0.1, non-positive
  reference rounds are rejected, and zero-duration cold rounds raise instead of
  passing.
- **Requested-version coverage.** An explicit `--native-versions` list must
  resolve every requested version; filtered reports are labeled partial, and
  `--enforce` rejects partial coverage.
- **Ambient runtime settings.** The driver sets `DOTNET_TieredCompilation` and
  `DOTNET_TieredPGO` explicitly for both protocols, so inherited environment
  variables cannot silently change the reported runtime.
- **First-run evidence.** The runner now also records the wall time of the first
  execution after a fresh cache-disabled compile (Medium and Large corpora) and
  the report includes the native comparison. This completes the #399
  compile/first-run/allocation evidence set.
- **Noisy host ratios.** The suite now alternates version/engine order across
  passes and reports the median of paired per-pass ratios instead of combining
  independent minima; the recorded tables use that protocol.

## Verification

- **Full TUnit suite.** 17,048 passed, 0 failed (`./scripts/test/quick.sh`).
- **Build.** `./scripts/build/quick.sh --all` succeeded with 0 warnings.
- **Harness.** `python3 scripts/benchmarks/measure-a6-exit.py --target-seconds 0.5 --passes 3`
  produced the tiered report on reference Lua 5.1–5.5; the
  `--no-pgo --native-versions 5.4` spot check covered only Lua 5.4. Every run
  executed all 4 string workloads and 4 cold-load chunks without a script error.
- **Harness tests.** `python3 scripts/benchmarks/test_measure_a6_exit.py` passed
  (3 tests covering median aggregation, paired ratios, and JSON-safe pass records).
- **Formatting and hygiene.** `pre-commit.sh`, CSharpier, PLAN hygiene, and the
  Markdown link check passed. The naming audit log gained the new type; the
  documentation audit log is unchanged after adding XML docs.
- **Unity.** `bash scripts/packaging/build-unity-package.sh` built the package;
  this slice changes no runtime or Unity source.
- **Allocation gate.** The existing hot-path allocation budgets are untouched
  and passed on all five Lua versions.

## Follow-ups

- [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401) tracks
  the cold-load compile gap, including the instruction-storage, parser, and
  fixed-overhead slices.
- A dedicated harness test now covers pairing/aggregation and the pass-record
  JSON shape; a full end-to-end harness run remains the integration gate.
- [#403](https://github.com/Ambiguous-Interactive/NovaSharp/issues/403) adds
  `StringMixed` to the benchmark CI matrix after the Phase A0 baseline is
  refreshed; the PR keeps the existing matrix so the new scenario cannot fail
  the baseline shape gate before it has a row.
- [#118](https://github.com/Ambiguous-Interactive/NovaSharp/issues/118) remains
  the cached-compilation RCA; the exit suite now gives it a reproducible
  cold-load baseline.
