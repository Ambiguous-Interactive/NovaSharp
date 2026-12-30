# Hot-path allocation gates

These gates turn the Phase A5 allocation claims into deterministic unit tests. A
benchmark can average away a small allocation, and a PR without a BDN run can
introduce one silently; these tests run on every pull request and fail on the
exact path that regressed.

## Running the gates

```bash
./scripts/test/quick.sh --full -c AllocationBaseline
```

The full TUnit suite in the `Tests` workflow also runs them on Linux, Windows,
and macOS. The tests are marked `NotInParallel` so shared pool or JIT
initialization from another test cannot be charged to the measuring thread.

## Method

Each scenario runs the operation enough times to populate lazy caches and
one-time pools, then performs `GC.Collect`, `GC.WaitForPendingFinalizers`, and
`GC.Collect`. A short post-collection warmup then settles weak pools and tiered
compilation before the snapshot, so runtime bookkeeping is not charged to the
hot path. The interop window uses 128 measured operations to stay below a gen0
collection. The assertion compares the total allocated bytes with the budget
multiplied by the measured iteration count, so a single small allocation during
the measurement cannot round down to zero. Per-operation bytes are derived for
reporting only; there are no timing assertions and no percentage thresholds.

The fixed 792-byte event was traced to a miss in `ArrayPool<ValueSlot>.Shared`
for the 16-slot local-scope array rented by `ExecBeginFn`: a miss allocates a
`ValueSlot[16]`, which is exactly 792 bytes. Each pooled `CallStackItem` now
retains and reuses its small `LocalScope` array; larger scopes return to the
shared pool. The suite includes a deterministic regression that resets a
per-thread scope-rental counter after warmup and asserts 512 Lua calls perform
zero scope rentals.

## Retained-state gate

`ScriptConstructionRetainsLessThanTheA5Budget` samples live managed bytes before
and after creating 32 `new Script(LuaVersion.Lua54, CoreModulePresets.Complete)`
instances. It takes the cleaner of two batches and asserts the per-script delta
is below the tightened 90 KiB budget. Phase A5's original target was 100 KiB;
session 244 removed the per-script compiled `require` wrapper, and the lower
budget locks in that gain. Use retained bytes for this budget instead of
`GC.GetAllocatedBytesForCurrentThread`: construction allocates about 137 KiB per
script but most of it is temporary parser/module-registration garbage, and the
gate is about what a live script keeps.

Live bytes are `GCMemoryInfo.HeapSizeBytes - GCMemoryInfo.FragmentedBytes`, not
`GC.GetTotalMemory(forceFullCollection: true)`. On arm64 macOS the latter
tracks the spanned heap range: the same build measured 262,922 B/script there
and 94,072 B/script on Linux for the same build. Heap size minus fragmentation
measured the same
build at 89,197 B (macOS arm64), 93,897 B (Linux x64), and 84,386 B (Windows
x64) for the earlier deferred-handle variant; the committed eager-handle
design measured 94,824 B on Linux x64 before session 244 and stays under the
budget on all three CI runners. The test also gates construction allocation at
200 KiB/script (about 137 KiB observed after session 244; the parent revision
allocated 314,753 B before session 243 and 167,092 B before session 244).

Session 243 removed the three retained owners that kept `new Script()` at
242,496 B: the per-`ByteCode` `LoopTracker` pre-sized 16,384 loop slots
(131,072 B), one `CallbackFunction.SharedState` per registered callback
(8,784 B), and the buffered reader/writer state behind the standard `io`
handles (about 7.3 KiB). The handles themselves are still created when the io
module opens, so handle identity, registry state, and construction-time stream
capture are unchanged; only the buffers wait for the first read or write.
The measured retained delta was 94,824 B after session 243.

Session 244 replaced the compiled Lua `require` wrapper with a native callback.
That removes its 822 B source string, source references, symbol and name tables,
and 93 emitted instructions from the root chunk of every script. The same
measurement reports 80,998 B retained on Linux x64, so the gate budget dropped
to 90 KiB; construction allocation dropped from 167,092 B to 137,468 B per
script. `require` now also follows reference Lua's `debug.getinfo` C-function
metadata, registry `_LOADED` lookups, truthiness cache rule, and `__index` /
`__newindex` hooks instead of the wrapper's Lua-closure behavior.

`AllocationGateFlagsDeliberateAllocations` is the negative control. It measures
a deliberate `new byte[1024]` per operation and then a single 40-byte
allocation spread across 512 operations. The second case rounds to 0 B/op but
must still be reported as a violation, so the total-bytes comparison itself is
covered.

## Hosted-PR deterministic allocation ratchet

