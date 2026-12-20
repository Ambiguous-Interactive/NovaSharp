# Session 305 — PGO-safe equality and argument-binding stack paths

Fixes the post-merge `main` CI failure in
`DeferredValueStackClearTUnitTests.HostCallbackReleasesDeferredValueStackSlots`
after PR #466 (`06966e11`). No Lua-visible behavior, bytecode format, public
facade API, or Unity payload dependency changed.

## Root cause

The merged commit passed pull-request CI on all three platforms but failed the
`main` Tests workflow on Ubuntu and Windows for all five Lua versions, with the
same output:

`false false true false false true false` instead of seven `true` values.

The failure reproduced locally only when the full suite ran under tiered PGO
with the runner restricted to four cores
(`DOTNET_TieredPGO=1 taskset -c 0-3`); disabling tiered compilation or tiered
PGO made it pass. Chronological TRX order was identical between the passing PR
run and the failing main run, so the trigger was PGO-compiled code retaining a
discarded host-created table in a hot VM stack local.

`ExecEq` and the single-argument path of `ExecArgs` materialized `LuaValue`
locals on their hot paths. When tiered PGO inlined those helpers into
`RunPlainDispatchLoop`, a discarded table could remain live in a caller frame
across a later host callback that forced GC. The deferred value-stack release
itself was correct; the stale reference lived in an inlined local.

## Change

- `ExecEq` now reads operand slots through `FastStack<T>.PeekReference`, decides
  primitive/identity/type-mismatch cases without copying `LuaValue` locals, and
  delegates tuple/void scalarization, userdata, and `__eq` metatable cases to a
  non-inlined `ExecEqSlow(int)` that pops and scalarizes the operands itself.
- `ExecArgs` binds its single-argument fast path through a read-only reference
  to the stack slot instead of copying the argument into a local.
- Added the five-version fixture
  `EqualityFastPathsMatchAcrossDispatchModes.lua` and its C# test covering
  primitive equality, table/function identity, tuple/void scalarization,
  type mismatches, `__eq` metamethods, and repeated table/nil comparisons in a
  loop across plain, sandbox-instrumented, and stepping-debugger dispatch
  modes.
- **Review follow-up:** CodeRabbit and the OpenAI review found that routing
  tuple/void operands directly to `ExecEqSlow` skipped the raw-identity check
  after scalarization (for example `pair() == sameTable` could invoke `__eq`).
  `ExecEqSlow` now checks `HasSameReferenceIdentity` immediately after
  scalarizing, and the fixture pins that identical tables return `true`
  without invoking `__eq`.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms artifacts/instruction-count/arms --output artifacts/instruction-deltas-s305.md --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `1419d6bf`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 9,226,605 | 8,653,201 | **−6.215%** | −6.217% | −0.084% | equal | **IMPROVEMENT** |
| `OneResultCall` | 13,936,459 | 13,793,138 | **−1.028%** | −1.022% | −0.539% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 14,042,586 | 14,042,622 | +0.000% | +0.392% | +0.059% | equal | **PASS** |
| `TableGetSet` | 27,842,638 | 26,696,562 | **−4.116%** | −4.116% | −0.284% | equal | **IMPROVEMENT** |

All quiet, total, native, and digest gates passed.

## Validation

- Reproduction before fix: `DOTNET_TieredPGO=1 taskset -c 0-3` full suite failed
  all five `HostCallbackReleasesDeferredValueStackSlots` cases with
  `false false true false false true false`; `DOTNET_TieredPGO=0` and
  `DOTNET_TieredCompilation=0` both passed the full suite.
- After fix: `DOTNET_TieredPGO=1 taskset -c 0-3` full suite passed twice
  before adding the new fixture/test, passed with 16,141 tests after, and
  passed again after the tuple-identity review follow-up.
- `dotnet build src/NovaSharp.sln -c Release -nologo` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,141 passed, 0 failed, 0 skipped.
- Reference `lua5.1`–`lua5.5` all produce the new fixture's expected output
  `true|false|true|true|true|false|false|true|false|true|false|true|false|false|true|false|false|true|false|2|true|0|65`.
- Full Lua fixture comparison after adding the fixture:
  - Lua 5.1 — 1,128 match / 0 mismatch / 168 both-error, enforce passed.
  - Lua 5.2 — 927 match / 0 mismatch / 130 both-error, enforce passed.
  - Lua 5.3 — 1,118 match / 0 mismatch / 244 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,247 match / 254 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
  - Lua 5.5 — 1,300 match / 0 mismatch / 266 both-error, enforce passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,065
  snippets with curated metadata preserved; `python3 tools/test_lua_fixture_metadata.py`
  — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the same
  runtime payload dependencies.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown, naming,
  spelling, fixture catalog, plan hygiene, suppressions, test lint, skill index,
  Liquid).

## Residual

- None for this fix; the PGO-inlining GC-retention hazard is closed for the
  equality and argument-binding paths.
