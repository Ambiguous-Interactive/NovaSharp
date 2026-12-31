# Session 353 — shared host conformance in the Unity package sample

The Unity package's `IL2CPPSpotCheck` sample now runs the same canonical host
conformance scenarios as the .NET and Godot hosts instead of maintaining a
separate approximation.

## Change

- `IL2CPPSpotCheckRunner` calls `HostConformance.RunAll()` before the benchmark
  workload, fails with the first failing scenario's Lua version and detail, and
  reports `conformance=8/8` in the machine-readable
  `NOVASHARP_IL2CPP_SPOTCHECK PASS` line.
- Both `build-unity-package.sh` and `build-unity-package.ps1` copy
  `src/samples/NovaSharp.HostSamples/HostConformance.cs` into the generated
  package's `Samples~/IL2CPPSpotCheck` directory after copying the tracked
  sample template. Both scripts verify the packaged copy matches the canonical
  source and that `HostConformance.cs.meta` is present.
- Added the stable Unity `.meta` template, documented the injected source in
  the packaging guide, sample README, and host conformance/Unity integration
  guides.

## Validation

- `dotnet build /tmp/opencode/ns21check/ns21check.csproj -c Release` — shared
  conformance source compiles cleanly for `netstandard2.1` with no warnings.
- `bash scripts/packaging/build-unity-package.sh --output /tmp/opencode/unity-package-test` —
  package builds successfully and contains `HostConformance.cs` and its `.meta`;
  byte comparison confirms the packaged file matches the canonical source.
- PowerShell parser check for `build-unity-package.ps1` — parse OK.
- Markdown links, spelling, and CSharpier checks on changed files passed.

## Residual

- Unity Mono, IL2CPP, and WebGL player execution still requires a licensed
  Unity runner ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294));
  this change makes the packaged sample execute the shared scenario set when
  that runner is available.
