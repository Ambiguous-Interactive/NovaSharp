# Session 347 — direct table-value copies and inlined loop/index handlers

Continues the table/math NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108). Hosted
`TableIntFillIter`, `TableGetSet`, and `SpectralNorm` still trailed NLua.
Callgrind showed local integer table reads copying a `LuaValue` through a
temporary local and then again onto the value stack, while `ExecForLoop` and
`ExecIndexLocal` paid out-of-line call prologues on every loop iteration.

## Change

- Replace `TryRawGetNonNilInt` with a destination-copy fast path
  (`TryRawCopyNonNilPositiveIntTo` / `TableStorage.TryCopyNonNilIntTo`) that
  copies dense-array and hash-node hits directly into the reserved stack slot.
  Misses roll back the reserved slot before the existing fallback runs, so
  present-nil entries, metatables, dynamic indexes, and error ordering are
  unchanged.
- Mark `ExecIndexLocal` and `ExecForLoop` with
  `MethodImplOptions.AggressiveInlining` so their compact hot paths inline into
  plain dispatch while cold fallbacks remain out of line. The deterministic
  native-instruction gate stayed below 1% (largest observed +0.708%).
- Add a cross-version fixture and C# test covering array and sparse/hash integer
  hits, missing keys, nil writes, fractional/zero/negative keys, metatable
  fallback, dynamic base/index expressions, and named-field hits/misses across
  plain, sandboxed, and debugger dispatch modes.
- Rejected a follow-up direct-copy variant for `NamedIndexCache` reads after it
  regressed NBody (+0.33% against the pre-slice baseline); it was reverted.

## Measurements

Local deterministic callgrind A/B against `54db6ccc` (same saved scenario
runner, equal outputs, A=4 runs, B=1 run, quiet/total/native gates):

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,282,874 | 6,168,059 | **−1.827%** | −1.837% | +0.211% | **IMPROVEMENT** |
| `OneResultCall` | 8,761,970 | 8,741,492 | −0.234% | −0.229% | +0.687% | **PASS** |
| `CoroutineResume` | 7,979,005 | 7,966,715 | −0.154% | −0.116% | +0.700% | **PASS** |
| `TableGetSet` | 17,791,806 | 17,185,855 | **−3.406%** | −3.403% | +0.175% | **IMPROVEMENT** |
| `TableIntFillIter` | 12,953,604 | 12,140,332 | **−6.278%** | −6.264% | +0.432% | **IMPROVEMENT** |
| `TowerOfHanoi` | 51,030,994 | 50,936,991 | −0.184% | −0.186% | −0.028% | **PASS** |
| `NBody` | 12,341,232 | 12,283,231 | −0.470% | −0.458% | +0.540% | **PASS** |
| `SpectralNorm` | 98,907,256 | 97,168,486 | **−1.758%** | −1.755% | +0.405% | **IMPROVEMENT** |
| `FibonacciRecursive` | 53,559,854 | 53,473,889 | −0.161% | −0.161% | +0.708% | **PASS** |
| `TableChurn` | 26,074,003 | 26,066,531 | −0.029% | −0.029% | −0.012% | **PASS** |
| `ClrInterop` | 13,135,664 | 13,056,818 | −0.600% | −0.577% | +0.442% | **IMPROVEMENT** |

`TableIntFillIter` changes were `ExecIndexLocal` −2,703,355,
`ExecForLoop` −1,865,632, and inlined `RunPlainDispatchLoop` +3,755,753.
`SpectralNorm` removed 3,973,200 `ExecIndexLocal` and 2,600,361 `ExecForLoop`
instructions while adding 4,834,791 inlined dispatch instructions.
`TableGetSet` removed 1,802,240 `ExecIndexLocal` and 1,299,712 `ExecForLoop`
instructions. All eleven scenarios passed the quiet/total/native gates with
equal output digests.

## Validation

- New fixture matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  byte-for-byte.
- `./scripts/test/quick.sh --full -c ProcessorIndexDirectCopy` — 5 passed,
  0 failed, 0 skipped (plain, sandboxed, debugger modes across all versions).
- `./scripts/test/quick.sh --full` — 16,547 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- Residual: hosted table/math/call-heavy rows still trail NLua; Unity
  Mono/IL2CPP/WebGL evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
