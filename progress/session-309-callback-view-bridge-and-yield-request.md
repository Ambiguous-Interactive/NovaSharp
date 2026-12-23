# Session 309 — callback view bridge and yield request paths

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
the remaining hot-helper prologue work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), and the
re-entry frame reduction in
[#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445). No
Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues at start: 123 across two cursor pages (100 + 23; the final page
  reported `hasNextPage: false`, matching `totalCount: 123`). Opened follow-up
  [#473](https://github.com/Ambiguous-Interactive/NovaSharp/issues/473) for the
  parallel console-capture test race found during validation.
- Dependency PR #472 (`markdown-it-py` 4.4.0) was green and merged; `main` CI at
  `3de1147f` was green for Tests, Benchmarks, CSharpier, and Pages.
- Session 308 PR #471 carried forward its in-progress test/documentation work
  (stale literal-hash retry coverage, `ExecAdd` metamethod release probe, final
  validation counts), fixed the shallow base-branch fetch that broke the PR
  documentation diff-base step after `main` advanced, and merged at `6f93954d`
  with all checks green.
- Highest gameplay-impact open issues remain the semantic divergences (#415
  weak tables, #322 backward-goto close ordering, #365–#381 io/string edge
  cases) and the Unity Mono/IL2CPP execution evidence in #294. This slice stays
  in the active A5 performance lane while reducing synchronous re-entry stack
  cost for Unity's 1 MiB main-thread budget.

## Change

- **CLR callback argument-view bridge stays out of caller frames.** The two
  `CallbackFunction.InvokeArgumentViewStack` overloads are now `NoInlining` and
  write into a caller-initialized `ref LuaValue` result slot, preserving the
  arm64 GC-safety contract from sessions 301/303 instead of returning a struct
  through a non-inlined return buffer. Inlining them previously duplicated five
  `CallbackArgumentsView` construction paths and a 1,248-byte zero-initialization
  loop into `InternalExecCallClrFast`, expanding that frame to `0x568` (1,384
  bytes). After splitting, the bridge frame is `0x178` and
  `InternalExecCallClrFast` is `0xA8` (168 bytes); x86-64 per-level synchronous
  re-entry stack cost drops 12–18% without changing the 32-entry ceiling.
- **Single validation and lazy method-call normalization.** Stack-callback
  invocation now shares `ValidateStackRange`, which reads `IList.Count` once,
  preserves the existing error type/parameter order, and calls
  `CheckScriptOwnership` directly. First-argument indexing and colon-behaviour
  sampling happen only when `isMethodCall` is true; `NormalizeMethodCall` on the
  script overload returns after the ownership check when not a method call.
  `CallbackArgumentsView` exposes an internal validated constructor for the
  stack bridge (avoiding duplicate range checks), reads the last span/list
  argument directly instead of a source switch, and inlines
  `GetStoredArgument`.
- **Yield requests borrow contiguous argument spans.** `YieldRequest.Load`
  takes `CallbackArgumentsView.TryGetSpan` for normalized contiguous arguments:
  zero through four values populate the inline fields directly, and five or
  more values copy from the span into the owned result array. Tuple, void, and
  non-contiguous fallbacks keep the indexed reads and clearing behavior.
- Added the five-version fixture
  `CoroutineModuleTUnitTests/YieldPreservesZeroThroughFiveValues.lua` and its
  C# test covering zero through five yielded values across repeated resumes,
  plus a data-driven invalid-range test for the no-context stack overload and a
  list-subrange test covering nonzero-offset last-argument selection and
  trailing-tuple expansion. Corpus extraction remains 2,074 snippets (the
  fixture is hand-authored and standalone) and fixture metadata validation
  passed.

## Stack measurements

Per-level stack pointer deltas on x86-64 Linux with tiering and PGO disabled
(local .NET 10.0.16 runtime), measured with `scratch/StackProbe` raising the
existing 32-entry synchronous ceiling. Baseline is `2185eff7` (production code
unchanged from merged `6f93954d`).

| Recursive path | Baseline B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.gsub` replacement callback | 4,400 | 3,616 | **−17.8%** |
| `string.format('%s', self)` via `__tostring` | 4,656 | 3,888 | **−16.5%** |
| `table.sort` comparator callback | 6,192 | 5,408 | **−12.7%** |

`RecursiveReentryFitsOneMiBBoundedThreadStack` and
`RequireChainFitsOneMiBBoundedThreadStack` pass unchanged. The shared ceiling
remains 32 (`MaxRequireDepth = 31`) until Unity Mono/IL2CPP measurements in
[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) support a
raise.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms /tmp/opencode/ic-arms-s309 --work-dir /tmp/opencode/ic-profiles-s309-final --output /tmp/opencode/instruction-deltas-s309-final.md --runs 4 --candidate-runs 1 --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `2185eff7`; production code matches merged main `6f93954d`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 8,268,045 | 8,268,045 | +0.000% | +0.027% | +0.002% | 0.0000% | 0.0039% | 0.070% | equal | **PASS** |
| `OneResultCall` | 13,347,399 | 13,347,399 | +0.000% | +0.007% | +0.658% | 0.0000% | 0.0150% | 0.030% | equal | **PASS** |
| `CoroutineResume` | 13,511,582 | 12,651,226 | **−6.368%** | −6.335% | −0.241% | 0.0000% | 0.0001% | 0.404% | equal | **IMPROVEMENT** |
| `TableGetSet` | 25,826,317 | 25,826,061 | −0.001% | −0.005% | +0.217% | 0.0000% | 0.0004% | 0.015% | equal | **PASS** |

All four scenarios passed the quiet, total, native, and output-digest gates.
`CoroutineResume` saved 843,982 instructions in `InternalExecCallClrFast`, more
than offsetting the new out-of-line `InvokeArgumentViewStack` (491,640) and
`CallbackArgumentsView` constructor (598,162, replacing 589,968 in the old
inlined copy and the 327,760-instruction `GetStoredArgument` frame). The other
three scenarios stayed within the deterministic noise gates.

## Validation

- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,224 passed, 0 failed, 0 skipped
  (a separate local run hit the parallel console-capture race tracked in
  [#473](https://github.com/Ambiguous-Interactive/NovaSharp/issues/473); the
  focused test passes in isolation and the rerun is green).
- Focused suites: `CoroutineModuleTUnitTests` (441/441),
  `CallbackFunctionTUnitTests` (25/25), `CallbackArgumentsSpanTUnitTests`
  (69/69), `ColonOperatorBehaviourTUnitTests` (25/25),
  `DeferredValueStackClearTUnitTests` (23/23, including
  `HostCallbackReleasesDeferredValueStackSlots`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` and
  `python3 scripts/lint/check-plan-hygiene.py` — clean.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  4-DLL runtime payload and Roslyn 4.3 generator.
- Full Lua fixture comparison after adding the new fixture (2,607 total):
  - Lua 5.1 — 1,136 match / 0 mismatch / 170 both-error; the only ratchet
    changes are the two `LoadModuleTUnitTests` both-error fixtures whose paths
    contain the arbitrary worktree root (`/tmp/opencode/wt-s309`) that
    `lua_error_ratchet.py` does not normalize yet ([#165](https://github.com/Ambiguous-Interactive/NovaSharp/issues/165)).
  - Lua 5.2 — 935 match / 0 mismatch / 131 both-error, enforce passed.
  - Lua 5.3 — 1,126 match / 0 mismatch / 245 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,255 match / 2 known devcontainer
    reference artifacts / 255 both-error; the two mismatches are the documented
    `TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`.
  - Lua 5.5 — 1,308 match / 0 mismatch / 267 both-error, enforce passed.
- Independent adversarial review: first pass rejected `NoInlining` on
  `LuaValue`-returning bridges for the arm64 return-buffer hazard; the fix to
  write via `ref LuaValue result` was re-reviewed and approved (macOS arm64 CI
  remains the platform confirmation). Follow-up review feedback about list
  offset selection was addressed by making the last-argument index explicit
  (`offset + count - 1`) and adding the list-subrange regression test; a final
  CoroutineResume profile measured 13,132,421 vs 13,134,129 method instructions
  (−1,708) relative to the recorded candidate, keeping the reported improvement.

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for comparison/bitwise slow-path tuning, `ExecForLoop`/`ExecArgs`/
  `InternalExecCall` frame probes, and the flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP re-entry stack measurements. The x86-64 stack cost
  dropped 12–18% in this slice, but the ceiling and `MaxRequireDepth` stay
  aligned at 32/31 without Unity runner evidence.
