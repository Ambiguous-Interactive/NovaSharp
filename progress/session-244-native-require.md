# Session 244 — native require and script retained state

PR: [#287](https://github.com/Ambiguous-Interactive/NovaSharp/pull/287).
Issue: [#286](https://github.com/Ambiguous-Interactive/NovaSharp/issues/286)
(Phase A5 follow-up to [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100` returned 71 non-PR issues on page 1
and `length == 0` on page 2, so the inventory is pagination-exhausted. `gh pr
list --state open` returned no open pull requests. The latest `main` commit
`4f240b7d` was green for Tests, CSharpier, Benchmarks, Pages, and dependency
lanes.

Gameplay-impact ranking keeps Lua-visible semantics and host API behavior first,
then the A5 lifecycle gates. #286 was the highest-impact measured slice: every
`new Script(Complete)` still compiled an 822 B Lua `require` wrapper into the
shared root chunk at construction even though reference Lua exposes `require` as
a C function.

## Slice

Replace the per-script Lua wrapper with a native `[NovaSharpModuleMethod]`
callback:

- `LoadModule.Require` resolves through `Script.RequireModule`, invokes the
  compiled module chunk with the module name, and caches the result in the
  registry `_LOADED` table.
- Reads and writes follow `__index` / `__newindex` hooks. The existing table
  indexing chain moved from `TableModule` into the shared internal
  `TableIndexAccess` helper so table library operations and `require` use the
  same semantics.
- Truthy cache entries return immediately; Lua 5.1 keeps its load sentinel and
  reports `loop or previous error loading module '...'` on recursive loads,
  while 5.2+ leaves the sentinel out.
- Loader returns `nil` become `true` in 5.2+; Lua 5.1 only substitutes `true`
  when the sentinel is still present, matching the reference implementation.
- Module names are validated/coerced before the cache lookup.
- `debug.getinfo(require, 'S')` now reports `what == "C"`, source `=[C]`, and
  `linedefined == -1`; `setfenv` rejects it as a C function.
- Removed the superseded `LoadModule.REQUIRE` string and
  `LoadModule.RequireClrCore`/`__require_clr_impl` host helper from the public
  API baseline instead of keeping compatibility shims.

The removal also exposed a real `SourceRef.FormatLocation` bug: it indexed the
script source list before checking for a CLR location. The check now comes
first, so a CLR frame formats even when the script has no compiled Lua source.

## Measurements

Live managed bytes (`GCMemoryInfo.HeapSizeBytes - FragmentedBytes`) before and
after creating 32 `new Script(LuaCompatibilityVersion.Lua54,
CoreModulePresets.Complete)` instances, best of two batches on Linux x64. The
baseline is a clean worktree at `4f240b7d`; after is this branch.

| Metric | Before | After | Delta |
| --- | ---: | ---: | ---: |
| Retained bytes/script | 94,910 B | 80,998 B | −13,912 B |
| Allocated bytes/script | 167,092 B | 137,468 B | −29,624 B |

The retained-state gate tightened from 100 KiB to 90 KiB, leaving about 11 KiB
of platform headroom while locking in the wrapper removal. `require` no longer
retains a 93-instruction chunk plus its source string, source references, symbol
lists, and names.

## Regression coverage

C# (`LoadModuleTUnitTests`):

- `RequireCachesModuleResult` now asserts the native `ClrFunction` type.
- `RequireReportsNativeFunctionMetadata` — all versions.
- `RequireReadsRegistryLoadedTableAfterPackageGlobalReplacement` — all versions.
- `RequireReadsPrepopulatedPackageLoadedTable` — all versions.
- `RequireCachesTrueWhenLoaderReturnsNothing` — all versions.
- `RequireHonorsLoadedTableIndexMetamethod` — all versions.
- `RequireHonorsLoadedTableNewIndexMetamethod` — 5.2+.
- `RequireDetectsLua51ModuleLoadLoops` — 5.1 sentinel/error behavior.

Extracted Lua fixtures cover the metadata, registry, pre-populated cache,
`__index`, and 5.2+ `__newindex` cases. Existing callers in
`ModuleRegisterTUnitTests`, `ScriptCompilationCacheTUnitTests`,
`ParserTUnitTests`, `SourceRefTUnitTests`, and
`ProcessorResourceManagementTUnitTests` were updated where they had encoded the
old compiled-wrapper source count or synthetic root-chunk assumption.

## Verification

- Focused `LoadModule` suite: 203/203 passed, all Lua 5.1–5.5.
- `./scripts/test/quick.sh --full`: 16,700 passed, 0 failed.
- Remote debugger TUnit suite: 74/74 passed.
- Full Lua fixture corpus: scoped `LoadModuleTUnitTests` comparisons matched on
  5.1–5.5; implementation mismatches outside that scope are pre-existing
  local-reference differences (same output on a 4f240b7d baseline for the
  `string.format` and `Setvbuf` cases; the 5.4 table/closing-value and 5.5
  `warn` cases were already present in the committed comparison artifacts).
- `./scripts/build/quick.sh --all`: 0 warnings, 0 errors.
- `bash scripts/packaging/build-unity-package.sh`: netstandard2.1 Unity package
  built successfully with the interpreter and companion assemblies.
- `dotnet tool run csharpier check` on the changed C# files: clean.
- VM hot-path allocation lint, suppression lint, fixture metadata validation,
  and plan hygiene checks listed in the PR verification.

## Follow-ups

- Phase A5 still needs fib/Hanoi within 2–3x of NLua; #286 only closes the
  script-construction part of the lifecycle budget.
- The full local corpus retains pre-existing mismatches unrelated to this slice:
  `string.format` space/zero padding, deferred `setvbuf` stdout capture on the
  local CLI path, the 5.4 local-reference table/closing-value cases, and 5.5
  `warn` line-count differences. These are tracked by the Lua parity backlog and
  were not introduced here.
