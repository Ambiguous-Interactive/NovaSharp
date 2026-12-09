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
  String runs reuse one compiled chunk. Cold-load runs create, measure, and dispose
  one engine per 64 compiles so retained sources and bytecode stay bounded;
  engine construction is outside the timed region. Fresh-engine allocations are recorded separately
  for the historical 5x gate. Results are emitted as camel-case JSON for the
  driver.
- **Python driver.** `scripts/benchmarks/measure-a6-exit.py` discovers reference
  Lua 5.1–5.5, builds and exports once, measures both engines with the same
  workload files, and reports pass/fail for the 3x string, 10x cold-load, and 5x
  allocation gates. Export writes a workload manifest, and the driver records
  first-run CPU time for the Medium/Large corpora as report-only evidence.
  `--passes` alternates version and engine order and reports the median of paired
  per-pass ratios, which matters on this bursty WSL2 host. `--enforce` requires
  all five reference versions; partial runs are labeled and rejected. `--no-pgo`
  repeats with tiered compilation and PGO disabled.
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
| `StringPatternOps`   | 1.86 | 1.61 | 1.26 | 1.73 | 1.65 |
| `StringFormat`       | 2.14 | 2.09 | 2.15 | 1.94 | 2.00 |
| `StringConcatChains` | 1.10 | 1.53 | 2.61 | 2.32 | 2.10 |
| `StringMixed`        | 2.75 | 2.48 | 2.51 | 2.83 | 2.84 |

All 20 cells pass; the worst is `StringMixed` at 2.84x.

### Cold load (gate ≤10x, `Large` gated)

| Version | Reference Lua us/load | NovaSharp us/load | Ratio | Gate  |
| ------- | --------------------: | ----------------: | ----: | ----- |
| 5.1     |                 62.97 |            521.59 |  8.45x | PASS |
| 5.2     |                 65.95 |            491.67 |  7.56x | PASS |
| 5.3     |                 41.96 |            578.81 | 15.11x | MISS |
| 5.4     |                 55.79 |            556.99 | 10.06x | MISS |
| 5.5     |                 49.01 |            490.47 | 10.01x | MISS |

Context rows: Tiny 2.3–3.2x, Small 2.5–3.4x, Medium 7.3–10.3x. The host noise
shows up most clearly in Tiny, where a 0.4 µs reference load makes the ratio
sensitive to a few tenths of a microsecond.

### Cold-load allocations (gate ≥5x below baseline)

Fresh engine + cache-disabled compile, compared with the 2025-12-06 container
`CompileOnly` Large row (3,179,074 B/op):

| Version | NovaSharp B/op | Reduction | Gate |
| ------- | -------------: | --------: | ---- |
| 5.1     |        441,411 |     7.20x | PASS |
| 5.2     |        440,571 |     7.22x | PASS |
| 5.3     |        441,315 |     7.20x | PASS |
| 5.4     |        443,876 |     7.16x | PASS |
| 5.5     |        443,636 |     7.17x | PASS |

### Cold-load first run (report only)

| Version | Medium native us | Medium NovaSharp us | Medium ratio | Large native us | Large NovaSharp us | Large ratio |
| ------- | ---------------: | ------------------: | -----------: | --------------: | -----------------: | ----------: |
| 5.1     |             4505 |               52659 |       11.69x |           98884 |             946749 |       9.57x |
| 5.2     |             5351 |               54490 |       10.53x |          117108 |             961190 |       8.21x |
| 5.3     |             4539 |               60386 |       13.30x |           99555 |             986328 |       9.81x |
| 5.4     |             3833 |               52599 |       13.74x |           80808 |             983514 |      12.12x |
| 5.5     |             3820 |               51840 |       13.55x |           84500 |             985669 |      11.37x |

First-run CPU time after a fresh compile; engine construction and compilation
are outside the timed region, and both engines use a fresh state per round. The ratios are dominated by execution cost, not
compilation, and are report-only for the A6/A7 gate.

### No-PGO spot check (5.4)

`DOTNET_TieredCompilation=0` reproduced the cold-load miss (12.58x) but widened
the string ratios to 3.47x (`StringFormat`) and 4.26x (`StringMixed`); the
production tiered run passes both. Per the exit-gate rule this is recorded as a
measurement-protocol difference, not a production regression.

