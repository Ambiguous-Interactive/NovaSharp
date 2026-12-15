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
  contiguous array geometrically instead of paging.
- The indexer, `GetReference`, `Append`, and retained-byte estimate support both
  storage modes. The flat fast path removes the per-dispatch page-directory
  lookup, page-length check, duplicate page shift, and page-table indirection;
  the explicit emitted-count check still rejects malformed out-of-range indices.
  The hot loops read `code.Flat` directly, so a host callback that compiles a new
  chunk during execution is observed on the next dispatch without stale storage.
- `Processor.ProcessingLoop` prepares once with an inlined fast-path check. Both
  plain and instrumented dispatch loops fetch from the flat array; the existing
  `Meta`/`BeginFn` fusion, `BeginFn`/`Args` fusion, tail-call return-site probe,
  comparison-coercion elision, and concat-chain scan read the flat array directly
  after their existing bounds checks.
- Added `ByteCodeTUnitTests.InstructionStoreCompactsForExecutionAndGrowsOnAppend`
  covering compaction, idempotent preparation, `GetReference` patching, growth
  past the initial flat capacity, and out-of-range rejection.
- Added the five-version test
  `ByteCodeTUnitTests.FlatInstructionStoragePreservesExecution` and fixture
  `ByteCodeTUnitTests/FlatInstructionStoragePreservesExecution.lua`. The fixture
  runs loops, closure captures, `load`/`loadstring` during top-level execution
  (which appends instructions to the already compacted store while the VM loop
  is running), a protected error, and a resumed coroutine; it prints and returns
  `111` under reference Lua 5.1–5.5. The C# test asserts the compacted array is
  live after execution and a subsequent `LoadString` appends and runs.
- Follow-up for post-execution flat capacity growth is tracked in
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434).

## Evidence

### Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `67f7ae40`):

| Scenario | Baseline quiet median | Candidate quiet median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,748,792 | 11,955,163 | **−6.225%** | −6.228% | +0.080% | equal | **IMPROVEMENT** |
| `OneResultCall` | 18,390,690 | 17,642,377 | **−4.069%** | −4.014% | +0.383% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 17,401,347 | 17,046,069 | **−2.042%** | −2.127% | +0.232% | equal | **IMPROVEMENT** |
| `TableGetSet` | 42,480,038 | 40,087,433 | **−5.632%** | −5.624% | +0.226% | equal | **IMPROVEMENT** |

`RunPlainDispatchLoop` self instructions fell by 795,744 (`ExecIncr`),
721,088 (`OneResultCall`), 295,104 (`CoroutineResume`), and 2,396,256
(`TableGetSet`); `IsTailCallReturnSite` fell by about 49,000 in the call and
coroutine scenarios. All quiet, total, native, and digest gates passed with a
0.0000% baseline spread and at most 0.0005% leave-one-out null spread.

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
  all four scenarios passed, outputs equal, −6.225% `ExecIncr`, −4.069%
  `OneResultCall`, −2.042% `CoroutineResume`, −5.632% `TableGetSet` quiet sum.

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
  outside their timed inner loop.
