# Session 272 — Direct pattern entry points and pooled gsub writer

PLAN item: A6/A7 string performance. Closes
[#398](https://github.com/Ambiguous-Interactive/NovaSharp/issues/398); follow-up
[#399](https://github.com/Ambiguous-Interactive/NovaSharp/issues/399) tracks the
remaining A6 exit measurement.

Pull request: [#400](https://github.com/Ambiguous-Interactive/NovaSharp/pull/400).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues and 22 on the second
page, whose `hasNextPage` was false: 122 in all. There were no open pull
requests. `main` at `2282ec79` was green: Tests, Benchmarks, CSharpier, and
pages passed on push.

The PLAN's next measured A6 step after session 271 (fused `..` chains) was the
`LuaState`/`LuaLBuffer` call scaffolding in `string.find`, `match`, `gmatch`, and
`gsub` (#398). On this host `StringPatternOps` was 334.7–339.5 µs with
`DOTNET_TieredCompilation=0`, and each run allocated 121,536 B, of which the
per-call `StringBuilder`/`LuaLBuffer` in `gsub` was ~60 KB. That was the slice.

## Slice

- **Direct argument views.** `StringFind`, `StringMatch`, `StringGMatch`, and
  `StringGSub` take `ScriptExecutionContext` and `CallbackArgumentsView`
  directly. `MatchState` carries only matcher state plus a pooled
  `MatchContext` for the version and result buffer, so the hot matcher object
  keeps its compact layout. The matcher itself (`Match`, `MatchStep`,
  `Classend`, `singlematch`, `match_class`, expansions) is unchanged.
- **Results without a LuaState round trip.** Captures are built as `LuaValue`
  values in the pooled result buffer and packed with `LuaValue.NewTuple`.
  `gmatch`'s iterator reads its `GMatchAuxData` from
  `ScriptExecutionContext.AdditionalData` instead of entering
  `EmulateClassicCall`. Replacement functions call the execution context's
  `CallLibrary` span overload, so they run on the calling coroutine's active
  processor.
- **Pooled gsub writer.** `str_gsub` writes through a pooled
  `Utf16ValueStringBuilder` (`ZStringBuilder.Create`) instead of a
  `StringBuilder` allocated per call; nesting falls back to the pool like the
  old state rental. Replacement strings are converted once per call with the
  call's Lua version, captures append as spans, and `n` is returned with the
  result tuple.
- **Reference behavior kept, two parity fixes fall out.** A replacement table
  now reads through `TableIndexAccess.GetStrict`, so `__index` chains and their
  versioned hop limits work as reference `lua_gettable` does; a userdata
  replacement is rejected by the reference `string/function/table expected`
  check instead of reaching the later `invalid replacement value` branch. Function replacements still adjust
  to one result, nil/false keep the original text, and numeric replacements use
  versioned formatting (5.1/5.2 drop the float marker, 5.3+ keep it).
- **Scaffolding deleted.** `LuaState`, `LuaLBuffer`, and the state-taking
  `LuaBase` half are gone; `ScriptExecutionContext.EmulateClassicCall` and its
  tests are removed. What remains in `LuaStateInterop` is `CharPtr` and the
  pure C-library helpers (`CharPtr` still carries the matcher's views).
- **Allocation gate tightened.** `StringGsub` now measures 144 B/op, so the
  budget drops from 384 B/op to 192 B/op. `StringFind` stays at 0 B/op.

## Measurements

Release, `DOTNET_TieredCompilation=0 taskset -c 2,3`, three rounds per build
(the repository CPU A/B protocol), best round per build. `main` was rebuilt in a
separate worktree at `2282ec79`. "Tiered" repeats the same probes with the
default tiered/PGO runtime and a 2.0 s warmup, which is what production sees.

| Probe | No-PGO `main` | No-PGO branch | Tiered `main` | Tiered branch |
| --- | ---: | ---: | ---: | ---: |
| `StringPatternOps` | 331.8–362.9 µs | 312.0–315.5 µs (−6–13%) | 262.5–286.7 µs | 227.7–230.8 µs (−12–20%) |
| `StringPatternOps` allocation | 121,536 B/run | 60,608 B/run (−50%) | same | same |
| gsub-only probe (64 gsubs/run) | 299.9–325.4 µs | 278.7–295.1 µs (−4–9%) | 252.8–255.8 µs | 217.2–227.7 µs (−11–15%) |
| gsub-only allocation | 116,928 B/run | 56,000 B/run (−52%) | same | same |
| `StringGsub` gate | 352 B/op | 144 B/op | same | same |

The remaining allocations are the `gsub` result string and the find tuple; the
per-call builder and intermediate strings are gone.

Native Lua 5.4 ratio for the gsub loop (12,800 calls inside `os.clock`):
reference 26.6–27.9 ms against NovaSharp 55.6 ms, about 2.1x, inside the A6
2–3x string gate. On a pure failing-match probe (`id%d+=v%d` over a 416-byte
subject) the tiered branch is 216.4–218.0 µs against 249.6–271.6 µs on `main`;
the no-PGO build is 320.5–321.1 µs against 275.5–296.1 µs. That one probe
depends on loop placement in the full-opt, no-PGO code, so it is recorded as a
residual measurement note, not a production regression; the `MatchState` layout
was kept identical to isolate it and the matcher source is unchanged.

## Verification

- **Full TUnit suite.** 17,048 passed, 0 failed.
- **Fixtures.** `StringGSubReplacementTablesFollowIndex`,
  `StringGSubReplacementValuesFollowVersionRules`,
  `StringGSubReplacementIndexChainFollowsVersionLimit`,
  `StringGSubReplacementFunctionCannotYield`, and
  `StringGSubReplacementFunctionSeesCallingCoroutine` run on Lua 5.1–5.5 and
  print the same output as reference Lua 5.1, 5.2, 5.3, 5.4, and 5.5. They cover
  `__index` functions and chains, versioned numeric replacements,
  multi-return and nested replacement functions, a
  non-string/function/table replacement, the 100-hop / 2000-hop indexing limits
  with their versioned `loop in gettable` / `'__index' chain too long`
  messages, and yield control values across the library boundary.
- **Corpus comparison.** The final local runs had zero mismatches on 5.1
  (1,110 matches) and 5.2 (907); 5.3 and 5.5 passed in the PR's CI matrix. 5.4
  locally has only the two known 5.4.4 failures
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`) that pass on CI's 5.4.7.
  The both-error ratchet is unchanged on every version (0 changed, 0 new).
- **Build and Unity.** `./scripts/build/quick.sh --all` succeeds with zero
  warnings; `bash scripts/packaging/build-unity-package.sh` builds the
  netstandard2.1 package with the runtime payload unchanged at 4 DLLs / 4.2 MB;
  CSharpier is clean on the changed files.
- **Allocation gate.** `HotPathsStayWithinDocumentedAllocationBudgets` passes on
  all five Lua versions with the tightened `StringGsub` budget.

## Review hardening

The first CI review found three real retention/parity issues; all are fixed and
re-verified:

- **Cached matcher state.** `ReturnMatchState` now calls `MatchState.Reset()`
  before caching, so `srcInit`, `srcEnd`, and `capture[]` cannot retain a large
  subject on an idle thread. The pooled `MatchContext` is cleared separately.
- **Captures written before an error.** `PushCaptures` records each result slot
  before extracting it and takes the `find` two-slot offset, so a pattern like
  `()(.*)(` cannot leave a large capture in the pooled array when the
  unfinished-capture error is raised.
- **Replacement-table chain limits.** `gsub` now uses
  `TableIndexAccess.GetStrict`, which applies the reference 100-hop limit and
  `loop in gettable` text on Lua 5.1/5.2 and the 2000-hop limit and
  `'__index' chain too long; possible loop` text on Lua 5.3+. A 99/100/2000/2001
  chain fixture matches reference Lua 5.1–5.5 exactly.
- **Yield control values.** A replacement function that yields now raises the
  existing `CannotYield` error instead of leaking an internal `YieldRequest`
  value into the invalid-replacement branch. The behavior test checks both a
  yielding Lua closure and `coroutine.yield` passed directly as the replacement.
- **Coroutine processor.** Replacement functions now go through
  `ScriptExecutionContext.CallLibrary` with a span, matching the previous
  library-boundary path; a replacement that compares `coroutine.running()` sees
  the calling coroutine on every version.
- **Nested gsub.** The values fixture now runs a replacement function that calls
  `gsub` again, proving the pooled matcher state is usable recursively.

## Follow-ups

- [#399](https://github.com/Ambiguous-Interactive/NovaSharp/issues/399) records
  the remaining A6 exit measurements: a native-Lua comparison set for the
  string-heavy workloads and the cold `LoadString` 5–10x gate.
- The pattern matcher still uses `CharPtr` views and a pooled `MatchState`; no
  further call scaffolding remains on the four entry points.
- A `gsub` replacement function that yields still enters through
  `CallLibraryValues`; the resulting `YieldRequest` is rejected with the
  previous `CannotYield` library-boundary error.
