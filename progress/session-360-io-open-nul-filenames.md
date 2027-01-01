# Session 360 — truncate io file names at embedded NUL

Base revision: `53a919b8`. Closes [#457](https://github.com/Ambiguous-Interactive/NovaSharp/issues/457)
across Lua 5.1–5.5.

## Root cause

Reference Lua passes file names from `io.open`, `io.lines`, `io.input`, and
`io.output` to C `fopen` as NUL-terminated strings, so both the opened path and
open error messages stop at the first embedded NUL. NovaSharp passed the full
.NET string to `FileStream`, which rejected embedded NULs with
`Null character in path. (Parameter 'path')`, and also formatted open errors
with the untruncated name.

## Change

- Added `IoModule.TruncateFileNameAtNul` and applied it at the Lua boundary in
  `io.open`, `io.lines`, `io.input`, and `io.output`, so the truncated name is
  passed to platform accessors and used in open failure messages, matching C
  string semantics.
- Added `IoModuleTUnitTests.OpenFileNameStopsAtEmbeddedNul` and its portable
  differential fixture covering `io.open` writes/reads and missing-file errors,
  normal names, `io.lines` success and failure, and `io.input`/`io.output`
  success and failure over embedded NULs for Lua 5.1–5.5. Added
  `IoModuleTUnitTests.OpenFilePassesNulTruncatedNameToPlatformAccessor` to pin
  the truncated name at the host `IPlatformAccessor` boundary; its portable
  fixture creates and removes its own temporary path instead of writing a
  literal placeholder filename.
- Updated [`docs/LuaCompatibility.md`](../docs/LuaCompatibility.md) and removed
  the completed item from [`PLAN.md`](../PLAN.md).

## Validation

- Red observation before the change: NovaSharp CLI printed
  `open-> false Null character in path. (Parameter 'path')` for
  `io.open(base .. '\0suffix', 'w')`, and `io.lines` failed; reference Lua
  5.1–5.5 created and read the truncated `base` path.
- The extracted fixture
  `IoModuleTUnitTests/OpenFileNameStopsAtEmbeddedNul.lua` prints
  `write=true:embedded|missing=true:true|normal=normal|lines=true:line1|linesmissing=true|inputmissing=true|outputmissing=true|input=true|output=true:out`
  on reference Lua 5.1, 5.2, 5.3, 5.4, and 5.5.
- Targeted differential comparison through
  `scripts/tests/run-lua-fixtures-fast.sh` and
  `scripts/tests/compare-lua-outputs.py --enforce` matched 1/1 for each of Lua
  5.1–5.5.
- `./scripts/build/quick.sh` — passed, 0 warnings, 0 errors.
- `./scripts/build/quick.sh --all` — passed, 0 warnings, 0 errors.
- Focused TUnit tests `OpenFileNameStopsAtEmbeddedNul` (re-run after the final
  fixture assertions) and `OpenFilePassesNulTruncatedNameToPlatformAccessor` —
  5/5 and 5/5 passed.
- `./scripts/test/quick.sh --full` — 16,760 passed, 0 failed, 0 skipped. The
  later fixture assertion strengthening changed only test code, not runtime
  code; PR CI runs the full suite on the final head.
- Full local Lua comparison (`run-lua-fixtures-fast.sh` plus
  `compare-lua-outputs.py --enforce`) matched for Lua 5.1, 5.2, 5.3, and 5.5
  (0 unexpected mismatches, 0 new/changed both-error ratchet entries). Lua 5.4
  reproduced only the two known local 5.4.4 devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength` and
  `GenericForClosingValueFollowsLexicalExitOrder`), which are unrelated to this
  change and pass against CI's 5.4.7 reference.
- `python3 tools/test_lua_fixture_metadata.py` — 3 tests passed, covering
  manifest/header/source consistency after corpus regeneration.
- `bash ./scripts/dev/pre-commit.sh` — passed, including CSharpier, Markdown,
  PLAN hygiene, naming/documentation/spelling audits, and fixture catalog.
- Local reference executables: `lua5.1` 5.1.5, `lua5.2` 5.2.4, `lua5.3` 5.3.6,
  `lua5.4` 5.4.4, `lua5.5` 5.5.0 on Linux. Windows/macOS reference comparison
  and full suite remain covered by PR CI.

## Residual risk

- A leading NUL truncates to an empty file name whose failure wording and
  missing errno remain the pre-existing empty-path divergence tracked by
  [#365](https://github.com/Ambiguous-Interactive/NovaSharp/issues/365); the
  docs and tests scope this change to names with a non-empty prefix.
