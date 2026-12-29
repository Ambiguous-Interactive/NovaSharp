# Session 344 — recursive call and comparison plain-dispatch path

Continues the call-heavy NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).
Callgrind profiling of `FibonacciRecursive` and `OneResultCall` showed the
remaining overhead concentrated in one/two-argument binding, closure loads on
call-frame setup, and comparison/fused-result dispatch.

## Change

- Store the executing `Closure` directly on `CallStackItem` (`FunctionClosure`)
  and materialize the debug-facing `Function` `LuaValue` lazily. Shared call
  and chunk-entry frames avoid a `LuaValue` write and repeated closure unwraps;
  `Reset` clears the closure reference for pooled reuse.
- Keep the exact one-scalar `ExecArgs` fast path inline only on the fused
  Meta/BeginFn entry that normal Lua calls use; separate `Args`/`BeginFn`
  dispatches go through out-of-line wrappers and the general binder lives in a
  `NoInlining` slow helper. This avoids duplicating the binder inside the
  dispatch loop, which cut JIT/native instruction growth from a gate failure to
  a clear pass while retaining the hot-path win.
- Split integer literal subtraction into an inline fast path and an
  out-of-line float/fallback helper.
- Add plain-dispatch comparison handlers for literal and stack `Eq`, `Less`,
  and `LessEq` operations. Built-in numeric, string, boolean, and identity
  results use unguarded store paths and fuse the compiler-emitted coercion;
  metamethod and tuple/void slow paths keep the existing guarded handlers.
  Literal handlers read fused `ToBool`/`CNot` results through the flat
  instruction cache with direct offset access.
- Mark `ClosureContext.GetSlot` and `RentCallFrame` aggressive-inline.
- Add a `FibonacciRecursive` deterministic scenario at input 22 to
  `WallstopStudios.NovaSharp.PerfScenarios`, register it with
  `scripts/benchmarks/instruction-deltas.py`, and update the harness docs to
  list nine scenarios.
- Add `CompilerDispatchFoldingTUnitTests/RecursiveCallAndComparisonDispatchMatchesAcrossModes.lua`
  plus its C# test to cover recursive calls, fixed arity binding, multi-return
  expansion, comparisons, and metamethod fallback across Lua 5.1–5.5 in plain,
  sandboxed, and debugger modes. Add a pooled-frame test for the closure-backed
  `Function` property and regenerate the corpus manifest (2,082 snippets,
  1,644 comparable).

## Measurements

Local deterministic callgrind A/B against `519e7773` (baseline runner built
from `main` with the same `FibonacciRecursive` scenario code, equal result
digests, A=4 runs, B=1 run):

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,367,918 | 6,365,170 | −0.043% | +0.009% | +0.613% | **PASS** |
| `OneResultCall` | 9,151,269 | 8,799,020 | **−3.849%** | −3.875% | −0.359% | **IMPROVEMENT** |
| `CoroutineResume` | 8,021,552 | 7,980,553 | −0.511% | −0.544% | +0.164% | **IMPROVEMENT** |
| `TableGetSet` | 18,376,459 | 18,373,647 | −0.015% | −0.031% | −0.101% | **PASS** |
| `NBody` | 12,682,922 | 12,674,872 | −0.063% | −0.075% | −0.292% | **PASS** |
| `SpectralNorm` | 102,053,164 | 101,619,561 | −0.425% | −0.425% | +0.038% | **PASS** |
| `FibonacciRecursive` | 57,056,426 | 53,961,522 | **−5.424%** | −5.431% | −0.474% | **IMPROVEMENT** |
| `TableChurn` | 26,104,778 | 26,084,691 | −0.077% | −0.066% | +0.171% | **PASS** |
| `ClrInterop` | 13,353,753 | 13,217,570 | −1.020% | −1.000% | +0.194% | **IMPROVEMENT** |

Largest `FibonacciRecursive` quiet changes: `ExecBinaryLiteralLess` −5,989,231,
`ExecBinaryLiteralLessPlain` +5,416,101, `ExecArgs` −3,782,690,
`RunPlainDispatchLoop` +3,094,657, and `RentCallFrame` −1,661,842. The largest
`OneResultCall` changes were `ExecArgs` −540,736, `RunPlainDispatchLoop`
+376,837, and `RentCallFrame` −237,602. All scenarios improved or passed the
0.5% regression gate with equal output digests.

## Validation

- New fixture matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  byte-for-byte:
  `true|false|false|true|true|false|true|false|true|false|true|false|true|false|true|true|lt|lt|le|eq|other|gt|55|1|x|true|nil|nil|1:2|1:nil|nil:nil|1:2|10:20|10|true|false|true|true|false`.
- `./scripts/test/quick.sh --full` — 16,532 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation audit refresh, PLAN hygiene, VM hot-path allocation lint,
  suppression check, yaml/actionlint, skill metadata, Liquid syntax).
- Residual: call-heavy comparison and 1/2-argument recursion still trail NLua
  on hosted comparison rows; Unity Mono/IL2CPP/WebGL evidence remains blocked
  on [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
