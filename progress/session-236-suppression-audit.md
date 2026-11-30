# Session 236 — Suppression justification audit

## Objective

Complete [#247](https://github.com/Ambiguous-Interactive/NovaSharp/issues/247):
give the analyzer policy an enforced suppression audit with positive controls,
and finish the analyzer foundation's remaining policy gap.

## Carry-forward audit

- Local `main` matched `github/main` at `b01b190b`.
- `main` CI was green at `b01b190b` (Tests, Benchmarks, CSharpier, and pages
  builds completed successfully).
- No open pull requests were present.
- The open-issue inventory returned 70 entries on the first API page and 0 on
  the second page, so pagination was exhausted and all open issues were read.
  The gameplay-facing parity backlog remains #124, #125, #138, #169, #175,
  #176, #192, #199, #201, #207, #208, #212, #217, and #229. `PLAN.md` keeps the
  quality-platform Wave 1 as the current priority, so this session closed the
  analyzer-policy gap in #247.

## Changes

- Added `scripts/lint/check-suppressions.py`, which scans every checked-in C#
  file under `src/` and fails when:
  - a `#pragma warning disable` names no rule ID;
  - a pragma lacks a same-line `//` or `/* */` justification of at least 12
    characters;
  - a `[SuppressMessage]` lacks a rule ID in `CheckId`; or
  - a suppression attribute lacks a literal `Justification` of at least 12
    characters.
- The scanner masks comments, regular strings, verbatim strings, character
  literals, and raw strings before looking for suppressions, so documentation
  and test data cannot create false positives. It understands qualified
  attribute names (`System.Diagnostics.CodeAnalysis.SuppressMessage`,
  `global::...`), target-prefixed attributes (`assembly:`, `return:`), and
  comma-combined attribute lists. It reports suppression counts per analyzer
  rule, supports `--json`, emits GitHub annotations, and fails closed when the
  source directory is missing or a file cannot be read.
- Added `scripts/lint/test_check_suppressions.py` with 72 controls: justified and
  unjustified pragmas and attributes, missing, null, empty, constant, and
  resolved constant rule ID expressions, short and non-literal justifications,
  block-comment justifications with URLs, concatenated, verbatim, raw, and
  multiline raw string justifications, decoded escape and raw indentation
  lengths, combined, multiline, aliased, local/global aliased, escaped,
  Unicode-escaped, escaped alias targets, namespace-alias-chained, colon-form,
  lambda, and generic type-parameter attribute lists, parameter attributes,
  comment/string/raw-string/interpolation decoys, suppressions inside
  interpolation holes with `global::` and named-argument colons, interpolation
  format text, inactive `#if false`/`#elif false`/`#if true` and unknown
  branches plus region text, collection expressions, UTF-16, CR-only, and
  invalid source encodings, `bin/` and `obj/` skipping (including a checkout
  below a directory named `obj`), project-scoped global aliases, index-snapshot
  `--staged` mode (including unchanged committed files), unreadable files and
  directories, CLI exit codes and JSON, and a repository-wide positive control.
  Interpolation holes are scanned structurally, including raw-string holes, so
  nested strings, comments, characters, braces, and delimiter-like text cannot
  truncate the literal or hide a later suppression, while suppressions on hole
  expressions remain visible.
- Fixed the 11 un-justified pragmas the audit found by adding precise same-line
  justifications: the `IsExternalInit` namespace polyfill, the two LuaPort
  `CS1591` files (also switched from numeric `1591` to `CS1591`), the enum-name
  fallback in `EnumStringCache`, the three rectangular-array interop fixtures,
  the two console capture scopes, and the two intentional null comparisons in
  `CharPtrTUnitTests`.
- Wired the audit into the lint job (`tests.yml`), the pre-commit hook (when C#
  source is staged), and the script documentation. Because the existing interop
  analyzer tests already cover every `NS0001`-`NS0007` rule, #247 has no
  remaining acceptance gap; future custom-analyzer controls belong to #246.
- Removed #247 from the quality-platform Wave 1 list in `PLAN.md`.

## CI RCA

The first pushed head failed the lint job in
`test_json_report_lists_rule_counts_and_violations`. Root cause: when
`GITHUB_ACTIONS=true`, `--json` printed JSON and then `emit_error` sent
`::error` workflow-command lines to stdout, so the document had trailing data.
The audit now writes human diagnostics for `--json` runs to stderr only, and the
JSON control runs the subprocess with `GITHUB_ACTIONS=true` and asserts stdout
parses cleanly and contains no `::error` lines. The same head also gained
structural interpolation-hole scanning so a nested string, character, comment,
or brace inside `$"..."`/`$@"..."` cannot truncate the literal and hide a later
suppression.

## Review hardening

CodeRabbit and the OpenAI review flagged gaps that are now covered by tests:

- a UTF-8 BOM before a first-line pragma;
- aliased suppression attributes (`using SM = ...SuppressMessageAttribute`),
  including `global using` aliases declared in another file;
- colon-form constructor arguments (`checkId: "CA1024"`);
- escape-decoded justification length (`"\u0061\u0062"` is two characters);
- lambda attribute lists after `=`, `=>`, and `return`, and generic
  type-parameter attribute lists after `<`;
- `bin`/`obj` exclusions applied only below `src/`, so a checkout beneath a
  directory named `obj` still scans source;
- nested raw/normal strings, comments, and delimiter-like text inside
  interpolation holes, including `$"""` raw-string holes, while suppressions on
  hole expressions stay visible;
- escaped attribute identifiers (`[@SuppressMessage]`) and inline `using`
  aliases inside namespaces;
- namespace-alias chains (`using SM = CA.SuppressMessageAttribute`) and
  collection expressions that only contain a method named `SuppressMessage`;
- inactive literal `#if false`/`#elif false` branches and inactive `#else`
  branches of `#if true`, so unmatched quotes or comment openers in disabled
  code cannot hide a later pragma; unknown conditions scan every branch
  conservatively;
- preprocessor directive text such as `#region Don't remove this` is not parsed
  as a character literal;
- constant `CheckId` expressions are accepted as named rules and reported as
  `<constant>`; same-file string constants are resolved, while `null`,
  `default`, empty literals, `string.Empty`, and empty constant values are
  rejected;
- Unicode-escaped attribute identifiers, aliases, and alias targets are decoded
  before matching;
- block comments in unknown conditional branches cannot cross `#elif`/`#else`/
  `#endif` boundaries;
- CR-only source newlines are normalized while preserving line numbers;
- pre-commit triggers include renamed C# files;
- interpolation format text (`$"{42:/*}"`) is literal, while `global::` alias
  qualifiers and named-argument colons are not format separators;
- UTF-16 source encodings and undecodable files fail or decode explicitly;
- unreadable source directories are reported instead of silently skipped;
- `--staged` audits only staged paths from the index snapshot and uses NUL-safe
  Git output;
- global aliases scoped to their owning project rather than all of `src/`;
- pre-commit audits a materialized Git index snapshot, so unrelated unstaged
  files and working-tree edits cannot mask staged content;
- in-position named constructor arguments advance the positional argument index;
- nested interpolation-hole masking no longer runs a second recursive pass;
- multiline raw-string indentation removed before measuring the justification;
- CI annotations leaking into `--json` stdout (the observed lint failure).

The pre-commit staged-content finding does not apply because
`format_all_csharp_files` restages every staged C# file from the working tree
before `check_suppressions` runs; the hook now documents that invariant.

## CI RCA — Windows Lua 5.4 batch timeout

The `72666161` `lua-comparison (windows-latest, 5.4)` job failed with one
unexpected mismatch. The uploaded artifact showed
`AllocationBaselineTUnitTests/CallFrameScopeReuse.lua` printing `PASS` and
producing Lua rc 0, but Nova rc 4 with
`Script execution timed out after 5 seconds`. The fixture is the first file
alphabetically, and the batch runner started the per-fixture wall clock before
`Script` construction, so cold assembly load and JIT work were charged to the
first fixture. The stopwatch now starts immediately before `script.DoFile`, so
the wall-clock limit measures execution (including parsing) rather than
interpreter construction. A one-time interpreter warmup also pays assembly
loading and first-use JIT before any fixture clock starts. The sandbox
instruction callback and `os.execute` limits still start with execution. A
focused local batch run of the fixture reports `PASS` with rc 0.

## Verification

- `python3 scripts/lint/check-suppressions.py`: 839 files scanned, 268
  suppressions, 0 violations. Rule counts are reported per analyzer ID.
- `python3 scripts/lint/test_check_suppressions.py`: 72 passed.
- End-to-end positive control: a scratch file with an unjustified
  `#pragma warning disable RS0030` exited 1 with an actionable file/line
  message; adding the justification made the same tree exit 0.
- `./scripts/build/quick.sh --all`: succeeded with 0 warnings and 0 errors.
- `dotnet src/tooling/.../LuaBatchRunner.dll ... CallFrameScopeReuse.lua --lua-version 5.4`:
  `PASS`, rc 0 after the wall-clock boundary fix.
- `./scripts/test/quick.sh`: 16,364 passed, 0 failed.
- `bash ./scripts/dev/pre-commit.sh`: result recorded in the pull request.
- No Lua runtime or interop behavior changed (comments and pragmas only), so
  reference-Lua fixture comparison and corpus regeneration are N/A for this
  slice.