## Bottleneck

After the bounded-state correction, cold load passes on 5.1/5.2 (8.45x/7.56x)
and the 5.4/5.5 Large rows are at 10.06x/10.01x; 5.3 remains 15.11x. The Large
compile allocates 339 KB/op. Sampling attributes 88.5 KB (26%) to about
900 `Instruction` class instances, 29.75 KB (8.8%) to `SymbolRefExpression`,
15.25 KB to strings, 11.5 KB to operator-chain `Node` objects, 10 KB to
`AssignmentTarget`, and 8 KB to `SourceRef`. Removing the expression-list pool
in favor of capacity-4 plain lists measured about 7% (within run noise) and
allocated 1% more, so it was reverted instead of landed as churn. The next
measured slice is ref-returning instruction storage plus a struct `Instruction`;
the detail and acceptance criteria are in
[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).

## Review hardening

Independent reviews found several harness issues; all are fixed and the evidence
was recaptured with the corrected protocol:

- **Fewer native rounds.** The reference drivers took the best of three rounds
  while NovaSharp took five, which biased ratios toward NovaSharp. Both engines
  now take the best of five rounds.
- **Partial enforced coverage.** `--enforce` could pass when only one reference
  version was installed. It now requires Lua 5.1–5.5 and rejects partial
  coverage; filtered reports are labeled with the reason.
- **Stale workload files.** Export writes a manifest and the driver reads only
  those names, so an older file in the output directory cannot be measured as a
  workload with no NovaSharp counterpart. Export no longer deletes directories.
- **Bounded cold-load state.** Each cache-disabled compile retains its source and
  bytecode in the engine. Cold samples now create, measure, and dispose one engine
  per 64 compiles (construction outside the timed region) instead of retaining
  every batch until the round ends, which had inflated later samples and GC
  pressure.
- **Clock resolution.** `--target-seconds` must be at least 0.1, non-positive
  reference rounds are rejected, and zero-duration cold rounds raise instead of
  passing.
- **Requested-version coverage.** An explicit `--native-versions` list must
  resolve every requested version; filtered reports are labeled partial, and
  `--enforce` rejects partial coverage.
- **Ambient runtime settings.** The driver sets `DOTNET_TieredCompilation` and
  `DOTNET_TieredPGO` explicitly for both protocols, so inherited environment
  variables cannot silently change the reported runtime.
- **First-run evidence.** The runner now also records the CPU time of the first
  execution after a fresh cache-disabled compile (Medium and Large corpora) and
  the report includes the native comparison. This completes the #399
  compile/first-run/allocation evidence set.
- **Noisy host ratios.** The suite now alternates version/engine order across
  passes and reports the median of paired per-pass ratios instead of combining
  independent minima; the recorded tables use that protocol.

## Verification

- **Full TUnit suite.** 17,048 passed, 0 failed (`./scripts/test/quick.sh`).
- **Build.** `./scripts/build/quick.sh --all` succeeded with 0 warnings.
- **Harness.** `python3 scripts/benchmarks/measure-a6-exit.py --target-seconds 0.5 --passes 3 --output artifacts/a6-exit/a6-exit-tiered.md`
  produced the tiered report on reference Lua 5.1–5.5; the
  `--no-pgo --native-versions 5.4 --output artifacts/a6-exit/a6-exit-nopgo-5.4.md`
  spot check covered only Lua 5.4. Every run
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
- [#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404) tracks
  the cold-load first-run execution gap measured here (Medium 10.5–13.7x,
  Large 8.2–12.1x native).
- [#403](https://github.com/Ambiguous-Interactive/NovaSharp/issues/403) adds
  `StringMixed` to the benchmark CI matrix after the Phase A0 baseline is
  refreshed; the PR keeps the existing matrix so the new scenario cannot fail
  the baseline shape gate before it has a row.
- [#118](https://github.com/Ambiguous-Interactive/NovaSharp/issues/118) remains
  the cached-compilation RCA; the exit suite now gives it a reproducible
  cold-load baseline.
