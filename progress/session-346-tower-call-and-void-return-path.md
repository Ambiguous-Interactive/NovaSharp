# Session 346 — four-argument call binding, boolean stores, and void returns

Continues the call-heavy NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).
Hosted `TowerOfHanoi` was 2.36x NLua. Callgrind showed four-argument
recursive calls paying both the slow argument dispatcher and the general
four-parameter binder, while comparison results and void returns paid
temporary `LuaValue` struct copy/write-barrier helper costs.

## Change

- Split exact four-argument scalar binding into a compact `ExecArgsFixedFour`
  helper reached through the existing slow-dispatcher call site, with the
  remaining fallback logic in `ExecArgsDispatchSlowCore`. The hot fused
  dispatch frame stays unchanged, avoiding JIT growth regressions in
  `FibonacciRecursive`/`SpectralNorm`.
- Add `LuaValue.CopyBooleanTo` and `LuaValue.CopyVoidTo` direct-layout helpers
  and use them for plain/guarded comparison result stores and `TryFastReturnVoid`
  so booleans and void returns avoid temporary `LuaValue` struct copies and
  write-barrier helpers.
- Add the deterministic `TowerOfHanoi` scenario (1,000 recursive four-argument
  disk-move traversals with leaves counted in the checked result, expected
  `16000`) to the perf runner and instruction-count harness; the harness now
  covers eleven scenarios.
- Add a cross-version Lua fixture and C# test covering exact four-argument
  calls, missing/extra arguments, multi-return expansion, varargs fallback,
  recursive void returns, and boolean comparison stores across plain, sandboxed,
  and debugger dispatch modes.

## Measurements

Local deterministic callgrind A/B against `f2705601` (baseline runner built
from `main` with the same `TowerOfHanoi` scenario code, equal outputs, A=4
runs, B=1 run):

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,284,136 | 6,284,127 | −0.000% | −0.066% | −0.459% | **PASS** |
| `OneResultCall` | 8,760,884 | 8,760,900 | +0.000% | +0.001% | +0.017% | **PASS** |
| `CoroutineResume` | 7,980,570 | 7,980,258 | −0.004% | −0.056% | −0.459% | **PASS** |
| `TableGetSet` | 17,793,285 | 17,793,293 | +0.000% | +0.015% | +0.478% | **PASS** |
| `TableIntFillIter` | 12,951,445 | 12,951,477 | +0.000% | −0.019% | −0.479% | **PASS** |
| `TowerOfHanoi` | 52,752,203 | 51,031,211 | **−3.262%** | −3.260% | −0.140% | **IMPROVEMENT** |
| `NBody` | 12,343,814 | 12,342,839 | −0.008% | −0.026% | −0.056% | **PASS** |
| `SpectralNorm` | 98,909,580 | 98,909,273 | −0.000% | −0.000% | −0.241% | **PASS** |
| `FibonacciRecursive` | 53,617,142 | 53,559,837 | −0.107% | −0.104% | +0.024% | **PASS** |
| `TableChurn` | 26,075,970 | 26,075,490 | −0.002% | +0.002% | +0.023% | **PASS** |
| `ClrInterop` | 13,136,918 | 13,136,934 | +0.000% | −0.008% | −0.216% | **PASS** |

`TowerOfHanoi` changes were `ExecArgsFixedMany` −5,363,000, `ExecArgsFixedFour`
+4,836,000, `ExecArgsDispatchSlow` −651,019, `ExecLessPlain` −295,000, and
`TryFastReturnVoid` −248,008. All eleven scenarios passed the quiet/total/native
gates with equal output digests.

## Validation

- New fixture matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  byte-for-byte:
  `1:2:3:4|1:2:3:nil|100|10|12342|true|false|true|false|true|false|7|true|lt|le|other`.
- `./scripts/test/quick.sh --full` — 16,542 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- Residual: hosted `TowerOfHanoi` still trails NLua and the broader
  table/call-heavy rows remain above parity; Unity Mono/IL2CPP/WebGL evidence
  remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
