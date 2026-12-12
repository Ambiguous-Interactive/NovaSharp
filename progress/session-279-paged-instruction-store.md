# Session 279 — paged struct instruction storage

This session retries the A6 instruction-storage slice that session 278 rejected,
this time with growth-free paged storage and a chunk-level literal pool. It
follows [#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409)
under [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Backlog and CI review

- Open issues: 125 across two cursor pages (100 + 25,
  `hasNextPage: false`, confirmed on the final page). No open pull requests.
  `main` CI was green on `0e4bef9d` (CSharpier, Tests, Benchmarks, Pages).
- Highest gameplay-impact open issues remain the host-process crashes and
  silent semantic differences: recursive `__tostring` through
  `string.format` ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), and
  the CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)).
  This session keeps the planned A6 performance slice because it is the active
  `PLAN.md` milestone; those parity bugs remain queued.
- Session 278's WIP branch (`perf/session-278-instruction-storage`) was checked
  for carry-forward. Its contiguous `InstructionBuffer` is the rejected
  prototype described below; no work was merged from it.

## Why the prototype regressed

Session 278's contiguous buffer resized by doubling a single array. Cold-load
engines retain every chunk compiled into one `ByteCode`, so each resize copied
all earlier instructions; a 500-compile batch measured 20.2 MB/load. The
instruction itself was also 80 bytes because it still embedded a `LuaValue`.

This session uses two independent fixes:

- **Paged, never-copied instruction storage.** `InstructionStore` allocates
  8-slot pages on demand; appending past a page boundary allocates only the new
  page. Refs are stable for the chunk's lifetime.
- **Chunk-level literal pool.** `Instruction` keeps `int ValueIndex` (-1 means
  no value). A paged `InstructionValue` store carries the 24-byte `LuaValue`
  outside the instruction. Read-index string hashes stay in `NumVal2` as in the
  session 278 layout; write-index hashes are computed on demand, as before, so
  non-index string literals pay no hash cost.

## Design

- `Instruction` is a 48-byte value type: opcode, `NumVal`, `NumVal2`,
  `ValueIndex`, `SymbolRef`, `SymbolRef[]`, `string Name`, and `SourceRef`
  (was an 88-byte class).
- `ByteCode` emits and patches through a 16-byte `InstructionRef` handle
  (`ByteCode` + index); parser call sites keep the same `NumVal`/`SymbolList`
  updates.
- The dispatch loop holds `ref readonly Instruction` and all opcode helpers take
  `in Instruction`, so the VM never copies the 48-byte value per opcode.
- `GetValueAt` is the only extra indirection on the `Literal` path. `Index`
  reads the precomputed hash from `NumVal2`; `IndexSet` computes a string-key
  hash once per execution.
- The binary dump format is unchanged: values are serialized from the pool and
  rehashed when read, so existing chunk round-trip and rejection behavior is
  preserved.
- Instruction pages and constant pages are plain arrays; no `unsafe`, no
  runtime-specific APIs, and no new Unity surface. `Script` memory statistics use
  page counts instead of `List.Capacity`.

## Measurements

`scratch/A6Probe` (`Large`, Lua 5.4, cache-disabled compile, 300 loads, same
session, alternating engines):

| Probe | `main` (`0e4bef9d`) | branch | Δ |
| --- | ---: | ---: | ---: |
| Total allocated B/load | 335,080 | 274,684 | −18.0% |
| `Instruction` B/load (sampled) | 85,333 | 48,000 | −43.8% |
| Instruction count | 1,110 | 1,110 | — |
| Instruction stream bytes (`count × size`) | 97,680 (`88 B`) | 53,280 (`48 B`) | −45.5% |
| Instruction page bytes allocated | 97,680 | 53,376 | −45.4% |

Official A6 driver, Lua 5.4, `--target-seconds 0.3 --passes 2` (partial version
filter, so not a full exit run):

| Build | NovaSharp µs/load | Reference µs/load | Ratio | Allocated B/op |
| --- | ---: | ---: | ---: | ---: |
| `0e4bef9d` worktree | — | — | — | 432,886 |
| branch | — | — | — | 368,383 |

The allocation drop is −14.9% in the official driver, matching the probe. The
baseline CPU rows from that run were discarded because corpus extraction was
running concurrently; the clean CPU pairs below are the evidence. A6Probe
per-version `Large` allocations (300 loads, same session):

| Version | `main` B/load | branch B/load | Δ |
| --- | ---: | ---: | ---: |
| 5.1 | 329,180 | 275,119 | −16.4% |
| 5.2 | 328,084 | 274,023 | −16.5% |
| 5.3 | 328,084 | 274,023 | −16.5% |
| 5.4 | 328,084 | 274,023 | −16.5% |
| 5.5 | 328,084 | 274,023 | −16.5% |

CPU pairs (`CpuProbe`, pinned to two cores, best of five to seven rounds,
alternating engines):

| Runtime | Scenario | `main` | branch | Δ |
| --- | --- | ---: | ---: | ---: |
| default tiered | FibonacciRecursive (median of 3 runs) | 288.1 ms | 289.4 ms | +0.5% |
| default tiered | TowerOfHanoi (median of 3 runs) | 4.70 ms | 4.72 ms | +0.6% |
| no tiering | FibonacciRecursive (median of 3 runs) | 292.9 ms | 294.4 ms | +0.5% |
| no tiering | TowerOfHanoi (median of 3 runs) | 4.65 ms | 4.67 ms | +0.3% |

The final tiered pairs are within 0.6% of baseline and the deterministic no-tier
pairs within 0.5%; no consistent fib/Hanoi regression was observed.

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings.
- `./scripts/test/quick.sh --full` — 17,073 passed, 0 failed (includes the new
  fixture-backed test, both storage tests, and the undump index round-trip).
- Fixture statuses: 5.1 1,113/236, 5.2 910/178, 5.3 1,100/292, 5.4
  1,229/302 NovaSharp vs 1,227/304 reference, 5.5 1,280/314; every version
  matches except the two known devcontainer 5.4.4 reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`). Output comparison after
  normalization is clean on 5.1/5.2/5.3/5.5 and reports only those two 5.4
  mismatches.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,223
  snippets extracted; the new fixture is included and its curated header
  survived.
- `./scripts/packaging/build-unity-package.sh` — netstandard2.1 package builds.

## Residual

- The cold-load first-run gap remains
  [#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404); this
  change is compile/allocation-side.
- Parser-side `SymbolRefExpression`, operator-chain nodes, and
  `AssignmentTarget` remain the next allocation cluster in
  [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401).
- `Instruction` could shrink to 40 bytes with a line-range table, but that
  broadens debugger work; the current 45.5% instruction-byte reduction clears
  the #409 target without it.
- Paged storage rounds a tiny chunk up to one 384-byte instruction page plus
  one 192-byte value page; page directories allocate lazily, so an empty
  `ByteCode` pays no page cost. A one-instruction script still retains more
  per-chunk storage than the old list, but `Large` cold loads and the A6
  allocation gate are dominated by chunks with hundreds of instructions.
