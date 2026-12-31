# Session 359 — weak-table collection semantics

Base revision: `7c3397d2`. Implemented [#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)
across Lua 5.1–5.5.

## Change

- Added `WeakTableStorage` with weak-reference keys and values so collectible
  tables, Lua closures, userdata, and threads no longer stay alive solely
  through a weak table. Strings, numbers, booleans, and CLR callbacks remain
  non-weak like reference Lua.
- Weak-key tables use `ConditionalWeakTable` ephemeron retention from Lua 5.2+
  while Lua 5.1 keeps strong values, preserving the reference interpreter's
  version-specific cycle behavior.
- Added per-script `WeakTableRegistry`: `collectgarbage` refreshes `__mode`
  before the host collection (including mode additions/removals after table
  creation) and sweeps collected entries afterward. Reads, iteration, and
  `Table.Count` also lazily drop dead entries.
- Added `TableStorage` weak-mode migration when `__mode` changes, length-cache
  invalidation for weak tables, and weak-aware `TableStorage` dispatch. The
  compact 64-byte table header size is preserved by storing the weak backing
  store in the existing array reference slot with a mode flag, so the accepted
  allocation baselines remain unchanged.
- Added `WeakTableTUnitTests` C# coverage (including a host `WeakReference`
  collection test) and Lua differential fixtures under
  `LuaFixtures/WeakTableTUnitTests/`; updated
  [LuaCompatibility](../docs/LuaCompatibility.md#metatables-gc-and-weak-tables),
  the runtime research gate, and `PLAN.md`.

## Validation

- Reproduction from #415 prints `COLLECTED` for `__mode = 'v'` after two
  `collectgarbage('collect')` calls (Lua 5.4 CLI), and weak-key/block-local
  probes collect as expected.
- Differential check of all four new fixtures against `lua5.1`–`lua5.5`
  matched byte-for-byte on every version; the ephemeron cycle fixture prints
  `1` on Lua 5.1 and `0` on Lua 5.2–5.5 in both drivers.
- `./scripts/build/quick.sh` — passed with 0 warnings and 0 errors.
- Focused `WeakTable` TUnit tests — 25 passed, 0 failed.
- `./scripts/test/quick.sh --full` — 16,594 passed, 0 failed, 0 skipped.
- Local `check-allocation-budget.py` against the accepted performance budget:
  all scenarios at or below budget after keeping the 64-byte table header
  unchanged (local runtime provenance differs from the CI `.NET 10` budget;
  hosted CI remains the authority).
- `dotnet build src/NovaSharp.sln -c Release -nologo` — passed, 0 warnings,
  0 errors.
- `bash ./scripts/dev/pre-commit.sh` — passed, including CSharpier, Markdown,
  PLAN hygiene, naming audit, and VM hot-path allocation lint.
- PR #536 CI and merge — pending.
