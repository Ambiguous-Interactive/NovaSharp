# Session 281 — Unity detection startup and format allocation diet

Follows the PLAN's Unity compatibility lane (B2/[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294))
and the cold-load allocation trail in
[#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401). The slice
removes the per-loaded-type reflection scan from Unity auto-detection and elides
the per-call closure in version-aware value printing.

## Backlog and CI review

- Open issues: 125 across two cursor pages (100 + 25, page 3 empty,
  `hasNextPage: false`). No open pull requests. `main` CI was green on
  `1a128878` (CSharpier, Tests, Benchmarks, Pages).
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)),
  the CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)),
  and `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)).
  They stay queued behind the active quality/perf lanes.

## Investigation

A `dotnet-trace` startup profile of `LuaEngine.Create()` attributed 27.9 ms of
the first engine creation to `RuntimeModule.GetDefinedTypes` under
`PlatformAutoDetector.AutoDetectPlatformFlags`. The detector walked every type
of every loaded assembly looking for a `UnityEngine.` full name, even though
Unity places all engine types in assemblies named `UnityEngine` or
`UnityEngine.*`. The scan cost tens of milliseconds per process, needs full
type preservation under IL2CPP, and is the only reflection dependency left in
that detection path.

A cold-load compile trace (`Large` corpus, 4,000 compiles) showed the compile
CPU is dominated by gen0 collection of allocations: forcing a 256 MB gen0
budget cut `Large` from 378–434 µs/load to 167–185 µs/load. The transient AST
dominates allocation *volume* but not the surviving set. An operator-chain array
prototype removed the `Node`/`LinkedList` allocations (274,684 → 253,334 B/load,
−7.8%) and was 5–6% faster with GC noise removed, but was CPU-neutral under the
production tiered protocol; it was dropped rather than landed unproven.

The `StringMixed` allocation profile (500,936 B/op) also showed
`LuaValue+<>c__DisplayClass145_0` at 36,864 B/op. The closure came from the
capturing selector in `LuaValue.ToPrintString(LuaCompatibilityVersion)`; Roslyn
hoisted its display class to method entry, so every version-aware print paid it
even when the value was not a tuple.

## Change

- `PlatformAutoDetector.AutoDetectPlatformFlags` now detects Unity from assembly
  names only (`UnityEngine` or `UnityEngine.*`), matching Unity's actual module
  layout. The per-type `SafeGetTypes()` scan is gone, so startup no longer
  enumerates every loaded type or depends on reflection metadata for this
  decision.
- `LuaValue` replaced the three `Func<LuaValue,string>` tuple joins
  (`JoinTupleStrings`) with direct loops: version-aware print, debug print, and
  raw `ToString` representations keep their exact separators and output while
  removing the capturing closure (`ToPrintString`) and the delegate dispatch from
  every call.
- Added `AutoDetectionIgnoresUnityTypesInNonUnityAssemblies` (negative control)
  and `AutoDetectionMarksUnityForVersionedUnityEngineAssembly` (positive
  `UnityEngine.*` prefix control), and removed the unused `UnityTypeProbe`
  scaffolding from the platform detector tests.
- Added real two-element tuple assertions for the version-aware print path so a
  regression that ignores the supplied version fails: Lua 5.1 prints
  `"x\t5"` and Lua 5.4 prints `"x\t5.0"`.
- Added the `DynValueTUnitTests/ToStringFormatsVersionedNumbersThroughPrint.lua`
  fixture (all versions) covering `tostring`, `print`, and `table.concat` output
  through the changed print method, and regenerated the corpus (2,224 → 2,225
  snippets).
- Refreshed the Unity row in `docs/modernization/reflection-audit.md` to
  describe assembly-name detection.

No Lua-visible behavior, bytecode format, debugger contract, or host API
changed. `is_unity` still reports true for every real Unity assembly and false
elsewhere. The tuple joins themselves are internal representations, so the
fixture pins the Lua-visible formatting produced by the same method
(`tostring`/`print`/`table.concat`) across 5.1–5.5; the tuple assertions pin the
internal composite output.

## Measurements

Engine creation, pinned to CPUs 2–3, 100 repeated creates after the first, eight
alternating process pairs on the same host:

| Pair | base first create | branch first create |
| ---: | ---: | ---: |
| 1 | 69.00 ms | 43.37 ms |
| 2 | 61.15 ms | 42.05 ms |
| 3 | 60.94 ms | 41.98 ms |
| 4 | 57.32 ms | 45.40 ms |
| 5 | 67.14 ms | 42.47 ms |
| 6 | 60.57 ms | 43.43 ms |
| Median | **60.9 ms** | **43.0 ms** |

That is −17.9 ms (−29.4%) per process. Subsequent engine creates stay at
roughly 0.5–0.8 ms on both builds.

`StringMixed` (`scratch/StringProbe`, 500 runs after warm-up) fell from
500,936 B/run to 464,072 B/run (−36,864 B, −7.4%); the `DisplayClass` row
disappeared from the allocation histogram. `StringFormat` (30,376 B) and
`StringPatternOps` (60,608 B) allocations are unchanged, and alternating
best-of-five CPU rounds stayed within host noise.

## Verification

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full -c PlatformAutoDetector` — 32/32 passed,
  including the versioned positive control and the negative control.
- `./scripts/test/quick.sh --full -c PlatformAccessorBase` — 8/8 passed.
- `./scripts/test/quick.sh --full -c DynValue` — 174/174 passed.
- `./scripts/test/quick.sh --full -c StringLib` — 169/169 passed.
- `./scripts/test/quick.sh` — 17,087 passed, 0 failed, 0 skipped.
- New fixture `DynValueTUnitTests/ToStringFormatsVersionedNumbersThroughPrint.lua`
  matches reference Lua 5.1–5.5 and NovaSharp in the corpus harness.
- `dotnet tool run csharpier check` on the changed files — clean.
- Lua comparison corpus 5.1–5.5: 5.1 236, 5.2 178, 5.3 292, 5.4 302, 5.5 314
  both-error entries, zero mismatches/removals/changes. 5.4 reproduces only the
  two known devcontainer reference artifacts
  (`OperationsUseVersionedIndexingAndLength`,
  `GenericForClosingValueFollowsLexicalExitOrder`).
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds; payload stays 4 DLLs / 4.2 MB.

## Residual

- The A6 cold-load gate ([#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401))
  remains open. The measurement shows the next lever is the surviving compiled
  chunk (instruction pages, source refs, closure symbol arrays), not the
  transient AST; the operator-chain experiment and survivor targets are recorded
  in [#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416) so
  they are not re-run without a new signal.
- The A5 dispatch gate remains the dominant gameplay cost: `ProcessingLoopCore`
  self time is still about 85% of `fib(30)`.
- Remaining startup cost is module registration and first-use JIT, not platform
  detection; `PlatformAutoDetector.AutoDetectPlatformFlags` now samples at about
  1 ms.
