# Session 284 — deferred value-stack clearing on call returns

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
with the dispatch-loop slice PLAN.md queued after session 283. The change removes
the per-call-return GC clear from the hottest VM path and moves it to execution
boundaries, keeping Lua semantics and host-visible allocation behavior
unchanged.

## Backlog and CI review

- Open issues: 127 across two pages (100 + 27, page 3 empty). No open pull
  requests. `main` CI was green at `abbafda0` (CSharpier, Tests, Benchmarks,
  Pages).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)),
  the CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix
  ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They stay queued behind the active quality/perf lanes.

## Profile

A fresh `dotnet-trace` sampled-thread-time profile of `fib(30)` (managed
self-time) still puts the dispatch loop first, with the call-return clear as the
largest removable block outside it:

| Frame | Share |
| --- | ---: |
| `ProcessingLoopCore` (opcode dispatch and inlined handlers) | 81.0% |
| `ExecArgs` | 6.9% |
| `SpanHelpers.ClearWithReferences` (from `FastStack<LuaValue>.RemoveLast`) | 2.3% |
| `CastHelpers.StelemRef` | 1.6% |
| `ExecBeginFn` | 1.6% |
| `CallStackItem.Reset` | 1.2% |
| `Array.Clear` (same caller) | 0.9% |

`TryFastReturn` crops the value stack to the frame base once per Lua call
return. That crop was the only caller of the bulk clear on the hot path, and
the cleared slots are immediately reused by the caller.

## Change

- `FastStack<T>.CropAtCount` truncates the head without clearing the removed
  slots. Single pops and other removals still clear their own slots, so the only
  dirty range is the crop tail.
- `FastStack<T>` tracks that tail in `_deferredClearTop` (the highest head a
  crop lowered since the last clear). `ClearDeadRange` clears only
  `[Count, _deferredClearTop)`, so the boundary cost is proportional to the
  removed temporaries rather than the whole stack capacity.
- The processor calls `ClearDeadRange` at execution boundaries:
  - the outermost `Processor.LeaveProcessor` after a top-level call;
  - `ResumeCoroutine`'s `finally` whenever the coroutine ends a resume in a
    suspended or dead state, which covers yields, normal death, Lua errors, raw
    CLR exceptions, and self-close aborts;
  - `CloseCoroutine`'s `finally` when a close handler throws a raw CLR exception
    before `UnwindFramesForClose` reaches its whole-stack clear;
  - `ClearUsed` during coroutine recycling, clearing only the written prefix;
  - the cold stack-overflow rollbacks in `PushClrToScriptStackFrame` and
    `PushChunkEntryPointStackFrame`, so the stack really is restored to its
    baseline.
- `FastStackDynamic` (the `USE_DYNAMIC_STACKS` profiling variant) gained the
  matching `ClearDeadRange`/`ClearUsed` methods; `List<T>.RemoveRange` already
  clears eagerly there.
- No bytecode, host API, debugger contract, allocation layout, or Lua-visible
  behavior changed. Dead values above the value-stack head are never read; the
  only observable difference is when their references become eligible for
  collection, bounded to one host call (or one suspended/dead coroutine).

An adversarial review of the first revision found that error-death coroutines
never reached a boundary (their processor has a parent, so `LeaveProcessor`
skips) and that the first `ClearDeadRange` cleared the whole capacity. The
final revision fixes both: the coroutine clear lives in one state-based
`finally`, and the high-water range bounds every clear to the crop tail. A
per-yield clear with `ClearDeadRange` inlined then measured neutral on
`CoroutinePingPong`.

