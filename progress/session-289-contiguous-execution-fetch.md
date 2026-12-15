# Session 289 — contiguous execution instruction fetch

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
with the dispatch/fetch slice queued after the deterministic instruction-count
harness. No Lua-visible behavior, bytecode format, host API, or Unity payload
surface changed.

## Backlog and CI review

- Open issues: 127 across three 50-item pages (50 + 50 + 27; page 4 returned 0,
  so pagination is exhausted). No open pull requests. `main` CI was green at
  `67f7ae40` (CSharpier, Tests, Benchmarks, Pages).
- Highest gameplay-impact issues remain the host-process crashes and semantic
  divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), the
  CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They stay queued behind the active A5 performance lane.

## Profile and change

The deterministic `ExecIncr` profile attributed 30 of every dispatch's
instructions to the plain-loop prologue: an 18-instruction paged fetch
(`_count`, page-directory length, page-length checks, duplicate shift, and
`imul`) plus the debugger check and switch table. The fetch alone was the
largest single removable block in the loop.

Changes:

- `InstructionStore` keeps its growth-free paged layout while compiling, so
  compile-only cold loads still never copy earlier instructions. On the first
  execution, `PrepareForExecution` compacts the emitted instructions into one
  contiguous `Instruction[]`, releases the page directory, and publishes the
  array with an idempotent thread-safe preparation path. Later appends grow the
  contiguous array geometrically instead of paging. If allocating the
  contiguous array fails (including the temporary page-plus-flat peak or an
  oversized instruction stream), the store stays on the paged layout as a
  fallback instead of failing execution. If growing the flat array on a later
  append fails, the existing flat array stays live as the first segment and
  subsequent instructions append into pages indexed after that prefix, avoiding
  a second full copy under memory pressure.
- The indexer, `GetReference`, `Append`, and retained-byte estimate support both
  storage modes. `GetExecutable` uses the flat fast path and keeps the paged
  lookup behind a non-inlined fallback; it removes the per-dispatch
  page-directory lookup, page-length check, duplicate page shift, and page-table
  indirection while preserving the emitted-count check and malformed-index
  rejection. The hot loops read through `GetExecutable` each dispatch, so a host
  callback that compiles a new chunk during execution is observed on the next
  dispatch without stale storage.
- `Processor.ProcessingLoop` prepares once with an inlined fast-path check. Both
  plain and instrumented dispatch loops fetch through `GetExecutable`; the
  existing `Meta`/`BeginFn` fusion, `BeginFn`/`Args` fusion, tail-call
  return-site probe, comparison-coercion elision, and concat-chain scan use the
  same executable-storage accessor.
- Added `ByteCodeTUnitTests.InstructionStoreCompactsForExecutionAndGrowsOnAppend`
  covering compaction, idempotent preparation, `GetReference` patching, growth
  past the initial flat capacity, out-of-range rejection, and the paged fallback
  accessor/append path.
- Added the five-version test
  `ByteCodeTUnitTests.FlatInstructionStoragePreservesExecution` and fixture
  `ByteCodeTUnitTests/FlatInstructionStoragePreservesExecution.lua`. The fixture
  runs loops, closure captures, `load`/`loadstring` during top-level execution
  (which appends instructions to the already compacted store while the VM loop
  is running), a protected error, and a resumed coroutine; it prints and returns
  `111` under reference Lua 5.1–5.5. The C# test asserts the compacted array is
  live after execution, a subsequent `LoadString` appends and runs, and the same
  fixture executes through the forced paged fallback with appends after
  execution.
- Follow-up for post-execution flat capacity growth is tracked in
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434).

## Review follow-up

