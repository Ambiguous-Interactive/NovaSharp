# NovaSharp Plan

This file is the session-sized execution queue. Repository closure gates live in
[`AGENTS.md`](AGENTS.md); queue rules live in
[`plan-maintenance`](.llm/skills/plan-maintenance/SKILL.md). Design detail and
unselected work stay in domain documents and issues. Take the first ready item,
finish it, and replace it rather than accumulating status here.

## Now

1. Finish the facade API contract exposed by the host samples: compare
   [`PublicAPI.Shipped.txt`](src/runtime/WallstopStudios.NovaSharp.Interpreter/PublicAPI.Shipped.txt),
   `PublicAPI.Unshipped.txt`, and [Host API](docs/HostApi.md), remove or
   document orphaned members, and keep the .NET and Godot samples on the public
   root namespace. Exit: the baseline, docs, and samples agree with no legacy
   alias or unrecorded member.
1. Fix weak-table collection semantics ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415))
   across Lua 5.1–5.5. Exit: weak keys/values do not retain collected objects
   and differential fixtures pass against the matching reference interpreters.
1. Truncate `io.open` file names at embedded NUL like C `fopen`
   ([#457](https://github.com/Ambiguous-Interactive/NovaSharp/issues/457)).
   Exit: Lua 5.1–5.5 differential fixtures match reference behavior for embedded
   NULs and normal names.
1. Fix library number-argument parsing to use Lua's numeral grammar instead of
   `double.TryParse` ([#395](https://github.com/Ambiguous-Interactive/NovaSharp/issues/395)).
   Exit: decimal/hex/exponent/whitespace cases match reference Lua 5.1–5.5.
1. Support the Lua 5.4 `%p` conversion in `string.format`
   ([#391](https://github.com/Ambiguous-Interactive/NovaSharp/issues/391)).
   Exit: `%p` formatting matches reference Lua 5.4–5.5 and has differential
   coverage.

## Next

1. Settle the generated-interop async suspension boundary: define and implement
   the facade-owned async contract for generated `Task`/`ValueTask` methods in
   [the generated-interop proposal](docs/proposals/roslyn-hardwire-generator.md).
   Exit: generated async bindings pass success, failure, and cancellation tests;
   unsupported shapes still report `NS0005`.
1. Generate deterministic LuaLS/EmmyLua stubs from the facade `PublicAPI` baseline.
   Exit: golden stubs cover ordering, escaping, enums, overloads, and async-facing
   types, with the proposal updated to remove the private manifest authority.
1. Prove a reflection-free trimmed consumer for generated interop. Exit: a
   published trimmed consumer executes method, property, field, and enum bindings
   without reflection fallback, with the command and artifact evidence recorded.
1. Advance Phase A5 in [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108)
   only against named gates: complete the re-entry stack measurement in
   [#445](https://github.com/Ambiguous-Interactive/NovaSharp/issues/445), then
   close the remaining script-construction and coroutine lifecycle gates.
   Retain `2–3x NLua`, `0 B` one-result calls, `<90 KiB` script creation, and
   near-zero coroutine create/resume targets.
1. Close the post-`LuaValue` table measurements in
   [#93](https://github.com/Ambiguous-Interactive/NovaSharp/issues/93), then
   resume cold-load work in [#401](https://github.com/Ambiguous-Interactive/NovaSharp/issues/401)
   and [#404](https://github.com/Ambiguous-Interactive/NovaSharp/issues/404)
   without relaxing the `Large`, strings, allocations, or Unity gates.
1. Work the remaining Lua parity leaves from `docs/LuaCompatibility.md`: io mode
   and argument errors ([#454](https://github.com/Ambiguous-Interactive/NovaSharp/issues/454),
   [#446](https://github.com/Ambiguous-Interactive/NovaSharp/issues/446)),
   coroutine-close audit cases ([#229](https://github.com/Ambiguous-Interactive/NovaSharp/issues/229)),
   yieldable close handlers ([#169](https://github.com/Ambiguous-Interactive/NovaSharp/issues/169)),
   protected-call yield ([#217](https://github.com/Ambiguous-Interactive/NovaSharp/issues/217)),
   numeral-string byte/NUL handling
   ([#192](https://github.com/Ambiguous-Interactive/NovaSharp/issues/192),
   [#379](https://github.com/Ambiguous-Interactive/NovaSharp/issues/379)), and
   error/name wording
   ([#373](https://github.com/Ambiguous-Interactive/NovaSharp/issues/373),
   [#334](https://github.com/Ambiguous-Interactive/NovaSharp/issues/334)).

## Later or gated

1. Record Unity Mono, IL2CPP, and WebGL player evidence for the existing spot
   check and resolve the generator scope question
   ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294),
   [#344](https://github.com/Ambiguous-Interactive/NovaSharp/issues/344)).
   This requires a licensed Unity runner; a compiled UPM package is not evidence.
1. Execute the Godot 4.8 host sample in a clean desktop project/export and record
   the `NOVASHARP_GODOT_HOST PASS` line in `progress/`. This requires a Godot
   4.8 .NET editor/export environment; CI compilation is already enforced.
1. Resume the [quality platform](https://github.com/Ambiguous-Interactive/NovaSharp/issues/242)
   expansion, sandbox/mod-hosting work, and client-facing Unity analyzer package
   ([#256](https://github.com/Ambiguous-Interactive/NovaSharp/issues/256)) after
   the host and correctness leaves above are closed.
1. Run [issue triage](.llm/workflows/issue-triage.md) when the ready queue has
   fewer than three items; batch labels, close duplicates or obsolete entries,
   and promote only leaf issues with observable exits.
