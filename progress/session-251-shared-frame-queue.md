# Session 251 — lock-free shared call-frame queue

Issue: [#290](https://github.com/Ambiguous-Interactive/NovaSharp/issues/290),
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `06c0cda3` was
green for Tests, Benchmarks, CSharpier, and Pages.

## Slice

Replace the lock-based per-thread frame cache with a bounded process-wide
`ConcurrentQueue<PoolEntry>`:

- `Rent` and `Return` are lock-free; no Monitor, no thread-local cache, and no
  trim-epoch bookkeeping.
- A `RetainedCount` reservation counter is incremented before enqueueing, so
  concurrent returns can never push the queue past `MaxPoolSize` frames. A
  reservation that loses the cap race decrements the counter and increments
  `DroppedCount`, preserving the previous drop semantics.
- Critical trim drains the queue immediately; idle trim drains, keeps recent
  entries, re-enqueues them, and leaves their reservations counted. Both keep
  the process-wide trim contract the earlier deferred-window designs failed.
- Retained statistics enumerate the queue on demand (host-invoked only), so the
  hot path no longer performs retained-byte accounting or peak CAS loops.
- `MaxPoolSize` is internal so tests can assert the cap.

No Lua-visible behavior changed. `CallStackItem` reuse, reset, and local-scope
retention are unchanged.

## Measurements

Same-run interleaved `best-of-five` probes, baseline worktree at `06c0cda3`,
final code (reservation counter included):

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 585–599 ms | 538–551 ms | ~1.08x |
| Tower of Hanoi | 9.02–9.35 ms | 8.61–8.98 ms | ~1.04x |

The earlier `Pool.Count` admission variant measured 515–529 ms fib before the
hard-cap counter was added; the counter trades roughly one atomic per return for
an exact cap.

BenchmarkDotNet `FibonacciRecursive` (final code): `607,033,550 ns` ->
`555,155,090 ns`; same-run NLua `53,238,442 ns`, moving the ratio from 11.4x to
**10.4x**. `TowerOfHanoi`: `9,107,052 ns` -> `7,731,383 ns`; same-run NLua
`719,849 ns` gives **10.7x** (down from 11.7x).

## Remaining gap

The A5 2–3x NLua exit gate remains far open. The queue removes the frame-pool
Monitor and hot accounting from every call; interpreter dispatch and
instruction/object indirection still dominate. The compact hot/cold frame
layout, A2 packed instructions, and the gated A8 register-VM study remain the
next steps.

## Verification

- New `CallStackItemPoolConcurrencyTUnitTests`: concurrent rentals hand out
  distinct reset frames; concurrent rent/return under repeated idle and critical
  trims stays bounded and leaves frames usable — 2/2 passed.
- Lua-visible behavior is unchanged; the existing extracted
  `CallStackItemPoolReuseTUnitTests/RepeatedCallsKeepCapturedLocalsIsolated.lua`
  fixture continues to cover frame reuse in the full corpus.
- Focused MemoryPoolLifecycle 27/27, CallStackItemPoolReuse 5/5, and
  CallArgumentLayoutFastPath 5/5 passed (earlier revision).
- `./scripts/test/quick.sh --full` — 16,776 passed, 0 failed (includes the two
  new concurrency tests).
- Full Lua corpus (2,627 fixtures): 5.1 1,068 / 237 both-error / 0 mismatch;
  5.2 858 / 179 / 0; 5.3 1,042 / 293 / 0; 5.4 1,164 / 302 / 2; 5.5 1,217 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference cases; every
  profile reports zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- VM hot-path allocation lint, suppression lint, plan hygiene, and CSharpier —
  clean. Pre-commit runs before the commit.
