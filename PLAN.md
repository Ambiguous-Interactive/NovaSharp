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
   deterministic perf ([#248](https://github.com/Ambiguous-Interactive/NovaSharp/issues/248)) and deep verification ([#250](https://github.com/Ambiguous-Interactive/NovaSharp/issues/250), [#251](https://github.com/Ambiguous-Interactive/NovaSharp/issues/251),
   [#252](https://github.com/Ambiguous-Interactive/NovaSharp/issues/252), [#253](https://github.com/Ambiguous-Interactive/NovaSharp/issues/253), [#254](https://github.com/Ambiguous-Interactive/NovaSharp/issues/254), [#255](https://github.com/Ambiguous-Interactive/NovaSharp/issues/255)).
   Exit when every adopted rule is `error` with a positive control, analyzer
   time is budgeted, instruction-count deltas reproduce, and the deep lane is
   green for two weeks.
   Close the Wave 1 follow-ups in the same pass: tighten the analyzer time
   budget from CI measurements
   ([#259](https://github.com/Ambiguous-Interactive/NovaSharp/issues/259)) and
   add NS1002/NS1003/NS1004
   ([#271](https://github.com/Ambiguous-Interactive/NovaSharp/issues/271)).
1. Advance Phase A5 call paths in [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).
   Complete the remaining CoreLib registrations and keep hot call/return/yield
   paths free of exception-driven control flow.
   `fib(30)` is 332 ms and 1,000 × `move(4)` Hanoi 5.24 ms (5.8x and 7.0x NLua)
   after the non-tail call path, direct yield dispatch, marker-free argument
   frames, owner-held frame cache, inline comparison coercion, and 24-byte
   `LuaValue`; retained `new Script(Lua54, Complete)` state is 80,998 B.
   Measure per [CPU A/B Probes](docs/Performance.md#cpu-ab-probes); single-core
   probes voided Session 258's ≤1% bisects (the frame-cache lock was ~7%). Next:
   #307's frame-clearing cost (experiment 3 dropped in Session 262), then A2 (both `for` forms are fused; Session 261),
   not the full [inline-frame experiment](docs/performance/memory-cache-retention-research.md).
   Exit when fib/Hanoi are within 2–3x of NLua, one-result calls allocate 0 B,
   `new Script()` retains <90 KiB, and coroutine create/resume stay near zero.
1. Close the post-`LuaValue` table measurements in
   [#93](https://github.com/Ambiguous-Interactive/NovaSharp/issues/93), then ratchet the hosted
   allocation baseline in [#92](https://github.com/Ambiguous-Interactive/NovaSharp/issues/92).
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
1. Fix the session 267 parity bugs, worst first: [`io.open` append and update modes](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362),
   [table constructor evaluation order](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382), [5.3+ empty `gsub` matches](https://github.com/Ambiguous-Interactive/NovaSharp/issues/364), [closing to-be-closed locals on backward `goto`](https://github.com/Ambiguous-Interactive/NovaSharp/issues/322), the [CLI abort](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374), and the `__tostring` crashes past `pcall` ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392), [#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393));
   then the remaining io and string divergences ([#365](https://github.com/Ambiguous-Interactive/NovaSharp/issues/365)–[#367](https://github.com/Ambiguous-Interactive/NovaSharp/issues/367), [#369](https://github.com/Ambiguous-Interactive/NovaSharp/issues/369)–[#373](https://github.com/Ambiguous-Interactive/NovaSharp/issues/373), [#377](https://github.com/Ambiguous-Interactive/NovaSharp/issues/377)–[#381](https://github.com/Ambiguous-Interactive/NovaSharp/issues/381)), [`string.format('%p')`](https://github.com/Ambiguous-Interactive/NovaSharp/issues/391), [numeral strings as number arguments](https://github.com/Ambiguous-Interactive/NovaSharp/issues/395), and the [5.1 pattern depth limit](https://github.com/Ambiguous-Interactive/NovaSharp/issues/376).
1. A1d: measure remaining `LuaValue` copy sites and `in`/`ref` call-site changes;
   retain only demonstrated wins. The 24-byte value layout landed in session 256.
1. A2: pack instructions and constants into contiguous chunk storage, version the
   binary format, and prove round-trip and rejection behavior with chunk memory at
   least 4x smaller plus a measurable branch-heavy dispatch win, then [expose precompiled chunks](https://github.com/Ambiguous-Interactive/NovaSharp/issues/337).
1. A3: split plain and instrumented VM loops; move sandbox work to loop edges and
   allocation sites without weakening limits, debugger behavior, or Unity safety;
   keep plain dispatch within about 2x of Lua-CSharp with zero non-debug
   instrumentation tax, document fuel as basic-block-granular with tests that trip
   within `limit + K`, and close the applicable
   [sandbox threat-model](docs/security/sandbox-threat-model.md) controls.
1. A4.5: evaluate table-field inline caches, specialized arithmetic, fast builtins,
   and safe global-import caching independently against the scoreboard.
1. A6/A7: profile strings and cold compilation, including the cached-compilation
   work tracked in [#118](https://github.com/Ambiguous-Interactive/NovaSharp/issues/118), then
   optimize only measured bottlenecks; exit with string-heavy workloads within
   2–3x of native Lua, cold `LoadString` within 5–10x, and cold-load allocations
   reduced at least 5x. Do not rewrite the parser without a demonstrated loading
   need. Next: `gsub`/`find`/`match` off the emulated `LuaState` and `CharPtr`, then `..` chains.
1. B2: ship the UPM package, Lua assets/loaders, and allocation-gated Unity
   value marshalling; prove Mono, IL2CPP, and WebGL paths, including the shipped
   generator's `generated=42` spot-check field ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294)).
   Runtime payload is 4 DLLs / 4.2 MB (was 9 / 5.6 MB), gated by the dependency test; runtime userdata
   skip the registry (session 267), so [delete the reflection machinery](https://github.com/Ambiguous-Interactive/NovaSharp/issues/339).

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