The OpenAI review on PR #424 flagged the host-observable side of the tradeoff:
a host callback inside a long execution can force a full GC and see a weak
reference to a value dropped by a return. That is GC timing rather than a Lua
semantic guarantee, so the slice keeps the measured win and tracks a host trim
hook / CLR-boundary clear in
[#425](https://github.com/Ambiguous-Interactive/NovaSharp/issues/425). The
review thread is resolved with that rationale.

## Measurements

`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to the two least-busy CPUs, deterministic
fully optimized mode (`DOTNET_TieredCompilation=0`), alternating base
(`abbafda0`) and branch binaries in one session. Values are medians of eight
best-of-6 rounds after a 1.5 s warm-up; the host was heavily loaded during the
session, so only paired deltas are meaningful.

| Workload | Base → branch median | Paired Δ median | Pairs favoring branch |
| --- | ---: | ---: | ---: |
| `FibonacciRecursive` | 236.7 → 226.4 ms | **−5.3%** | 8/8 |
| `TowerOfHanoi` | 4,146 → 4,005 µs | **−3.7%** | 8/8 |

The Δ column is the median of the eight paired percentage deltas, which is the
decision metric; the ratio of the displayed medians is −4.4% and −3.4%.

An earlier broad pass over `NumericLoops`, `TableStringKeyLookup`,
`StringFormat`, `TableMutation`, `EightQueens`, and `BinaryTrees` measured
−2.5% to −7.4% medians. `CoroutinePingPong` moved 0–0.6% (within host noise)
after `ClearDeadRange` was inlined; an earlier per-yield clear without the
high-water range cost 1–2%. A later broad run overlapped a host load spike
(+100% outliers) and was discarded.

An earlier isolation probe that removed the crop clear entirely (without any
boundary clear) measured −4.3% `fib(30)` and −2.7% Hanoi across five pairs. It
ran in a different host-load window and is not directly comparable with the
final eight-pair run; the final change is slightly larger on both workloads
while keeping the retention boundary.

## Validation

- New `DeferredValueStackClearTUnitTests` runs on all five Lua versions:
  - `TopLevelExecutionClearsDeadValueStackSlots` is a positive control for the
    outermost boundary: stubbing `ClearDeadRange` fails every version
    (`Expected to be true but found False`).
  - `SuspendedCoroutineClearsDeadValueStackSlots` is a positive control for the
    coroutine boundary: with the `ResumeCoroutine` clear stubbed out it reports
    `DeferredClearTopForTests = 3` against `Count = 1` on every version.
  - `ErrorDeathCoroutineClearsDeadValueStackSlots` pins the error-death blocker
    found in review (Lua errors, CLR exceptions, and self-close aborts all take
    the same state-based `finally` clear).
  - `FailedCoroutineCloseClearsDeadValueStackSlots` (Lua 5.4+) is the positive
    control for the CodeRabbit outside-diff finding: with the close clear
    stubbed out it reports `DeferredClearTopForTests = 3/4` against `Count = 1`.
- `FastStackTUnitTests` covers the deferred-crop contract, a clear that leaves
  values pushed after the crop untouched, a clear that removes dead slots
  behind a live post-crop value, and `ClearUsed` during recycle. The crop test
  is red on the base revision (`stack[2]` is already cleared).
- New fixture
  `DeferredValueStackClearTUnitTests/TopLevelExecutionClearsDeadValueStackSlots.lua`
  matches reference `lua5.1`–`lua5.5` (`leafxxxx`); corpus regenerated to 2,230
  snippets.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 17,127 passed, 0 failed, 0 skipped.
- Lua comparison corpus 5.1–5.5: zero mismatches on 5.1, 5.2, 5.3, and 5.5;
  5.4 reproduces only the two known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds; the runtime payload DLLs are unchanged in count and size.
- `dotnet tool run csharpier format` on changed files — clean.
- The Windows CI run flagged `CallStackItemPoolIdleTrimKeepsRecentFrames`:
  the process-wide pool can hand the returned frame to any concurrently
  running interpreter test. The test now opts out of parallel execution;
  its class key alone did not exclude unrelated pool users.

## Residual

- The per-call `InstructionStore` page fetch and the per-iteration debugger
  check remain the top dispatch-loop costs; both need an A3-style split of the
  plain and instrumented loops rather than another wrapper tweak.
- Dead slots are now retained until the next boundary instead of per pop. On the
  main processor the boundary is the outermost `Run`/`Call` return; for a
  coroutine it is each suspension/death, so references cannot outlive a host
  call or an idle suspended coroutine.
