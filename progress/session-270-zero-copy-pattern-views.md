# Session 270 — Zero-copy pattern views

Issues: [#364](https://github.com/Ambiguous-Interactive/NovaSharp/issues/364)
(Lua 5.3+ repeated empty `gsub` matches) and the A6 string target in
[PLAN.md](../PLAN.md). No new issues: every divergence the differential fuzz
found is fixed here; the remaining pattern gaps stay in
[#372](https://github.com/Ambiguous-Interactive/NovaSharp/issues/372).

Pull request: [#396](https://github.com/Ambiguous-Interactive/NovaSharp/pull/396).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues, then 22 on a second
page whose `hasNextPage` was false: 122 in all. There were no open pull requests,
so no dependency or draft PRs were waiting. `main` at `6bc5c174` was green:
Tests, Benchmarks, CSharpier, and pages passed on push.

The session goal named performance, architecture, and Unity compatibility. The
A6 string target named `gsub`/`find`/`match` as the next measured bottleneck.
Their shared `CharPtr` copied every argument through `(str + '\0').ToCharArray()`
on every call. That copy, not pattern matching, dominated the allocation: 591 KB
per `StringPatternOps` run.

## Slice

- **`CharPtr` is a string view.** `CharPtr` now stores the Lua string and an
  index instead of a NUL-terminated `char[]` copy. Reads at or past the end
  return `'\0'`, embedded NUL bytes are ordinary characters, and every view
  derived from one pointer shares the same string. `ToString(length)` and the
  new `AppendTo` append straight from the string; neither allocates until the
  caller asks for a string.
- **`gsub` appends captures directly.** `add_s` now appends each capture and
  `%0` from the match state into the `LuaLBuffer` instead of pushing a
  `LuaValue` and formatting it back to a string. The replacement buffer is
  pre-sized to the subject length, so a typical `gsub` allocates only its
  result. Position captures still format through the buffer.
- **Dead pointer emulation removed.** `LuaBaseCLib.StringFindCharacter`,
  `StringCopy`, `StringCopyWithLength`, and `StringLength` had no production
  callers and needed mutable `char[]` pointers. They and their tests are gone.
  `CharPtr` loses the `char[]`, `byte[]`, and `IntPtr` constructors and the
  indexer setters for the same reason.
- **Parity fixes found by the differential fuzz.**
  - `string.find`/`string.match` with an out-of-range `init`: Lua 5.1 clamps to
    the end and can still match an empty pattern there; Lua 5.2+ return nil.
  - `string.gmatch` on Lua 5.4+ accepts `len + 1` as a start and yields no
    matches past it, instead of clamping both cases to the end.
  - Plain `string.find(..., true)` uses the original pattern bytes, so an
    embedded NUL is no longer rewritten to `%z` before `Lmemfind`.
  - Lua 5.1 has no `%g` class; an unknown class letter matches itself. Lua 5.1
    also stops a `match`/`gsub` pattern at its first NUL, while the plain-find
    path still sees the byte. `PatchPattern` now applies both rules by version.
  - Lua 5.3+ skip an empty `gsub` or `gmatch` match at the end of the previous
    match ([#364](https://github.com/Ambiguous-Interactive/NovaSharp/issues/364)).
    Lua 5.1/5.2 keep the older behavior.

## Measurements

Same machine, Release, `main` at `6bc5c174` in a worktree against this branch.
CPU is `DOTNET_TieredCompilation=0 taskset -c 2,3`, three rounds of 0.6 s, with
three alternating passes per build; the table gives the best round of each
build in the final pass.

| Probe | `main` | This branch |
| --- | ---: | ---: |
| `StringPatternOps` | 439.5 µs, 591,296 B/run | 333.3 µs (−24%), 126,912 B/run (−79%) |
| `StringConcatChains` (control) | 49.8 µs, 146,432 B | 49.6 µs, 146,432 B |
| `StringFormat` (control) | 503.9 µs, 30,376 B | 531.5 µs, 30,376 B |

The controls do not touch `CharPtr`; their spread overlaps the host's
run-to-run noise. Allocation probes over 512 calls:

| Probe | `main` | This branch |
| --- | ---: | ---: |
| `string.gsub(source, 'value(%d)', 'v%1')` | 7,504 B | 1,608 B |
| `string.find(source, 'value3', 1, true)` | 1,928 B | 72 B |
| `string.find(source, 'id%d+=value%d')` | 1,960 B | 72 B |
| `string.gsub(source, 'value', 'v')` | 5,952 B | 1,608 B |

Each probe also builds its 448-character source once per run; the per-call
figures subtract that shared 303 B cost. The remaining `gsub` bytes are the
result string and its builder. `find` keeps only the 72-byte array for its two
integer results.

The allocation gates now cover the pattern path:

| Gate | Operation | Budget | Measured |
| --- | --- | ---: | ---: |
| `StringGsub` | 36-character `gsub(s, 'value(%d)', 'v%1')` | 384 B/op | 352 B/op |
| `StringFind` | Failed `find(s, 'missing%d')` | 0 B/op | 0 B/op |

## Verification

- **Differential fuzz.** 28,521 generated cases per version: 23 sources
  (including embedded NUL, CR, tabs, brackets, long strings, and an error-text
  sample) × 65 patterns × `find`/`match`/`gsub` forms, with plain search, four
  init positions, every capture form, 12 replacement strings, a replacement
  function, and malformed patterns. Reference 5.1–5.5 against NovaSharp:

  | Version | Mismatches before the parity fixes | Mismatches on this branch |
  | --- | ---: | ---: |
  | 5.1 | 600 | 0 |
  | 5.2 | 18 | 0 |
  | 5.3 | 577 | 0 |
  | 5.4 | 577 | 0 |
  | 5.5 | 577 | 0 |

  Before the parity fixes, `main` and this branch produced byte-identical output
  on the same matrix, so none of the 600/18/577 classes were introduced here.
  A second 160-case `gmatch` matrix (8 sources × 20 patterns, counting every
  match) had 0 differences on 5.1/5.2 and 21 on each of 5.3–5.5 before the
  `lastMatch` fix; it matches on all five after.
- **Regression tests.** `StringLibTUnitTests` gains five tests, each tagged for
  every version it differs on:
  - `StringGSubAppendsCaptureForms` covers position captures, `%0`, ordered
    captures, whole-match duplication, and an embedded-NUL source.
  - `StringPatternInitAndEmbeddedNulFollowVersionRules` covers the init clamp,
    plain and pattern embedded-NUL search, Lua 5.1 `%g`, and Lua 5.1 NUL
    pattern truncation.
  - `StringGSubRepeatedEmptyMatchFollowsVersionRules` covers #364 across the
    5.1/5.2 and 5.3+ split.
  - `StringGMatchRepeatedEmptyMatchFollowsVersionRules` covers #364 for
    `gmatch` on the same 5.1/5.2 and 5.3+ split.
  - `StringGMatchInitPastEndYieldsNoMatches` covers the 5.4+ `gmatch` init.
- **Fixtures.** Six hand-authored fixtures were added under
  `LuaFixtures/StringLibTUnitTests/` because the corpus extractor still skips
  raw-string `DoString` snippets (#266). `run-lua-fixtures-fast.sh` and
  `compare-lua-outputs.py --enforce` pass on 5.1, 5.2, 5.3, and 5.5 (2,732
  snippets each). On 5.4 the only mismatches remain
  `OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder`, where the local `lua5.4`
  (5.4.4) fails and CI's 5.4.7 passes, as in sessions 267–269.
- **Tests.** Full TUnit suite: 17,025 passed, 0 failed. `./scripts/build/quick.sh
  --all` succeeds with 0 warnings. CSharpier is clean on the changed files.
  `bash ./scripts/dev/pre-commit.sh` completes successfully.
- **CharPtr tests.** The pointer tests now cover the string contract: terminator
  reads, embedded NUL, explicit-length truncation, source-reference equality,
  arithmetic, navigation, null behavior, and `AppendTo`.

## Adversarial review

The main-thread pass extended the differential matrix to `gmatch`, which found
and fixed the Lua 5.3+ repeated-empty half of
[#364](https://github.com/Ambiguous-Interactive/NovaSharp/issues/364). An
independent reviewer then re-ran the build, the full suite, all five versions of
the six new fixtures, and its own differential matrices. Its findings and the
fixes in the same branch:

- **P1, `PatchPattern` syntax rewrite.** Rewriting an embedded NUL to `%z`
  changed `%\0`, `%b\0\1`, and `[\0-\5]` on Lua 5.2+. The matcher is now
  pattern-length aware (`MatchState.patternEnd`); 5.2+ patterns keep their
  bytes and 5.1 still stops at the first NUL. The new
  `StringPatternInitAndEmbeddedNulFollowVersionRules` cases cover all three
  forms, plus `gsub('a\0b', '%\0', 'X')`.
- **P2, eager result buffer.** The `gsub` builder hint is capped at 4,096 chars,
  so a huge subject with a shrinking replacement cannot allocate a full-size
  buffer up front.
- **P2, capture-error wording.** 5.2+ now say `invalid capture index %1` in
  `check_capture`, and 5.3+ say `invalid capture index %9` for a replacement.
  New `StringPatternCaptureErrorsFollowVersionWording` and its fixture pin the
  split.
- **P3, `CharPtr` null contract.** Arithmetic on a null view is documented as
  unsupported, `AppendTo` rejects it, and `ToString` keeps returning empty.
  `AppendToClampsOverrunAndRejectsANullView` and `NullViewStringifiesAsEmpty`
  cover the contract.
- **OpenAI review, embedded-NUL special detection.** `StringFindAny` now scans
  the whole pattern view instead of stopping at the first NUL, so
  `find('\0a', '\0.')` takes the pattern path and returns `1,2` on 5.2+. The
  combined fixture covers both NUL-dot forms.
- **CodeRabbit, corpus regeneration.** The two multi-snippet tests now execute
  one raw-string block (skipped by the extractor, #266); regenerating the corpus
  produces no new files and no manifest change. The six hand-authored fixtures
  carry only `@lua-versions`, `@novasharp-only`, and `@expects-error`, as the
  guide requires.
- **CodeRabbit, out-of-scope split.** Declined: the zero-copy views, allocation
  gates, and parity fixes are one subsystem slice and the matrix only reaches
  zero with all of them; the review was dismissed with that rationale.
- **P3, metadata.** The allocation-gate doc records the 2026-12-08 gates, and
  the stale KopiLua allocation audit has a session-270 status note.
- **P4, tests.** The gsub test now asserts substitution counts, and the fixture
  avoids printing a raw NUL.

The 28,521-case pattern matrix, the 160-case `gmatch` matrix, and the
2,732-snippet corpus are the independent oracle for the result.

## Follow-ups

- The pattern library still runs through the emulated `LuaState` and a per-call
  `LuaLBuffer`; only the byte copies and per-capture strings are gone. The next
  A6 step is the call scaffolding, then `..` chains.
- `gsub` with a table replacement still pushes each capture through `LuaValue`;
  the function and table forms need the VM call path, so they keep their
  existing allocations.
- Remaining pattern divergences outside this matrix stay tracked in
  [#372](https://github.com/Ambiguous-Interactive/NovaSharp/issues/372)
  (`gmatch`/`find`/`gsub` end-of-match, `__index` tables, and two pattern
  errors).
