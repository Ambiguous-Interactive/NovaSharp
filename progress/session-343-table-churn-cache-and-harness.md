# Session 343 — table-churn cache retention and deterministic gate coverage

Continues the table-churn NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108). Hosted
`TableInsertRemove` execution was about 1.7x NLua, and callgrind profiling of
the benchmark script showed most of the overhead came from losing the table
length cache and collecting dead keys during `table.insert`/`table.remove`
shifts.

## Change

- Replace the table's boolean `_containsNilEntries` with a saturating
  `ushort` count of present nil entries. Overwriting a stored nil entry with a
  non-nil value now clears the nil-entry state once the last nil entry is gone,
  so `table.insert` after `table.remove` no longer collects dead keys or
  invalidates the length cache on every shift. The saturating count stays
  non-zero once saturated so the pessimistic path can never under-count.
- Preserve and update `_cachedLength` when a plain numeric write appends at
  `cachedLength + 1` or replaces a tail nil at `cachedLength`. Interior nil
  writes still invalidate the cache, constructor-array semantics keep their
  existing guards, and a tail shrink verifies the preceding slot is non-nil
  before caching `numericKey - 1` so a stored hole cannot become an invalid
  border.
- Add a `TableChurn` deterministic instruction-count scenario matching the
  comparison suite's `table.insert`/`table.remove` workload, register it with
  `scripts/benchmarks/instruction-deltas.py`, and update the harness docs to
  list eight scenarios.
- Add cross-version Lua fixture/C# coverage for insert/remove churn, tail nil
  and refill, interior nil/refill, border ambiguity, sparse constructor tail
  deletion, and string-key nil replacement.

## Measurements

Local deterministic callgrind A/B against `9a285cec` (baseline runner built
from `main` with the same `TableChurn` scenario, equal result digest, 4
baseline runs and 1 candidate run):

| Scenario | Baseline median | Candidate median | Quiet delta | Native delta | Gate |
| --- | ---: | ---: | ---: | ---: | --- |
| `TableChurn` | 35,097,662 | 26,103,288 | **−25.627%** | +0.069% | **IMPROVEMENT** |

Largest quiet changes: `Table.CalculatePrefixLength` −7,650,816,
`TableStorage.CollectDeadKeys` −2,540,544, `Table.OnEntryWritten` +1,257,530
(the new cache-preservation checks). Local saved-arm A/B over the seven
existing scenarios also passed with equal output digests: quiet deltas ranged
from +0.007% (`SpectralNorm`) to +0.076% (`ExecIncr`), native deltas from
−0.339% (`TableGetSet`) to +0.378% (`OneResultCall`), all inside the 0.5%
regression gate.

## Validation

- New fixture
  `TableModuleTUnitTests/TableInsertRemoveChurnPreservesLengthsAndOrder.lua`
  matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5` byte-for-byte:
  `churn:16:120:4:986|tailnil:4:true:a,b,c,d|tailrefill:5:a,b,c,d,z|middle:6:a,b,m,c,d,z|removed:b:5:a,m,c,d,z|trim:4:1,2,3,4|refill:8:1,2,3,4,50,60,70,80|border:true:true:6|holerefill:6:1,2,33,4,5,6|spaced:true:true:8|spacedtail:6:true:true|map:first=1,second=22,third=3`.
- `TableModuleTUnitTests/CachedLengthMaintainsBorderAcrossTailAndInteriorWrites.lua`
  matched `lua5.1`–`lua5.5` and NovaSharp CLI `-v 5.1`–`5.5` byte-for-byte
  (prints `true\ttrue\t8` before and `6\ttrue\ttrue` after deleting `t[8]`),
  covering the sparse constructor tail deletion review finding.
- `./scripts/test/quick.sh --full` — 16,526 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- Residual: 1/2-argument recursive call overhead and comparison/return
  dispatch still trail NLua on call-heavy workloads; Unity Mono/IL2CPP/WebGL
  evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
