# Session 251 — lock-free shared call-frame ring

Issue: [#290](https://github.com/Ambiguous-Interactive/NovaSharp/issues/290),
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `06c0cda3` was
green for Tests, Benchmarks, CSharpier, and Pages.

## Slice

Replace the lock-based per-thread frame cache with a bounded process-wide
multi-producer/multi-consumer ring:

- Slots are a fixed 64-element array allocated once with the type. Each slot has
  a sequence number; producers and consumers claim positions with a single CAS
  and publish through the sequence, so steady-state rent/return allocates nothing.
- `Rent`/`Return` contain no Monitor, no thread-local cache, no trim epoch, and
  no `ConcurrentQueue` segment allocation.
- `TryEnqueue` reports a full ring; the returning frame is dropped and counted.
- Trims are host-only and serialized, so an idle trim can never hold frames
  across a critical trim. Each drain is bounded to the 64 ring slots, and a trim
  waits out a producer that paused between claiming and publishing a slot
  (yielding to the scheduler), so a critical trim cannot report success while a
  published frame sits behind an unpublished slot.
- Positions and slot sequences are 64-bit, so the sequence-check CAS cannot be
  fooled by a wrap after 2^32 enqueues.
- Critical and expired-idle trims count discarded frames in `DroppedCount`, as
  before. Idle trim re-enqueues recent frames; if a concurrent return refills the
  ring first, the leftover frame is released and counted.
- Statistics read the ring positions and slot scope sizes on demand, so the hot
  path does no retained-byte accounting or peak CAS loop. Peak retained bytes is
  documented as "observed through that engine's statistics facade".
- `MaxPoolSize` is internal so tests can assert the cap.

No Lua-visible behavior changed. `CallStackItem` reuse, reset, and local-scope
retention are unchanged.

## Measurements

Same-run interleaved `best-of-five` probes, baseline worktree at `06c0cda3`:

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 589–597 ms | 517–530 ms | ~1.13x |
| Tower of Hanoi | 8.97–9.06 ms | 8.21–8.66 ms | ~1.09x |

`GC.GetAllocatedBytesForCurrentThread()` around a 200,000-call Lua loop: `0.00 B`
per call on both baseline and the ring (the intermediate `ConcurrentQueue`
revision allocated queue segments).

BenchmarkDotNet `FibonacciRecursive`: `607,033,550 ns` -> `519,990,629 ns`;
same-run NLua `52,696,733 ns`, moving the ratio from 11.4x to **9.9x**.
`TowerOfHanoi`: `9,107,052 ns` -> `7,759,017 ns`; same-run NLua `717,265 ns`
gives **10.8x** (down from 11.7x).

## Review follow-up

CodeRabbit requested changes on the first revision:

- Idle/critical trim race — fixed by serializing trims.
- `ConcurrentQueue` segment allocation in the call path — fixed by the
  allocation-free ring (confirmed 0 B/call).
- Trimmed frames not counted as drops — restored.
- Peak retained bytes sampled only at statistics time — kept because the
  documented contract is peak observed through the statistics facade, and the
  previous implementation only updated the peak for scope-bearing frames.
- Missing Lua fixture — added
  `DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated` and regenerated the
  corpus manifest.
- Test seeding and trimmer cleanup — fixed.

## Remaining gap

The A5 2–3x NLua exit gate remains far open. The ring removes the frame-pool
Monitor and allocation churn from every call; interpreter dispatch and
instruction/object indirection still dominate. The compact hot/cold frame
layout, A2 packed instructions, and the gated A8 register-VM study remain the
next steps.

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
- VM hot-path allocation lint, suppression lint, plan hygiene, and CSharpier —
  clean. Pre-commit runs before the commit.
