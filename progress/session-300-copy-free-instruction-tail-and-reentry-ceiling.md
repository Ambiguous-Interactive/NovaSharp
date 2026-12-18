# Session 300 — copy-free instruction tail and shared re-entry ceiling

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
closes [#453](https://github.com/Ambiguous-Interactive/NovaSharp/issues/453), and
advances [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, host API shape, or Unity payload dependency
changed. Follow-up filed:
[#459](https://github.com/Ambiguous-Interactive/NovaSharp/issues/459).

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
  callback through `InternalExecCallClrFast` instead of constructing the large
  generic `InternalExecCall` frame, while preserving `ThisCall`, `MethodCall`
  flags, tail-request handling, and sandbox depth checks. `InternalExecCallClrFast`
  uses the same filtered pending-abort catch as the generic path; a catch-all
  there caused exception dispatch to exhaust the stack before the Lua C-stack
  error could unwind at higher ceilings. The measured synchronous-entry ceiling
  is now 40 (41 with the reserved error-handler slot), shared directly with
  `LoadModule.MaxRequireDepth` so require chains and callback re-entry agree.
  Raised `BoundedGsubReentryCompletes` from 20 to 32 levels and included it in
  the 1 MiB thread-stack test; added a 39-module require-chain positive test.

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

Stack probe on a 1 MiB thread (`string.format("%s", self)` recursion): per-level
managed stack fell from ~7,536 B to ~6,016 B after the CLR tail-call fast path;
the natural host-stack depth measured ~155 levels, so the 40-level ceiling keeps
more than 3x headroom on CoreCLR. Unity Mono/IL2CPP stack measurement remains
tracked by [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `4194b0c2`, artifact `artifacts/instruction-deltas-s300.md`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 9,752,648 | 9,752,479 | −0.002% | −0.011% | +0.043% | equal | **PASS** |
| `OneResultCall` | 14,527,114 | 14,528,414 | +0.009% | +0.007% | −0.480% | equal | **PASS** |
| `CoroutineResume` | 14,188,248 | 14,188,134 | −0.001% | −0.174% | +0.046% | equal | **PASS** |
| `TableGetSet` | 29,591,653 | 29,591,424 | −0.001% | +0.008% | +0.507% | equal | **PASS** |

All quiet, total, native, and digest gates passed (0.0000% baseline spread;
max 0.0071% leave-one-out null spread).

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,079 passed, 0 failed, 0 skipped.
- Focused classes: `ByteCode` (133), `CallbackReentry` (43), `LoadModule` (260).
- Full Lua fixture comparison after the fixture change:
  - Lua 5.1 — 1,123 match / 0 mismatch / 168 both-error, enforce passed.
  - Lua 5.2 — 922 match / 0 mismatch / 130 both-error, enforce passed.
  - Lua 5.3 — 1,113 match / 0 mismatch / 244 both-error, enforce passed.
  - Lua 5.5 — 1,295 match / 0 mismatch / 266 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,242 match / 254 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — no manifest
  drift; `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  built with the unchanged 4-DLL runtime payload and verified interop generator.
- `bash ./scripts/dev/pre-commit.sh` — pending final run.
