# Session 286 — plain and instrumented dispatch loops

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and the A3 split called out by session 285. The VM now selects a dispatch loop
once per entry instead of testing the debugger and instruction-budget flags on
every instruction.

## Backlog and CI review

- Open issues: 127 across two pages (100 + 27; page 3 returned 0). No open pull
  requests. `main` CI was green at `09b36d91` (CSharpier, Tests, Benchmarks,
  Pages, Dependabot).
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
  They stay queued behind the active A5/perf lane.

## Change

`ProcessingLoopCore` now owns the shared exception unwind and chooses one of two
dispatch loops at entry:

1. **`RunPlainDispatchLoop`** is used when no sandbox instruction, sandbox
   memory, or auto-yield accounting is active. It skips the per-instruction
   budget increment and memory check. It still checks for a debugger at each
   dispatch boundary: a same-thread host callback can attach one, and the plain
   loop hands the next instruction back to the instrumented loop so breakpoints
   and pauses are not missed. Function-entry `Meta` fusion is unconditional
   within that loop, matching the old fused schedule.
2. **`RunInstrumentedDispatchLoop`** keeps the existing debugger, auto-yield,
   sandbox instruction, and sandbox memory behavior. It never fuses function
   entry, because either a debugger or the budget must observe `Meta` and
   `BeginFn` separately.

Both loops take `ref int instructionPtr`, so exception decoration and unwind
resume from the instruction that actually failed. Without that detail the
shared catch block would report the entry address and lose chunk names; the
existing `LoadString`/`ScriptLoad` regression tests caught it during the first
full-suite run.

The two dispatch switches must stay semantically identical: normal execution
exercises the plain loop and sandbox/debugger tests exercise the instrumented
one. No bytecode, host API, allocation layout, or Lua behavior changed.

A same-thread CLR callback can call `Script.AttachDebugger` while plain
execution is active. The plain loop checks the attachment at the top of each
dispatch; when it appears, it returns to `ProcessingLoopCore`, which re-enters
the instrumented loop at the next instruction so the debugger sees breakpoints
and pause requests from that point on. A focused test attaches from a callback
and fails (zero visits) when that handoff is stubbed out.

## Deterministic dispatch evidence

The exact dispatch count is unchanged. Measured on the committed fixture
`CompilerDispatchFoldingTUnitTests/FoldedDispatchPreservesResults.lua` with
saved base and branch binaries:

- base `09b36d91`: `python3 scratch/exact-instruction-count.py /tmp/limit-base/LimitProbe.dll <fixture>` → **250**, exit 0
- branch `9524139c`: the same command against `/tmp/limit-branch/LimitProbe.dll` → **250**, exit 0
- the probe accepts `(fixture, MaxInstructions)` and its `LimitProbe` exits 0
  when the script completes and 2 on any error, so the smallest passing limit is
  the exact number of dispatched instructions; the script bisects that limit.
  The branch count is unchanged by the later debugger-handoff fix, which only
  adds the plain-loop guard.
- the probe runs under a sandbox budget, so it exercises the instrumented loop;
  the plain loop's folding is covered by `FoldedDispatchPreservesResults` and
  `DebuggerStillVisitsTheFunctionEntryMeta`.

## Paired CPU evidence

Pinned to the two least-busy CPUs, alternating saved base/branch binaries,
`CpuProbe` best-of-five rounds, same workloads and allocations on both sides.
Per-pair deltas are branch/base; negative is faster.

| Workload | Tiering | Pairs | Median pair Δ | Mean pair Δ |
| --- | --- | ---: | ---: | ---: |
| `fib(30)` (`FibonacciRecursive`) | off | 7 | **−7.47%** | −6.49% |
| `TowerOfHanoi` | off | 7 | **−7.79%** | −7.38% |
| `fib(30)` | on | 5 | −4.18% | −3.89% |
| `TowerOfHanoi` | on | 5 | −14.83% | −14.86% |

Tiered runs were noisier on this shared host; the deterministic non-tiered
pairs are the gate. Allocation readings were unchanged (`fib`/Hanoi 160 B/op).

Same-run `--nlua` on the branch binary: `fib(30)` 243.5 ms vs NLua 64.3 ms
(**3.79x**, was ~4.7x) and Hanoi 4.11 ms vs 0.87 ms (**4.75x**, was ~5.8x).

## Validation

- New `CompilerDispatchFoldingTUnitTests.PlainAndInstrumentedDispatchLoopsAgree`
  (all five Lua versions) runs the same recursion/coroutine/error/metamethod
  fixture through the plain loop, a `MaxInstructions` sandbox, and a stepping
  debugger, and requires identical output.
- New `DebuggerAttachedFromHostCallbackSwitchesToInstrumentedLoop` (all five
  Lua versions) attaches a stepping debugger from inside a CLR callback; stubbing
  out the plain-loop handoff makes all five cases fail with zero visits.
- New fixture
  `CompilerDispatchFoldingTUnitTests/PlainAndInstrumentedDispatchLoopsAgree.lua`
  prints `55|5|12|false|7|9|11` under `lua5.1`–`lua5.5`.
- `./scripts/test/quick.sh` — 17,162 passed, 0 failed, 0 skipped.
- Focused debugger (57), sandbox (526), coroutine (928), `LoadModule` (255), and
  `ScriptLoad` (734) TUnit suites pass.
- Lua comparison corpus: 5.1, 5.2, 5.3, and 5.5 match reference exactly
  (5.1 1121/236, 5.2 918/178, 5.3 1109/292, 5.5 1289/314 pass/fail on both
  engines). 5.4 reproduces only the two known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds with the `Runtime/` and `Samples~` payloads.
- CSharpier and `git diff --check` clean.

## Residual

- The plain/instrumented split is done. The remaining A5 levers are the paged
  instruction fetch (page size/cache experiments were neutral or negative in
  sessions 282 and 285) and the deterministic instruction-count harness in
  [#248](https://github.com/Ambiguous-Interactive/NovaSharp/issues/248).
