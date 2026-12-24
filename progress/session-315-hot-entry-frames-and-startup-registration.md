# Session 315 — hot entry frames, yield reuse, and startup registration

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)),
the remaining hot-helper/frame work in
[#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438), and the
Unity startup/transient-allocation diet. No Lua-visible behavior, bytecode
format, public facade API, or Unity payload dependency changed.

## Backlog and CI review

- Open issues at start: 124 across paginated API responses (`per_page=50`
  exhausted by `gh api --paginate`), no open or draft pull requests. `main` CI
  at `7fa620da` was green for Tests, Benchmarks, CSharpier, and Pages.
- Highest gameplay-impact open issues remain the semantic divergences (`#415`
  weak tables, `#322` backward-goto close ordering, `#365`–`#381` io/string
  edge cases) and blocked Unity Mono/IL2CPP execution evidence in `#294`. This
  slice takes the active A5/startup lane named in `PLAN.md`.

## Change

- **Function-entry frame.** `ExecBeginFn` keeps the ordinary no-close function
  path in the inline dispatch frame; scope rental and root-closer bookkeeping
  moved to non-inlined helpers.
- **Numeric for-loop stack window.** `ExecForLoop` reads the top three control
  slots through one validated `FastStack` window instead of three independent
  `PeekReference` checks.
- **Direct CLR callback frames.** `InternalExecCallClrFast` and
  `InternalExecTailCallClrFast` rely on the rented frame's reset invariant,
  split the legacy callback fallback out of line, and keep the common
  argument-view/no-context paths compact; the tail-request completion path is
  non-inlined.
- **Yield request reuse.** `YieldRequest.Load` only clears previously occupied
  inline value slots when arity shrinks, and `CallbackArgumentsView.TryGetSpan`
  inlines its span fast path. The direct-callback boundary uses an active-scope
  count to skip the concurrent identity lookup when no host direct invocation
  is active.
- **Startup registration.** Module method classification uses one parameter
  lookup per reflected method and reuses paired overload name arrays; callback
  kinds flow from selection into descriptor creation. Module namespaces, the
  default/complete global table, and `_NovaSharp` preallocate hash storage from
  their exact compatible entry counts, skipping intermediate rehash copies while
  keeping the same final capacities.
- **Coverage.** Added all-version fixture
  `CoroutineModuleTUnitTests/RepeatedYieldShrinksAndGrowsReturnArity.lua` and
  matching C# test covering shrink/grow arity reuse across `coroutine.yield`
  zero-through-five values.

Rejected during local profiling: replacing the `CallbackArgumentsView` span
constructor initializers with `this = default` regressed its constructor by
~7.6k instructions; making `ReleaseConsumedValues` clear only occupied slots
added ~650 instructions of branches; a `MemoryMarshal.Cast` string hash rewrite
was neutral after startup; deduplicating `ValidateStackRange` in the FastStack
callback overloads was neutral and changed error-check ordering. All were
reverted.

## Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --arms
/tmp/opencode/arms-315 --runs 4 --candidate-runs 1 --work-dir
/tmp/opencode/ic-profiles-s315 --output artifacts/instruction-deltas-s315.md
--enforce`; identical output digests, base `7fa620da`):

| Scenario | Baseline median | Candidate median | Delta | Total delta | Native delta | Baseline spread | Null-arm spread | Excluded noise | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 7,722,352 | 7,577,738 | **−1.873%** | −1.903% | −0.117% | 0.0000% | 0.0226% | 0.050% | equal | **IMPROVEMENT** |
| `OneResultCall` | 11,049,151 | 10,770,651 | **−2.521%** | −2.515% | +0.197% | 0.0000% | 0.0180% | 0.066% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 10,432,957 | 9,920,946 | **−4.908%** | −4.887% | −0.077% | 0.0000% | 0.0026% | 0.021% | equal | **IMPROVEMENT** |
| `TableGetSet` | 23,255,487 | 23,107,170 | **−0.638%** | −0.639% | −0.353% | 0.0000% | 0.0034% | 0.012% | equal | **IMPROVEMENT** |

Largest quiet wins include `ExecForLoop` −32,768 in `ExecIncr`/`TableGetSet`,
`ExecBeginFn` −393,356 versus +225,340 in `RunPlainDispatchLoop` for
`OneResultCall`, `ConcurrentDictionary.TryGetValue` −172,074 and
`CallbackArgumentsView.TryGetSpan`/`ContainsArgumentNeedingNormalization`
−213,044 in `CoroutineResume`, and startup `TableStorage.Resize` −37,704 across
all scenarios. All quiet, total, native, and digest gates passed.

## Validation

- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors.
- `./scripts/test/quick.sh --no-build` — 16,288 passed, 0 failed, 0 skipped.
- Focused suites: `CoroutineModule` (451), `ModuleRegister` (73),
  `CallbackFunction` (30), `ScriptExecutionContext` (136).
- Full Lua fixture comparisons matched across all reference versions: 5.1 —
  1,143 match / 0 mismatch / 170 both-error; 5.2 — 942 match / 0 mismatch / 131
  both-error; 5.3 — 1,133 match / 0 mismatch / 245 both-error; 5.4 (local 5.4.4
  vs CI 5.4.7) — 1,263 match / 2 known devcontainer reference artifacts / 255
  both-error; 5.5 — 1,316 match / 0 mismatch / 267 both-error.
- `python3 tools/lua_error_ratchet.py` against the five comparison reports —
  0 new, 0 changed, 0 missing (10 removed stale entries allowed).
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — 2,074
  snippets (438 NovaSharp-only, 1,636 comparable);
  `python3 tools/test_lua_fixture_metadata.py` — 3 passed.
- `python3 scripts/lint/check-vm-hotpath-allocations.py`,
  `check-plan-hygiene.py`, `check-suppressions.py`,
  `check-platform-testhooks.py`, `check-test-finally.py`,
  `check-temp-path-usage.py`, `check-tunit-version-coverage.py`,
  `check-tooling-consistency.py`, and naming/namespace/spelling audits — clean.
- `bash scripts/packaging/build-unity-package.sh` — passed with the unchanged
  four-DLL runtime payload (Unsafe, Infrastructure, Interpreter, ZString).
- `dotnet tool run csharpier check` on changed C# files — clean.
- `python3 scripts/benchmarks/instruction-deltas.py --self-test`,
  `count-instructions.py --self-test`, `ab-arms.py --self-test` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed (formatting, Markdown,
  documentation/naming/spelling audits, plan hygiene, VM hot-path allocations,
  suppression justifications, test infrastructure lint, skill index, Liquid).

## Residual

- [#438](https://github.com/Ambiguous-Interactive/NovaSharp/issues/438) remains
  open for the remaining `ExecArgs`/`InternalExecCall` frame probes and
  flat-fetch/opcode-switch probes.
- [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445) remains
  open for Unity Mono/IL2CPP synchronous re-entry stack measurements.
- [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) Unity
  player execution evidence remains blocked on a licensed Unity runner.
