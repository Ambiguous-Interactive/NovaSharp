# Session 248 — non-tail Lua call fast path and inlined hot accessors

Issue: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `8407e3cd` was
green for Tests, Benchmarks, CSharpier, and Pages.

## Slice

- Add `InternalExecCallLuaNoTail` for ordinary `OpCode.Call` sites whose next
  instruction is not a one-value `Ret`. It handles the common Lua-function case
  directly: validate the sandbox depth, read the call source, push the argument
  count, rent a frame, set only the fields a plain Lua frame needs, and enter the
  function. Tail-call sites, `ThisCall`, callbacks, metamethod calls, and
  non-function values continue through `InternalExecCall`.
- Mark `LuaValue.ToScalar`, both `LuaValue.NewNumber` overloads, `LuaNumber.Add`,
  `LuaNumber.Subtract`, and `FastStack.EnsureCapacity` as aggressively inlined.
  These are called from every arithmetic/call-stack operation and were below the
  JIT's automatic inline threshold only because of surrounding method size.

No Lua-visible behavior changed: tail-call reuse, close handling, error
decoration, debugger frames, and sandbox stack limits still use the existing
paths.

## Measurements

Same-run interleaved `best-of-five` prepared-chunk probes on Linux x64, five
alternating rounds. Baseline is a clean worktree at `8407e3cd`.

| Scenario | Baseline | After | Speedup |
| --- | ---: | ---: | ---: |
| `fib(30)` | 691–698 ms | 630–638 ms | ~1.09x |
| Tower of Hanoi | 10.3–11.2 ms | 9.66–10.07 ms | ~1.06x |

BenchmarkDotNet `FibonacciRecursive`: main `730,848,328 ns` → `649,544,659 ns`;
same-run NLua `53,794,369 ns`, moving the ratio from 13.6x to **12.1x**.
`TowerOfHanoi`: main `9,911,089 ns` → `8,912,139 ns`; same-run NLua
`736,183 ns`, moving from 13.5x to **12.1x**.

## Remaining gap

The A5 2–3x NLua exit gate remains far open. `fib(30)` and Hanoi are both about
12.1x NLua after this slice. The remaining cost is dominated by interpreter
dispatch and instruction/object indirection. The compact hot/cold frame layout,
A2 packed instructions, and the gated A8 register-VM study remain the next
steps.

## Verification

- `./scripts/test/quick.sh --full` — 16,759 passed, 0 failed.
- Focused ScriptCall, TailCall, Processor, Coroutine, ErrorHandling, Debug, and
  Close suites — 3,546 tests passed.
- New `NonTailCallFastPathTUnitTests` runs on Lua 5.1–5.5 and covers
  multi-value arguments/results, callable-table fallback, CLR-callback fallback,
  and nested Lua calls; its extracted fixture matches reference Lua 5.1–5.5.
- Existing sandbox recursion tests cover the non-tail sandbox depth check.
- Full Lua corpus (2,624 fixtures): 5.1 1,065 / 237 both-error / 0 mismatch;
  5.2 855 / 179 / 0; 5.3 1,039 / 293 / 0; 5.4 1,161 / 302 / 2; 5.5 1,214 / 314 / 0.
  The two 5.4 mismatches are the pre-existing local-reference cases; every
  profile reports zero new or changed both-error entries.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- `check-plan-hygiene.py`, VM hot-path allocation lint, suppression lint, and
  CSharpier — clean.
- Pre-commit is pending.
