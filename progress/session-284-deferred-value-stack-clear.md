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
  slots. Single pops and other removals still clear their own slots, so the
  deferred range is exactly the crop tail.
- New `FastStack<T>.ClearDeadRange` releases every slot above the current head.
  The processor calls it at execution boundaries where references could
  otherwise outlive the host call:
  - the outermost processor leave after a top-level call;
  - coroutine death, where the coroutine object can remain reachable;
  - `ClearUsed` during coroutine recycling.

A first version also cleared at every coroutine suspension. It cost 1-2% on the
yield-heavy `CoroutinePingPong` workload (clearing the whole capacity per
yield), so it was dropped; a suspended coroutine retains its dead tail until it
dies or resumes and overwrites it.
- No bytecode, host API, debugger contract, allocation layout, or Lua-visible
  behavior changed. Dead values above the value-stack head are never read; the
  only observable difference is when their references become eligible for
  collection.

## Measurements

`scratch/CpuProbe` (facade `LuaEngine.Compile`/`LuaChunk.Run`,
`Process.TotalProcessorTime`), pinned to the two least-busy CPUs, deterministic
fully optimized mode (`DOTNET_TieredCompilation=0`), alternating base
(`abbafda0`) and branch binaries in one session. Values are medians of eight
best-of-6 rounds after a 1.5 s warm-up; the host was heavily loaded during the
session, so only paired deltas are meaningful.

| Workload | Base → branch median | Δ | Pairs favoring branch |
| --- | ---: | ---: | ---: |
| `FibonacciRecursive` | 237.7 → 224.7 ms | **−5.9%** | 8/8 |
| `TowerOfHanoi` | 4,169 → 3,990 µs | **−4.6%** | 7/8 |

An earlier broad pass over `NumericLoops`, `TableStringKeyLookup`,
`StringFormat`, `TableMutation`, `EightQueens`, and `BinaryTrees` measured
−2.5% to −7.4% medians; `CoroutinePingPong` moved +1.6% with the per-yield clear
and 0.1% without it. A later broad run overlapped a host load spike (+100%
outliers) and was discarded.

The isolation probe that removed the crop clear entirely measured the ceiling
at −4.3% `fib(30)` and −2.7% Hanoi across five pairs before boundary clears were
added; the final change recovers most of that while keeping the retention
boundary.

## Validation

- Focused: `DeferredValueStackClearTUnitTests` (5 Lua versions) and
  `FastStackTUnitTests` (19 tests) pass. The new boundary test is a positive
  control: with the `ClearDeadRange` calls stubbed out it fails on every Lua
  version (`Expected to be true but found False`), and passes after the fix.
- New fixture
  `DeferredValueStackClearTUnitTests/TopLevelExecutionClearsDeadValueStackSlots.lua`
  matches reference `lua5.1`–`lua5.5` (`leafxxxx`); corpus regenerated to 2,230
  snippets.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 17,113 passed, 0 failed, 0 skipped.
- Lua comparison corpus 5.1–5.5: zero mismatches on 5.1, 5.2, 5.3, and 5.5;
  5.4 reproduces only the two known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds; the runtime payload DLLs are unchanged in count and size.
- `dotnet tool run csharpier format` on changed files — clean.

## Residual

- The per-call `InstructionStore` page fetch and the per-iteration debugger
  check remain the top dispatch-loop costs; both need an A3-style split of the
  plain and instrumented loops rather than another wrapper tweak.
- Dead slots are now retained for the duration of one top-level execution
  instead of per pop. Hosts that run a deep recursion and then a long shallow
  loop see the deep frame's arguments retained until that `Run`/`Call` returns.
- A suspended coroutine retains its dead tail until it dies or is recycled;
  clearing it per yield cost 1-2% on `CoroutinePingPong`.
