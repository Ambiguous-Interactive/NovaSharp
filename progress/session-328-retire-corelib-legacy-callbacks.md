# Session 328 — retire legacy CoreLib callbacks and pairing registration

Completes the cleanup tracked in
[#500](https://github.com/Ambiguous-Interactive/NovaSharp/issues/500) and advances
the API-simplicity and Phase A5 work in
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108). No
Lua-visible behavior, bytecode format, facade API, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 126 across paginated API pages 50 + 50 + 26 + 0, so
  pagination is exhausted. No open or draft pull requests. `main` CI at
  `fe3a1ff3` was green for CSharpier, Benchmarks, Tests, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences
  (`#415` weak tables, `#365`–`#381` io/string edge cases) and the blocked Unity
  Mono/IL2CPP execution evidence in `#294`. This slice closes the deferred
  cleanup from session 327 by deleting every retired built-in module
  `CallbackArguments` overload and the now-unused pairing selection pass.

## Change

- **Removed all 100 retired built-in CoreLib legacy callbacks.** The public
  `(ScriptExecutionContext, CallbackArguments)` shims are gone from
  `BasicModule` (11), `CoroutineModule` (8), `DebugModule` (16), `IoModule` (11),
  `MathModule` (32), `StringModule` (18), and `TableIteratorsModule` (4). Every
  module entry point is now the single stack-only argument-view callback with its
  existing `[Preserve]`, `[NovaSharpModuleMethod]`, and compatibility metadata;
  XML documentation stayed on the surviving implementation.
- **Removed dead validation and registration machinery.**
  `ModuleArgumentValidation.RequireArguments` had no callers outside the deleted
  adapters. `ModuleRegister.SelectPreferredBuiltInModuleMethods`,
  `HaveSameNames`, and `HaveSameCompatibility` previously deduplicated paired
  legacy/view methods for built-in modules; with one argument-view method per
  Lua entry they became dead reflection work. Built-in registration now reads
  the signature and names directly while custom host modules retain legacy
  callback support.
- **Removed now-constant borrow switches.** `CoroutineModule` resume and
  `TableIteratorsModule.next` only ever run through the VM view callback now, so
  the retired `allowBorrowedResult`/`allowBorrowedTuple` parameters and their
  dead owned-result branches were deleted; dynamic execution still takes the
  owned fallback.
- **Tests now target the surviving view callbacks.** `BasicModule` and
  `CoroutineModule` view entry points are internal for direct regression tests
  (still non-public), with test call sites wrapped in `CallbackArgumentsView`.
  Deleted tests covered only removed null-argument/owned-overload contracts;
  the no-argument `debug.sethook`/`debug.gethook` behavior was already covered
  by existing Lua fixtures. `CoreLibArgumentViewTUnitTests` now enumerates all
  20 built-in module types directly and asserts that no method takes
  `CallbackArguments`, every `[NovaSharpModuleMethod]` has an argument-view
  signature, and every reflection-discovered callback/init remains rooted for
  IL2CPP.
- **Coverage.** Removed dead tests for the retired helpers/overloads and
  updated the Math registration test to assert the legacy `Sin` overload is
  absent and the view overload remains registered. Added paired C# + Lua fixture
  coverage for nested `next` traversal stability
  (`TableIteratorsModuleTUnitTests/NextTraversalRemainsStableAcrossNestedCalls.lua`)
  and repeated `coroutine.resume` result survival
  (`CoroutineModuleTUnitTests/ResumeResultsSurviveSubsequentResumesInLua.lua`);
  the corpus manifest grew from 2,077 to 2,079 snippets and both new comparable
  fixtures match reference Lua 5.1–5.5 (2/2 on every version).

## Performance and payload evidence

Candidate interpreter assembly size fell from 840,192 B to 828,928 B
(-11,264 B, -1.3%) versus `fe3a1ff3`, and all 100 removed callbacks plus the
pairing pass no longer compile into the Unity AOT payload.

Saved-arm callgrind run (`python3 scripts/benchmarks/instruction-deltas.py
--arms /tmp/opencode/arms-328 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-328 --output artifacts/instruction-deltas-s328.md --enforce`;
base `fe3a1ff3`, equal output digests):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Gate |
| --- | ---: | ---: | ---: | ---: | --- |
| `ExecIncr` | 6,840,705 | 6,740,651 | -1.463% | -1.443% | **IMPROVEMENT** |
| `OneResultCall` | 10,197,773 | 10,097,611 | -0.982% | -1.011% | **IMPROVEMENT** |
| `CoroutineResume` | 8,882,882 | 8,782,720 | -1.128% | -1.168% | **IMPROVEMENT** |
| `TableGetSet` | 20,948,082 | 20,847,920 | -0.478% | -0.476% | **PASS** |

The largest saved cost is the deleted `SelectPreferredBuiltInModuleMethods`
pairing pass (-75,179 instructions), followed by its per-method
`GetCallbackSignature` (-4,698) and `HaveSameNames` (-3,638) work; all scenario
output digests matched.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,367 passed, 0 failed, 0 skipped.
- Focused `./scripts/test/quick.sh --no-build -c CoroutineModule` — 451 passed;
  `-c TableIteratorsModule` — 21 passed; `-c CoreLibArgumentView` — 12 passed.
- Full Lua fixture comparisons before the follow-up coverage commit
  (2,631 fixtures, 2,077-snippet manifest):
  - Lua 5.1 — 1,154 match / 0 mismatch / 170 both-error; ratchet passed
    (0 new/changed/missing; 2 removed stale entries).
  - Lua 5.2 — 953 match / 0 mismatch / 131 both-error; ratchet passed
    (0 new/changed/missing; 2 removed).
  - Lua 5.3 — 1,144 match / 0 mismatch / 245 both-error; ratchet passed
    (0 new/changed/missing; 2 removed).
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,274 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; ratchet passed (0 new/changed/missing; 2 removed).
  - Lua 5.5 — 1,328 match / 0 mismatch / 267 both-error; ratchet passed
    (0 new/changed/missing; 2 removed).
- `python3 tools/DocumentationAudit/documentation_audit.py --write-log
  docs/audits/documentation_audit.log` — 235 undocumented declarations
  unchanged; line numbers refreshed for existing entries after removal.
- New paired fixtures from the follow-up commit compared against reference Lua
  5.1–5.5 with the final 2,079-snippet manifest — 2/2 match on each version,
  0 mismatch (final fixture directory: 2,633 `.lua` files).
- `python3 tools/test_lua_fixture_metadata.py` — 3 tests passed.
- `bash scripts/packaging/build-unity-package.sh` — passed; unchanged four-DLL
  runtime payload (`Unsafe`, `Infrastructure`, `Interpreter`, `ZString`) and
  debugger assemblies.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown links,
  documentation/naming/spelling audits, fixture catalog, branding, namespace
  alignment, tooling consistency, PLAN hygiene, suppressions, test
  infrastructure lint, skill index, Liquid).
- Independent adversarial sub-agent review — APPROVE with zero blocking findings;
  removed a duplicate coroutine assertion and tightened the Basic view
  encapsulation assertion to `IsAssembly` before final validation.

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for further synchronous re-entry stack reductions and Unity Mono/IL2CPP
  stack measurements; Unity execution evidence remains blocked on
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).
- [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108) remains
  open for the remaining Phase A5 call-frame, script-construction, and coroutine
  lifecycle gates.