Review findings covered three allocation-failure paths in the contiguous store:
initial compaction can fail for an oversized bytecode stream or when the
temporary page-plus-flat peak does not fit, and later flat growth can fail when
a `load` appends to a large executed chunk. `PrepareForExecutionSlow` catches
`OutOfMemoryException` around compaction and keeps the paged storage;
`GetAppendSlot` catches growth allocation failure and switches to a segmented
layout that keeps the existing flat array as its first segment and appends new
instructions into pages, avoiding a full duplicate copy under memory pressure.
`GetExecutable` routes the flat prefix directly and uses the paged tail or pure
paged fallback otherwise; no partial migration pages are ever published or
omitted from retained-byte accounting. `DisableExecutionCompactionForTests` and
`FailFlatGrowthForTests` let the five-version fixture test execute both forced
fallback paths and append afterward.

## Evidence

### Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `67f7ae40`):

| Scenario | Baseline quiet median | Candidate quiet median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,748,575 | 12,271,046 | **−3.746%** | −3.733% | +0.324% | equal | **IMPROVEMENT** |
| `OneResultCall` | 18,392,794 | 18,017,739 | **−2.039%** | −2.011% | +0.368% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 17,403,352 | 17,245,264 | **−0.908%** | −0.894% | +0.309% | equal | **IMPROVEMENT** |
| `TableGetSet` | 42,482,043 | 41,073,498 | **−3.316%** | −3.308% | +0.527% | equal | **IMPROVEMENT** |

`RunPlainDispatchLoop` self instructions fell by 480,375 (`ExecIncr`),
389,230 (`OneResultCall`), 172,137 (`CoroutineResume`), and 1,413,431
(`TableGetSet`). All quiet, total, native, and digest gates passed with a
0.0000% baseline spread and at most 0.0021% leave-one-out null spread.

### Timed attempts

Saved-binary `ab-arms.py` rounds (`--iterations 65536`, opposite orders,
`ExecIncr`) were run on the shared host after the deterministic result. The
host produced 0.51–0.62 s scenario readings with pair deltas from −6% to +15%
and mixed/negative verdicts; an earlier sequence of rounds before the final
review hardening also varied. Per
[`docs/performance/noise-floor.md`](../docs/performance/noise-floor.md), the
deterministic instruction-count gate is the decision metric for this slice; the
wall-clock attempts are recorded here as noisy host evidence rather than a
claim of a timed adoption.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,178 passed, 0 failed, 0 skipped.
- `./scripts/test/quick.sh --full -c ByteCode` — 127/127 passed, including the
  new unit and five-version fixture tests.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — corpus remains
  2,233 snippets; fixture metadata validation 6/6 passed.
- New fixture executed by reference `lua5.1`–`lua5.5`: all print and return
  `111`.
- Full Lua fixture comparison 5.1–5.5: 5.1 (1124/236), 5.2 (921/178), 5.3
  (1112/292), and 5.5 (1292/314) match reference exactly; 5.4 reproduces only
  the two known devcontainer reference artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`,
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged runtime payload (4 runtime DLLs; no new dependency).
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, and `check-plan-hygiene.py` — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed (recorded after formatting).
- Final deterministic instruction-count run with the review-hardened code:
  all four scenarios passed, outputs equal, −3.746% `ExecIncr`, −2.039%
  `OneResultCall`, −0.908% `CoroutineResume`, −3.316% `TableGetSet` quiet sum.

## Residual

- Post-execution appends grow the flat array geometrically and can retain up to
  about 2x instruction capacity until another append; compile-only cold loads
  keep the copy-free paged path. Tracked in
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434).
- The dispatch loop's switch table and debugger check remain; the next A5
  evaluation stays on the deterministic instruction-count harness.
- `InstructionStore.PrepareForExecutionSlow` adds a one-time copy at first
  execution (page-to-flat compaction); the cold-load compile-only allocation
  gate stays unchanged and the harness scenarios include the preparation cost
  outside their timed inner loop. Failed compaction keeps paged execution, so an
  oversized or memory-constrained store never loses executable bytecode; failed
  flat growth keeps the flat prefix and appends into pages.
- The flat fast path checks the flat segment range (`GetExecutable`) before the
  paged tail/fallback lookup, which is non-inlined so the common flat loop stays
  compact.
