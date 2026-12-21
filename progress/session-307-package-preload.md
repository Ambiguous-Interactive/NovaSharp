# Session 307 — package.preload initialization and require searcher parity

Closes [#461](https://github.com/Ambiguous-Interactive/NovaSharp/issues/461). No
public facade API, bytecode format, or Unity payload dependency changed.

## Backlog and CI review

- Open issues: 124 across three cursor pages (50 + 50 + 24; final cursor page
  reported `hasNextPage: false`). No open or draft pull requests.
- `main` at `70c6f7aa` had green Tests, Benchmarks, CSharpier, and scheduled
  Instruction Count runs.
- Selected #461 as the highest-impact unblocked gameplay parity gap: pure-Lua
  modules registered in `package.preload` could not be resolved by `require`.

## Change

- `LoadModule.NovaSharpInit` now initializes `package.preload` as a table for
  Lua 5.1–5.5, exposes it as registry `_PRELOAD` from Lua 5.2 onward (matching
  reference Lua; Lua 5.1 keeps only `package.preload`), and preserves the
  existing registry-backed table when load methods are registered again.
- `require` checks the preload searcher before file resolution while preserving
  sandbox module-access checks, existing `IScriptLoader` behavior, cached
  `package.loaded` lookup, Lua 5.1 sentinel loop/error behavior, and Lua 5.4+
  loader-data returns. Custom environments that register load methods while the
  primary globals omitted them fall back to their own package/preload tables.
- Loader arguments match reference Lua: one module-name argument in 5.1; module
  name plus `nil` in 5.2/5.3; module name plus `":preload:"` in 5.4/5.5. Lua
  5.4/5.5 `require` also returns `":preload:"` as loader data.
- Invalid Lua 5.1 non-table `package.preload` raises
  `'package.preload' must be a table`; non-function preload entries fall through
  to file loaders and contribute the version-appropriate searcher error text
  (including omitted preload lines for table/boolean entries).
- Each registered `require` callback is bound to the package state captured at
  its registration, so saved Lua 5.1 callbacks keep the original package table,
  custom environments use their own package/preload state, and callers cannot
  substitute another environment's preload table.
- Added twelve new all-version test methods plus two Lua 5.1-only tests across
  the load-module and sandbox suites covering preload initialization and
  registry identity, loader precedence, versioned loader arguments and return
  data, cached results and nil-result substitution, nested preload chains,
  registry and package/global replacement, re-registration preservation,
  per-require package binding, custom-environment preload isolation and
  environments with or without primary load methods, sandbox module
  restrictions, and table/boolean/number/empty-string invalid preload entries.
- Added nine Lua fixtures in `LuaFixtures/LoadModuleTUnitTests/` and
  `LuaFixtures/SandboxAccessRestrictionTUnitTests/` (one NovaSharp-only sandbox
  fixture), updated the both-error ratchet baseline for the two reference error
  fixtures, and regenerated the corpus manifest (2,074 snippets; metadata tests
  passed).

## Validation

- `./scripts/test/quick.sh --full` — 16,204 passed, 0 failed, 0 skipped.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- Lua fixture comparison (`run-lua-fixtures-fast.sh` + `compare-lua-outputs.py`)
  against reference Lua:
  - Lua 5.1 — 1,134 match / 0 mismatch / 170 both-error, enforce passed.
  - Lua 5.2 — 933 match / 0 mismatch / 131 both-error, enforce passed.
  - Lua 5.3 — 1,124 match / 0 mismatch / 245 both-error, enforce passed.
  - Lua 5.4 — 1,253 match / 255 both-error, reproducing only the two known
    devcontainer reference artifacts (local Lua 5.4.4 vs CI 5.4.7):
    `TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`.
  - Lua 5.5 — 1,306 match / 0 mismatch / 267 both-error, enforce passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074 snippets;
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  passed after adding the six new both-error entries.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test` — passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  4-DLL runtime payload dependency set.

## Residual

- None for this slice; `PLAN.md` remains current because #461 was not queued
  there and no other plan item was completed or invalidated.
