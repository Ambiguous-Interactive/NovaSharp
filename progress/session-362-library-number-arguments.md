# Session 362 — Library number arguments use Lua's numeral grammar

Issue: [#395](https://github.com/Ambiguous-Interactive/NovaSharp/issues/395)
Pull request: [#539](https://github.com/Ambiguous-Interactive/NovaSharp/pull/539)

Base revision: `45d44ac5` on `github/main` (CSharpier, Benchmarks, Tests, and
Pages green).

## Root cause

`CallbackArguments`/`CallbackArgumentsView.AsType(..., DataType.Number)` and
`LuaValue.CheckType` coerced string arguments through
`LuaValue.CastToNumber`, which called `double.TryParse`. That rejected Lua
numeral forms such as hex integers and hex floats, lost exact integer subtypes
above 2^53 from Lua 5.3, and accepted .NET spellings such as Unicode whitespace.
The direct CoreLib callers that bypassed `AsType` (`string.char`, `os.time` table
fields, `math.tointeger`, `debug.traceback`, and string arithmetic helpers) had
the same gap.

## Change

- `CallbackArguments` and `CallbackArgumentsView` carry the resolved numeral
  grammar version from the invoking `CallbackFunction`, preserving it through
  fixed-argument fast paths, `SkipMethodCall`, and legacy wrapping.
- `LuaValue.CheckType` now accepts the grammar version and converts strings with
  `CastToLuaNumber(version)`, preserving Lua 5.3+ integer subtypes while keeping
  the already-number fast path and the `number expected, got string` error.
- `LuaNumber.TryParse` now restricts whitespace and digits to ASCII as Lua's
  C-locale scanner does; `tonumber`'s explicit-base parser uses the same trim.
- Direct CoreLib paths now follow reference semantics:
  - `string.char` uses shared argument conversion;
  - `string.rep` validates exact long counts and rejects overflowing output with
    `resulting string too large` on Lua 5.3+;
  - `math.abs`, `math.ceil`, `math.floor`, and `math.modf` preserve the
    reference `lua_isinteger` distinction between actual integers and numeric
    strings;
  - `math.tointeger` parses numerals with the script's version;
  - `os.time` table fields parse numeric strings by version, reject
    out-of-bound integers before narrowing to `int` on Lua 5.3+, and
    `os.difftime` returns a float on Lua 5.3+ with the legacy time_t truncation
    on 5.1/5.2;
  - `select` handles full-width integer indices and narrows the index to
    32-bit `int` on Lua 5.1/5.2 like `luaL_checkint`, and string arithmetic
    metamethods use the version-aware parser;
  - `debug.traceback` validates its numeric level as a number and, from Lua 5.3,
    requires an integer representation while preserving the Lua 5.1 fallback;
  - `os.time` accepts negative-zero date fields and `TableModule` uses the shared
    ASCII-only numeral parser directly.
- Added `LibraryNumberArgumentTUnitTests` and six extracted fixtures covering
  `string.format`, `math.floor`, and `string.rep` with hex, hex-float, exponent,
  long-integer, whitespace, non-numeral, and NaN strings, plus representative
  shared-coercion callers, negative-zero `os.time` fields, and `debug.traceback`
  level validation.

## Validation

- New TUnit class `LibraryNumberArgumentTUnitTests`: 28 passed, 0 failed across
  Lua 5.1–5.5 (including the direct argument-container version test).
- Differential probes against `lua5.1`–`lua5.5`: 86 numeral strings matched
  reference exactly for `tonumber` and `math.floor` after the change; the issue
  table and targeted `string.format`/`math.floor`/`string.rep`/`math.abs`/
  `math.tointeger`/`os.time` probes matched reference on all five versions.
- Fixture extraction: `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py`
  added the six fixtures and manifest entries.
- Targeted fixture comparison (`run-lua-fixtures-fast.sh` plus
  `compare-lua-outputs.py --enforce --skip-error-ratchet` over the six new
  fixtures): 5.1 4/4, 5.2 5/5, 5.3 6/6, 5.4 6/6, 5.5 6/6 matched.
- Full fixture comparison (`compare-lua-outputs.py --enforce`):
  - Lua 5.1: 1204 match, 0 mismatch, 0 new/changed ratchet entries.
  - Lua 5.2: 1004 match, 0 mismatch, 0 new/changed ratchet entries.
  - Lua 5.3: 1196 match, 0 mismatch, 0 new/changed ratchet entries.
  - Lua 5.4: 1327 match; only the two documented local 5.4.4 devcontainer
    reference artifacts (`OperationsUseVersionedIndexingAndLength` and
    `GenericForClosingValueFollowsLexicalExitOrder`) mismatched.
  - Lua 5.5: 1381 match, 0 mismatch, 0 new/changed ratchet entries.
- `python3 tools/test_lua_fixture_metadata.py` — 3 tests passed.
- `./scripts/build/quick.sh --all` — passed, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,788 passed, 0 failed, 0 skipped
  (9m 50s). A prior concurrent run hit a 30s `CallbackReentry` thread timeout
  while a stray reviewer `grep` process was scanning the repo's artifacts at
  full I/O; the focused `CallbackReentryTUnitTests` class passed 48/48 and the
  clean full run above passed.
- `bash ./scripts/dev/pre-commit.sh` — passed, including CSharpier, Markdown
  formatting/links, documentation/naming/spelling audits, PLAN hygiene, VM
  hot-path allocations, suppressions, lint checks, and skill validation.
- PR CI on `d85d9c73`: CSharpier, Benchmarks, analyzer-report, lint, unity
  package, and Lua comparison on Linux/Windows passed. macOS Lua 5.2 exposed a
  platform-dependent 5.2 `%d` out-of-range cast in the new format fixture; the
  fixture now normalizes that pre-5.3 CPU-defined case while the C# assertion
  and 5.3+ exact cases remain intact. The fix was revalidated by the targeted
  TUnit class (28/28) and targeted Lua fixture comparison (4/4, 5/5, 6/6, 6/6,
  6/6) before pushing the follow-up.
- Review feedback: `os.time` now rejects out-of-bound date fields before the
  `int` narrowing (reference `field '<key>' is out-of-bound`), and regression
  coverage was added to `SharedNumberCoercionReachesOtherLibraryFunctions`.
  The `string.rep` empty-input guard already returns before computing
  `maxCount`, so `string.rep('', 1)` does not divide by zero. Lua 5.1/5.2
  `string.rep` counts now narrow through the 64-bit integer then `int` as
  reference does (for example `4294967297` becomes `1`). The new test class and
  `StringModuleTUnitTests` (1059) were re-run after the fixes.
- Final review feedback: Lua 5.1/5.2 `select` now narrows its index through the
  64-bit conversion to 32-bit `int` before range handling, matching reference
  `luaL_checkint` (for example `select('4294967297', 'a', 'b')` returns both
  values and `select('4294967296', 'a', 'b')` reports out of range). Regression
  coverage was added to `SharedNumberCoercionReachesOtherLibraryFunctions`;
  `LibraryNumberArgumentTUnitTests` (28/28), `BasicModuleTUnitTests` (298/298),
  and targeted Lua fixture comparison (5.1 4/4, 5.2 5/5, 5.3 6/6, 5.4 6/6,
  5.5 6/6) pass.
