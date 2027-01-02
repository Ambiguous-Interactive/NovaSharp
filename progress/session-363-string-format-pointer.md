# Session 363 — Lua 5.4 `%p` conversion in `string.format`

Issue: [#391](https://github.com/Ambiguous-Interactive/NovaSharp/issues/391)
Pull request: [#540](https://github.com/Ambiguous-Interactive/NovaSharp/pull/540)

Base revision: `2a18a6d2` on `github/main` (main CI green).

## Root cause

`LuaStringFormat.AppendNonStringConversion` only recognized the conversions
implemented by Lua 5.1–5.3, so Lua 5.4/5.5 `%p` fell into the `default` arm and
raised `invalid conversion '%p' to 'format'`. Reference Lua 5.4 `str_format`
calls `lua_topointer` for any argument type, substitutes `(null)` when the
pointer is null, and validates the directive with `checkformat(L, form,
L_FMTFLAGSC, 0)` (the `-` flag and width only).

## Change

- Added the Lua 5.4+ `p` conversion to `LuaStringFormat`:
  - Lua 5.1–5.3 keep their existing `invalid option '%p' to 'format'` error.
  - Lua 5.4+ validate only the `-` flag and a width (no precision, no zero
    padding, no `+`/space/`#`), matching `checkformat`.
  - Nil, booleans, numbers, and internal non-collectable values format as
    `(null)`; tables, Lua/CLR functions, userdata, and threads use their
    `RefIdObject.ReferenceId`, the same identity printed by `tostring` after
    `<type>: `.
  - Strings mirror Lua's short-string interning: strings up to 40 UTF-8 bytes
    encode injectively as lowercase hex after `0x0` (the leading zero keeps the
    identity disjoint from `RefIdObject` ids and makes empty distinct from
    non-empty content), so equal short strings always match, distinct short
    strings cannot collide, and no string is retained. Longer strings get a
    unique per-object identity from a `ConditionalWeakTable` backed by
    `RefIdObject` identities.
  - String-library operations that create a new Lua string value now keep
    long-string identities distinct: `StringRange.ApplyToString` creates a new
    long string for a whole-string slice, `string.lower`/`string.upper` create a
    new long string even for no-op case conversion, `CharPtr.ToString(int)`
    creates a fresh long capture string for whole-subject matches, and
    `string.gsub` returns the original subject when no replacement changed it,
    matching reference Lua's original-string return without a change.
  - Output is written directly into the pooled builder with a stack buffer as
    `0x` plus lowercase hex digits, then padded with `AppendField` for width and
    left alignment; no `__tostring` metamethod is invoked.
- Added `StringFormatConversionTUnitTests.FormatPointerConversionMatchesLua54`
  (Lua 5.4+) and `FormatPointerConversionStaysInvalidBeforeLua54` (Lua 5.1–5.3)
  plus two extracted fixtures in
  `LuaFixtures/StringFormatConversionTUnitTests/`.
  - The modern test pins `(null)` for non-pointer values, `(null)` padding,
    stable and distinct identities, equal short-string identity, equal
    long-string distinction, multibyte 40/42-byte boundary interning, non-null
    empty-string identity, identity retention after collecting equal observed
    and unobserved instances, whole-slice `string.sub`, no-op
    `string.lower`/`string.upper`, changed/unchanged/function/table
    `string.gsub` identity, whole-subject `string.match` captures for short and
    long strings, `tostring` suffix agreement for table/function/thread,
    ignored `__tostring`, width overflow and tight width, invalid modern specs,
    and the raw `0x` lowercase hex prefix.
  - The legacy test pins the version-specific invalid option messages.
- Updated `docs/LuaCompatibility.md` and advanced `PLAN.md`.

## Validation

- Reference probes against `lua5.1`–`lua5.5` confirmed the expected modern and
  legacy outputs before implementation.
- `./scripts/test/quick.sh --full -c StringFormatConversionTUnitTests` — 44
  passed, 0 failed.
- Targeted fixture comparison for both new fixtures against `lua5.1`–`lua5.5`:
  1 match per applicable version (5.1–5.3 legacy fixture; 5.4–5.5 modern
  fixture), 0 mismatches.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — regenerated
  manifest with 2114 snippets (1672 comparable).
- `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/lint/test_plan_hygiene.py`,
  `python3 scripts/lint/check-plan-hygiene.py`, and
  `python3 scripts/ci/check_markdown_links.py --files PLAN.md docs/LuaCompatibility.md`
  — passed.
- Full local Lua fixture comparison (`run-lua-fixtures-fast.sh` +
  `compare-lua-outputs.py --enforce`) over 2692 files:
  - Lua 5.1: 1205 match, 0 mismatch, 171 both-error ratcheted.
  - Lua 5.2: 1005 match, 0 mismatch, 132 both-error ratcheted.
  - Lua 5.3: 1197 match, 0 mismatch, 246 both-error ratcheted.
  - Lua 5.4: 1328 match; only the two documented local 5.4.4 devcontainer
    reference artifacts (`OperationsUseVersionedIndexingAndLength` and
    `GenericForClosingValueFollowsLexicalExitOrder`) mismatched.
  - Lua 5.5: 1382 match, 0 mismatch, 268 both-error ratcheted.
- `./scripts/test/quick.sh --full` — 16,793 passed, 0 failed, 0 skipped.
- `./scripts/build/quick.sh --all` — build succeeded, 0 warnings, 0 errors.
- `bash ./scripts/dev/pre-commit.sh` — passed, including CSharpier, Markdown,
  document/naming/spelling audits, PLAN hygiene, fixture catalog, allocation
  and suppression checks, and skill validation.
- Independent adversarial review of the final diff approved with zero
  actionable findings after correcting string-identity parity for short/long
  strings and string-library operations.
