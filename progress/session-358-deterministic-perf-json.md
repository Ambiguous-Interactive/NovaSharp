# Session 358 — deterministic benchmark result serialization

Base revision: `df9511c4`. Follow-up fix for the scheduled `Instruction Count`
lane after #534 raised the cross-run native budget tolerance.

## Root cause

Dispatching `Instruction Count` (`53011655407`) against the accepted baseline
still failed the same-run A/B native gate for `EightQueens`: candidate native
delta `+1.2472%` exceeded the `1.0000%` gate. The report's uploaded profiles
showed native counts were bimodal by roughly `0.52%–0.61%` across repeated runs
of the same binary: in the high mode the JIT compiled four additional
`System.Collections.Concurrent.ConcurrentDictionary<(object,object,object),object>`
methods (`GrowTable`, `GetCountNoLocks`, `AcquirePostFirstLock`, `ReleaseLocks`)
from `System.Text.Json.Serialization.Metadata.ReflectionEmitCachingMemberAccessor`.
All four baseline runs landed in the low mode while the candidate run landed in
the high mode, so the `#531` native delta (`~0.73%`) plus the `~0.52%` mode
switch exceeded the 1% gate.

## Change

- Replaced reflection-based `JsonSerializer.Serialize(result, SerializerOptions)`
  in `WallstopStudios.NovaSharp.PerfScenarios` with a source-generated
  `ScenarioJsonContext` (`JsonSourceGenerationOptions` camelCase) in
  `src/tooling/WallstopStudios.NovaSharp.PerfScenarios/Program.cs`.
- The serialized result JSON is byte-for-byte identical to the previous output
  modulo timing values, and `--print-workload-hash` still returns the same
  digest (`B329D018...` for `ExecIncr`), so output digests and provenance remain
  compatible.
- Documented the deterministic serialization protocol in
  [`docs/performance/noise-floor.md`](../docs/performance/noise-floor.md) and
  [`scripts/benchmarks/README.md`](../scripts/benchmarks/README.md).

## Validation

- Local pinned-runtime profiles of the updated `ExecIncr` runner: native
  `1,408,040,059` vs `1,408,037,903` (difference `0.00015%`), with no
  `ReflectionEmitCachingMemberAccessor`/`ConcurrentDictionary` growth JIT.
- Local `EightQueens` profile: portable result JSON unchanged and workload hash
  `3BE2203B...`; native `1,543,008,971` and quiet `7,407,704`, both below the
  old-runner baseline and candidate values.
- `python3 scripts/benchmarks/performance-budget.py --self-test`,
  `instruction-deltas.py --self-test`, `check-allocation-budget.py --self-test`,
  `count-instructions.py --self-test`, and `ab-arms.py --self-test` — passed.
- `./scripts/build/quick.sh --all` and `./scripts/test/quick.sh` — passed.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- PR CI and post-merge `Instruction Count` dispatch — recorded on the pull
  request.
