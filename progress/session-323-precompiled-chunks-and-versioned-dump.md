# Session 323 — facade precompiled chunks and versioned dump format

Advances Phase A2 and closes
[#337](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337) while
keeping the facade small and Unity IL2CPP/AOT-safe. No Lua language semantics,
VM dispatch path, or Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 125 across three cursor pages (50 + 50 + 25; page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `ca94ced4` was green for CSharpier, Benchmarks, Tests, and Pages;
  Instruction Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-`goto` close ordering, `#365`–`#381` io/string
  edge cases) and the blocked Unity Mono/IL2CPP execution evidence in `#294`.
  This slice completes the adopted precompiled-chunk host capability and
  versions the binary format before exposing it.

## Change

- **Versioned binary format (0x154).** The chunk header now records the resolved
  Lua compatibility version alongside the format version. Loading rejects a
  different format or Lua version, and corrupt/truncated data names the failure
  (`Invalid version`, `Invalid Lua version`, `Not a NovaSharp chunk`,
  `Truncated NovaSharp chunk`, `invalid opcode`, `invalid symbol reference`,
  `invalid symbol attributes`, `invalid number subtype`, and similar).
- **Atomic, validated deserialization.** `Processor.Undump` parses symbols and
  instructions into temporary buffers before appending bytecode or registering a
  source, so a failed load leaves the engine reusable and does not pollute the
  chunk stream. It validates metadata ranges/terminators and begin-function
  pairing, jump-target bounds/overflow (including the exclusive end), opcodes,
  required symbol operands/types, local/upvalue indices against each function
  frame, symbol types/attributes/environment references, closure capture symbols,
  symbol lists, literal types, number subtypes, canonical booleans, and
  string-map references; the facade path also rejects trailing bytes after a
  chunk. `BinDumpBinaryReader` bounds raw string decoding by the stream and
  rejects overflowing or non-canonical length prefixes instead of trusting a
  corrupt header.
- **Facade API.** `LuaChunk.Dump(Stream)` serializes a compiled chunk without
  closing the caller's stream; `LuaEngine.Load(ReadOnlySpan<byte>, string)` loads
  a precompiled chunk with optional debugger-facing chunk name and returns a
  `LuaChunk`. Disposal, null, readonly-stream, and syntax/sandbox failures use the
  existing facade exception hierarchy.
- **Sandbox binary-chunk control.** `LuaSandboxOptions.AllowBinaryChunks`
  defaults to `true`; setting it to `false` rejects host `LuaEngine.Load` and Lua
  `load`/`loadstring`/`loadfile` binary chunks with a sandbox violation before
  decoding or parsing the payload. `LuaSandboxOptions.CreateRestrictive` and
  `LuaEngineOptions.HardSandbox` disable binary chunks.
- **Coverage.** Added `NovaSharpPrecompiledChunkTUnitTests` covering round-trip
  (including sequential loads and re-dump) across Lua 5.1–5.5, destination
  validation, format/Lua version rejection, trailing bytes, truncation,
  structural corruption and second-instruction atomicity, empty/source-text
  rejection (including exclusive-end jumps, frame-bound local/upvalue indices,
  symbol/environment typing, and missing function returns), nested multi-upvalue
  round-trip, chunk-name error reporting, sandbox denial (custom option,
  restrictive presets, Lua 5.1 `loadstring`, malformed data) and engine reuse,
  plus a Lua fixture
  `BinaryDumpTUnitTests/BinDumpPreservesLoopsAndTableLiterals.lua` verified
  against reference Lua 5.1–5.5. Updated the sandbox option copy/preset tests.
- **Documentation.** Updated `docs/HostApi.md` (new section and capability
  decision), `docs/UnityIntegration.md` (precompile mod chunks for Unity),
  `docs/Performance.md` (cold-start comparison), `docs/security/sandbox-threat-model.md`
  (restrictive-preset binary policy), `PublicAPI.Unshipped.txt`,
  `NovaSharpFacade.PublicAPI.txt`, and `PLAN.md`'s A2 entry.

## Cold-start measurement

Temporary probe on the Linux x64 devcontainer, `DOTNET_TieredCompilation=0`, two
pinned CPUs, median of five rounds of 160 operations with a fresh
cache-disabled `LuaEngine` each operation. Workload: 4,700-byte synthetic
`Large` script (20 functions × 320-iteration loops), 5,617-byte dump.

| Operation (`LuaEngine.Create` + compile/load) | Median CPU | Allocated |
| ---------------------------------------------- | ---------: | --------: |
| Compile from source                            |   248.7 us | 342,183 B |
| Load precompiled chunk (`LuaEngine.Load`)      |   171.6 us | 265,571 B |
| Difference                                     |   **−31%** |  **−22%** |

Engine creation alone measured 37.1 us and 66,513 B median in the same run. The
shared host is noisy so timing is directional; allocation is deterministic.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,371 passed, 0 failed, 0 skipped.
- Focused suites passed: `NovaSharpPrecompiledChunk` (16), `BinaryDump` (118),
  `ProcessorBinaryDump` (61), `LimitedPlatformStdIo` (137), `ScriptLoad` (733),
  `SandboxOptions` (19), and `PublicFacadeExportsExpectedCoreSurface`.
- Full Lua fixture comparisons after adding the fixture (2,626 total):
  - Lua 5.1 — 1,152 match / 0 mismatch / 170 both-error; enforce passed.
  - Lua 5.2 — 951 match / 0 mismatch / 131 both-error; enforce passed.
  - Lua 5.3 — 1,142 match / 0 mismatch / 245 both-error; enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,272 match / 2 known devcontainer
    reference artifacts / 255 both-error (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`).
  - Lua 5.5 — 1,325 match / 0 mismatch / 267 both-error; enforce passed.
  - Both-error ratchet: 0 new, 0 changed, 0 missing (2 stale removals allowed).
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload and debugger assemblies.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,076 snippets
  (438 NovaSharp-only, 1,638 comparable); `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- Lint/audit: plan hygiene, VM hot-path allocations, suppressions,
  tooling consistency, naming/namespace/spelling, Markdown formatting and links,
  and Liquid checks — clean.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier across the repository,
  Markdown formatting/links, documentation/naming/spelling audits, branding,
  namespace alignment, VM hot-path allocation lint, suppressions, test
  infrastructure lint, skill index, and Liquid).
- Instruction-count delta gate: N/A — no VM dispatch/opcode hot path changed;
  this slice only changes cold dump/load and format validation.

## Residual

- [#337](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337) closes
  with this slice.
- A2's remaining branch-heavy dispatch measurement stays in `PLAN.md` / `#108`.
- [#494](https://github.com/Ambiguous-Interactive/NovaSharp/issues/494) tracks
  full stack-effect verification for precompiled chunks.
- [#495](https://github.com/Ambiguous-Interactive/NovaSharp/issues/495) tracks
  reference-Lua multi-upvalue root closure dump/load support.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
