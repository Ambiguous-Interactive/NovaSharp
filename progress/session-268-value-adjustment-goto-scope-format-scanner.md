# Session 268 — Value adjustment, end-of-block goto labels, and a regex-free `string.format`

Issues: [#363](https://github.com/Ambiguous-Interactive/NovaSharp/issues/363)
(`Void` parameters), [#326](https://github.com/Ambiguous-Interactive/NovaSharp/issues/326)
(multi-value operands in single-value positions), and
[#323](https://github.com/Ambiguous-Interactive/NovaSharp/issues/323)
(`goto continue` past a local), plus the A6 string profiling in [PLAN.md](../PLAN.md).
Pull request: [#384](https://github.com/Ambiguous-Interactive/NovaSharp/pull/384).
New issues: [#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)
(table constructor evaluation order) and
[#383](https://github.com/Ambiguous-Interactive/NovaSharp/issues/383)
(`#` flag on float formats), both reproducible on `main`, and
[#385](https://github.com/Ambiguous-Interactive/NovaSharp/issues/385)
(remaining `string.format` allocations).

## Inventory and baseline

The GitHub MCP `list_issues` call returned 100 open issues, then 17 on a second
page whose `hasNextPage` was false: 117 in all. There were no open pull
requests, so no dependency or draft PRs were waiting. `main` at `8235f67f` was
green: Tests, Benchmarks, and CSharpier all passed on push.

The branch carried session 268's uncommitted start on #363, #326, and #323:
tests and fixtures plus a partial compiler change.

## Slice

- **A missing value adjusts to nil** (#363, #326). A call or `...` in a
  single-value position yields its first value or nil (Lua 5.4 §3.4.12).
  NovaSharp leaked the internal `Void` sentinel instead. For example, a
  parameter given no argument read as `Void`, `(f())` was `Void` when `f`
  returned nothing, and `t[f()]` failed. `LuaValue.ToScalar` now maps `Void`
  and empty tuples to nil. Argument views and `InternalAdjustTuple` drop a
  trailing `Void` from a value list, including the last value of an expanded
  tuple, so a Lua vararg function that receives `pcall(f)` for an `f` that
  returns nothing still sees one value. Two
  other positions now compile through `Expression.CompileScalar`:
  - `and`/`or` operands;
  - table-constructor keys and keyed fields.

  Hosts can see one change. Lua `(f())` for an `f` that returns nothing now
  reaches C# as nil, so a C# optional parameter given `(f())` binds null
  rather than its default, and `(act())` for a C# `Action` returns one nil
  rather than no values. Passing `nil` already did this.

  A `__tostring` that returns nothing on 5.1/5.2 now gives nil, as reference
  Lua does. The test that pinned `Void` was renamed and now expects nil.
- **Goto labels follow `lparser.c`** (#323). A label is the last statement in
  its block when only `;` and other labels follow it up to `end`, `else`,
  `elseif`, or the end of the chunk. Such a label is outside the scope of the
  block's locals, so `goto continue` past a `local` compiles. A label before
  `until` stays in scope, because the loop condition still sees the locals.
  An earlier label no longer inherits a later label's end-of-block status.
  The scope error names the first local the jump enters, using 5.5's
  `jumps into the scope of 'x'` wording. `BuildTimeScope` resolves the Lua
  version once, so the 5.4+ label-shadowing check also applies to `Latest`.
- **`string.format` no longer uses `Regex`.**
  - `Tools.StringFormatCore` scans each `%[n$][flags][width][.precision][h|l]specifier`
    directive by hand. The output is written once into a pooled ZString
    builder, instead of a `StringBuilder` that removed, inserted, and
    re-stringified at every directive.
  - The scanner is equivalent to the old pattern. No flag, digit, `$`, `.`,
    `h`, or `l` character is a specifier, so the regex never had a
    backtracking alternative.
  - `%n` reports the same output offset as before.
  - The dead `ReplaceMetaChars` and `Fprintf` helpers and their tests are
    deleted.
  - `Tools.cs` was the runtime's only `System.Text.RegularExpressions` user.
    Unity IL2CPP builds can now strip the regex engine whenever the game
    itself does not use it.
- **Classic-call emulation reuses its `LuaState`.**
  - `EmulateClassicCall` (behind `format`, `find`, `match`, `gmatch`, and
    `gsub`) rents one per-thread `LuaState` and returns it after copying the
    results. Previously it built a new state and a 16-slot list on every call.
  - A nested call, such as a `gsub` replacement function that calls
    `string.format`, finds the slot empty and allocates.
  - A stack that grew past 64 slots is not kept.
  - Tests still construct `LuaState` directly.

## Measurements

Same machine, Release. Probes compare a `main` worktree at `8235f67f` with this
branch. Allocation figures are bytes per call over 512 calls. CPU figures are
the best of the alternating, pinned
[A/B protocol](../docs/Performance.md#cpu-ab-probes).

| Probe | `main` | This branch |
| --- | ---: | ---: |
| `string.format('%04d:%0.3f:%s', i, i / 3, 'bench')` | 5,843 B | 1,732 B |
| `string.format('%d:%s', i, 'bench')` | 3,743 B | 975 B |
| `string.format('%04d', i)` | 2,624 B | 824 B |
| `string.format('%0.3f', i / 3)` | 2,478 B | 742 B |
| `string.format('%s', 'bench')` | 2,088 B | 488 B |
| `string.format('abc')` | 744 B | 232 B |
| `StringFormat` CPU scenario | 1,360.6 | 642.9 (−52.8%) |
| Runtime DLL (`netstandard2.1`) | 888,320 B | 888,832 B |

The `StringPatternOps`, `StringConcatChains`, `EightQueens`,
`TableStringKeyLookup`, and `TableNextTraversal` scenarios stayed within the
protocol's noise of about 7%. `TableStringKeyLookup` read +7.3% in the
two-pass run and +0.5% in a three-pass rerun.

Removing the regex took the combined probe from 5,843 B to 2,244 B. Pooling
`LuaState` took it to 1,732 B. What remains is the result strings and
KopiLua's per-call `LuaLBuffer` and `StringBuilder`.

The value-adjustment and goto changes were CPU-neutral on the call and loop
scenarios.

The new `StringFormat` gate in `AllocationBaselineTUnitTests` measures 992 B/op
for `'%d:%s'` against a 1,536 B budget. Its budget and note are in
[allocation gates](../docs/quality/allocation-gates.md).

## Verification

- The value-adjustment and goto tests (`ValueAdjustmentTUnitTests`, three new
  `GotoTUnitTests`) run on every version with reference-captured
  expectations and extracted fixtures.
- `FormatScansEveryDirectivePartAndKeepsLiteralText` pins flags, widths,
  precisions, `%%`, `%c`, literal text, and a directive-free format. Its
  expected string is reference Lua 5.1–5.5 output, and every version printed
  the same line. Building the case found #383: `%#g` and `%#.0f` differ on
  `main` and on the branch alike, so that case is left out of the test.
- Full quick suite: 17,104 of 17,104 passed at the first commit, 17,095
  of 17,095 at `a926d007`, and 17,100 of 17,100 after the review fixes. The scanner commit deleted 14 tests of the removed
  helpers and added the five version cases of the new format test.
- Reference comparison of every fixture on 5.1–5.5 (the local `lua5.4` is
  5.4.4):
  - 5.1–5.3 matched.
  - The 5.4 mismatches were the known 5.4.4-versus-5.4.7 cases (#315).
  - The 5.5 ratchet changed only for the goto scope message.
- The corpus extractor's orphan report found the fixture of the renamed
  `__tostring` test; it was deleted.

## Adversarial review

A zero-knowledge verifier received a neutral handoff for `a926d007`: criteria,
revisions, oracles, and commands, with no rationale. It probed about 190 value
adjustment cases, 79 goto cases, 917,568 single-directive `string.format`
cases, and a 16-thread `LuaState` reuse stress test against reference Lua and
`main`. It returned `REQUEST_CHANGES` with three findings, all fixed:

- **A regression on 5.1–5.5:** a Lua vararg function counted one value too
  many from a list whose last call returned nothing through `pcall`,
  `xpcall`, or `coroutine.resume`. For example,
  `select('#', ...)` over `pcall(table.insert, t, 1)` gave 2; reference gives
  1. The expanded tuple ended in `Void`, which the new `ToScalar` turned into
  nil. The first fix, passing raw values to `InternalAdjustTuple`, regressed
  non-last zero-result arguments in the verifier's probes, so the final fix
  drops the trailing `Void` where `VmCallArguments` expands the tuple.
  `VarargsReceiveNoValueFromACallThatReturnedNothing` pins twelve cases.
  Rerunning every verifier probe found no regression on any version.
- The goto-scope fixture was tagged 5.3+ because `' | '` in a string read as
  bitwise OR (#223); it is now 5.2+.
- The `__tostring` fixture printed nothing, so it compared nothing. It now
  prints its result and covers 5.1 and 5.2.

The verifier also found pre-existing gaps outside this slice. One of them,
`string.format('%c', -1)` crashing past `pcall`, is filed as
[#387](https://github.com/Ambiguous-Interactive/NovaSharp/issues/387).

A separate adversarial reviewer then received the same handoff plus the
verifier's evidence for `1f591ad3`. It probed about 200 more cases: lists
ending in a call that returned nothing, code reached by a `goto` past locals,
the format scanner, `LuaState` reuse under nesting and coroutines, and CLR
interop through a C# harness. It returned `APPROVE`. Two non-blocking
findings followed:

- The host-visible change above was undocumented.
- The `and`/`or` adjustment adds one instruction; folding it into the
  short-circuit jump is
  [#388](https://github.com/Ambiguous-Interactive/NovaSharp/issues/388).

## CI

The first PR run failed one test on Windows only:
`GeneratedMethodCallsAndReadsDoNotAllocate(Lua54)` measured 1,000 B against
a `< 1,000` budget. The same one-off reproduces on `main`. Running only that
test on Linux gave these counts:

| Mode | Non-zero samples |
| --- | ---: |
| Parallel | 6 of 30, each 664 B on a random version |
| Serial (`--maximum-parallel-tests 1`) | 0 of 30 |
| Parallel, with the test marked `[NotInParallel]` | 0 of 40 |

Disabling tiered compilation or on-stack replacement did not remove the
one-off, which rules out the JIT. The cause is state shared with concurrently
running tests, not the measured path and not this branch.

The test is now `[NotInParallel]`, like `AllocationBaselineTUnitTests`, and
its assertion is unchanged.
[#386](https://github.com/Ambiguous-Interactive/NovaSharp/issues/386) tracks
two things: finding the shared state, and auditing the 13 other test files
that measure allocations while running in parallel.

## Merge

The second run, on `1f591ad3`, passed every check. A docs-only commit then
added this log's review section as `ed7f51ca`, which reran all 45 checks
(about 35 minutes). Batching it into the earlier push, as
[github-interaction](../.llm/workflows/github-interaction.md#poll-ci-once)
already asks, would have saved that cycle.

The last bot findings needed no change in the PR:

- CodeRabbit said the `5.2+` header falls back to Lua 5.1 in
  `LuaBatchRunner`. That fallback applies only without `--lua-version`, which
  the comparison scripts always pass. It also misreads all 432 range headers,
  not this one, so the runner fix is
  [#389](https://github.com/Ambiguous-Interactive/NovaSharp/issues/389).
- The OpenAI review found stale `@source` lines in two new fixtures. Stable
  lines are the documented extractor behaviour, and 1,257 of 2,396 fixtures
  have a line outside their test. #300 tracks refreshing them.

All threads were answered and resolved. CodeRabbit's two older
`CHANGES_REQUESTED` reviews still blocked the merge under the ruleset (squash
only, 0 approvals, resolved threads). They were dismissed with links to the
fixes, as GOAL.md directs, and the PR was squash-merged as `3363f86d`.
Tests, Benchmarks, CSharpier, and the pages build then passed on `main`.

Not run:

- A Unity IL2CPP player build. The devcontainer has no Unity editor.
  Instead:
  - CI's `unity-package` job built the netstandard2.1 package on `main`.
  - The adversarial reviewer checked the new APIs for Mono and IL2CPP: span
    `int.Parse`, ZString span appends, and `[ThreadStatic]` without an
    initializer.
- A local comparison against Lua 5.4.7. CI's comparison covers it.

The session ran about 4 h 05 min, against the 4-hour target given for it and
GOAL.md's under-2-hour target. Three full CI cycles took about 1 h 50 min of
that.

## Follow-ups

- #382: table constructors evaluate keyed fields before positional ones.
  Found while scalarizing constructor keys for #326.
- #383: `string.format` ignores `#` for `%g`, `%G`, `%f`, `%e`, and `%E`.
- [#385](https://github.com/Ambiguous-Interactive/NovaSharp/issues/385): the
  rest of `string.format`'s cost is KopiLua's per-directive `CharPtr` and
  `string` round trips, argument boxing, and the per-call `LuaLBuffer`
  `StringBuilder`. Profile `gsub`/`find`/`match` after it (PLAN.md A6).
- [#388](https://github.com/Ambiguous-Interactive/NovaSharp/issues/388):
  fold the `and`/`or` left-operand adjustment into the short-circuit jump.
- [#389](https://github.com/Ambiguous-Interactive/NovaSharp/issues/389):
  `LuaBatchRunner` reads range headers such as `5.2+` as Lua 5.1.
- #322 (closing to-be-closed locals on a backward `goto`) is still open. It
  now leads the parity list in PLAN.md.
