# Session 341 — local-base table read/write fusion

Continues the Phase A5 hot-path work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) by
shrinking the remaining table/math workloads where the hosted comparison still
trails NLua (`TableIntFillIter` 3.04x, `NBody` 1.93x, `SpectralNorm` 1.47x).

## Change

- Fuse direct local table operands into existing read/write opcodes without
  adding new bytecode enum values:
  - `IndexN` carries a local base symbol when `Local base; IndexN` reads a
    field such as `bi.x`; `Index` carries a local base symbol plus the local
    index slot (`NumVal = slot + 1`) when `Local base; Local index; Index`
    reads `values[i]`.
  - `IndexSetN` carries a local base symbol for named-field writes such as
    `bi.vx = ...`, omitting the base load while preserving the assigned value
    on the stack and all fallback/ownership/metatable semantics.
  - `IndexExpression.Compile` and `AssignmentStatement.Compile` emit the fused
    forms only for direct local symbols without side effects; multi-assignment
    conflict snapshots and non-local operands retain the existing stack
    sequence.
  - VM handlers implement integer-local-index, non-integer fallback, named
    cache hits, first-miss hashed lookup through the existing stack path, and
    local-base named writes; cold fallbacks stay out of line so the host JIT
    code-size gate remains under budget.
- `InstructionFieldUsage` and the binary chunk format record the new operands;
  `DumpChunkVersion` advances to `0x156` with validation for fused local
  operands. `SandboxOptions.MaxInstructions` documents the lower instruction
  cost for local-base reads.
- Tests and fixture: `LocalBaseIndexFusionMatchesAcrossDispatchModes.lua`
  covers local integer/string/boolean/float indexes, captured local bases,
  metatable fallbacks, deferred assignment order, and conflict snapshots across
  Lua 5.1–5.5 in plain, sandboxed, and debugger dispatch modes. Added a binary
  dump/load round-trip test for fused local index/field operations.

## Measurements

Local callgrind profiles against `7c820171` (same saved scenario runner,
equal result digests):

| Scenario | Quiet delta | Native delta | Notes |
| --- | ---: | ---: | --- |
| `NBody` | **−3.384%** | +0.595% | 4-run gate: 13,972,380 → 13,499,571, `IMPROVEMENT` |
| `TableGetSet` | **−3.632%** | +0.152% | 4-run gate: 19,418,480 → 18,713,292, `IMPROVEMENT` |
| `SpectralNorm` | **−1.491%** | +0.550% | 4-run gate: 104,323,373 → 102,768,035, `IMPROVEMENT` |
| `TableIntFillIter` script | **−9.65%** | +0.31% | single interleaved profile: 4,088,242 → 3,693,808 quiet instructions |

Native deltas remain below the 1% deterministic native-gate limit. Cold
fallback handlers are `NoInlining` and are not JIT-compiled during hot
workloads, keeping code-size growth bounded.

## Validation

- `./scripts/test/quick.sh -n` — 16,511 passed, 0 failed, 0 skipped.
- Focused: `CompilerDispatchFolding` (258), `ProcessorBinaryDump` (66),
  `ByteCodeTUnitTests` (135), `InstructionFieldUsage` (20), `PrecompiledChunk`
  (18), `ProcessorIndexing` (2) — passed.
- New fixture verified against reference `lua5.1`–`lua5.5` with identical
  output `1|10|1|2:11|1|3|5|7|8|9|21|21|22|true|31|41|6|0:7|10:2`.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed;
  `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets (manifest unchanged).
- `dotnet tool run csharpier format` on touched C# files;
  `python3 tools/DocumentationAudit/documentation_audit.py --write-log` updated
  line references; `git diff --check` clean.
- Hosted CI and the scheduled instruction-count bootstrap will cover the final
  runtime matrix and native gate after merge.

## Residual

- The NLua gap is narrowed but not closed across all workloads; `TableIntFill`
  and recursive-call scenarios remain the largest hosted gaps.
- Unity Mono/IL2CPP/WebGL player evidence remains blocked on a licensed Unity
  runner/credentials in
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
