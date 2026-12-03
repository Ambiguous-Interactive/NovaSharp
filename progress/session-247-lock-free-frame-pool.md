# Session 247 — lock-free call-frame windows and ordinary call fast path

Issues: [#290](https://github.com/Ambiguous-Interactive/NovaSharp/issues/290),
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `db4380d0` was
green for Tests, Benchmarks, CSharpier, and Pages.

Gameplay-impact ranking keeps Lua-visible semantics first, then the A5 call-path
gates. The highest-impact measurable slice was the remaining per-call frame
pool and ordinary return path. #289 had already removed block-close pooling;
this session removes the thread-local cache lock, global counters, and duplicate
local-scope clearing from every ordinary call.

## Slice

1. `CallStackItemPool` now uses a strictly owner-only thread-local window per
   thread. `Rent` and `Return` touch only that window's `Stack<PoolEntry>` and
   plain counters; they take no Monitor lock and perform no global interlocked
   accounting. A critical trim swaps every cache window with an empty window via
   `Interlocked.Exchange`, preserving the process-wide trim contract without
   synchronizing the fast path. Idle trim applies immediately to the calling
   thread's window and is deferred to the owning thread for other live caches.
2. Retained-frame statistics are summed from per-cache window counters in
   `GetStatistics`; each window carries a high-water mark so a burst that ends
   before a statistics sample is still visible for that window. The process-wide
   peak is updated when `GetStatistics` runs, so a burst that is entirely
   trimmed before any sample can be missed; the statistics contract remains
   approximate.
3. A critical trim retires each cache window rather than waiting for in-flight
   operations. A thread paused inside one `Rent`/`Return` can hold its retired
   window until that operation resumes; the window is bounded, is never returned
   to the reusable pool, and is documented in the type remarks. Blocking
   `TrimMemory` on arbitrary worker scheduling would be worse than this bounded
   transient.
4. `ExecBeginFn` no longer clears a retained `LocalScope` that
   `CallStackItem.Reset` already cleared, and no longer performs the block-close
   cleanup at function entry. Both operations were no-ops for ordinary frames
   after the #289 block-close fast path.
5. `OpCode.Ret` fast-paths ordinary values: it skips `CloseAllPendingBlocks`
   when no blocks are pending and skips the tail-request dispatcher when the
   returned value is neither a tail-call nor yield request. Operator-result
   adjustment is still applied when the call carries `SingleOperatorResult`.
6. The instruction loop only tracks `executedInstructions` when auto-yield,
   sandbox instruction fuel, or sandbox memory checks need it. Plain execution
   now has one predictable branch instead of an increment and three checks per
   instruction.

## Measurements

Same-run interleaved `best-of-five` prepared-chunk probes on Linux x64, ten
alternating rounds. Baseline is a clean worktree at `db4380d0`; after is this
branch.

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 747–770 ms | 602–635 ms | ~1.22x |
| Tower of Hanoi | 11.6–12.1 ms | 9.43–9.79 ms | ~1.23x |
| `call_leaf` 2M calls | 478–504 ms | 363–403 ms | ~1.25x |
| `loop_add` 5M iterations | 342–372 ms | 325–342 ms | ~1.05x |

The pool rent/return microbenchmark dropped from ~50 ns/pair to ~26 ns/pair.
BenchmarkDotNet `FibonacciRecursive`: baseline `765,013,114 ns` after #289;
after this slice `622,085,285 ns` / 24,816 B reported once. Same-run NLua was
`54,614,744 ns`, so the ratio moved from 13.8x to **11.4x**. Lua-CSharp moved
from 7.3x to 6.2x. `TowerOfHanoi` measured `9,481,617 ns` after against NLua
`741,779 ns`, moving from 14.2x to **12.8x**. A local per-execute allocation
probe remains at 208 B after warmup; the 24,816 B BDN allocation cell is a
one-time warm-up artifact that the CI benchmark lane will confirm.

## Remaining gap

The improvement is real but the A5 exit gate remains open. `fib(30)` is 11.4x
NLua and Hanoi is 12.8x, down from 13.8x and 14.2x. The remaining cost is
dominated by interpreter dispatch and instruction/object indirection, not the
frame pool. The next larger steps remain the compact hot/cold frame layout, then
the A2 packed-instruction work and the gated A8 register-VM study.

## Regression coverage

- `MemoryPoolLifecycleTUnitTests.CallStackItemPoolIdleTrimKeepsRecentFrames`
  verifies idle trim keeps a just-returned frame.
- `CallStackItemPoolCriticalTrimRequestAppliesToWorkerCacheOnNextAccess` verifies
  a cross-thread critical trim request reaches the owner cache on its next rent.
- `CallStackItemPoolReuseTUnitTests.RepeatedCallsKeepCapturedLocalsIsolated`
  runs on Lua 5.1–5.5 and stresses 100 captured locals across pooled frames.
  Its extracted fixture matches reference Lua on 5.1–5.5.
- Existing critical-trim, retained-statistics, script-construction, and zero
  allocation gates remain in place.

## Verification

- `./scripts/test/quick.sh --full` — 16,759 passed, 0 failed.
- `python3 scripts/quality/test_build_gates.py` — 15/15 passed.
- New corpus fixture `CallStackItemPoolReuseTUnitTests/RepeatedCallsKeepCapturedLocalsIsolated.lua`
  matched reference Lua 5.1–5.5 in the scoped comparison.
- Full Lua corpus (2,624 fixtures): 5.1 1,065 / 237 both-error / 0 mismatch;
  5.2 855 / 179 / 0; 5.3 1,039 / 293 / 0; 5.4 1,161 / 302 / 2; 5.5 1,214 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference
  `OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder` cases; every profile reports
  zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built with the interpreter and companion assemblies.
- Local per-execute allocation probe for `fib(30)` stays at 208 B after warmup;
  the zero-allocation fib(20) gate still passes.
- CSharpier, fixture metadata, plan hygiene, and pre-commit are pending.
