# Session 252 — processor-local call-frame cache

Issue: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

Open issues were enumerated through the final page: page 1 returned 50 items,
page 2 returned 38, and pages 3–8 returned nothing, so pagination is exhausted
(88 open items including the in-progress PR). The latest `main` commit
`a15525ff` (#297) is green. The API `TryGetNext` work is a separate slice; this
change owns only the processor frame lifecycle.

## Slice

Keep a bounded processor-local LIFO of spare `CallStackItem` frames:

- `Processor` owns up to 32 retained frames (allocated with the processor, outside the opcode path). `RentCallFrame` takes from the local
  cache before touching `CallStackItemPool`; `ReturnCallFrame` resets and caches
  frames while the processor still has parent frames.
- Rents are lock-free: the count is decremented by CAS and each slot is claimed
  with `Interlocked.Exchange`. Returns publish a slot before incrementing the
  count under a per-processor `SpinLock`; trims and statistics take the same
  lock, skip slots claimed by concurrent rents, and can therefore run safely
  while a processor is executing on another thread.
- When the execution stack becomes empty (a top-level Lua call returns), the
  spare frames are drained back to the process-wide pool. Retention therefore
  stays visible to `CallStackItemPool` statistics between host calls.
- `LuaEngine.TrimMemory(MemoryPressure|Critical)` drains the main processor and
  every live coroutine's spare-frame cache before trimming shared pools.
- Recycled coroutine processors transfer their retained frame array instead of
  allocating a new one. Processor memory statistics include the local cache.
- No public API changed. Lua-visible behavior, frame reset, local-scope
  retention, tail-call reuse, coroutine unwind, and close handling are unchanged.

This removes the uncontended `SpinLock`/clock/accounting sequence from all but
the first frame rent of a top-level call and overflow beyond 32 frames.

## Measurements

Same-run interleaved best-of-seven probes, pinned to one core, using the exact
comparison benchmark scripts (`fib(30)`, `hanoi(4)` × 1000), baseline worktree at
`a15525ff`:

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 610–623 ms | 504–507 ms | ~1.20x |
| Tower of Hanoi | 8.45–8.63 ms | 7.29–7.67 ms | ~1.12x |

Same-run NLua comparison on the same probes:

| Scenario | Baseline ratio | After ratio |
| --- | ---: | ---: |
| `fib(30)` | 10.5–10.8x NLua | **9.1x NLua** |
| Tower of Hanoi | 10.3–11.6x NLua | **9.2x NLua** |

`LuaEngine.GetMemoryStatistics` includes local cache capacity and retained
frames; critical trim drops the cache before the shared-pool trim. One-result
call allocation remains 0 B. Each processor preallocates a 256 B frame-reference
array with its construction, so `new Script()` retention stays under the 90 KiB
gate and coroutine-create allocation measured 896 B/op against its 1,024 B
budget.

## Remaining gap

The A5 2–3x NLua exit gate remains open. The frame pool is no longer the
dominant removable cost; interpreter dispatch and instruction/object
indirection still dominate. The compact hot/cold frame layout and A2 packed
instructions remain the next measured steps.

## Verification

- `./scripts/test/quick.sh --full` — 16,786 passed, 0 failed.
- New `CallStackItemPoolReuseTUnitTests.ActiveCallRetainsAndTrimsSpareFrames`
  runs on Lua 5.1–5.5, asserts a non-zero processor cache during unwind, a
  zero cache and lower retained bytes after `TrimMemory(Critical)`, and its
  extracted NovaSharp-only fixture passes.
- `ConcurrentTrimDoesNotCorruptActiveCall` runs a trimmer on another thread
  while a 256-deep recursive call unwinds and verifies the result; 10/10
  repeated local runs passed.
- `MemoryPoolLifecycleTUnitTests` 27/27, `CallStackItemPoolConcurrencyTUnitTests`
  2/2, and `AllocationBaselineTUnitTests` 8/8 passed.
- `CallStackItemPoolReuseTUnitTests` 15/15 passed across Lua 5.1–5.5.
- Full Lua corpus fixture metadata regenerated with the extractor; the new
  fixture is tagged `@novasharp-only` because it calls the host `probe` global.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
