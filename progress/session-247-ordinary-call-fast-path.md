# Session 247 — ordinary call fast path and rejected lock-free frame pool

Issues: [#290](https://github.com/Ambiguous-Interactive/NovaSharp/issues/290),
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `db4380d0` was
green for Tests, Benchmarks, CSharpier, and Pages.

Gameplay-impact ranking keeps Lua-visible semantics first, then the A5 call-path
gates. #289 had already removed block-close pooling. This session profiled the
remaining frame lifetime and the ordinary return path.

## Lock-free pool experiments and decision

Two lock-free pool designs were implemented and measured, then rejected:

1. Owner-only thread-local cache with deferred cross-thread trim. `fib(30)`
   improved, but `CallStackItemPool.Trim(Critical)` no longer cleared caches
   owned by other threads. The existing deep-recursion trim test observed 1,882
   frames still retained after a process-wide critical trim. Rejected.
2. Owner-only window per thread with critical trim implemented by atomically
   swapping the window. This kept the process-wide trim result, but a retired
   window is still reachable by a worker paused inside `Rent`/`Return`, and the
   per-window peak was not a true process-wide high-water mark. Multiple review
   rounds found in-flight retention and sampled-statistics gaps. Rejected rather
   than weakening the trim or statistics contract.

`CallStackItemPool` therefore remains the lock-based, process-wide-trim-safe
implementation. #290 stays open for the compact hot/cold frame layout or a
future pool design that proves exact trim semantics.

## Accepted slice

- `ExecBeginFn` no longer clears a retained `LocalScope` that
  `CallStackItem.Reset` already cleared, and no longer performs the block-close
  cleanup at function entry. Both were no-ops for ordinary frames after #289.
- `OpCode.Ret` fast-paths ordinary values: it skips `CloseAllPendingBlocks` when
  no blocks are pending and skips the tail-request dispatcher when the returned
  value is neither a tail-call nor yield request. Operator-result adjustment is
  still applied when the call carries `SingleOperatorResult`.
- The instruction loop only tracks `executedInstructions` when auto-yield,
  sandbox instruction fuel, or sandbox memory checks need it. Plain execution
  now has one predictable branch instead of an increment and three checks per
  instruction.

## Measurements

Same-run interleaved `best-of-five` prepared-chunk probes on Linux x64, five
alternating rounds. Baseline is a clean worktree at `db4380d0`; after is this
branch.

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 739–775 ms | 684–714 ms | ~1.08x |
| Tower of Hanoi | 11.4–12.3 ms | 10.3–11.8 ms | ~1.06x |

`loop_add` and `call_leaf` probes also improved by roughly 5% and 8%
respectively. BenchmarkDotNet `FibonacciRecursive` moved from `765,013,114 ns`
after #289 to `730,848,328 ns`; same-run NLua was `56,155,060 ns`, so the ratio
moved from 13.8x to **13.0x**. `TowerOfHanoi` moved from `11,029,688 ns` to
`9,911,089 ns` against NLua `722,554 ns`, from 14.2x to **13.7x**.

## Remaining gap

The improvement is small and the A5 2–3x NLua exit gate remains far open.
`fib(30)` and Hanoi remain around 13x NLua. The dominant remaining costs are
interpreter dispatch and instruction/object indirection; the compact hot/cold
frame layout, A2 packed instructions, and the gated A8 register-VM study are the
next steps.

## Regression coverage

- `MemoryPoolLifecycleTUnitTests.CallStackItemPoolIdleTrimKeepsRecentFrames`
  verifies idle trim keeps a just-returned frame.
- `CallStackItemPoolCriticalTrimRequestAppliesToWorkerCacheOnNextAccess` verifies
  a cross-thread critical trim drops a worker's returned frame before reuse.
- `CallStackItemPoolReuseTUnitTests.RepeatedCallsKeepCapturedLocalsIsolated`
  runs on Lua 5.1–5.5 and stresses 100 captured locals across pooled frames.
  Its extracted fixture matches reference Lua on 5.1–5.5.
- Existing critical-trim, retained-statistics, script-construction, and zero
  allocation gates remain in place.

## Verification

- `./scripts/test/quick.sh --full` — 16,759 passed, 0 failed.
- New fixture matched reference Lua 5.1–5.5 in the scoped comparison.
- Full Lua corpus (2,624 fixtures): 5.1 1,065 / 237 both-error / 0 mismatch;
  5.2 855 / 179 / 0; 5.3 1,039 / 293 / 0; 5.4 1,161 / 302 / 2; 5.5 1,214 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference cases; every
  profile reports zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built with the interpreter and companion assemblies.
- CSharpier, VM hot-path allocation lint, suppression lint, fixture metadata,
  plan hygiene, and pre-commit — clean.
