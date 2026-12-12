# Session 278 — compact instruction and identifier storage

This session followed the A6 cold-load allocation cluster in
[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401) and
[#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409). It
rejected a contiguous struct instruction store on measured growth cost and kept
two smaller storage wins that need no dispatch change.

## Backlog and CI review

- Open issues: 125 across three cursor pages (50 + 50 + 25,
  `hasNextPage: false`). No open pull requests. `main` CI was green on
  `5bc23763` (CSharpier, Tests, Benchmarks, Pages).
- The next measured slice was [#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409):
  `Instruction` objects were 31–35% of `Large` cold-load allocations.

## Rejected prototype — contiguous struct instruction store

The prototype converted `Instruction` to an 80-byte struct stored in a
contiguous `InstructionBuffer`, replaced emit returns with address handles, and
changed VM helpers to `in Instruction`. Focused ByteCode, Processor, binary-dump,
and coroutine suites passed. It was rejected because cold-load engines retain all
chunks compiled into one `ByteCode`; growing the contiguous buffer reallocates
and copies every earlier instruction:

| Probe | Result |
| --- | ---: |
| `Large` cold compile, 500 compiles in one engine | 20.2 MB/load, 8.5 ms/load |
| Same workload, class instructions | 355 KB/load, ~0.6 ms/load |

The global-array layout needs chunk-local or paged storage before it can be
retried; a paged dispatch was not attempted in the remaining session budget.
The prototype branch is `perf/session-278-instruction-storage` (WIP commit
`f83a04cb`) and is not merged.

## Retained changes

- `Instruction` keeps the read-index string hash in the otherwise unused
  `NumVal2` operand (`Index`/`IndexN`/`IndexL`), removing the dedicated
  `StringKeyHash` field. Write-index opcodes still compute their hash on demand
  because their numeric operands are live. Instruction size is 96 → 88 bytes.
- `SymbolRefExpression` stored a 40-byte `Token` for the const-assignment error
  but only needed its five position fields. It now stores those five integers and
  reconstructs the name token only when the error is raised; the class is
  80 → 56 bytes.
- `FunctionDefinitionStatement` had the same stored-token pattern and received
  the same compaction.
- Added `ForLoopConstVariableTUnitTests.ConstAssignmentErrorReportsTheNameTokenLocation`
  and the extracted `ConstAssignmentErrorReportsTheNameTokenLocation.lua`
  fixture (corpus 2,222 → 2,223) to pin the reconstructed token metadata.

## Measurements

`scratch/A6Probe`, `Large`, Lua 5.4, cache-disabled compile, alternating
`main` (`5bc23763`) and branch binaries in one session:

| Probe | `main` | branch | Δ |
| --- | ---: | ---: | ---: |
| A6Probe allocated bytes/load | 355,124 | 337,868 | −4.9% |
| Pinned paired compile CPU median (6 pairs, 1,000 loads) | 717.5 µs | 704.0 µs | −1.9% |

Official A6 driver, Lua 5.4, `--target-seconds 0.5 --passes 3`:

| Build | NovaSharp µs/load | Reference µs/load | Ratio | Allocated B/op |
| --- | ---: | ---: | ---: | ---: |
| `5bc23763` worktree | 494.23 | 51.06 | 9.68x | 447,355 |
| branch | 474.37 | 53.46 | 8.98x | 430,148 |

The allocation result is deterministic (−3.85%). Compile-time evidence is
host-load sensitive; the pinned A6Probe pairs and this official pair both favor
the branch, but the full-suite rerun still reports 5.3 (16.7x) and 5.5 (10.9x)
misses driven by reference `load` variance.

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings.
- `./scripts/test/quick.sh --full` — 17,060 passed, 0 failed.
- Lua corpus: 5.1 (1,121/1,121), 5.2 (914/914), 5.3 (1,137/1,137), and
  5.5 (1,336/1,336) comparable fixtures match. Lua 5.4 shows only the two known
  devcontainer 5.4.4 reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 scripts/benchmarks/measure-a6-exit.py --target-seconds 0.5 --passes 3`
  — full-suite allocations 426,870–430,148 B/op (7.39–7.45x below baseline);
  report at `artifacts/a6-exit/session278-final-all.md`.
- `./scripts/packaging/build-unity-package.sh` — netstandard2.1 package builds.
- fib(30), Hanoi, and `TableStringKeyLookup` CPU pairs are within host noise; the
  change is compile-side and adds no new dispatch branch for non-index opcodes.

## Residual

- [#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409) remains
  open. `Instruction` is still an 88-byte class; the 40% instruction-byte target
  needs a growth-free contiguous/paged layout or per-function instruction
  buffers. The rejected prototype evidence is recorded above.
- Parser-side `Node`/`Chain` and `SymbolRef[]` allocation clusters remain in
  [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).
