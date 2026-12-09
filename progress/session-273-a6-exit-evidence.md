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
[CPU A/B Probes](../docs/Performance.md#cpu-a-b-probes); the new suite warms up
for 2 s, runs an unmeasured settling round at the calibrated iteration count, and
takes the best of five rounds.

## Slice

- **Shared workloads.** `ScriptScenario.StringMixed` adds a mixed
  `gmatch`/`format`/`table.concat`/`gsub` script to the comparison corpus. The
  existing `StringPatternOps`, `StringFormat`, and `StringConcatChains` scenarios
  stay the other three A6 workloads, and cold-load chunks come from the shared
  `LuaScriptCorpus` used by `ScriptLoadingBenchmarks`.
- **C# runner.** `A6ExitRunner` exports the workloads and measures NovaSharp with
  `Process.TotalProcessorTime` after calibration, settling, and five rounds.
  String runs reuse one compiled chunk; cold-load runs use a reused engine with
  script caching disabled and also record fresh-engine allocations for the
  historical 5x gate. Results are emitted as camel-case JSON for the driver.
- **Python driver.** `scripts/benchmarks/measure-a6-exit.py` discovers reference
  Lua 5.1–5.5, builds and exports once, measures both engines with the same
  workload files, and reports pass/fail for the 3x string, 10x cold-load, and 5x
  allocation gates. `--passes` alternates version and engine order and keeps the
  best observation per cell, which matters on this bursty WSL2 host. `--no-pgo`
  repeats with `DOTNET_TieredCompilation=0`; `--enforce` makes misses fail.
- **Docs and guidance.** `docs/Performance.md` records the evidence and the one
  remaining bottleneck; `scripts/README.md` and
  `scripts/benchmarks/README.md` document the new entry point.

## Measurements

Host: Intel Core Ultra 9 285K, WSL2 Linux 6.18.58.1, 16 logical CPUs, net8.0.
Three full-suite passes at 0.5 s per round, alternating version/engine order,
best observation per cell, pinned to two CPUs, default tiered/PGO runtime. The
`os.clock()` reference driver measures inside the Lua process; NovaSharp uses
`Process.TotalProcessorTime`. Host load was bursty, so the best observation is
reported and the ranges below are approximate.

### String-heavy workloads (gate ≤3x)

| Workload             | 5.1  | 5.2  | 5.3  | 5.4  | 5.5  |
| -------------------- | ---: | ---: | ---: | ---: | ---: |
| `StringPatternOps`   | 1.66 | 1.66 | 1.22 | 1.57 | 1.61 |
| `StringFormat`       | 2.23 | 1.89 | 2.23 | 1.94 | 2.02 |
| `StringConcatChains` | 1.13 | 1.45 | 2.41 | 2.10 | 2.13 |
| `StringMixed`        | 2.45 | 2.42 | 2.67 | 2.64 | 2.83 |

All 20 cells pass; the worst is `StringMixed` at 2.83x.

### Cold load (gate ≤10x, `Large` gated)

| Version | Reference Lua us/load | NovaSharp us/load | Ratio | Gate  |
| ------- | --------------------: | ----------------: | ----: | ----- |
| 5.1     |                 64.10 |            582.76 | 9.09x | PASS  |
| 5.2     |                 62.66 |            706.56 | 11.28x | MISS |
| 5.3     |                 44.04 |            696.94 | 15.82x | MISS |
| 5.4     |                 55.60 |            648.31 | 11.66x | MISS |
| 5.5     |                 46.89 |            651.25 | 13.89x | MISS |

Context rows: Tiny 5.9–18.9x, Small 5.8–16.3x, Medium 10.7–15.2x. The host noise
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
| 5.4     |        443,878 |     7.16x | PASS |
| 5.5     |        443,638 |     7.17x | PASS |

### No-PGO spot check (5.4)

`DOTNET_TieredCompilation=0` reproduced the cold-load miss (12.36x) but widened
the string ratios to 3.69x (`StringFormat`) and 4.43x (`StringMixed`); the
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

## Verification

- **Full TUnit suite.** 17,048 passed, 0 failed (`./scripts/test/quick.sh`).
- **Build.** `./scripts/build/quick.sh --all` succeeded with 0 warnings.
- **Harness.** `python3 scripts/benchmarks/measure-a6-exit.py --passes 3`
  produced the tiered report and `--no-pgo --native-versions 5.4` produced the
  5.4 spot check; every run executed all 4 string workloads and 4 cold-load
  chunks on reference Lua 5.1–5.5 without a script error.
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
- [#118](https://github.com/Ambiguous-Interactive/NovaSharp/issues/118) remains
  the cached-compilation RCA; the exit suite now gives it a reproducible
  cold-load baseline.
