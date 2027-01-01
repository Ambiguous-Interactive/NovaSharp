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
- Added `WeakTableRegistry` with bounded registration pruning and host-wide
  mode refresh, plus immediate dependent-table refresh when a metatable's
  `__mode` field changes. `collectgarbage` refreshes modes before the host
  collection and sweeps the current script's entries afterward. Reads,
  iteration, and `Table.Count` also lazily drop dead entries.
- Added `TableStorage` weak-mode migration when `__mode` changes, monotonic
  structure/value tokens across storage swaps, length-cache invalidation for
  weak tables, and weak-aware `TableStorage` dispatch. The compact 64-byte
  table header size is preserved by storing the weak backing store in the
  existing array reference slot with a mode flag, so the accepted allocation
  baselines remain unchanged.
- Weak-key entries keep Lua 5.2+ ephemeron retention for every strong value,
  including CLR callbacks; overwriting an equal key preserves the original
  stored key wrapper. Weak-value collection leaves a traversal tombstone so a
  pending `next` cursor remains valid, and `collectgarbage` releases deferred
  value-stack and borrowed-tuple roots before collecting. `__mode` scanning
  stops at an embedded NUL like reference `strchr`.
- Added `WeakTableTUnitTests` C# coverage (including a host `WeakReference`
  collection test) and Lua differential fixtures under
  `LuaFixtures/WeakTableTUnitTests/`; updated
  [LuaCompatibility](../docs/LuaCompatibility.md#metatables-gc-and-weak-tables),
  the runtime research gate, and `PLAN.md`.

## Validation

- Reproduction from #415 prints `COLLECTED` for `__mode = 'v'` after two
  `collectgarbage('collect')` calls (Lua 5.4 CLI), and weak-key/block-local
  probes collect as expected.
- Differential check of all seventeen comparable fixtures against `lua5.1`–`lua5.5`
  matched byte-for-byte on every version (four host-only cross-script snippets are
  marked `novasharp-only`); the ephemeron cycle fixture prints
  `1` on Lua 5.1 and `0` on Lua 5.2–5.5 in both drivers.
- `./scripts/build/quick.sh` — passed with 0 warnings and 0 errors.
- Focused `WeakTable` TUnit tests — 181 passed, 0 failed.
- `./scripts/test/quick.sh --full` — 16,750 passed, 0 failed, 0 skipped.
- Local `check-allocation-budget.py` against the accepted performance budget:
  all scenarios at or below budget after keeping the 64-byte table header
  unchanged (local runtime provenance differs from the CI `.NET 10` budget;
  hosted CI remains the authority).
- `dotnet build src/NovaSharp.sln -c Release -nologo` — passed, 0 warnings,
  0 errors.
- `bash ./scripts/dev/pre-commit.sh` — passed, including CSharpier, Markdown,
  PLAN hygiene, naming audit, and VM hot-path allocation lint.
- PR #536 review feedback addressed: immediate metatable mode propagation from
  all write paths including cached node writes, script-scoped pre-GC mode
  refresh, thread-safe host-wide post-GC weak sweeps under a shared
  weak-operation lock, owner-sweep memory reconciliation, cached-node version
  validation and weak-path key lookup, periodic O(n) registration pruning,
  ephemeron retention for callback values, original-key preservation on
  overwrite, pending-`next` cursor tombstones that retain collectible keys
  weakly and survive lazy collection, shared weak-value/weak-key release
  coverage, second-pass rebuild counts, NUL mode truncation, monotonic
  structure tokens after migration, deterministic mode-change test pinning,
  cached-node version validation with weak-path key lookup, write-time
  nil-valued weak-entry tombstoning that releases collectible keys before host
  GC, bounded rebuilds sized
  from retained entries, owner-sweep memory reconciliation without nested
  locks, deferred sweep compaction that keeps active host enumerator cursors
  stable across cross-script collection, existence-before-ownership checks on
  cached weak writes, allocation-safe weak-to-strong migration, atomic
  structure-version validation for cached weak reads, migration-preserved
  non-collectible cursor tombstones, foreign-active-script refresh deferral,
  Lua 5.3 weak-array cursor validation parity, weak-storage mode-0 promotion
  retaining weak cursor tombstones, present-nil weak-entry count parity,
  idle-script deferred migration replay with exclusive processor-idle claims
  before collections, array-part traversal ordering, published metatable mode
  snapshots for concurrent readers, and rehash-cleared nil array cursors.
  PR CI and merge — pending rerun.
