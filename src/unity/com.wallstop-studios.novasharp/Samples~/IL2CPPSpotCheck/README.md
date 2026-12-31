# IL2CPP Spot Check

This sample is a minimal Unity player smoke test for NovaSharp's Unity and IL2CPP path. The scene contains one `IL2CPPSpotCheckRunner` component that:

- runs the shared host-conformance scenarios from `HostConformance.cs` across Lua 5.1–5.5 and reports `conformance=8/8` (the package build injects the canonical `src/samples/NovaSharp.HostSamples/HostConformance.cs` file);
- compiles a small Lua chunk once;
- warms the call path;
- times pure Lua calls, table mutation, and a simple Lua-to-CLR callback;
- binds the `[LuaObject]` type `SpotCheckCounter` through the package's source generator, calls it with method syntax (`spot_counter:add(2)`), and reports its total as `generated=42`;
- supplies a host standard output stream, runs the limited-platform stdio-only `io` table (`io.write`/`io.flush`, `io.type(io.stdout)`), verifies `io.open`/`io.popen`/`io.tmpfile` stay absent, and reports `stdio=ok`;
- writes one machine-readable player-log line beginning with `NOVASHARP_IL2CPP_SPOTCHECK PASS` or `NOVASHARP_IL2CPP_SPOTCHECK FAIL`.

Build the scene with IL2CPP and inspect the player log for the pass line. A fail line includes single-line exception type and message fields. The timing is a stopwatch smoke signal, not a BenchmarkDotNet-quality performance gate.

The generated-interop check needs Unity 6 or later, whose compiler loads the package's Roslyn 4.3 source generator. Earlier editors compile the sample without it (`UNITY_6000_0_OR_NEWER` guards `SpotCheckCounter` and the check) and report `generated=unsupported`.
