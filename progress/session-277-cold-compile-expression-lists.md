# Session 277 — owned expression lists and a rejected call-entry fusion

This session followed Phase A5/A6 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108),
[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401)) and the
entry-binding follow-up in
[#408](https://github.com/Ambiguous-Interactive/NovaSharp/issues/408). It
prototyped the `BeginFn`/`Args` fusion, rejected it on paired CPU evidence, and
kept the measured cold-compile win found while profiling the same workload.

## Backlog and CI review

- Open issues: 125 across three cursor pages (`hasNextPage: false`; the third
  page held 25 items, so pagination was exhausted). No open pull requests.
- `main` CI was green: CSharpier, Tests (17,053), Benchmarks, and Pages all
  succeeded on `478625f8`.
- Priorities were the Phase A5 call path and the A6 cold-load gate
  ([#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401)).
  #408 was the newest call-path follow-up; cold load is the remaining measured
  A6 miss for Lua 5.3–5.5.

## Rejected prototype — fused call entry (#408)

The prototype cached a compile-time `FunctionEntryLayout` on `BeginFn`
(parameter slots, varargs slot, root closers), bound parameters during
`ExecBeginFn`, and made the following `Args` opcode a flag-check no-op. The
layout was built at emit time from the same symbol arrays the bytecode already
uses; loaded dumps rebuilt a parameter-only layout lazily. Focused TUnit
suites (argument binding, binary dump, block scope, debugger stepping,
tail/yield fast paths, close attributes) passed, and no allocation gate moved.

CPU A/B used `scratch/CpuProbe` with `fib(30)` and the 1,000 × `move(4)` Hanoi
workload, pinned to CPUs 5 and 9, alternating base (`478625f8`) and branch
binaries in one session.

| Mode | Pair | fib Δ | Hanoi Δ |
| --- | ---: | ---: | ---: |
| Tiered | 1 | −0.3% | +0.4% |
| Tiered | 2 | +0.0% | −6.6% |
| Tiered | 3 | +2.4% | −3.3% |
| Tiered | 4 | −0.1% | −0.3% |
| `DOTNET_TieredCompilation=0` | 1 | +0.9% | +1.7% |
| `DOTNET_TieredCompilation=0` | 2 | +0.9% | +14.0% |
| `DOTNET_TieredCompilation=0` | 3 | −3.6% | +1.2% |

The signal is noise: three tiered fib pairs are flat and one is slower, while
Hanoi is mixed in both directions. The remaining `ExecArgs` sample time is the
parameter copy itself, which the fusion moves rather than removes. Per the
issue's acceptance rule the prototype was reverted; no host API, bytecode, or
debugger contract changed.

## Cold-load profile and retained change

A `dotnet-trace` sample profile of 2,000 `Large` corpus compilations on Lua 5.4
(`scratch/A6Probe`, script caching disabled) showed the expression-list path
dominating cold compile:

| Sampled leaf frame | Share |
| --- | ---: |
| `GenericPool<__Canon>.RentCore` | 35.7% |
| `List<__Canon>..ctor(IEnumerable)` | 19.5% |
| `GenericPool<__Canon>.Return` | 12.4% |

`Expression.ExprList` and `ExprListAfterFirstExpr` rented a pooled
`List<Expression>`, filled it, then copied it into a new list and returned the
pooled one. The returned list belongs to the AST for the chunk's lifetime, so
the pool instance could never come back; the rent, copy, clear, and return were
pure overhead, including a process-wide pool lock per list. Instruction objects
remain the largest single cold-load allocation at 31–35% of bytes.

The change builds the owned list directly with capacity 4. It removes the pool
round trip and the copy while preserving the exact list contents and order.

### Paired measurement

`scratch/A6Probe` compiled the exported `Large` corpus 500 times per process
with script caching disabled, alternating the `main` and final branch binaries
in one session (host load 12–22 throughout, so only paired deltas are
meaningful).

| Pair | Lua 5.4 base | 5.4 branch | Δ | Lua 5.1 base | 5.1 branch | Δ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 712.0 µs | 684.6 µs | −3.9% | 693.3 µs | 628.2 µs | −9.4% |
| 2 | 664.2 µs | 622.8 µs | −6.2% | 645.8 µs | 634.6 µs | −1.7% |
| 3 | 689.2 µs | 631.2 µs | −8.4% | 653.2 µs | 649.4 µs | −0.6% |
| 4 | 681.1 µs | 639.4 µs | −6.1% | 692.8 µs | 643.6 µs | −7.1% |
| Median | | | **−6.2%** | | | **−4.4%** |

All eight pairs favored the branch. Allocated bytes also dropped: 349,482 →
342,546 B/load on 5.4 and 350,578 → 343,642 B/load on 5.1 (−2.0% each).

### Official A6 same-run check

The A6 driver measured `Large` on the base worktree and the branch in the same
session (`--native-versions 5.4 --target-seconds 0.5 --passes 3`):

| Build | Reference Lua µs/load | NovaSharp µs/load | Ratio | Gate |
| --- | ---: | ---: | ---: | --- |
| `main` worktree | 56.40 | 606.73 | 10.76x | MISS |
| branch | 57.71 | 542.17 | 9.17x | PASS |

An earlier branch capture measured 579.58 µs (10.09x), so 5.4 sits on the gate
and the direction is consistent; 5.1/5.2 still pass. Lua 5.3 (699.55 µs,
15.02x) and 5.5 (639.85 µs, 12.35x) remain misses and need the instruction
storage work in [#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409).

## Verification

- Added `ParserTUnitTests.ExpressionListsPreserveOrderBeyondInitialCapacity`
  (six-expression local declaration and call across Lua 5.1–5.5) and
  `ParserTUnitTests/ExpressionListsPreserveOrderBeyondInitialCapacity.lua`;
  reference Lua 5.1–5.5 print `10 20 30 40 50 60`. The corpus extractor now
  reports 2,222 snippets (was 2,221).
- `./scripts/build/quick.sh --all` — 0 warnings.
- `./scripts/test/quick.sh --full` — 17,058 passed, 0 failed.
- Lua corpus: 5.1, 5.2, 5.3, 5.5 all comparable fixtures match. Lua 5.4 shows
  only the two known devcontainer 5.4.4 reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`); NovaSharp output is
  unchanged from the pre-session capture.
- `./scripts/packaging/build-unity-package.sh` — see PR.
- Runtime fib/Hanoi are unaffected (the change is compile-time only); the
  existing one-result allocation gate passes.

## Residual

- #408 is closed as not planned: per-call entry binding is not a measurable
  lever after session 276's fast path.
- Instruction objects are the next cold-load lever (31–35% of allocated
  bytes per `Large` load, roughly 1,000 retained objects per load). A2
  instruction storage is tracked in
  [#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409).
- Cold-load 5.3/5.5 remain above the 10x gate; this change narrows but does not
  close them.
