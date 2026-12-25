# Session 324 — backward goto closes to-be-closed locals

Fixes session 267 parity bug
[#322](https://github.com/Ambiguous-Interactive/NovaSharp/issues/322) on Lua
5.4/5.5. No public facade API, Lua 5.1–5.3 behavior, or Unity payload dependency
changed.

## Backlog and CI review

- Open issues at start: 126 across cursor pages 50 + 50 + 26 + 0 (page 4
  returned zero, so pagination is exhausted). No open or draft pull requests.
  `main` CI at `6df395ec` was green for CSharpier, Benchmarks, Tests, and Pages;
  Instruction Count is schedule/manual-only and did not run for that push.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#365`–`#381` io/string edge cases, `#322` backward-`goto`
  close ordering) and the blocked Unity Mono/IL2CPP execution evidence in
  `#294`. This slice fixes `#322` before the remaining session 267 parity
  bugs.

## Change

- **Label cleanup carries its closers.** `ByteCode.EmitClean` now emits one
  contiguous `Clean` range for the block's locals after the label and records
  the block's own to-be-closed symbols at or after the label in declaration/slot
  order. To-be-closed slots before the label stay untouched, and the previous
  split ranges around closer slots are gone.
- **Backward `goto` closes in reference order.** `Processor.CleanBlockData`
  closes the listed active values through the existing `CloseClosers` error
  chain in reverse slot order, including raising `__close` handlers and
  self-close/unwind matching, then clears the contiguous slot range. The close
  tracking (`ToBeClosedIndices`/`BlocksToClose`) stays registered so the
  redeclared locals remain tracked for normal scope exit; deactivated slots are
  skipped by the later close pass. Captured closers and locals are cleared to
  fresh slots on every backward jump, matching reference capture identity.
  `CloseClosers`/`CloseClosersFrom` accept `IReadOnlyList<SymbolRef>`, so
  `Clean` passes the instruction's symbol array directly without renting or
  copying a list on the VM path.
- **Precompiled chunks.** The format version bumps to `0x155` so chunks from the
  previous `Clean` semantics are rejected rather than misexecuted. Loading
  validates that `Clean` symbol-list entries are locals inside the instruction's
  `Clean` range, preserving the validated-chunk invariant while allowing the new
  compiler output to round-trip.
- **Coverage.** Extended
  `GotoTUnitTests/BackwardGotoClosesToBeClosedLocals.lua` to interleave body
  and close events, exercise two closers in one scope, prove fresh captures of
  closers and ordinary locals, and verify a raising `__close` closes the
  remaining siblings before reporting its error. Updated
  `ByteCodeTUnitTests` emission expectations and
  `ProcessorResourceManagementTUnitTests` for `ClearBlockData` versus
  `CleanBlockData`. Added
  `NovaSharpPrecompiledChunkTUnitTests.DumpAndLoadRoundTripsBackwardGotoCloseLabels`
  (Lua 5.4/5.5) and an invalid `Clean` symbol-range chunk rejection case.

## Validation

- Reference Lua 5.4.4 and 5.5.0 direct runs of the updated fixture: passed.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,374 passed, 0 failed, 0 skipped.
- Focused suites: `GotoTUnitTests` (64), `ByteCodeTUnitTests` (133),
  `ProcessorResourceManagementTUnitTests` (5), `CloseAttributeTUnitTests` (14),
  `BinaryDumpTUnitTests` (118), `ProcessorBinaryDumpTUnitTests` (61), and
  `NovaSharpPrecompiledChunkTUnitTests` (18) — all passed.
- Full Lua fixture comparisons after updating the fixture (2,626 total):
  - Lua 5.1 — 1,152 match / 0 mismatch / 170 both-error; ratchet passed.
  - Lua 5.2 — 951 match / 0 mismatch / 131 both-error; ratchet passed.
  - Lua 5.3 — 1,142 match / 0 mismatch / 245 both-error; ratchet passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,272 match / 2 known devcontainer
    reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength.lua`,
    `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder.lua`)
    / 255 both-error; the two are the same local-reference artifacts recorded
    in session 323.
  - Lua 5.5 — 1,325 match / 0 mismatch / 267 both-error; ratchet passed.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,076 snippets
  (438 NovaSharp-only, 1,638 comparable), no fixture diff; `python3
  tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/benchmarks/count-instructions.py --self-test`,
  `ab-arms.py --self-test`, and `instruction-deltas.py --self-test` — passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload and debugger assemblies.
- Instruction-count delta gate: N/A — only the `Clean` label-cleanup opcode
  implementation changed; the four deterministic dispatch scenarios contain no
  label cleanup.
- `bash ./scripts/dev/pre-commit.sh` — passed (CSharpier, Markdown
  formatting/links, documentation/naming/spelling audits, branding, namespace
  alignment, PLAN hygiene, VM hot-path allocation lint, suppressions, test
  infrastructure lint, skill index, and Liquid).

## Residual

- [#322](https://github.com/Ambiguous-Interactive/NovaSharp/issues/322) closes
  with this slice.
- Remaining session 267 io/string parity bugs stay in `PLAN.md`.
- [#494](https://github.com/Ambiguous-Interactive/NovaSharp/issues/494)
  tracks full stack-effect verification for precompiled chunks.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
