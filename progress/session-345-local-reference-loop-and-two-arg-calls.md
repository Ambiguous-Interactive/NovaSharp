# Session 345 — local-slot references, fresh loop bindings, and two-argument calls

Continues the call-heavy and table/math NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).
Hosted `TableIntFillIter` was 2.23x NLua, `NBody` 1.60x, and
`SpectralNorm` 1.47x. Callgrind showed local table reads copying `LuaValue`
out of `ValueSlot`, loop back-edges rebuilding whole `ValueSlot` structs
through write-barrier helpers, and exact two-argument Lua calls leaving the
hot fused dispatch path for `ExecArgsDispatchSlow`.

## Change

- Add `ValueSlot.GetValueReference(ref ValueSlot)`/`UpvalueCell.ValueReference`
  so `ExecIndexLocal`, `ExecIndexLocalNamed`, and `ExecIndexSetLocalNamed` read
  the live inline or captured value by reference instead of copying a 24-byte
  `LuaValue`; slow fallbacks copy only on misses.
- Replace loop-control `new ValueSlot(...)` struct copies with
  `ValueSlot.AssignFresh`/`AssignFreshInteger`/`AssignFreshNumber`. Integer and
  float loop helpers write scalar payloads through new
  `LuaValue.CopyIntegerTo`/`CopyFloatTo` helpers, avoiding struct-copy write
  barriers while preserving fresh per-iteration capture semantics.
- Extend the inlined fused Meta/BeginFn `ExecArgs` fast path to exact
  two-scalar-argument calls. This removes the out-of-line binder call for the
  `a(i, j)` calls inside `SpectralNorm` while keeping the dispatch loop compact
  enough for the native-instruction gate.
- Add the deterministic `TableIntFillIter` scenario (512-entry integer fill plus
  twelve full read passes, four outer iterations) to the perf runner and
  instruction-count harness; the harness now covers ten scenarios.
- Add a cross-version Lua fixture and C# test covering captured local table
  reads, numeric/negative-step/float/generic loop closure captures, and nested
  table reads from freshly bound loop controls.

## Measurements

Local deterministic callgrind A/B against `35a8ed33` (baseline runner built
from `main` with the same `TableIntFillIter` scenario code, equal outputs, A=4
runs, B=1 run):

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,364,954 | 6,282,648 | **−1.293%** | −1.291% | +0.495% | **IMPROVEMENT** |
| `OneResultCall` | 8,797,751 | 8,762,793 | −0.397% | −0.380% | +0.760% | **PASS** |
| `CoroutineResume` | 7,978,998 | 7,978,996 | −0.000% | +0.008% | +0.266% | **PASS** |
| `TableGetSet` | 18,373,648 | 17,792,014 | **−3.166%** | −3.159% | +0.217% | **IMPROVEMENT** |
| `TableIntFillIter` | 13,652,141 | 12,951,661 | **−5.131%** | −5.123% | +0.211% | **IMPROVEMENT** |
| `NBody` | 12,676,143 | 12,343,510 | **−2.624%** | −2.641% | −0.193% | **IMPROVEMENT** |
| `SpectralNorm` | 101,619,562 | 98,907,774 | **−2.669%** | −2.670% | −0.035% | **IMPROVEMENT** |
| `FibonacciRecursive` | 53,959,528 | 53,615,654 | −0.637% | −0.633% | +0.533% | **IMPROVEMENT** |
| `TableChurn` | 26,084,692 | 26,075,968 | −0.033% | −0.038% | +0.280% | **PASS** |
| `ClrInterop` | 13,217,571 | 13,135,647 | −0.620% | −0.619% | +0.493% | **IMPROVEMENT** |

Largest `TableIntFillIter` changes were `ExecIndexLocal` −614,400 and
`ExecForLoop` −26,672. `NBody` dropped `ExecIndexLocalNamed` by 225,462 and
`ExecIndexSetLocalNamed` by 52,659. `SpectralNorm` removed 3,748,200
`ExecArgsDispatchSlow` instructions, added 1,976,682 inline instructions in
`RunPlainDispatchLoop`, and removed 903,000 `ExecIndexLocal` instructions.
All ten scenarios passed the quiet/total/native gates with equal output
digests.

## Validation

- New fixture matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5`
  byte-for-byte:
  `20|30|30|1|2|3|5|3|1|true|true|true|4.5|1|a|2|b|2|4`.
- `./scripts/test/quick.sh --full` — 16,537 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation audit refresh, PLAN hygiene, VM hot-path allocation lint,
  suppression check, yaml/actionlint, skill metadata, Liquid syntax).
- Residual: hosted table-fill/table-mutation and call-heavy rows still trail
  NLua; Unity Mono/IL2CPP/WebGL execution evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
