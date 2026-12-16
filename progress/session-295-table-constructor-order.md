# Session 295 — table constructor field evaluation order

Closes [#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382):
table constructors evaluated every keyed field before any positional field, so
expression side effects and error order diverged from reference Lua 5.1–5.5.
No public API or Unity payload surface changed; chunk dumps now encode the
constructor batch operands under format `0x153`.

## Backlog and CI review

- Open issues: 128 across two REST pages (100 + 28, so pagination is
  exhausted). Open pull requests at the start: #442 (session 294 limited-platform
  stdio `io` lane) and #443 (dependabot workflow bump); no draft PRs.
- Highest gameplay-impact open issues remain the host-process crashes and
  semantic divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  the CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` append/update matrix
  ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  This session took the compiler-side table-constructor evaluation order bug.

## Investigation

Reference Lua parses fields as one ordered list, evaluates field expressions
left to right, writes keyed fields as they are evaluated, and flushes positional
field values in batches of 50 (`LFIELDS_PER_FLUSH`), with the final batch
flushed after the constructor. NovaSharp's compiler split keyed and positional
fields into separate lists and emitted `TblInitN` for every keyed field first,
then `TblInitI` for positionals, so:
- the repro logged `b k v a c` instead of `a b c k v`;
- `{ f(), x = 1 }` incorrectly expanded `f()` as a multi-result trailing call
  even though the keyed field followed it;
- positional values were always written after all keyed fields instead of
  following reference batch boundaries (`{ 50 positions, [1] = 'x' }` differs
  from `{ 49 positions, [1] = 'x', 'p50' }`).

## Change

- `TableConstructor` records one source-ordered `ConstructorField` list.
  `Compile` emits keyed `TblInitN` and positional batches in source evaluation
  order, expands a trailing tuple/last positional call only when it is the
  constructor's final field, and flushes batches at 50 positional fields or at
  the constructor end. The dynamic shared-table `Eval` path mirrors the same
  order and batch flush semantics.
- `TblInitN` now carries the count of pending positional stack values below its
  key/value pair so keyed writes can still reach the table while positional
  values wait to flush. `TblInitI` carries the batch size in `NumVal2`; a batch
  writes its pending values oldest-first and removes the batch in one stack
  trim. Legacy single-value `TblInitI` encoding remains `NumVal2 == 0`.
- Updated `InstructionFieldUsage` serialization metadata and bumped the chunk
  dump version to `0x153` for the new `TblInitN`/`TblInitI` operands.
- Added `TableConstructorEvaluatesFieldsInSourceOrder` with fixture
  `TableTUnitTests/TableConstructorEvaluatesFieldsInSourceOrder.lua` covering
  source-order side effects, keyed/positional collisions, trailing call
  adjustment, trailing tuple expansion, and `pcall` cleanup after a constructor
  error with pending values. Added
  `TableConstructorFlushesPositionalBatchesAtFifty` for the 49/50/51 batch
  boundaries.

## Verification

- Red gate: the new fixture on base `12f5e4c3` produced
  `b k v a c d 3 x e f|bvac|129|4d123|yyab|efx|falsetrue` instead of
  `a b c k v d e 3 x f|bvac|1nil9|4d123|yyab|efx|falsetrue`, showing both the
  reordered side effects and the wrongly expanded `{ multi(), x = 9 }` call.
- Reference Lua 5.1–5.5 all produce
  `a b c k v d e 3 x f|bvac|1nil9|4d123|yyab|efx|falsetrue` for the new fixture
  and agree on all three 49/50/51 boundary checks.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- Focused classes: `TableTUnitTests` (656), `ByteCodeTUnitTests` (132),
  `ProcessorBinaryDumpTUnitTests` (61), `InstructionFieldUsageExtensionsTUnitTests`
  (18), `ProcessorIteratorAndTableOpsTUnitTests` (4), and `ValueAdjustmentTUnitTests`
  (20) — all passed.
- `./scripts/test/quick.sh --full` — 17,225 passed, 0 failed, 0 skipped.
- New fixture run through `scripts/tests/run-lua-fixtures-fast.sh` on Lua
  5.1–5.5: reference and NovaSharp outputs byte-identical on every version.
- Full fixture comparison with `scripts/tests/compare-lua-outputs.py --enforce`:
  5.1 (1128 match / 236 both-error), 5.2 (925 / 178), 5.3 (1116 / 292), and 5.5
  (1296 / 314) have zero mismatches, zero Lua-only, zero Nova-only, and zero
  missing outputs. 5.4 reproduces only the two known devcontainer reference
  artifacts (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
  and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,238
  snippets, 533 NovaSharp-only, 1,705 comparable; fixture metadata validation
  (`python3 tools/test_lua_fixture_metadata.py`) passed.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  builds with the unchanged 4-DLL runtime payload.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- The `TblInitN`/`TblInitI` batch operand encoding is recorded in chunk dumps at
  version `0x153`; precompiled-chunk publishing remains gated by #337.
- Remaining parity backlog includes #392/#393 `__tostring` error paths, #415 weak
  tables, #362 `io.open` modes, and #374 CLI abort.
