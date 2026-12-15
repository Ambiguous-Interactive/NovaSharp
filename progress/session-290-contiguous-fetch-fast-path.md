# Session 290 — whole-store flat fetch fast path

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
with a deterministic dispatch-loop reduction. No Lua-visible behavior, bytecode
format, host API, or Unity payload surface changed.

## Backlog and CI review

- Open issues: 128 across three cursor pages (50 + 50 + 28; page 4 returned 0,
  so pagination is exhausted). No open pull requests.
- `main` CI was green at `60924cf7` (CSharpier, Tests, Benchmarks, Pages).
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

## Change

The session 289 dispatch loop still checked `index < _flat.Length` on every
dispatch because the segmented memory-pressure fallback kept a partial flat
prefix in `_flat`. The callgrind profile showed that three-instruction range
check in the top dispatch prologue block, alongside the emitted-count check and
debugger check.

`InstructionStore` now keeps the invariant that a non-null `_flat` covers the
whole instruction stream. When growing the flat array fails, the existing array
moves to `_flatPrefix`, `_flat` is cleared, and later instructions append into
pages. `PrepareForExecution` still refuses a second compaction after that
transition, and `ResolvePagedStorage` (non-inlined) resolves the retained prefix
before the page table, so the fallback keeps both the flat prefix and appended
pages without copying the prefix under memory pressure.

Consequences:

- `ResolveStorage` returns directly from `_flat[index]` once `GetExecutable` or
  `GetReference` has validated the emitted-count bound; the per-dispatch flat
  range check disappears from both plain and instrumented loops.
- `Flat` exposes `_flat ?? _flatPrefix` so existing tests and diagnostics still
  observe the retained prefix after growth failure.
- `GetEstimatedRetainedBytes` counts the retained prefix, preserving retained
  memory accounting after the segmented transition.
- `InstructionStoreCompactsForExecutionAndGrowsOnAppend` now pins the retained
  prefix accounting after growth fails, in addition to existing prefix/tail
  read/write coverage.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests,
base `60924cf7`, artifact `artifacts/instruction-deltas-s290.md`):

| Scenario | Baseline quiet median | Candidate quiet median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,271,781 | 12,089,690 | **−1.484%** | −1.495% | −0.352% | equal | **IMPROVEMENT** |
| `OneResultCall` | 18,017,631 | 17,874,367 | **−0.795%** | −0.781% | −0.107% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 17,247,924 | 17,161,802 | **−0.499%** | −0.497% | −0.593% | equal | **PASS** |
| `TableGetSet` | 41,073,390 | 40,508,383 | **−1.376%** | −1.372% | +0.112% | equal | **IMPROVEMENT** |

`RunPlainDispatchLoop` self instructions fell by 182,290 (`ExecIncr`),
139,300 (`OneResultCall`), 77,863 (`CoroutineResume`), and 565,266
(`TableGetSet`). All quiet, total, native, and digest gates passed with a
0.0000% baseline spread and at most 0.0017% leave-one-out null spread.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 17,178 passed, 0 failed, 0 skipped.
- `./scripts/test/quick.sh --full -c ByteCode` — 127/127 passed, including the
  existing five-version `FlatInstructionStoragePreservesExecution` fixture path
  through forced paged and segmented fallbacks.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — corpus remains
  2,233 snippets with no fixture changes; `python3 -m unittest
  tools.test_lua_fixture_metadata` — 6/6 passed.
- Full Lua fixture comparison 5.1–5.5: 5.1 (1124/236), 5.2 (921/178), 5.3
  (1112/292), and 5.5 (1292/314) match reference exactly; 5.4 reproduces only
  the two known devcontainer reference artifacts
  (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`,
  `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged runtime payload (4 runtime DLLs / 4.2 MB; interpreter
  DLL size unchanged at 890,880 B).
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, `check-plan-hygiene.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`, and
  `check-temp-path-usage.py` — clean.
- `dotnet tool run csharpier format` on changed files — 0 changed.

## Residual

- The remaining plain-loop prologue costs are the per-dispatch debugger-attach
  check, the emitted-count bounds check, the flat null check, the 48-byte
  instruction stride, and the opcode switch table. Evaluating the debugger
  handoff and switch-table cost against the deterministic harness is the next
  A5 slice.
- Normal post-execution appends still grow the flat array geometrically and can
  retain up to about 2x instruction capacity until the next append; tracked in
  [#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434).
- The segmented growth-failure fallback intentionally stays on paged tail
  execution for later appends; it exists for memory-constrained growth failure
  and is covered by the forced-failure tests.
