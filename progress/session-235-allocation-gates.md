# Session 235 — Hot-path allocation gates

## Objective

Complete [#249](https://github.com/Ambiguous-Interactive/NovaSharp/issues/249):
add deterministic per-path allocation tests with exact byte budgets, a
deliberate-allocation negative control, and pull-request coverage.

## Carry-forward audit

- Local `main` matched `github/main` at `945406ac`.
- `main` CI was green at `945406ac` (Tests, Benchmarks, CSharpier, and pages
  builds all completed successfully).
- No open pull requests were present.
- The issue inventory returned 50 issues on the first page and 20 on the second,
  so all 70 open issues were read and pagination was exhausted. The
  gameplay-facing parity backlog remains #124, #125, #138, #169, #175, #176,
  #192, #199, #201, #207, #208, #212, #217, and #229. `PLAN.md` keeps the
  quality-platform Wave 1 as the current priority, so this session continued
  with the next deterministic-performance slice, #249.

## Changes

- Added `AllocationBaselineTUnitTests`, a `NotInParallel` TUnit suite that
  measures one compiled numeric for loop (`ExecIncr`), a non-tail Lua-to-Lua call that
  returns one result, coroutine create and resume, integer-key table get/set,
  and a CLR callback invoked from Lua across all Lua 5.1–5.5 profiles.
- Every measurement warms the path, forces `GC.Collect`,
  `GC.WaitForPendingFinalizers`, and `GC.Collect`, then records
  `GC.GetAllocatedBytesForCurrentThread` over a fixed iteration count. A short
  post-collection warmup settles weak pools and tiered compilation before the
  snapshot, and the interop window uses 128 measured operations to stay below a
  gen0 collection. The assertion compares total allocated bytes with the budget
  multiplied by the iteration count, so an intermittent allocation cannot round
  down to zero; per-operation bytes are reported for diagnostics only. Each
  scenario retries up to three windows so a sporadic macOS arm64 runtime
  bookkeeping allocation cannot fail an otherwise allocation-free path; a
  recurring allocation still appears in every window and fails. Budgets are
  fixed byte counts, not percentages, and the report lists every scenario's
  measured bytes and budget when any gate fails.
- Added `AllocationGateFlagsDeliberateAllocations` as the negative control: it
  measures a deliberate `new byte[1024]` per operation and a single 40-byte
  allocation spread across 512 operations, proving both the budget evaluator and
  the total-bytes comparison detect allocations. A temporary `new byte[16]`
  injected into the `ExecIncr` path failed the focused suite before the probe was
  removed.
- Added `LuaFixtures/AllocationBaselineTUnitTests` covering the pure-Lua
  scenarios against reference Lua 5.1–5.5.
- Documented the method, baselines, and update procedure in
  `docs/quality/allocation-gates.md` and linked it from the docs index.
- Removed completed #249 from the quality-platform Wave 1 list in `PLAN.md`.

## Baselines

Measured on .NET 8.0.x, Linux x64; values were identical across Lua 5.1–5.5.
Coroutine creation measured 17,397–17,399 B/op across runs.

| Scenario          | Budget (B/op) |
| ----------------- | ------------: |
| `ExecIncr`        |             0 |
| `OneResultCall`   |             0 |
| `CoroutineCreate` |        17,600 |
| `CoroutineResume` |            48 |
| `TableGetSet`     |             0 |
| `InteropCallback` |           384 |

## Verification

- `./scripts/test/quick.sh --full -c AllocationBaseline`: 6 passed, including
  all five Lua profiles and the negative control.
- The injected `new byte[16]` probe failed the same suite with
  `ExecIncr: 40 B/op, 20480 B total (budget 0 B/op, 0 B total) VIOLATION`;
  reverting it returned the suite to green. The negative control also proves a
  single 40-byte allocation across 512 operations is flagged even though its
  per-operation value rounds to 0.
- The fixture prints `PASS` under reference Lua 5.1, 5.2, 5.3, 5.4, and 5.5 and
  under NovaSharp 5.4 batch execution.
- `python3 tools/test_lua_fixture_metadata.py`: 6 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` completed with
  2,117 extracted snippets and no changes to existing corpus files.
- Full quick tests, solution build, formatting, and pre-commit gates are
  recorded in the pull request.

## Post-merge macOS RCA

`#265` merged as `8cd09ee0`, but the first `main` test run failed macOS arm64
`dotnet-tests` in `HotPathsStayWithinDocumentedAllocationBudgets(Lua53)`:
`OneResultCall` reported 792 B total (1 B/op) against a zero budget. The same
fixed 792-byte event appeared in the earlier pull-request run in different
scenarios, so it is runtime bookkeeping rather than a path allocation. The gate
now retries up to three measurement windows and requires one exact clean window;
the failure report names the best total and whether any clean attempt occurred.
The fix is tracked by the follow-up pull request from `fix/allocation-gate-noise`.

