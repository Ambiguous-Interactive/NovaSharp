# Session 245 — block-close fast path and ordinary-call throughput

Issue: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) (Phase A5
call paths).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 71 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list --state
open` returned `[]`, so there was no in-progress PR to carry forward. The latest
`main` commit `1eb353a1` was green for Tests, CSharpier, Benchmarks, Pages, and the
dependency lanes.

Gameplay-impact ranking keeps Lua-visible semantics first, then the A5 call-path
and lifecycle gates (#108), then API/Unity surface work. The highest-impact
measured slice was the ordinary-call path: every Lua call, including functions with
no to-be-closed locals, rented and returned a pooled `List<List<SymbolRef>>` and
`HashSet<int>` at frame entry, and rented an empty `List<SymbolRef>` for every
entered block. Those rents take a lock on shared pools and dominated `fib(30)`.

## Slice

Teach the VM that block-close bookkeeping is only needed when a frame or block
actually owns to-be-closed locals:

- `ExecBeginFn` scans the frame's debug symbols first and only rents the outer
  block-close list and index set when a root-scope `<close>` local exists.
- `ExecEnter` returns after clearing the block's local slots when the block has no
  closers, instead of pushing an empty closers list.
- `ExecLeave`/`ExecExit` pop and run a block's closers only when that block's
  instruction carries closers. Empty blocks therefore leave an enclosing
  frame-level closer list untouched.
- The unused internal `CallStackItemPools` wrapper and its dedicated tests were
  removed; the only production caller was the old unconditional entry path, and
  every helper it exposed is already available through `ListPool<T>`/`HashSetPool<T>`.

No Lua-visible behavior changed. Blocks with closers keep the same ordering,
goto/return unwinding, error propagation, and tail-call rules; ordinary blocks
still clear their local slots on entry and exit.

## Measurements

Same-run interleaved probes on one Linux x64 host. Each probe runs a prepared
compiled chunk five times and reports the median; the baseline is a clean worktree
at `1eb353a1`, and `after` is this branch. Three alternating rounds:

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 1,208–1,216 ms | 734–758 ms | 1.61x |
| Tower of Hanoi | 17.43–17.61 ms | 11.66–12.05 ms | 1.47x |
| Eight Queens | 2.30–2.41 ms | 1.85–1.94 ms | 1.23x |
| Binary Trees | 52.0–54.1 ms | 41.2–43.6 ms | 1.25x |
| Spectral Norm | 33.9–35.7 ms | 29.3–31.2 ms | 1.13x |
| NBody | 4.89–5.03 ms | 4.70–5.12 ms | flat |

BenchmarkDotNet same-machine comparison for `FibonacciRecursive` (short-run job,
ten iterations): baseline `1,254,566,493 ns` / 192 B; after `765,013,114 ns` /
192 B. NLua measured `57,686,342 ns` before and `55,477,430 ns` after, so the
ratio moved from 21.7x to 13.8x. Lua-CSharp measured `109,712,295 ns` before and
`105,176,187 ns` after, so the ratio moved from 11.4x to 7.3x. `TowerOfHanoi`
measured `11,029,688 ns` after against NLua `778,256 ns`, or 14.2x; the
pre-slice issue baseline was 20.27x. The A5 2–3x NLua exit gate is still open;
this slice removes cold close bookkeeping from every ordinary call rather than
changing the frame layout that remains the dominant cost.

## Regression coverage

- `ProcessorBlockScopeFastPathTUnitTests.NestedBlocksKeepPerCallLocalStateIsolated`
  runs on Lua 5.1–5.5 and checks that reuse across `do`, `if`, and `while` blocks
  keeps per-call locals isolated.
- `NestedBlocksWithoutClosersPreserveEnclosingCloseScope` runs on Lua 5.4/5.5 and
  fails if an empty nested block pops an enclosing `<close>` list early.
- Both snippets are extracted as standalone corpus fixtures and were run against
  reference Lua 5.1–5.5 (the close fixture on 5.4/5.5) plus the NovaSharp CLI.

## Verification

- `./scripts/test/quick.sh --full` — 16,752 passed, 0 failed (after removing the
  17 obsolete `CallStackItemPools` helper tests).
- Focused close/scope suites — 302 close, 928 coroutine, 44 goto, 242 for-loop,
  3 scope-block, 676 processor tests passed; the new class passed 7/7.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built with the interpreter and companion assemblies.
- Full Lua corpus (2,623 fixtures): 5.1 1,064 / 237 both-error / 0 mismatch;
  5.2 854 / 179 / 0; 5.3 1,038 / 293 / 0; 5.4 1,160 / 302 / 2; 5.5 1,213 / 314 /
  0. The two 5.4 mismatches are the pre-existing local-reference
  `TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`
  cases recorded in earlier sessions; CI builds Lua 5.4 from source and does not
  reproduce them. Every profile reports zero new or changed both-error entries.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, `check-plan-hygiene.py`, and
  `dotnet tool run csharpier check .` — clean.
