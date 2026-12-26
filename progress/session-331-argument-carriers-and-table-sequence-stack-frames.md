# Session 331 — argument carriers and table-sequence stack frames

Advances the synchronous CLR-to-Lua re-entry stack work in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445), the
Phase A5 hot call/callback frame work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108), and the
Unity-compatible stack constraints in the same lane. No Lua-visible behavior,
bytecode format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 125 across three cursor pages (50 + 50 + 25; the final
  page returned fewer than 50 items, so pagination is exhausted). No open or
  draft pull requests. `main` CI at `a8f9152d` was green for CSharpier,
  Benchmarks, Tests, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice continues the active
  Unity-style re-entry stack lane in `#445` and removes redundant argument/table
  carrier copies in `#108`.

## Change

- **Callback argument views avoid value copies.** `CallbackArgumentsView`
  computes trailing tuple/void expansion through `in LuaValue` instead of
  copying the last argument into `ComputeExpandedCount`, including the common
  contiguous-span constructor path. `LuaStringFormat` reads its format
  argument through one non-inlined helper and the current conversion argument
  through `TryRawGet(..., out argument)`, removing the indexer's extra
  `LuaValue` temporary from the persistent format frame.
- **Fixed-arity argument carriers initialize in place.** `CallArguments1`
  through `CallArguments7` replace their `newobj` constructors (which the JIT
  materialized through a temporary struct before copying into the local) with
  `Init(ref ...)` field assignment and `AsSpan()`. `FastStack.Push` keeps its
  original by-value signature because the `in` variant measured a
  `RunPlainDispatchLoop` instruction regression.
- **Fixed payload copies leave persistent frames.** `CopyBorrowedTupleIfNeeded`
  mutates the value by reference; its common non-tuple check is inline and the
  slow traversal/copy is non-inlined, so tuple ownership stays exact without
  paying a call on every `CallCore`/`CallChunkCore` return. `IndexedTableSort`
  receives its comparator by `in` reference instead of copying it into a struct
  field, and `TableSequence.Get` has an `out` form so sort/partition reads write
  directly into their locals.
- **Table sequences initialize without a temporary struct.** `TableSequence`
  uses a static `Init(out TableSequence, ...)` and `readonly` instance members,
  matching the JIT's zero-copy struct behavior while keeping `in` dispatch free
  of defensive copies. `table.sort` also reads its comparator via `TryRawGet`
  directly into the local.
- **Coverage.** Added all-version fixture
  `CompilerDispatchFoldingTUnitTests/LibrarySequenceAndCallbackFramePathsMatchAcrossDispatchModes.lua`
  and C# test `LibrarySequenceAndCallbackFramePathsMatchAcrossDispatchModes`
  covering `table.sort` (comparator and default), `table.insert`/`remove`/`concat`,
  `unpack`, `table.move`, `string.gsub` function/table replacements,
  `string.format` trailing tuple expansion and `__tostring` re-entry, and
  `pcall` errors from library callbacks across plain, sandbox-instrumented, and
  stepping-debugger dispatch modes.

## Unity-style re-entry stack check

Same-host `scratch/StackProbe` with tiering and PGO disabled (the shared
synchronous-entry ceiling remains 32 with `MaxRequireDepth` 31; Unity
Mono/IL2CPP measurements remain blocked on `#294`; the 1 MiB bounded-thread
re-entry tests pass unchanged):

| Recursive path | Base B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 1,552 | 1,504 | **−48 (−3.1%)** |
| `string.format('%s', self)` via `__tostring` | 1,760 | 1,616 | **−144 (−8.2%)** |
| `table.sort` comparator callback | 2,128 | 1,760 | **−368 (−17.3%)** |

The shared synchronous ceiling stays 32 (`MaxRequireDepth` 31) pending Unity
Mono/IL2CPP measurements.

## Deterministic instruction counts

Saved-arm callgrind run (four baseline runs plus one candidate profile per
scenario; base `a8f9152d`; report `artifacts/instruction-deltas-s331.md`,
equal output digests; work directory `/tmp/opencode/ic-331-b`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 6,742,735 | 6,742,537 | −0.003% | +0.043% | +0.303% | 0.0000% | 0.0045% | 0.085% | equal | **PASS** |
| `OneResultCall` | 10,063,562 | 10,051,262 | −0.122% | −0.119% | −0.267% | 0.0000% | 0.0021% | 0.027% | equal | **PASS** |
| `CoroutineResume` | 8,756,874 | 8,732,286 | −0.281% | −0.238% | +0.298% | 0.0000% | 0.0118% | 0.095% | equal | **PASS** |
| `TableGetSet` | 20,897,342 | 20,896,568 | −0.004% | +0.022% | +0.532% | 0.0000% | 0.0012% | 0.033% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. The median quiet
counts improved in `OneResultCall` and `CoroutineResume`, and were neutral in
`ExecIncr` and `TableGetSet`.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,384 passed, 0 failed, 0 skipped.
- Focused suites: `CompilerDispatchFolding` (193, including the new
  all-version dispatch-mode test), `CallbackReentry` (48), `TableModule` (240),
  `StringFormat` (108), and `RuntimeDependencySurface` (3) — all passed.
- Full Lua fixture comparisons (2,636 fixtures per version):
  - Lua 5.1 — 1,159 match / 0 mismatch / 170 both-error; enforced ratchet
    passed.
  - Lua 5.2 — 958 / 0 / 131; enforced ratchet passed.
  - Lua 5.3 — 1,149 / 0 / 245; enforced ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,279 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed (monitor mode for local reference drift).
  - Lua 5.5 — 1,333 / 0 / 267; enforced ratchet passed.
  - The new fixture's output matched reference Lua 5.1–5.5 directly.
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,079
  snippets, no generated manifest diff.
- `bash scripts/packaging/build-unity-package.sh` — passed; four-DLL runtime
  payload unchanged.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links, documentation/naming/spelling audits, fixture catalog, branding, namespace alignment, tooling consistency, PLAN hygiene, VM hot-path allocation lint, suppression/test lint, LLM skill index, and Liquid checks).

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445)
  remains open for the remaining shared dispatch frame
  (`RunPlainDispatchLoop`, 456 B) and Unity Mono/IL2CPP stack measurements
  blocked on [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and
  coroutine lifecycle gates.
- [#483](https://github.com/Ambiguous-Interactive/NovaSharp/issues/483) still
  tracks the ref-based `FastStack` API parity under `USE_DYNAMIC_STACKS`.
