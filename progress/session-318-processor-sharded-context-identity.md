# Session 318 — processor-sharded context identity and compact callback context

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and closes [#485](https://github.com/Ambiguous-Interactive/NovaSharp/issues/485).
No Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 126 across two cursor pages (100 + 26; the second page
  reported `hasNextPage=false`, so pagination is exhausted). No open or draft
  pull requests. `main` CI at `04a16ff9` was green for tests, benchmarks,
  instruction counts, lint, code coverage, Unity package, Pages, and all Lua
  comparison legs.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-`goto` close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice takes the active A5 call-path work from `#438` and the context
  identity follow-up `#485`.

## Change

- **Per-processor identity blocks.** `ScriptExecutionContext` no longer calls
  `Interlocked.Increment` on a process-wide counter for every construction.
  Each `Processor` reserves an aligned 2^24-identity block once from a shared
  63-bit space and allocates context identities by incrementing a local 64-bit
  sequence; exhausting a block reserves a fresh block, and exhausting the space
  throws explicitly instead of setting the dynamic sign bit. The 63-bit space
  supports 2^39 processor blocks (about 17,400 years at 1,000 scripts/second)
  with no per-context atomic on the hot callback path. Identity uniqueness,
  retained-copy visibility, reentrant VM dispatch separation, worker-thread
  observation, and nested direct-invocation depth semantics are unchanged.
- **Compact 32-byte context.** The dynamic-execution flag now occupies the sign
  bit of the context identity (processor sequences stay positive), removing a
  separate boolean plus padding. `ScriptExecutionContext` shrinks from 40 to
  32 bytes, reducing per-callback copies and stack footprint. All dynamic checks
  (`IsDynamicExecution`, deferred value-stack release, yieldability, and call
  stack snapshots) read the sign bit.
- **Coverage.** Added the all-version fixture and C# test
  `ContextIdentityPreservesCoroutineYieldAcrossDispatchModes` covering
  coroutine yields/resumes across plain and sandbox-instrumented loops, plus
  `ContextIdentitiesDoNotCollideAcrossProcessorsAndThreads`, which allocates
  dynamic contexts on two processor/thread pairs, verifies direct invocation
  marks only its owner, and checks the dynamic/default flag states alongside a
  captured VM context in the fixture test. The fixture test carries
  `[ScriptDefaultOptionsIsolation]` so it cannot overlap another test's temporary
  `Script.DefaultOptions.ScriptLoader` override; the failure was diagnosed and
  documented in the TUnit test guidance. Follow-up
  [#487](https://github.com/Ambiguous-Interactive/NovaSharp/issues/487) tracks
  making default-options isolation protect non-attributed readers too. The five
  existing direct-invocation retention tests remain unchanged and pass.
- **Rejected probes.** Extracting `ExecForLoop`'s float path or scope-clear
  loop, and hot-span copying / conditional-ref fetching in the dispatch loop,
  regressed callgrind instruction counts (`ExecIncr` +2.46%, `TableGetSet`
  +1.09%, and `TableGetSet` +2.6% respectively); all were reverted. The
  remaining opcode-switch and `InternalExecCall` frame probes stay queued in
  `#438`.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-318 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-profiles-s318-final3 --output
artifacts/instruction-deltas-s318.md --enforce`; base `04a16ff9`, equal output
digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,289,475 | 7,288,912 | −0.008% | +0.040% | +0.265% | equal | **PASS** |
| `OneResultCall` | 10,402,480 | 10,365,617 | **−0.354%** | −0.372% | −0.018% | equal | **PASS** |
| `CoroutineResume` | 9,111,935 | 9,071,002 | **−0.449%** | −0.463% | +0.016% | equal | **PASS** |
| `TableGetSet` | 22,208,076 | 22,205,785 | −0.010% | −0.017% | −0.006% | equal | **PASS** |

All quiet, total, native, and output-digest gates passed. `OneResultCall`
saved 36,864 quiet instructions in `Processor.CallCore`; `CoroutineResume`
saved 36,873 in `ResumeCoroutineCore`, 12,291 in
`CallbackFunction.InvokeArgumentViewStack`, and 8,197 in
`InternalExecCallClrFast`, offset by +16,391 in `CoroutineModule.Yield`.

## Wall-clock A/B

Saved-arm timing (`scripts/benchmarks/ab-arms.py`, tiering/PGO disabled,
iterations raised to 1,048,576 for resolution, opposite-order rounds):

- `CoroutineResume`: earlier candidate iterations won 4/4 pairs in both
  opposite-order rounds (median +3.6% and +4.5%, verdict **qualifies**); a
  later recheck produced medians +0.3% and +3.8% (mixed/re-read), showing host
  wall-clock noise. Deterministic callgrind remains the authoritative −0.449%
  win.
- `OneResultCall`: clean round median +0.9% (B won 3/4), within host noise;
  deterministic callgrind remains the authoritative −0.354% win.

## Unity re-entry stack check

Same-host `scratch/StackProbe` with tiering/PGO disabled against the session
317 measurement (previous context layout):

| Recursive path | Previous B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 3,168 | 3,104 | **−64 (−2.0%)** |
| `string.format('%s', self)` via `__tostring` | 3,168 | 3,104 | **−64 (−2.0%)** |
| `table.sort` comparator callback | 4,912 | 4,784 | **−128 (−2.6%)** |

Unity Mono/IL2CPP stack measurements remain blocked on
[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,325 passed, 0 failed, 0 skipped.
- Focused `ScriptExecutionContext` suite — 142 passed.
- Full Lua fixture comparisons after adding the fixture:
  - Lua 5.1 — 1,146 match / 0 mismatch / 170 both-error.
  - Lua 5.2 — 945 match / 0 mismatch / 131 both-error.
  - Lua 5.3 — 1,136 match / 0 mismatch / 245 both-error.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,266 match / 2 known devcontainer
    reference artifacts / 255 both-error
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,319 match / 0 mismatch / 267 both-error.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  0 new, 0 changed, 0 missing (10 removed stale baseline entries allowed).
- New fixture executed directly with reference `lua5.1`–`lua5.5` — identical
  summary string.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets (438 NovaSharp-only, 1,636 comparable);
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `dotnet tool run csharpier check` on changed C# files — clean.
- Lint: `check-plan-hygiene.py`, `check-vm-hotpath-allocations.py`,
  `check-suppressions.py`, `check-platform-testhooks.py`,
  `check-test-finally.py`, `check-temp-path-usage.py`,
  `check-tunit-version-coverage.py`, `check-tooling-consistency.py`,
  `test_plan_hygiene.py`, skill indexer `--check`, and `git diff --check` —
  clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, `ab-arms.py --self-test` — passed.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for opcode-switch and remaining `InternalExecCall` frame probes after the
  rejected loop/dispatch experiments above.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements; x86-64 callback stack
  cost dropped by 64–128 B/level in this slice.
- [#487](https://github.com/Ambiguous-Interactive/NovaSharp/issues/487) tracks
  extending default-options test isolation to non-attributed readers.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
