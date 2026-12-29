# Session 348 — numeric for-prep fast path and EightQueens scenario

Continues the table/math/call NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108). Hosted
`EightQueens` remained about 2.08x NLua. Callgrind showed `ExecForPrep` taking
about 276 instructions per loop entry (including a large stack-frame setup) even
for ordinary Lua 5.3+ integer loops such as `for i = 1, x - 1`.

## Change

- Split `ExecForPrep` into a compact Lua 5.3+ integer-loop fast path and a
  `NoInlining` `ExecForPrepSlow` fallback. When all three raw controls are
  already integer numbers and the step is nonzero, the fast path validates and
  writes the remaining-iteration counter directly from the raw stack slots,
  preserving skip checks, negative-step unsigned magnitude division, and
  full-range counter capping. Float loops, zero-step version behavior, string
  coercion, non-number errors, and all other version profiles remain on the
  existing fallback path.
- Add the deterministic `EightQueens` scenario (the comparison suite's N=8
  backtracking solver) to the perf runner and instruction-count harness; the
  harness now covers twelve scenarios. Update the harness documentation.
- Add `IntegerFastPathNavigationMatchesReference.lua` and an all-version C#
  test covering ascending/descending loops, nonzero steps, empty/skipped
  ranges, negative ranges, float controls, and large exact integer bounds.

## Measurements

Local deterministic callgrind A/B against `9ed1f03c` (same saved scenario
runner, equal outputs, A=4 runs, B=1 run, quiet/total/native gates):

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,167,037 | 6,149,373 | −0.286% | −0.302% | −1.337% | **PASS** |
| `OneResultCall` | 8,739,760 | 8,739,760 | +0.000% | +0.030% | +0.485% | **PASS** |
| `CoroutineResume` | 7,965,809 | 7,965,809 | +0.000% | −0.006% | −0.001% | **PASS** |
| `TableGetSet` | 17,184,948 | 17,114,292 | −0.411% | −0.406% | −0.870% | **PASS** |
| `TableIntFillIter` | 12,137,102 | 12,121,646 | −0.127% | −0.101% | −0.680% | **PASS** |
| `EightQueens` | 7,374,612 | 7,099,205 | **−3.735%** | −3.724% | −0.840% | **IMPROVEMENT** |
| `TowerOfHanoi` | 50,935,780 | 50,935,499 | −0.001% | −0.004% | −1.091% | **PASS** |
| `NBody` | 12,279,468 | 12,088,585 | **−1.554%** | −1.509% | −0.591% | **IMPROVEMENT** |
| `SpectralNorm` | 97,165,013 | 96,821,945 | −0.353% | −0.353% | −1.263% | **PASS** |
| `FibonacciRecursive` | 53,471,507 | 53,471,507 | +0.000% | −0.005% | −0.002% | **PASS** |
| `TableChurn` | 26,065,202 | 26,062,994 | −0.008% | −0.006% | −1.070% | **PASS** |
| `ClrInterop` | 13,055,888 | 12,773,172 | **−2.165%** | −2.195% | −1.524% | **IMPROVEMENT** |

`EightQueens` changes were `ExecForPrep` −205,547, `CastToLuaNumber` −55,888,
and `TryResolveIntegerForLimit` −13,972. All twelve scenarios passed the
quiet/total/native gates with equal output digests; the largest native delta
was +0.485% on `OneResultCall`.

## Validation

- New fixture matched reference `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  byte-for-byte.
- `./scripts/test/quick.sh --full -c NumericForLoopTUnitTests` — 237 passed,
  0 failed, 0 skipped.
- `./scripts/test/quick.sh` — 16,552 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — pass.
- Residual: hosted table/math/call-heavy rows still trail NLua; Unity
  Mono/IL2CPP/WebGL evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
