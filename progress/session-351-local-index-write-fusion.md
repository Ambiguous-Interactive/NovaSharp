# Session 351 — single-target local-index table-write fusion and CI recovery

Continues the Phase A5 table/write NLua gap work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) with the
Unity-compatible four-DLL payload, public facade, and exact Lua 5.1–5.5
semantics unchanged.

## Backlog and CI review

- Inventoried all 126 open issues across three API pages (100 + 26 + 0;
  pagination exhausted). No open or draft pull requests.
- Highest gameplay-impact open issues remain the semantic divergences in weak
  tables, io/string edge cases, and the blocked Unity Mono/IL2CPP execution
  evidence ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294)).
- Diagnosed main's failing scheduled `Instruction Count` run `52709609516`:
  the merged reliability harness advance changed the scenario runner's IL and
  therefore its fixed JIT-compile native instruction cost (+1.1–2.1% against
  the pre-harness baseline branch), while the accepted baseline and monotonic
  budget branches had not yet been refreshed. Dispatched the reviewed
  `workflow_dispatch` refresh (`accept_baseline=true`, `accept_regression=true`)
  against the current main commit to restore the durable baseline, timing
  reference, and budget without weakening the gates.

## Change

- **Fused single-target local-index writes.** `AssignmentStatement` now emits
  `ByteCode.EmitIndexSetLocalIndex` when a single target has a local table base
  and a local index. The fused instruction reuses `OpCode.IndexSet` with
  `Symbol` holding the local base and `NumVal` holding the local index slot + 1;
  the assigned value stays the only stack operand, matching the existing `Index`
  local-base/local-index read encoding and avoiding the two operand pushes and
  dispatches.
- **Compact out-of-line fast path with exact fallbacks.** `ExecIndexSetLocalIndex`
  reads both local slots, takes the integer table-write fast path
  (`TrySetExistingIntegerValue` then metatable-free `SetIntegerValue`), and routes
  non-table bases, non-positive or non-integer keys, metatables, tuple/void values,
  and upvalue or complex indexes to `ExecIndexSetLocalIndexSlow` and the existing
  store engine. The slow path scalarizes tuple-valued local base/index slots to
  match the stack handler.
- **Chunk validation.** The dump version advances to `0x157`, and undump
  validation rejects fused `IndexSet` instructions with a missing local base,
  an out-of-range local index slot, a value operand, or a nonzero tuple index.
  Round-trip and malformed-chunk tests cover the new encoding.
- **Coverage.** Extended
  `CompilerDispatchFoldingTUnitTests/LocalBaseIndexFusionMatchesAcrossDispatchModes.lua`
  and its all-version plain/sandboxed/debugger test for tuple/void RHS values,
  deferred base/index reads, string/boolean/float keys, `__newindex` bypass on
  existing entries, non-table errors, upvalue bases, complex index expressions,
  and multi-assignment fallback. Extended
  `AssignmentStatementTUnitTests/AssignmentPreservesValuesAcrossYieldableSetter.lua`
  with a fused yielding `__newindex` case and added the
  `LuaCompatibleErrors` local base-name write test. Added
  `SingleTargetLocalIndexedWriteEmitsFusedIndexSet` and the
  `EmitIndexSetLocalIndexEncodesBothLocalSlots` unit test.

## Measurements

Local deterministic callgrind A/B against current `main` (`3d3cb2ad`, same
runner binaries, A=4 runs, B=1 run, equal output digests, all gates passed).
`ExecIndexSetLocalIndex` is marked `NoInlining` after an inlined prototype passed
quiet gates but pushed `ClrInterop` native JIT-compile growth to +1.143% over the
1.0% gate; the out-of-line compact handler keeps native growth below 0.3% while
retaining most of the quiet win.

