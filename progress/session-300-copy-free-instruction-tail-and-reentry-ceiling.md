# Session 300 — copy-free instruction tail and shared re-entry ceiling

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
closes [#453](https://github.com/Ambiguous-Interactive/NovaSharp/issues/453), and
advances [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, host API shape, or Unity payload dependency
changed. Follow-ups filed:
[#459](https://github.com/Ambiguous-Interactive/NovaSharp/issues/459) and
[#461](https://github.com/Ambiguous-Interactive/NovaSharp/issues/461).

## Backlog and CI review

- Open issues at start: 127 across three cursor pages (50 + 50 + 27;
  `pageInfo.hasNextPage` was false on the third page, and the MCP cursor loop
  exhausted the inventory after the exact full pages). No open or draft pull
  requests. `main` CI was green at `4194b0c2` (Tests, CSharpier, Benchmarks,
  Pages).
- Highest gameplay-impact open issues remain the session 267 parity cluster
  (weak tables, backward-`goto` closes, io/string edge cases) while this session
  took the active A5 Unity-safe performance items named in the objective.

## Change

- **Copy-free post-execution instruction appends (#453).** After the first
  execution compacts the store into one array, subsequent appends now keep the
  executed array as an immutable prefix and write new instructions into pages
  without copying the prefix. `PrepareForExecution` recompacts the prefix and
  paged tail into one array with bounded slack (one page or one eighth of the
  stream) on the next execution entry, so the dispatch loop keeps its
  one-array fetch and append/execute cycles stay amortized constant. Compaction
  failure and `FailFlatGrowthForTests` still leave the segmented paged fallback.
  Updated `ByteCodeTUnitTests` to pin copy-free append allocations, bounded
  recompaction slack, retained-byte accounting, and the forced-failure fallback.
  The existing five-version `FlatInstructionStoragePreservesExecution` fixture
  now exercises the new segmented-tail recompaction path directly, and
  `SegmentedInstructionStoragePreservesDynamicChunks` covers the forced
  failure path.
- **Lean CLR tail-call dispatch and shared re-entry ceiling (#445).**
  `InternalExecTailCall` routes tail-call return sites whose target is a CLR
  callback through `InternalExecTailCallClrFast` instead of constructing the
  large generic `InternalExecCall` frame, while preserving `ThisCall`,
  `MethodCall` flags, tail-request handling, and sandbox depth checks.
  `InternalExecCallClrFast` and the tail-call path use the same filtered
  pending-abort catch as the generic path; a catch-all there caused exception
  dispatch to exhaust the stack before the Lua C-stack error could unwind at
  higher ceilings. `Script.CallLibraryCallback` now inlines its compatibility
  guard instead of routing through the generic `ExecuteWithCompatibilityGuard`
  state tuple and static lambda, removing two frames from `table.sort`, `gsub`,
  and `require` re-entry. The measured synchronous-entry ceiling is 32 (33 with
  the reserved error-handler slot), shared with `LoadModule.MaxRequireDepth`
  (`MaxSynchronousEntryDepth - 1`, the reachable chain boundary after the outer
  script entry). Raised `BoundedGsubReentryCompletes` from 20 to 28 levels and
  included it in the 1 MiB thread-stack test; added 31-module require-chain
  boundary/1 MiB tests and the pure-Lua 30-level loaded-lookup fixture. A macOS
  CI stack overflow at ceiling 40 in recursive `table.sort` drove the lower
  ceiling and frame reduction.

## Measurements

Probe on the branch (`dotnet run -c Release`, 256 initial instructions then
4096 appends; 128 distinct `Script.LoadString` chunks after one executed chunk;
steady-state of 3 runs, same machine, baseline `4194b0c2`):

| Workload | Metric | Baseline | Candidate | Delta |
| --- | --- | ---: | ---: | ---: |
| Store append | retained bytes before recompaction | 231,024 | 212,992 | **−7.8%** |
| Store append | allocated bytes | 1,973,440 | 217,232 | **−89.0%** |
| Store append | elapsed ms | 0.49–1.19 | 0.026 | **~−95%** |
| Store append then execute | retained bytes after recompaction | 231,024 | 235,008 | +1.7% (bounded slack) |
| 128-chunk host load | retained delta | 110,608 | 106,944 | **−3.3%** |
| 128-chunk host load | allocated bytes | 1,417,376 | 594,392 | **−58.1%** |
| 128-chunk host load | elapsed ms | 0.40–0.44 | 0.29–0.31 | **~−27%** |
| 128-chunk host load + execute all | allocated bytes (compile + first execute) | 1,417,416 | 705,624 | **−50.2%** |
| 128-chunk load + execute one by one | allocated bytes | 1,417,376 | 1,335,392 | **−5.8%** |

Stack probes: recursive `string.format("%s", self)` on a 1 MiB thread fell from
~7,536 B to ~6,016 B per level after the CLR tail-call fast path (natural depth
~155 levels); recursive `table.sort` comparator re-entry on the main thread fell
from ~7,760 B to ~7,072 B per level after removing the library-callback guard
tuple/lambda. The 32-level ceiling leaves margin for 1 MiB threads on Windows,
Linux, and macOS worker stacks; Unity Mono/IL2CPP stack measurement remains
tracked by [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `4194b0c2`, artifact `artifacts/instruction-deltas-s300.md`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 9,752,648 | 9,752,479 | −0.002% | −0.009% | +0.044% | equal | **PASS** |
| `OneResultCall` | 14,527,114 | 14,528,414 | +0.009% | −0.002% | −0.236% | equal | **PASS** |
| `CoroutineResume` | 14,188,248 | 14,188,134 | −0.001% | +0.020% | +0.284% | equal | **PASS** |
| `TableGetSet` | 29,595,497 | 29,595,358 | −0.000% | +0.002% | +0.056% | equal | **PASS** |

All quiet, total, native, and digest gates passed (0.0000% baseline spread;
max 0.0089% leave-one-out null spread).

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,094 passed, 0 failed, 0 skipped.
- Focused classes: `ByteCode` (133), `CallbackReentry` (43), `LoadModule` (275).
- Full Lua fixture comparison after the fixture changes:
  - Lua 5.1 — 1,124 match / 0 mismatch / 168 both-error, enforce passed.
  - Lua 5.2 — 923 match / 0 mismatch / 130 both-error, enforce passed.
  - Lua 5.3 — 1,114 match / 0 mismatch / 244 both-error, enforce passed.
  - Lua 5.5 — 1,296 match / 0 mismatch / 266 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,243 match / 254 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — added
  `RequireAllowsDeepLoadedLookupChain.lua`, 2,065 snippets;
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  4-DLL runtime payload and verified interop generator.
- `bash ./scripts/dev/pre-commit.sh` — passed.
