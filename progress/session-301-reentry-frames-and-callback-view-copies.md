# Session 301 — synchronous re-entry frames and zero-copy callback argument views

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
and closes [#459](https://github.com/Ambiguous-Interactive/NovaSharp/issues/459) with
a measured reduction in per-level synchronous CLR-to-Lua re-entry stack cost.
No Lua-visible behavior, bytecode format, public facade API, or Unity payload
dependency changed.

## Backlog and CI review

- Open issues: 128 across two cursor pages (100 + 28; `pageInfo.hasNextPage`
  was false on the second page). No open or draft pull requests.
  `main` CI was green at `acb12149` (48 checks: all success or skipped).
- The active performance queue in `PLAN.md` names `ExecForLoop`/switch-table
  probes (#438) and re-entry frame reduction (#445, #459). This slice completes
  the re-entry frame reduction while leaving #438 and the Unity Mono/IL2CPP
  measurement in #445 open.

## Change

- **Span-based processor call arguments.** `Processor.CallCore` now accepts
  `ReadOnlySpan<LuaValue>` instead of the 200-byte `ClrCallArguments` struct.
  The public `Call` overloads construct small sequential per-arity argument
  structs (one local for the common one-argument path) and pass a span over
  them, avoiding the duplicated 200-byte struct copies and bulk write barriers
  that dominated every call frame. Coroutine resume retains `ClrCallArguments`
  for its borrowed-array tuple reuse; its entry push keeps the old in-struct
  path so the interpreter does not reference `System.Runtime.CompilerServices.Unsafe`.
- **Lean call and library-callback boundaries.** `Script.CallValues(span)` routes
  directly to `_mainProcessor.Call` instead of re-dispatching through 0–7 fixed
  overloads. Slow callable/non-function helpers are `NoInlining`, keeping their
  large argument structs out of `Script.CallValues` frames. Fixed-arity callback
  dispatchers remain inline: a non-inlined wrapper returning a `LuaValue` struct
  can retain a previous callback result in its return-buffer slot during GC on
  arm64 (caught by `HostCallbackReleasesDeferredValueStackSlots`), so only the
  pre-existing one-argument argument-view overload keeps `NoInlining`.
  `Processor.CallLibraryFunction` takes non-nullable values plus an
  explicit count and builds one argument struct; its only caller already
  resolves every callback to a Lua function, removing a redundant metamethod
  chain scan and duplicate struct copies. Redundant compatibility catches in
  `Script.CallValues(span)` and `Script.CallLibraryCallback` were removed because
  `Processor.CallCore` owns the outermost compatibility guard.
- **Zero-copy argument views.** Internal `ScriptFunctionCallbackView` and
  `ScriptFunctionCallbackViewNoContext` delegates and all module callback
  handlers take `in CallbackArgumentsView` (224 bytes), and argument-view
  helpers in `LuaStringFormat` forward by reference. Reflection signature checks
  require the `in` by-ref parameter. `CallbackFunction.InvokeArgumentViewStack`
  materializes the view into a local before passing it by reference, avoiding a
  second stack copy.
- Added a five-version `BoundedMixedCallbackReentryCompletes` fixture and C#
  test (also run on the 1 MiB bounded thread stack) that recursively nests
  `string.gsub` replacement callbacks and `table.sort` comparators. Corpus
  extraction and fixture metadata validation were rerun; the fixture is
  hand-authored/standalone and the extracted corpus remains 2,065 snippets.

## Stack measurements

Per-level stack pointer deltas on x86-64 Linux with tiered JIT disabled
(`DOTNET_TieredCompilation=0`, local .NET 10.0.16 runtime), measured with a
C# probe that records stack addresses at each recursive callback level; fixed
probe callback frames cancel between levels. Baseline is `acb12149`.

| Recursive path | Baseline B/level | Candidate B/level | Delta |
| --- | ---: | ---: | ---: |
| `string.format('%s', self)` via `__tostring` | 6,016 | 4,192 | **−30.3%** |
| `string.gsub` replacement callback | 6,384 | 3,936 | **−38.3%** |
| `table.sort` comparator callback | 7,072 | 5,504 | **−22.2%** |

At the shipped shared ceiling of 32 synchronous entries (`MaxRequireDepth = 31`),
the measured re-entry stack is about 126–176 KiB instead of 193–226 KiB,
leaving substantially more margin on Unity's 1 MiB main thread and the macOS
CI worker stacks that forced the earlier ceiling reduction from 40 to 32. The
existing `RecursiveReentryFitsOneMiBBoundedThreadStack` and
`RequireChainFitsOneMiBBoundedThreadStack` tests pass unchanged.

## Deterministic instruction counts

Saved-arm callgrind run
(`python3 scripts/benchmarks/instruction-deltas.py --arms artifacts/instruction-count/arms --output artifacts/instruction-deltas-s301.md --enforce`;
four baseline runs and one candidate run per scenario, identical output
digests, base `acb12149`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 9,751,527 | 9,749,824 | −0.017% | +0.006% | +0.271% | equal | **PASS** |
| `OneResultCall` | 14,528,197 | 14,031,071 | **−3.422%** | −3.343% | +0.031% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 14,188,134 | 13,616,498 | **−4.029%** | −3.903% | −0.467% | equal | **IMPROVEMENT** |
| `TableGetSet` | 29,591,532 | 29,559,961 | −0.107% | −0.110% | −0.053% | equal | **PASS** |

All quiet, total, native, and digest gates passed.

## Validation

- `./scripts/build/quick.sh --all` / `dotnet build src/NovaSharp.sln -c Release` —
  0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,099 passed, 0 failed, 0 skipped.
- Full Lua fixture comparison after adding the mixed reentry fixture:
  - Lua 5.1 — 1,125 match / 0 mismatch / 168 both-error, enforce passed.
  - Lua 5.2 — 924 match / 0 mismatch / 130 both-error, enforce passed.
  - Lua 5.3 — 1,115 match / 0 mismatch / 244 both-error, enforce passed.
  - Lua 5.5 — 1,297 match / 0 mismatch / 266 both-error, enforce passed.
  - Lua 5.4 (local 5.4.4 vs CI 5.4.7) — 1,244 match / 254 both-error,
    reproducing only the two known devcontainer reference artifacts
    (`TableLibraryIndexedAccessTUnitTests/OperationsUseVersionedIndexingAndLength`
    and `ValueSlotSemanticsTUnitTests/GenericForClosingValueFollowsLexicalExitOrder`).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` —
  2,065 snippets; `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `bash scripts/packaging/build-unity-package.sh` — passed with the same
  runtime payload references and generated interop.
- `bash ./scripts/dev/pre-commit.sh` — passed.

## Residual

- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Mono/IL2CPP stack measurements and a possible future ceiling increase
  backed by Unity runner evidence.
- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  for `ExecForLoop`/switch-table probes and other hot helper prologues.
