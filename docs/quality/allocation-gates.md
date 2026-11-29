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
shared pool. The suite includes a regression that drains the shared pool and
asserts a Lua call still allocates 0 bytes. A scenario is also measured up to
three times as a safety net for other platform bookkeeping: the first exact
clean window passes, and a failure reports the best of the three totals. A
recurring allocation appears in every window and still fails; the negative
control proves the total-bytes comparison itself.

`AllocationGateFlagsDeliberateAllocations` is the negative control. It measures
a deliberate `new byte[1024]` per operation and then a single 40-byte
allocation spread across 512 operations. The second case rounds to 0 B/op but
must still be reported as a violation, so the total-bytes comparison itself is
covered.

## Baselines

Measured 2026-11-29 on .NET 8.0.x, Linux x64, with identical values across Lua
5.1 through 5.5. Coroutine creation measured 17,397–17,399 B/op across runs;
its budget keeps a 200-byte guard band for allocation-accounting variance and
still fails on a 256-byte regression.

| Scenario          | Operation                                      | Budget (B/op) | Notes                                                      |
| ----------------- | ---------------------------------------------- | ------------: | ---------------------------------------------------------- |
| `ExecIncr`        | Compiled numeric `for` loop, 256 increments    |             0 | `ExecIncr` and the loop control path stay allocation free. |
| `OneResultCall`   | Non-tail Lua-to-Lua call returning one number  |             0 | The Phase A5 one-result call budget.                       |
| `CoroutineCreate` | Create a suspended coroutine                   |        17,600 | Processor and initial stack sizing; targeted by #240.      |
| `CoroutineResume` | Resume a coroutine paused at `coroutine.yield` |            48 | The processor reuses its yield request; targeted by #240.  |
| `TableGetSet`     | 64 integer-key reads and writes                |             0 | Table access stays inside the VM value stack.              |
| `InteropCallback` | CLR `Func<double, double, double>` from Lua    |           384 | Contextful callback invocation; targeted by #240.          |

The budgets are upper bounds. When a deliberate optimization lowers a baseline,
update the constant in `AllocationBaselineTUnitTests` and this table in the same
pull request; do not leave slack for a path that is expected to remain
allocation free. If a platform-specific runtime detail moves a baseline, record
the observed value and the platform in the pull request before updating it.