| Scenario | Baseline median | Candidate median | Quiet delta | Total delta | Native delta | Allocation delta | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,156,191 | 6,156,201 | +0.000% | −0.077% | −0.004% | +0 B | **PASS** |
| `OneResultCall` | 8,655,898 | 8,664,095 | +0.095% | +0.082% | −0.003% | +0 B | **PASS** |
| `CoroutineResume` | 7,918,844 | 7,927,038 | +0.103% | +0.050% | −0.283% | +0 B | **PASS** |
| `TableGetSet` | 16,859,212 | 15,056,192 | **−10.695%** | −10.678% | +0.095% | −408 B | **IMPROVEMENT** |
| `TableIntFillIter` | 12,126,948 | 11,946,431 | **−1.489%** | −1.468% | +0.134% | −96 B | **IMPROVEMENT** |
| `EightQueens` | 7,097,612 | 7,119,068 | +0.302% | +0.315% | +0.546% | −96 B | **PASS** |
| `TowerOfHanoi` | 50,468,305 | 50,530,332 | +0.123% | +0.130% | +0.155% | +0 B | **PASS** |
| `NBody` | 11,407,487 | 11,414,018 | +0.057% | +0.045% | +0.146% | +0 B | **PASS** |
| `SpectralNorm` | 94,057,237 | 93,983,141 | −0.079% | −0.078% | +0.110% | −480 B | **PASS** |
| `FibonacciRecursive` | 53,477,954 | 53,477,954 | +0.000% | −0.010% | +0.005% | +0 B | **PASS** |
| `TableChurn` | 25,961,822 | 25,965,165 | +0.013% | −0.008% | +0.123% | +0 B | **PASS** |
| `ClrInterop` | 12,550,454 | 12,566,820 | +0.130% | +0.177% | +0.149% | +0 B | **PASS** |

`TableGetSet` removed 2,212,352 `ExecIndexSetBasic` instructions, added
2,162,688 compact local-index handler instructions, and removed 1,752,825
inlined dispatch instructions; `TableIntFillIter` removed 248,032
`ExecIndexSetBasic` instructions and 174,072 dispatch instructions while adding
242,004 compact handler instructions. All twelve scenarios passed the
quiet/total/native/allocation gates with equal outputs.

## Validation

- Updated `LocalBaseIndexFusionMatchesAcrossDispatchModes.lua` output verified
  directly against reference `lua5.1`, `lua5.2`, `lua5.3`, `lua5.4`, and
  `lua5.5`:
  `1|10|1|2:11|1|3|5|7|8|9|21|21|22|true|31|41|6|0:7|10:2|101|51|true|0:8|0:9|12|13|14|43|7|2:7|false|5|15|16|17:18`.
- `./scripts/tests/run-lua-fixtures-fast.sh` over all 40
  `CompilerDispatchFoldingTUnitTests` fixtures on Lua 5.1, 5.2, 5.3, 5.4, and
  5.5: 40/40 pass in each reference and NovaSharp arm.
  `AssignmentPreservesValuesAcrossYieldableSetter.lua` was verified against
  reference `lua5.2`–`lua5.5`.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed;
  `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,083
  snippets (the new `LuaCompatibleErrors` write test extracted with its
  fixture).
- Focused suites: `ProcessorBinaryDump` (66), `NovaSharpPrecompiledChunk` (18),
  `CompilerDispatchFolding` (278), `AssignmentStatement` (24), `ScriptOptions`
  (193), and `ByteCodeTUnitTests` (136) — passed.
- `bash ./scripts/test/quick.sh --no-build` — 16,569 passed, 0 failed, 0
  skipped.
- `bash ./scripts/build/quick.sh --all` — full solution Release build passed
  (0 warnings, 0 errors); `bash scripts/packaging/build-unity-package.sh` —
  passed with the four-DLL UPM runtime payload.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown/link and
  documentation audits, fixture catalog, PLAN hygiene, VM allocation and
  suppression checks, yamllint/actionlint, and skill metadata).
- Main CI recovery: `workflow_dispatch` run `52802189451` passed, advancing
  `instruction-count-baseline` to `3d3cb2ad` and publishing
  `performance-budget-baseline`; the failed scheduled run was rerun against the
  refreshed baseline/budget and completed successfully. Follow-up automation is
  tracked in
  [#530](https://github.com/Ambiguous-Interactive/NovaSharp/issues/530).
- Review hardening: scalarized tuple-valued local base slots in the slow path,
  tightened undump validation for fused writes, added malformed-chunk variants
  (out-of-range slot, nonzero tuple index, unexpected value operand), and
  expanded fixture coverage for existing-entry metatable bypass and yielding
  `__newindex`.
