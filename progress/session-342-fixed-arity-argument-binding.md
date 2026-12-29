# Session 342 — fixed-arity call binding for hot recursive workloads

Continues the call-heavy NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108). Hosted
comparison rows for `TowerOfHanoi`, `EightQueens`, and `FibonacciRecursive`
remain above NLua, and callgrind profiling showed the four-parameter
`TowerOfHanoi` worker was falling into `ExecArgsGeneral` for every call.

## Change

- Add an out-of-line fixed-arity fast path for exact 3- and 4-parameter Lua
  calls (`ExecArgsFixedMany`). It binds scalars directly from the value stack,
  rejects varargs/tuple/void inputs to the existing general fallback, and keeps
  the new helper out of line so the seven existing deterministic gate
  scenarios do not pay its JIT compilation cost.
- Keep `CallStackItem.Reset` local-scope clearing on its unrolled path. An
  experimental `Array.Clear` replacement reduced quiet instructions but moved
  roughly twice as many instructions into native memset work, increasing total
  instructions and native-gate risk; it was reverted.
- Add `FixedArityArgumentBindingMatchesAcrossDispatchModes.lua` covering exact
  3/4-argument calls, nil/boolean arguments, missing arguments, captured
  parameters, multi-return tuple expansion, and varargs fallback across Lua
  5.1–5.5 in plain, sandboxed, and debugger dispatch modes.

## Measurements

Local callgrind against `03a9c497` (same runner, equal results):

| Workload | Quiet delta | Native delta | Notes |
| --- | ---: | ---: | --- |
| TowerOfHanoi script (5 runs) | **−5.08%** | +0.72% | 256,103,747 → 243,084,143 quiet instructions |
| Fibonacci `fib(24)` script | +0.10% | +0.01% | unchanged 1-arg path; regression guard only |
| Existing PerfScenarios single profiles | ≤ +0.06% | within ±0.46% | `ExecIncr`, `OneResultCall`, `CoroutineResume`, `TableGetSet`, `NBody`; equal outputs |

The TowerOfHanoi quiet reduction comes from replacing the general argument
binder with direct four-parameter slot assignments; existing deterministic
scenarios remain essentially unchanged.

## Validation

- Focused `FixedArityArgumentBindingMatchesAcrossDispatchModes` (5 versions) —
  passed; reference `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  produced the identical summary
  `1:2:3:4|a:b:c:d|true:false:nil:0|1:2:3:nil|60|30|0|1234|abcd|10:20:30:40|1:10:20:30|1:2:3:4:2|1:2:3:nil:0`.
- `./scripts/test/quick.sh` — 16,516 passed, 0 failed, 0 skipped.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation audit refresh, PLAN hygiene, VM hot-path allocation lint,
  suppression check, yaml/actionlint, skill metadata, Liquid syntax).
- Residual: call overhead in 1/2-arg recursion (Fibonacci/EightQueens) and
  comparison/return dispatch remain the next call-heavy targets; Unity
  Mono/IL2CPP/WebGL evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
