# NovaSharp Plan

This file is the execution queue. Repository priorities and closure gates live in
[`AGENTS.md`](AGENTS.md); planning rules — including the under-2-hour
session scoping target — live in the
[plan-maintenance skill](.llm/skills/plan-maintenance/SKILL.md). Design evidence
belongs in domain documentation, completed work in `progress/`, and the full
backlog in [GitHub issues](https://github.com/Ambiguous-Interactive/NovaSharp/issues).

## Now

1. Execute the quality-platform Wave 1 in
   [#242](https://github.com/Ambiguous-Interactive/NovaSharp/issues/242):
   deep verification
   ([#250](https://github.com/Ambiguous-Interactive/NovaSharp/issues/250), [#251](https://github.com/Ambiguous-Interactive/NovaSharp/issues/251),
   [#252](https://github.com/Ambiguous-Interactive/NovaSharp/issues/252), [#253](https://github.com/Ambiguous-Interactive/NovaSharp/issues/253), [#254](https://github.com/Ambiguous-Interactive/NovaSharp/issues/254), [#255](https://github.com/Ambiguous-Interactive/NovaSharp/issues/255)).
   Exit when every adopted rule is `error` with a positive control, analyzer
   time is budgeted, and the deep lane is green for two weeks.
   Close the Wave 1 follow-ups in the same pass: tighten the analyzer time
   budget from CI measurements
   ([#259](https://github.com/Ambiguous-Interactive/NovaSharp/issues/259)) and
   add NS1002/NS1003/NS1004
   ([#271](https://github.com/Ambiguous-Interactive/NovaSharp/issues/271)).
1. Advance Phase A5 call paths in [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).
   Keep the completed stack-only CoreLib callback registrations and hot call/return/yield paths free of exception-driven control flow.
   Sessions 283–348 closed dispatch, fetch, helper, arithmetic, comparison/bitwise,
   table read/write, named-index, call-path, callback-view, host-entry/frame, yield reuse, re-entry,
   io, interop, PGO-safe hot-handler, coroutine-resume, startup presizing, context-identity sharding,
   script-call entry stack, dispatch-fetch bounds, local/loop frame-cache, re-entry frame-local,
   generic call-dispatch, library callback, value-reference, re-entry frame, remaining CoreLib
   argument-view registration, retired legacy callback shim cleanup, by-reference execution-context callback contract, dispatch/format frame trims, packed callback argument views, by-reference fixed-arity callback contexts, library boundary callback frame trims, argument-carrier/table-sequence stack frames, shared plain-dispatch return/yield/boolean frame trims, host-entry call/result/synchronous-entry boundary trims, lazy coroutine processor/frame-cache materialization, two-argument entry binding, unified host-entry ownership/cache state, numeric literal-operator superinstructions, math result subtypes, flat literal-operand storage, comparison-folding fetch trims, table-field inline caches, contextless math fast builtins, float modulo/floor-division fast paths, metatable-safe integer table insert fast paths, `math.sqrt` fast builtin dispatch, node-backed named-field caches, direct `LuaValue` field copies, fused scalar/local-store dispatch, local-base table read/write fusion, fixed-arity 3/4-parameter argument binding, table-churn length/nil cache retention, recursive call/comparison plain-dispatch fast paths, local-slot value references, fresh loop-control bindings, and two-argument fused call binding, single-target local-index table-write fusion, four-argument fixed binding, direct boolean/void result stores, direct table-value destination copies, inlined loop/index and arithmetic handlers, simplified named-field cache keys, numeric `for`-prep fast path, and deterministic `TableChurn`, `FibonacciRecursive`, `TableIntFillIter`, `EightQueens`, and `TowerOfHanoi` gate scenarios with a deterministic allocation ratchet, monotonic instruction/allocation budgets, and a paired bootstrap timing gate (`progress/`).
   Next: complete Unity Mono/IL2CPP re-entry stack measurements ([#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445))
   and close the remaining call-frame, script-construction, and coroutine lifecycle gates in [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).
   Exit at 2–3x NLua, 0 B one-result calls, <90 KiB `new Script()`, near-zero coroutine create/resume.
1. Close the post-`LuaValue` table measurements in
   [#93](https://github.com/Ambiguous-Interactive/NovaSharp/issues/93).
1. Finish the
   [B1 source-generator MVP](docs/proposals/roslyn-hardwire-generator.md): async
   suspension output, the NS0002 code fix after adapter contracts settle,
   LuaLS stubs and docs from the facade's `PublicAPI.Shipped.txt` ([gate](docs/proposals/runtime-research-gates.md#machine-readable-api-authority)),
   and reflection-free trimmed-publish evidence.

## Next

1. Use the deferred coroutine close state and preserved Lua error values to fix
   [yieldable close handlers](https://github.com/Ambiguous-Interactive/NovaSharp/issues/169),
   then close the remaining
   [coroutine-close audit cases](https://github.com/Ambiguous-Interactive/NovaSharp/issues/229).
1. Fix the remaining session 267 parity bugs first:
   the remaining io and string divergences ([#365](https://github.com/Ambiguous-Interactive/NovaSharp/issues/365)–[#367](https://github.com/Ambiguous-Interactive/NovaSharp/issues/367), [#369](https://github.com/Ambiguous-Interactive/NovaSharp/issues/369)–[#373](https://github.com/Ambiguous-Interactive/NovaSharp/issues/373), [#377](https://github.com/Ambiguous-Interactive/NovaSharp/issues/377)–[#381](https://github.com/Ambiguous-Interactive/NovaSharp/issues/381), [#446](https://github.com/Ambiguous-Interactive/NovaSharp/issues/446)), [`string.format('%p')`](https://github.com/Ambiguous-Interactive/NovaSharp/issues/391), [numeral strings as number arguments](https://github.com/Ambiguous-Interactive/NovaSharp/issues/395), the [5.1 pattern depth limit](https://github.com/Ambiguous-Interactive/NovaSharp/issues/376), [`debug.debug` return-value echo](https://github.com/Ambiguous-Interactive/NovaSharp/issues/448), [call-kind traceback wording](https://github.com/Ambiguous-Interactive/NovaSharp/issues/450), and [formatting error objects before close unwinding](https://github.com/Ambiguous-Interactive/NovaSharp/issues/451).
1. A1d: measure remaining `LuaValue` copy sites and `in`/`ref` call-site changes;
   retain only demonstrated wins. The 24-byte value layout landed in session 256.
1. A2: measure and close the remaining branch-heavy dispatch gate for packed
   instruction and constant storage while keeping the versioned precompiled chunk
   format and facade API stable ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)).
1. A3: split plain and instrumented VM loops; move sandbox work to loop edges and
   allocation sites without weakening limits, debugger behavior, or Unity safety;
   keep plain dispatch within about 2x of Lua-CSharp with zero non-debug
   instrumentation tax, document fuel as basic-block-granular with tests that trip
   within `limit + K`, and close the applicable
   [sandbox threat-model](docs/security/sandbox-threat-model.md) controls.
1. A4.5: evaluate safe global-import caching against the scoreboard and keep the
   landed table-field inline caches and fast builtins within their regression gates.
1. A6/A7: close the cold-load compile gap ([#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401)).
   Session 281 measured the gate as gen0-bound on the surviving chunk, not the
   transient AST, and recorded the survivor targets in
   [#416](https://github.com/Ambiguous-Interactive/NovaSharp/issues/416). Next is
   the cold-load first-run gap ([#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404))
   and the parser cluster in #401. Exit when `Large` is ≤10x, strings stay ≤3x,
   allocations stay ≥5x below baseline, and fib/Hanoi/Unity do not regress.
1. B2: prove Mono, IL2CPP, and WebGL paths and the shipped
   `generated=42` and stdio-only `io` spot-check fields
   ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294));
   resolve the generator scope question in
   [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344).
   The UPM runtime payload is 4 DLLs, gated by the dependency test;
   limited platforms expose stdio-only `io` when host standard streams are supplied.

## Later or gated

1. If NovaSharp ships analyzers to Unity consumers, execute
   [#256](https://github.com/Ambiguous-Interactive/NovaSharp/issues/256) with
   `netstandard2.0`/Unity Roslyn constraints, consumer-safe severities, and
   shipped-DLL verification.
1. Run the [paired agent guidance pilot](tools/LlmSkillIndexer/pilot.md) once authenticated, isolated sessions are available for all three frontends. Require held-out task correctness before adopting further skill consolidations.
1. B3/B4: async/coroutine hosting, capability-based mod isolation, deterministic
   providers, hot reload, supply-chain controls, and a Unity mod-host sample;
   close the remaining [sandbox threat-model](docs/security/sandbox-threat-model.md)
   controls.
1. B6: retarget the VS Code extension to the facade's debugger entry points,
   without compatibility layers or deprecation windows. The facade's host
   capability decisions are in [Host API](docs/HostApi.md#host-capability-decisions).
1. A8: consider a side-by-side register VM only after A6 if measured compute is
   still more than 5x native Lua or call-heavy work remains more than 2x behind
   Lua-CSharp; evaluate the gated
   [stackless/fuel model](docs/proposals/runtime-research-gates.md#stacklessfuel-execution-model)
   in the same study.
1. Lua parity backlog: [call-context error names](https://github.com/Ambiguous-Interactive/NovaSharp/issues/124), [closer source lines on generic-for jumps](https://github.com/Ambiguous-Interactive/NovaSharp/issues/176),
   [optional-argument validation](https://github.com/Ambiguous-Interactive/NovaSharp/issues/125), [residual number/string parity nits](https://github.com/Ambiguous-Interactive/NovaSharp/issues/138),
   [reference builds for legacy floating modulo](https://github.com/Ambiguous-Interactive/NovaSharp/issues/188), [Lua string byte identity](https://github.com/Ambiguous-Interactive/NovaSharp/issues/201)
   and the remaining [string ordering](https://github.com/Ambiguous-Interactive/NovaSharp/issues/199)
   byte-escape cases it gates,
   [NUL handling in numeric callback arguments](https://github.com/Ambiguous-Interactive/NovaSharp/issues/192),
   [native file userdata metatables](https://github.com/Ambiguous-Interactive/NovaSharp/issues/212),
   [protected calls to coroutine.yield](https://github.com/Ambiguous-Interactive/NovaSharp/issues/217),
   [legacy sort comparator side effects](https://github.com/Ambiguous-Interactive/NovaSharp/issues/207),
   other error formats, `__gc`, Lua 5.4 garbage collector options,
   version-migration docs, and explicit compatibility-version matrix coverage;
   retain the
   [host-GC and byte-fidelity constraints](docs/proposals/runtime-research-gates.md#host-gc-and-string-fidelity).
1. Maintenance backlog: complete TUnit data-driving migration and numeric
   conversion boundary audits; consolidate repeated error-message and module-name
   literals incrementally when touched; harden the Phase A0 baseline against
   compile-P95 runner noise with a multi-run median capture; fix the corpus
   extractor heuristics and single-letter false positive
   ([#300](https://github.com/Ambiguous-Interactive/NovaSharp/issues/300),
   [#223](https://github.com/Ambiguous-Interactive/NovaSharp/issues/223),
   [#99](https://github.com/Ambiguous-Interactive/NovaSharp/issues/99)); find the [shared state that charges parallel tests a one-off allocation](https://github.com/Ambiguous-Interactive/NovaSharp/issues/386).
1. Run `python scripts/test/devcontainer-smoke.py` on a Docker host; its Claude Code state-volume checks have never run.
