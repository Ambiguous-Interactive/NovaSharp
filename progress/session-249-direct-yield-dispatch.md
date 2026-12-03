# Session 249 — direct yield dispatch check

Issue: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `a920dc22` was
green for Tests, Benchmarks, CSharpier, and Pages.

## Slice

Replace the per-instruction `shouldYieldToCaller` flag with a direct branch only
in opcodes that can return `YieldSpecialTrap`:

- Remove the `shouldYieldToCaller = false` assignment and the post-switch check
  that ran for every instruction.
- Yield-capable opcodes now `goto yield_to_calling_coroutine` immediately when
  their handler returns `YieldSpecialTrap`.
- Opcodes that cannot yield lose the flag assignment and the bottom branch
  entirely.

No instruction semantics changed: the same yield boundary is taken for the same
handlers, and opcodes that return other negative sentinels still fall through to
the existing `return_to_native_code` path.

## Measurements

Same-run interleaved `best-of-five` probes on Linux x64, five alternating
rounds. Baseline is a clean worktree at `a920dc22`.

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 682–689 ms | 628–659 ms | ~1.08x |
| Tower of Hanoi | 10.24–10.64 ms | 9.34–9.95 ms | ~1.08x |

BenchmarkDotNet, same worktree baseline:
`FibonacciRecursive` `711,753,836 ns` -> `641,163,650 ns`; NLua was
`54,174,587 ns` / `53,544,644 ns`, moving the ratio from 13.1x to **12.0x**.
`TowerOfHanoi` `9,802,554 ns` -> `9,247,201 ns` (1.06x absolute). The NLua
Hanoi row varied from `732,746 ns` to `897,538 ns` between the two runs, so the
absolute NovaSharp comparison is the reliable signal for that scenario.

## Remaining gap

The A5 2–3x NLua exit gate remains far open. The reliable same-run gains are
about 6–11%, leaving fib at 12.0x NLua and Hanoi still far above the gate. The
remaining cost is interpreter dispatch and instruction/object indirection. The
compact hot/cold frame layout, A2 packed instructions, and the gated A8
register-VM study remain the next steps.

## Verification

- `./scripts/test/quick.sh --full` — 16,769 passed, 0 failed.
- Focused Coroutine, TailCall, ScriptCall, Processor, Debug, ErrorHandling, and
  Close suites — 3,551 tests passed.
- New `YieldDispatchFastPathTUnitTests` (Lua 5.1–5.5) and extracted fixture
  cover yields across calls, loop jumps, and returns; fixture matches reference
  Lua 5.1–5.5.
- Full Lua corpus (2,626 fixtures): 5.1 1,067 / 237 both-error / 0 mismatch;
  5.2 857 / 179 / 0; 5.3 1,041 / 293 / 0; 5.4 1,163 / 302 / 2; 5.5 1,216 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference cases; every
  profile reports zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- VM hot-path allocation lint and suppression lint — clean.
- CSharpier, plan hygiene, and pre-commit are pending.
