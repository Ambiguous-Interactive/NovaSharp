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
   Complete remaining CoreLib registrations; keep hot call/return/yield paths free of exception-driven control flow.
   Session 276 measured −11.6% fib / −4.4% Hanoi non-tiered (−8.1% / −5.3%
   tiered) from direct argument binding and a cached instruction list; session
   277 measured the `BeginFn`/`Args` fusion (#408) as noise and reverted it.
   Measure per [CPU A/B Probes](docs/Performance.md#cpu-ab-probes). Next: A2
   instruction storage (both `for` forms are fused; Session 261), then #307's
   bounded depth-owned frame study only if call lifecycle remains measurable.
   Exit when fib/Hanoi are within 2–3x of NLua, one-result calls allocate 0 B, `new Script()` retains <90 KiB, and coroutine create/resume are near zero.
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
   [table constructor evaluation order](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382), [closing to-be-closed locals on backward `goto`](https://github.com/Ambiguous-Interactive/NovaSharp/issues/322), the [CLI abort](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374), and the `__tostring` crashes past `pcall` ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392), [#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393));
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
1. A6/A7: close the measured cold-load compile gap ([#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401)).
   The [exit suite](docs/Performance.md#a6a7-exit-evidence) shows strings at
   1.2–3.0x native and allocations 7.2x below baseline; cold `LoadString` is
   8.9–13.9x native (5.1/5.2 pass, 5.3–5.5 miss). Session 277 removed a
   redundant expression-list pool copy (−4.4% to −6.2% paired) and flipped 5.4
   `Large` to 9.17x same-run; 5.3 (15.0x) and 5.5 (12.4x) remain. Compacting
   instruction objects (31–35% of cold-load allocations) is next in
   [#409](https://github.com/Ambiguous-Interactive/NovaSharp/issues/409).
   Exit when `Large` is ≤10x, strings stay ≤3x, allocations stay ≥5x below
   baseline, and fib/Hanoi/Unity do not regress.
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
