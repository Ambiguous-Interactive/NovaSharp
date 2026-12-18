# Session 299 — Unity-safe io modes, bounded instruction storage, and interop cleanup

Issues:
[#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362),
[#434](https://github.com/Ambiguous-Interactive/NovaSharp/issues/434),
[#339](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339).
Follow-ups filed:
[#453](https://github.com/Ambiguous-Interactive/NovaSharp/issues/453),
[#454](https://github.com/Ambiguous-Interactive/NovaSharp/issues/454).

## Backlog and CI review

- Open issues at start: 126, inventoried through the final REST page
  (per_page=50 pages 50 + 50 + 26, then an empty page 4 so pagination is
  exhausted even with full pages).
- Highest gameplay-impact open issues remain weak tables (#415), the remaining
  io/string parity cluster, and the open bug cluster. This session took the
  clean-architecture/Unity-platform and performance items named in the user
  objective.
- `main` CI was green at `a8571e81`; dependency PR #452 (pyyaml 6.0.5) had one
  macOS test failure (the known GC-sensitive callback test). A rerun was green
  and the PR was squash-merged at `4e3dbec2`. No open or draft PRs remained.

## Change

- **Lua `fopen` modes (#362).** Added shared `LuaFileOpenMode` and
  `AppendFileStream` in the platform layer; both `DotNetCorePlatformAccessor`
  and `StandardPlatformAccessor` (the Unity/netstandard path) now use the same
  mode parser and stream factory. `r`/`r+` use `FileMode.Open` (no creation),
  `w`/`w+` use `FileMode.Create` (create or truncate), and `a`/`a+` use
  `FileMode.OpenOrCreate` plus append-on-write semantics; `a+` starts at
  position 0 while every write seeks to end. Version-aware validation uses
  Lua 5.2's single-`b` `l_checkmode` grammar, Lua 5.3+'s repeated-`b` grammar,
  and Lua 5.1 lenient starter validation; embedded NUL bytes truncate the mode
  like C strings. Append streams skip seeking when the underlying stream is
  non-seekable (FIFO/pipe) and dispose the opened stream if initialization
  fails; `WriteAsync` also seeks to end before writing. Removed duplicated
  `ParseFileMode`/`ParseFileAccess` helpers. New data-driven
  `IoOpenModeTUnitTests` covers every canonical mode on missing/existing
  files, append writes after seek, both shipped platform accessors,
  version-specific mode grammar, embedded NULs, non-seekable writes, and
  extracted fixtures compared with reference Lua 5.1-5.5.
- **Bounded post-execution instruction growth (#434).** `InstructionStore`
  still compacts once for one-array dispatch, but post-execution growth now
  adds `max(PageSize, length / 8)` capacity instead of doubling. Retained flat
  slack is bounded to one page or one eighth of the stream rather than nearly
  100%; added `FlatInstructionStorageBoundsPostExecutionSlack` to pin the bound
  and retained-byte estimate. Same-machine probe (256 executed instructions,
  then 4096 appends; plus a 128-chunk `Script.LoadString` host workload):
  retained store bytes -41.2% (393,216 -> 231,024), host retained delta -30.5%
  (208,236 -> 144,780); appended allocations increased (761,976 -> 1,973,400)
  and append elapsed went ~0.22-0.32 ms -> ~0.61-1.13 ms, so follow-up #453
  tracks evaluating a copy-free segmented tail.
- **Legacy reflection shim removal.** Deleted the obsolete parameterless
  `PlatformAccessorBase.DefaultInput()` and the reflection-based
  `TryInvokeLegacyDefaultInput` fallback; `DefaultInput(string)` now returns
  `null` directly, removing per-prompt reflection and aligning with the API
  evolution policy. Follow-up #454 tracks Lua 5.1 legacy `io.open` suffix
  differences vs host `fopen`.
- **Reflection descriptor machinery removal (#339).** Removed the reflection
  userdata attributes, descriptor hierarchy, registration policies/registries,
  proxy/event descriptors, custom-converter registry, property table assigner,
  and their test/lint/CLI/benchmark scaffolding. Runtime-owned descriptors
  (`FileUserDataDescriptor`, debug upvalue descriptor, `OpaqueUserDataDescriptor`,
  `AutoDescribingUserDataDescriptor`/`EnumerableWrapper`) and generated
  `[LuaObject]` bindings remain. `LoadModule` uses `OpaqueUserDataDescriptor`
  for its require sentinel; uppercase-run normalization moved to
  `InteropNaming`. CLI `!register`/`makestatic` and `UserDataInterop` benchmark
  scenarios were removed with their tooling/docs. Migrated mixed tests to
  explicit runtime descriptors, pruned 185 orphan fixtures, and removed stale
  both-error ratchet entries for deleted fixtures.
- **Review hardening.** An adversarial review found three should-fix issues,
  all fixed: Lua 5.2's single-`b` grammar vs 5.3+'s repeated-`b` grammar,
  non-seekable append streams and failed-seek disposal, and the
  self-referential `InstructionStore` slack test (now hardcodes the expected
  eighth-page bound). Embedded NUL mode truncation was also added, and stale
  method names in the historical coverage notes were corrected. A second
  adversarial review of #339 found lambda/private callback delegates no longer
  converting because the removed reflection fallback had masked the inverted
  callback visibility predicate; the predicate was renamed to
  `allowNonPublicVisibility`, delegate conversion now allows non-public methods,
  and a lambda-delegate regression test was added. The debugger JSON protocol's
  remaining `ObjectToJson` property reflection is documented in the reflection
  audit as a protocol-only dependency.
- **Payload/size delta (#339).** `WallstopStudios.NovaSharp.Interpreter.dll`
  (netstandard2.1) shrank from 915,968 bytes to 808,960 bytes (-107,008,
  -11.68%); other UPM DLLs unchanged. `new Script(Lua54, Complete)` retained
  72,679 B and allocated 106,369 B per script before and after.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- Focused classes: `IoOpenMode` (67), `IoModule` (523), `PlatformAccessor`
  (39), `ByteCode` (133), `ClrToScriptConversions`/callback conversion suites
  passed.
- Full `./scripts/test/quick.sh --full` — 16,073 passed, 0 failed, 0 skipped
  after merging #339.
- Full Lua fixture comparison on 5.1, 5.2, 5.3, 5.5 — all comparable fixtures
  matched reference; 5.4 reproduced only the two known devcontainer reference
  artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,064
  snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 tests passed.
- `bash ./scripts/packaging/build-unity-package.sh` — netstandard2.1 package
  builds with the reduced runtime DLL and unchanged 4-DLL payload shape.
- `bash ./scripts/dev/pre-commit.sh` — passed on the committed slices and the
  #339 merge.
