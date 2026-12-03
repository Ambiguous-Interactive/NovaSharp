# Session 251 — shared preallocated call-frame stack

Issue: [#290](https://github.com/Ambiguous-Interactive/NovaSharp/issues/290),
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `06c0cda3` was
green for Tests, Benchmarks, CSharpier, and Pages.

## Slice

Replace the lock-based per-thread frame cache with a bounded process-wide
preallocated stack:

- 256 frame slots, their return timestamps, and their retained scope sizes are
  fixed arrays allocated once with the type. Steady-state rent/return allocates
  nothing; the cap covers four concurrent 64-frame call depths.
- A `SpinLock` guards the stack. Rent/return are a short enter/take-or-push/exit
  sequence with no kernel contention; trims and statistics take the same lock.
- Because trims and statistics share the lock, critical and idle trims cannot
  interleave, a critical trim always drains everything, retained counts and
  scope bytes are exact at observation time, and the peak is recorded whenever
  retention grows.
- Thread aborts are safe by ordering. `Count` only moves after the slots it
  describes are consistent: return publishes frame and metadata before
  incrementing `Count`, then adds scope bytes; rent removes the frame and shrinks
  `Count` before clearing its slot; idle trim hides the destination and tail
  (`Count = index`) while it moves the last frame and its metadata, then
  republishes (`Count = last`); critical trim zeroes `Count` and then clears the
  whole array. An abort can only leave a reference outside `Count`, which rent ignores
  and the next trim purges; `Count` never includes an empty slot. Retained scope
  bytes are recomputed from visible slots in statistics and trims, healing
  interrupted accounting. Return timestamps are taken under the lock.
- Critical and expired-idle trims count discarded frames in `DroppedCount`, as
  before.
- `MaxPoolSize` is internal so tests can assert the cap.

No Lua-visible behavior changed. `CallStackItem` reuse, reset, and local-scope
retention are unchanged.

## Measurements

Same-run interleaved `best-of-five` probes, baseline worktree at `06c0cda3`:

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 588–600 ms | 527–555 ms | ~1.10x |
| Tower of Hanoi | 8.97–9.12 ms | 8.33–8.69 ms | ~1.07x |

`GC.GetAllocatedBytesForCurrentThread()` around a 200,000-call Lua loop: `0.00 B`
per call on baseline and on the shared stack. An intermediate lock-free ring
revision reached 517–530 ms / 8.21–8.66 ms, but it could not make trims
abort-safe or keep statistics consistent under concurrent producers; the
SpinLock design trades about 3% of that gain for those guarantees.

BenchmarkDotNet `FibonacciRecursive`: `607,033,550 ns` -> `554,726,425 ns`;
same-run NLua `52,667,104 ns`, moving the ratio from 11.4x to **10.5x**.
`TowerOfHanoi`: `9,107,052 ns` -> `7,679,494 ns`; same-run NLua `710,710 ns`
gives **10.8x** (down from 11.7x).

## Review follow-up

CodeRabbit requested changes across the earlier lock-free queue/ring revisions:

- Idle/critical trim race, bounded trims, unpublished-slot drains, and abort
  safety are structurally resolved by one lock around the fixed stack.
- `ConcurrentQueue` segment allocation is gone; 0 B/call is confirmed.
- Statistics now snapshot one exact state under the lock, and the peak is
  recorded on every retention increase.
- Trimmed frames are counted as drops again.
- Added `DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated` (non-tail
  recursion, distinct captured closures invoked after deeper frames return) and
  regenerated the corpus fixture/manifest.
- `CallStackItemPoolReuseTUnitTests` now shares the `SharedPoolRegistry`
  parallelization key; the concurrency test seeds all 64 slots and no longer
  leaves a background trimmer.

## Remaining gap

The A5 2–3x NLua exit gate remains far open. The shared stack removes per-thread
locks, thread-local caches, segment allocation, and retained-byte accounting
from the call path; interpreter dispatch and instruction/object indirection
still dominate. The compact hot/cold frame layout, A2 packed instructions, and
the gated A8 register-VM study remain the next steps.

## Verification

- New `CallStackItemPoolConcurrencyTUnitTests`: seeded concurrent rentals hand
  out distinct reset frames; concurrent rent/return under repeated idle and
  critical trims stays bounded, and a final critical trim leaves zero retained —
  2/2 passed.
- `CallStackItemPoolReuseTUnitTests` 10/10 and `MemoryPoolLifecycle` 27/27
  passed.
- New extracted fixture
  `CallStackItemPoolReuseTUnitTests/DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated.lua`
  matches reference Lua 5.1–5.5.
- `./scripts/test/quick.sh --full` — 16,781 passed, 0 failed.
- Full Lua corpus (2,628 fixtures): 5.1 1,069 / 237 both-error / 0 mismatch;
  5.2 859 / 179 / 0; 5.3 1,043 / 293 / 0; 5.4 1,165 / 302 / 2; 5.5 1,218 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference cases; every
  profile reports zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- VM hot-path allocation lint, suppression lint, plan hygiene, CSharpier, and
  pre-commit — clean.
