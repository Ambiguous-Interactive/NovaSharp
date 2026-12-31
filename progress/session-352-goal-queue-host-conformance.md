# Session 352 — goal-driven queue, host conformance, and Godot host

Turns the planning system into a one-run execution contract and makes the
Unity/Godot host quality bar concrete and runnable.

## Planning and issue flow

- Rewrote [`GOAL.md`](../GOAL.md) as the one-session run contract: fix red main,
  take one ready `Now` leaf, merge one green PR, update evidence/queue, stop at
  the two-hour limit. Removed the every-run full issue inventory, per-finding
  issue requirement, and duplicated policy that belonged in `AGENTS.md`.
- Moved durable priorities into [`AGENTS.md`](../AGENTS.md): leaf-only `PLAN.md`
  items, batch issue triage, and host/correctness priority ahead of internal
  optimization. Added [issue triage](../.llm/workflows/issue-triage.md) with
  batch size, labels, close/duplicate/ready criteria, and outcome metrics.
- Replaced [`PLAN.md`](../PLAN.md) with five ready leaf outcomes (API contract,
  weak tables, file-I/O parity, numeral parsing, `string.format`), followed by
  generator, performance, cold-load, and parity queues plus gated Unity/Godot
  execution and quality-platform work. Removed the session-history narrative
  and promoted observable defects ahead of internal projects.

## Host integration and API authority

- Added [`docs/HostConformance.md`](../docs/HostConformance.md) with the support
  matrix, shared scenario contract, and evidence rules for .NET, Unity, and
  Godot.
- Added [`docs/GodotIntegration.md`](../docs/GodotIntegration.md) defining Godot
  4.8 .NET 10 desktop as the first supported Godot target, sandbox/threading
  guidance, package/generator references, and the runnable sample command.
- Added [`src/samples/NovaSharp.HostSamples/HostConformance.cs`](../src/samples/NovaSharp.HostSamples/HostConformance.cs),
  run across Lua 5.1–5.5 by `B0Samples` for engine execute, host callbacks, C#
  calls of Lua functions, sandbox isolation, chunk dump/load, error translation,
  coroutine yield, and stdio capture.
- Added the Godot 4.8 .NET 10 sample under
  [`src/samples/NovaSharp.GodotHost`](../src/samples/NovaSharp.GodotHost). It
  links the shared scenarios, exercises `[LuaObject]` generated interop, emits
  `NOVASHARP_GODOT_HOST PASS checks=8 generated=84`, and is built in CI on every
  pull request with locked packages.
- Documented the public API authority and full root-facade map in
  [`docs/HostApi.md`](../docs/HostApi.md), linked the engine guides from the
  README/docs index, and updated Unity guidance to require shared-scenario and
  player-log evidence. Added the Godot `_Ready` lifecycle name to the naming
  audit allowlist.

## Validation

- `./scripts/build/quick.sh --all` — passed (solution build).
- `./scripts/test/quick.sh` — 16,569 tests passed, 0 failed.
- `dotnet run --project src/samples/WallstopStudios.NovaSharp.B0Samples/WallstopStudios.NovaSharp.B0Samples.csproj -c Release` —
  all eight shared scenarios passed for Lua 5.1–5.5; generated interop passed.
- `dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Release -p:RestoreLockedMode=true` —
  passed with 0 warnings and 0 errors.
- `python3 scripts/lint/test_plan_hygiene.py`, `check-plan-hygiene.py`,
  markdown link check, spelling audit, namespace audit, naming audit, and
  CSharpier check passed after the final formatting pass.

## Residual gates

- Godot engine/export execution requires a Godot 4.8 .NET editor environment;
  CI currently proves compilation and the .NET host proves shared behavior.
- Unity Mono/IL2CPP/WebGL evidence remains gated on a licensed Unity runner
  ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294)).
- Live GitHub labeling/issue-closing for batch triage could not run because the
  configured GitHub token returned HTTP 401; the workflow and ready queue are
  committed locally.