The unit gates above cover specific steady-state paths. The saved
`WallstopStudios.NovaSharp.PerfScenarios` runner additionally records
deterministic `GC.GetAllocatedBytesForCurrentThread()` values and a workload
hash for every scenario; every accepted budget entry must carry a nonnegative
allocation cap, and a new scenario must report a valid allocation measurement
before it can initialize an accepted budget. The `Instruction Count` workflow stores monotonic
allocation and instruction caps on the durable `performance-budget-baseline`
branch with runtime/protocol provenance. Passing main runs may tighten those
caps but never raise them; changed runtime or workload provenance fails until a
reviewed `workflow_dispatch` refresh, and `accept_regression=true` is the
explicit audited path for intentionally accepting a higher value or removing a
budgeted scenario. An intentional PR allocation budget change can bypass the PR
gate only with the reviewed `performance-budget-refresh` label; the report
still lists every override as a warning, while missing or invalid
measurements remain hard failures, and the post-merge manual refresh updates
the durable budget.

The `Benchmarks` workflow runs `scripts/benchmarks/check-allocation-budget.py`
on pull requests and pushes. It builds the saved scenario runner, compares the
deterministic `allocatedBytes` for every scenario discovered from the runner
against the accepted budget using the same `max(64 B, 0.1%)` tolerance, and fails on a regression
without paying the callgrind cost. The same job's canary run injects real
+1 KiB-per-iteration allocations through the same GC counter and budget
evaluator and asserts the gate rejects it. The scheduled `Instruction Count`
workflow repeats that canary as an end-to-end positive control.

Cold compilation retains the separate `ScriptConstructionAllocatedBudgetBytes`
and `ScriptConstructionRetainedBudgetBytes` gates above, along with the Phase
A0 compile/cached-compile B/op gate. The three earlier one-off table-chunk
compile rows remain tracked by [#515](https://github.com/Ambiguous-Interactive/NovaSharp/issues/515).

## Baselines

Measured 2026-12-01 on .NET 8.0.x, Linux x64, with identical values across Lua
5.1 through 5.5. Session 270 added the `StringGsub` and `StringFind` gates on
2026-12-08 on the same host; session 271 added `StringConcatChain` on
2026-12-09, which measured 27,744 B/op on Lua 5.1/5.2 and 11,496 B/op on Lua
5.3–5.5 after scalar chain fusion replaced four intermediate strings per
iteration. Session 241 removed the per-context allocation and the initial
VM stack reservations; session 242 removed the per-step resume-argument and
status tuple arrays. A multi-value yield still owns one result tuple for
concurrency safety: coroutine creation measured 592 B/op in session 242 and
888 B/op at `6daa2fb9`, warmed single-value resume 0 B/op, and the three-value
round trip 120 B/op. Session 334 defers the per-coroutine processor (including
its spare-frame storage) and entry closure until first resume or close, leaving
creation at the coroutine handle plus its weak memory-statistics reference
(about 120–150 B/op, 144 B/op measured on Linux x64, budget 256 B/op); warmed
single-value resume remains 0 B/op.

| Scenario                    | Operation                                        |   Budget (B/op) | Notes                                                                                                              |
| --------------------------- | ------------------------------------------------ | --------------: | ------------------------------------------------------------------------------------------------------------------ |
| `ExecIncr`                  | Compiled numeric `for` loop, 256 increments      |               0 | `ExecIncr` and the loop control path stay allocation free.                                                         |
| `OneResultCall`             | Non-tail Lua-to-Lua call returning one number    |               0 | The Phase A5 one-result call budget.                                                                               |
| `CoroutineCreate`           | Create a suspended coroutine                     |             256 | Coroutine handle and weak tracking only; processor materializes on first resume/close.                             |
| `CoroutineResume`           | Resume a coroutine paused at `coroutine.yield`   |               0 | The processor reuses its yield request; targeted by #240 and #279.                                                 |
| `CoroutineResumeMultiValue` | Resume with three values and yield three values  |             160 | Resume args and status borrow; the yield result is owned (#279).                                                   |
| `TableGetSet`               | 64 integer-key reads and writes                  |               0 | Table access stays inside the VM value stack.                                                                      |
| `InteropCallback`           | CLR `Func<double, double, double>` from Lua      |             384 | Contextful callback invocation; targeted by #240.                                                                  |
| `StringFormat`              | `string.format('%d:%s', i, 'bench')`             |              64 | Only the 48 B result string; 992 B before the direct writer (#385).                                                |
| `StringGsub`                | `string.gsub(s, 'value(%d)', 'v%1')` on 36 chars |             384 | The result string and its builder; argument views and captures copy nothing.                                       |
| `StringFind`                | Failed `string.find(s, 'missing%d')` on 36 chars |               0 | Pattern matching reads the Lua string in place; it allocates nothing.                                              |
| `StringConcatChain`         | 256 × `'a' .. i .. 'b' .. i + 1 .. 'c' .. 'd'`   | 32,768 / 16,384 | One result string per iteration; 47,512 B before session 271's chain fusion. 32 KiB on 5.1/5.2, 16 KiB on 5.3–5.5. |

The budgets are upper bounds. When a deliberate optimization lowers a baseline,
update the constant in `AllocationBaselineTUnitTests` and this table in the same
pull request; do not leave slack for a path that is expected to remain
allocation free. If a platform-specific runtime detail moves a baseline, record
the observed value and the platform in the pull request before updating it.
