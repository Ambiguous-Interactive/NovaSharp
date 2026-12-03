# Session 250 — remove the call argument-count marker

Issue: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `81027906` was
green for Tests, Benchmarks, CSharpier, and Pages.

## Slice

Remove the per-call `LuaValue` argument-count marker from the VM value stack:

- `CallStackItem` already has `BasePointer` and `ArgumentCount`. Lua frames now
  store `BasePointer` at the function slot and `ArgumentCount` on the frame,
  instead of pushing a number marker after the arguments.
- `ExecArgs` reads the frame's `ArgumentCount` instead of the marker.
- `ExecRet` relies on `PopToBasePointer` cropping the function/argument slots;
  the marker pop and double conversion disappear.
- `PerformTco`, CLR entry frames, chunk entry frames, and error-unwind cleanup
  use the same `BasePointer`/`ArgumentCount` contract.
- `VmCallArguments` for `Args` now spans from the current stack count minus the
  argument count, since there is no marker slot to skip.

No Lua-visible behavior changed: fixed arguments, varargs, tuple expansion,
tail-call frame reuse, CLR-to-Lua calls, and error unwinding all keep the same
observable results.

## Measurements

Same-run interleaved `best-of-five` probes, baseline worktree at `81027906`:

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 635–639 ms | 594–624 ms | ~1.06x |
| Tower of Hanoi | 9.41–9.76 ms | 8.93–9.45 ms | ~1.05x |

BenchmarkDotNet `FibonacciRecursive`: main `641,163,650 ns` -> `607,033,550 ns`;
same-run NLua `53,440,326 ns`, moving the ratio from 12.0x to **11.4x**.
`TowerOfHanoi`: main `9,247,201 ns` -> `9,107,052 ns` (local probes show ~1.05x); same-run NLua `777,551 ns` gives **11.7x**. The BDN Hanoi row is noisier than the local interleaved comparison.

## Remaining gap

The A5 2–3x NLua exit gate remains far open. The marker removal saves a
value-stack push/pop and conversions per call; fib is 11.4x and Hanoi about
11.7x NLua. Interpreter dispatch and instruction/object indirection still
dominate. The compact hot/cold frame
layout, A2 packed instructions, and the gated A8 register-VM study remain the
next steps.

## Verification

- `./scripts/test/quick.sh --full` — 16,774 passed, 0 failed.
- Focused ScriptCall, TailCall, Coroutine, ErrorHandling, Close, Processor, and
  Vararg suites — 2,833 tests passed.
- New `CallArgumentLayoutFastPathTUnitTests` (Lua 5.1–5.5) plus extracted
  fixture cover fixed arguments, varargs, tuple returns, and tail-call reuse;
  the fixture matches reference Lua 5.1–5.5.
- Full Lua corpus (2,627 fixtures): 5.1 1,068 / 237 both-error / 0 mismatch;
  5.2 858 / 179 / 0; 5.3 1,042 / 293 / 0; 5.4 1,164 / 302 / 2; 5.5 1,217 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference cases; every
  profile reports zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- VM hot-path allocation lint and suppression lint — clean.
- CSharpier, plan hygiene, and pre-commit are pending.
