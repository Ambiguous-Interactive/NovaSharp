# Session 239 — source-lint edge cases, `__tostring` parity, and CSharpier 1.4.2

## Scope

- Carry the only open dependency update (CSharpier 1.4.1 → 1.4.2) into the
  session branch and make it green.
- Close the source-lint follow-up in
  [#273](https://github.com/Ambiguous-Interactive/NovaSharp/issues/273).
- Close the gameplay-visible Lua parity bug in
  [#235](https://github.com/Ambiguous-Interactive/NovaSharp/issues/235):
  `string.format('%s', ...)` and `print` error text/coercion when
  `__tostring` returns a non-string value.

## Issue inventory

`gh api --paginate "repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100"`
returned 71 entries (70 open issues plus PR #270). Page 2 returned length 0, so
pagination is exhausted. No draft PRs existed; PR #270 was the only open
dependency PR.

Gameplay-impact ranking used for this session: Lua-visible semantic and error
parity first (#235, #217, #169, #212), then corpus/tooling defects (#266, #223),
then quality-platform work that prevents regressions (#271, #273, #259, #261).
#235 and #273 fit the session; #271 remains the next quality-platform slice.

## Main CI baseline

`gh run list --branch main` showed the latest `main` commit `0ccf2fdf` green for
CSharpier, Tests, Benchmarks, Pages, and NuGet audit. No main-branch RCA was
needed.

## Dependency: CSharpier 1.4.2

PR #270 failed `format-check` and `lint` because 1.4.2 indents a comment in a
fluent chain differently. The session branch now carries the tool bump and the
reformatted `FunctionDefinitionExpression.cs`; `dotnet tool run csharpier check .`
passes with 1.4.2. The dependabot PR is superseded by this branch.

## #273 source-lint inactive-branch edge cases

`scripts/lint/check-vm-hotpath-allocations.py` now tracks multi-line collection
expressions instead of matching only the opening line:

- split empty `LuaValue[] values = [` … `];` is no longer reported;
- non-empty split and multi-line collection expressions are reported from a
  declaration, `return [...]`, or expression-bodied `=> [...]`;
- the return/arrow forms require a `LuaValue[]` return type so `return [0]` in
  an `int[]` method stays clean;
- comments inside a multi-line expression are ignored by the existing string
  and comment stripper.

Self-tests cover empty split declarations, split `return`/arrow expressions,
multi-line variables, the assignment continuation form, and comment-only
content. The policy note in `docs/quality/analyzer-policy.md` now records the
textual limit for inferred lambda return types and aliases.

## #235 `__tostring` result parity

Reference behavior measured with `lua5.1`–`lua5.5`:

| Version | `string.format('%s', v)` with `__tostring` returning `{}` | `print(v)` | `tostring(v)` returning `42` |
| ------- | -------------------------------------------------------- | ---------- | ---------------------------- |
| 5.1     | `bad argument #2 to 'format' (string expected, got table)` | `'tostring' must return a string to 'print'` | number `42` |
| 5.2     | `(null)` | `'tostring' must return a string to 'print'` | string `"42"` |
| 5.3–5.5 | `'__tostring' must return a string` | `'__tostring' must return a string` | string `"42"` |

Implementation changes:

- `CallbackArguments.AsStringUsingMetaCore` now returns `(null)` for Lua 5.2
  non-string/non-number metamethod results and raises the PUC 5.3+ text
  `'__tostring' must return a string` for later profiles. The 5.2 null
  conversion is surfaced to `string.format`, which applies the reference
  precision rule: precision below `"(null)".Length` produces an empty string.
- `BasicModule.ToStringContinuation` converts numeric results for Lua 5.2+ and
  keeps the existing pass-through for Lua 5.1.
- `BasicModule.CallGlobalTostring` completes the `TailCallRequest` from the
  built-in `tostring` (including the continuation that validates the
  metamethod result) before validating it. This also fixes the pre-existing
  Lua 5.1–5.3 `print` failure for a valid `__tostring` metamethod.
- `BasicModule.CallGlobalTostring` accepts numeric `tostring` results (matching
  `lua_tolstring`) and raises the version-appropriate error text.

The old `ToStringMetamethodRejectsNumberReturnInLua53Plus` expectation was
wrong against the oracle; it is now
`ToStringMetamethodConvertsNumberReturnInLua53Plus`, and the 5.1/5.2 test now
distinguishes pass-through from numeric coercion.

## Review follow-ups applied

- CodeRabbit found that `print` in Lua 5.1–5.3 rejected a valid `__tostring`
  result because `CallGlobalTostring` never completed the built-in `tostring`
  tail call. `CompleteTostringTailCall` now runs the metamethod and its
  continuation, with coverage for the side effect and printed output.
- The source lint scans every collection expression on a line, restricts split `return` markers to `LuaValue[]` members, tracks local-function return types and lambda body ranges so nested `int[]` returns do not inherit the member type while outer `LuaValue[]` returns are still reported, recognizes expression-bodied properties, keeps a
  `return`/`=>` marker across line breaks (including a member arrow on the line
  after its signature), ignores collection expressions in nested lambdas, and
  stops content checks at the bracket that closes the tracked expression so
  `return []; }` is not a false positive. Deferring a split collection
  expression removes only that match, so an earlier `new LuaValue[1]` on the
  same line still fails the lint.
- Protected `tostring` overrides (for example `tostring = pcall`) now flow
  through the captured tail error handler instead of raising an internal
  replacement-function error. Overrides returning multiple values use the
  first result, matching Lua's single-result print contract. Nested tail-call
  requests are completed iteratively before a continuation runs, with nested
  failures caught by the nearest enclosing protected frame (including failures
  raised by inner error handlers, with the final handler exception surfaced)
  and long chains bounded by heap state rather than CLR recursion. Frames are
  retained only when they carry a continuation or error handler, and the frame
  buffer is rented from `ArrayPool` rather than allocated per call. `print` captures global
  `tostring` once before its argument loop, matching reference Lua when a
  `__tostring` metamethod replaces the global mid-call.
- The Lua 5.2 `(null)` conversion now preserves precision behavior:
  `string.format('%.2s', value)` is empty and `%.10s`/`%s` are `(null)`.
  That precision result is libc-dependent in reference Lua 5.2, so the fixture
  is marked NovaSharp-only and follows glibc/Linux behavior deterministically.
- The overridden-global `tostring` path is covered without a corpus fixture via
  `LoadString`/`Call` so the reference comparison stays meaningful.

## Verification

- `./scripts/build/quick.sh --all` — clean build, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,450 passed, 0 failed.
- Focused runs: `ToStringMetamethod` 34/34, `FormatPercentS` 24/24,
  `PrintUsesTostringErrorText` 3/3, `PrintKeepsTostringErrorMessage` 5/5,
  `PrintCompletesTostringMetamethod` 5/5, `PrintRejectsProtectedTostring` 3/3, `PrintUsesFirstOverrideTostring` 3/3, `PrintCompletesNestedTostringTailCall` 5/5, `PrintCompletesLongTostringTailChain` 5/5, `PrintKeepsNestedTailFailure` 3/3, `PrintReadsGlobalTostringOnce` 5/5, `PrintUnwindsFailingTailHandler` 5/5, `PrintReportsFinalTailHandler` 5/5, `PrintExpandsTupleTailResult` 5/5.
- New fixtures compared against reference Lua 5.1–5.5 with
  `run-lua-fixtures-fast.sh` and `compare-lua-outputs.py`: 100% match on every
  version (3/3, 5/5, 4/4, 4/4, 4/4).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` regenerated the
  corpus and manifest.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean, self-tests
  included.
- `python3 scripts/lint/test_check_suppressions.py` — 72/72 passed.

## Follow-ups

- [#271](https://github.com/Ambiguous-Interactive/NovaSharp/issues/271) still
  tracks NS1002, NS1003, and NS1004; NS1003 can now reference the tightened
  `tostring` error/coercion paths when it lands.
- [#259](https://github.com/Ambiguous-Interactive/NovaSharp/issues/259) and
  [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261) remain
  the other Wave 1 quality follow-ups.
- [#124](https://github.com/Ambiguous-Interactive/NovaSharp/issues/124) still
  covers the residual Lua 5.1 `'?'` versus `'format'` callback-name text seen
  while measuring the oracle.
- [#274](https://github.com/Ambiguous-Interactive/NovaSharp/issues/274) records
  the pre-existing `pcall` error-boundary gap found while testing an overridden
  global `tostring`: the callback correctly raises print's historical message,
  but the exception escapes `DoString` instead of being caught by `pcall`.
