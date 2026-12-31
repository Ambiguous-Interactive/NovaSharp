# Session 356 — facade API contract alignment

Base revision: `efdd63c1`.

## Scope

Completed the first `Now` item in [`PLAN.md`](../PLAN.md): aligned the public
facade baseline, the human-readable [Host API](../docs/HostApi.md) contract, and
the .NET/Godot host samples.

- Added the two public facade types missing from the Host API map:
  `LuaCallback` and `LuaCoreModules`.
- Added a full Host API member reference for every public facade type and member
  recorded in `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, including
  previously undocumented members such as `LuaException.InstructionPointer`,
  `LuaMemoryStatistics.RetainedPoolCount`, the provider interfaces, memory
  trimming, coroutine controls, and the generated-interop runtime hooks.
- Added `FacadeContractTests` to `scripts/quality/test_build_gates.py` with
  positive controls. The tests fail when the baseline and Host API map/reference
  drift, when a declared member is missing from its type's own reference entry
  (including constructors, indexers, operators, and removal records), when a
  documented `Type.Member` reference is not in the baseline, when a reference
  entry names an unknown type, a removed member (including special labels such
  as indexers), or a signature type outside that type's baseline signatures,
  when a .NET/shared/Godot sample uses an implementation namespace or omits the
  root `NovaSharp` qualification (ignoring comments and string text while still
  scanning interpolated and raw-interpolated expressions, resolving namespace
  aliases, and accounting for project-level global imports and aliases), or
  when a sample assembly becomes an internals friend
  through any runtime source attribute or project item in qualified,
  attribute-suffix, strong-named, or single-quoted XML forms. Member coverage
  matches backticked member claims rather than arbitrary type mentions in the
  same entry.
- Documented the gate in the Host API, build-gates guide, and quality scripts
  README. No public member was removed and no legacy alias or obsolete public
  member remains; every baseline member is now documented.
- Removed the completed item from [`PLAN.md`](../PLAN.md).

## Validation

- `python3 scripts/quality/test_build_gates.py` — 24 tests passed, including 8
  new `FacadeContractTests` cases.
- `./scripts/build/quick.sh` — passed, 0 warnings, 0 errors.
- `./scripts/test/quick.sh` — 16,569 passed, 0 failed.
- `dotnet run --project src/samples/WallstopStudios.NovaSharp.B0Samples/WallstopStudios.NovaSharp.B0Samples.csproj -c Release --no-build`
  — all eight shared conformance scenarios passed for Lua 5.1–5.5.
- `dotnet build src/samples/NovaSharp.GodotHost/NovaSharp.GodotHost.csproj -c Release`
  — passed, 0 warnings, 0 errors.
- Markdown format and link checks, spelling audit, documentation audit, PLAN
  hygiene tests, and `bash ./scripts/dev/pre-commit.sh` passed.

## Residual gates

- Unity Mono, IL2CPP, and WebGL player evidence and Godot editor/export
  execution remain gated on their external runners, as recorded in
  [`docs/HostConformance.md`](../docs/HostConformance.md). No runtime, compiler,
  interop, or Lua behavior changed in this slice, so Lua reference comparison
  is not applicable.
