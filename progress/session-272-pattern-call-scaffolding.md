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
  `EmulateClassicCall`.
- **Pooled gsub writer.** `str_gsub` writes through a pooled
  `Utf16ValueStringBuilder` (`ZStringBuilder.Create`) instead of a
  `StringBuilder` allocated per call; nesting falls back to the pool like the
  old state rental. Replacement strings are converted once per call with the
  call's Lua version, captures append as spans, and `n` is returned with the
  result tuple.
- **Reference behavior kept, two parity fixes fall out.** A replacement table
  now reads through `TableIndexAccess.Get`, so `__index` chains work as
  reference `lua_gettable` does; a userdata replacement is rejected by the
  reference `string/function/table expected` check instead of reaching the
  later `invalid replacement value` branch. Function replacements still adjust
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
| `StringPatternOps` | 334.7–339.5 µs | 316.8–321.8 µs (−5%) | 271.6–277.9 µs | 217.8–233.2 µs (−16–21%) |
| `StringPatternOps` allocation | 121,536 B/run | 60,608 B/run (−50%) | same | same |
| gsub-only probe (64 gsubs/run) | 302.4–309.0 µs | 286.6–289.6 µs (−5–7%) | 241.3–266.4 µs | 201.1–207.4 µs (−14–23%) |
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

- **Full TUnit suite.** 17,033 passed, 0 failed.
- **Fixtures.** `StringGSubReplacementTablesFollowIndex` and
  `StringGSubReplacementValuesFollowVersionRules` run on Lua 5.1–5.5 and print
  the same output as reference Lua 5.1, 5.2, 5.3, 5.4, and 5.5. They cover
  `__index` functions and chains, versioned numeric replacements, multi-return
  replacement functions, and a non-string/function/table replacement.
- **Corpus comparison.** 5.1 (1,107 matches), 5.2 (904), 5.3 (1,094), and 5.5
  (1,274) had zero mismatches; 5.4 has only the two known local 5.4.4 failures
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`) that pass on CI's 5.4.7.
  The both-error ratchet is unchanged on every version (0 changed, 0 new).
- **Build and Unity.** `./scripts/build/quick.sh --all` succeeds with zero
  warnings; `bash scripts/packaging/build-unity-package.sh` builds the
  netstandard2.1 package with the runtime payload unchanged at 4 DLLs / 4.2 MB;
  CSharpier is clean on the changed files.
- **Allocation gate.** `HotPathsStayWithinDocumentedAllocationBudgets` passes on
  all five Lua versions with the tightened `StringGsub` budget.

## Follow-ups

- [#399](https://github.com/Ambiguous-Interactive/NovaSharp/issues/399) records
  the remaining A6 exit measurements: a native-Lua comparison set for the
  string-heavy workloads and the cold `LoadString` 5–10x gate.
- The pattern matcher still uses `CharPtr` views and a pooled `MatchState`; no
  further call scaffolding remains on the four entry points.
- A `gsub` replacement function that yields still enters through
  `CallLibraryValues`, matching the previous library-call boundary.
