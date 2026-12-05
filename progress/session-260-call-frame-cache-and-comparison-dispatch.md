# Session 260 — Lock-free call-frame cache and inline comparison coercion

Issues: [#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108),
[#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307),
[#95](https://github.com/Ambiguous-Interactive/NovaSharp/issues/95).

## Inventory and baseline

`gh api 'repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100&page=N'`
returned 74 issues on page 1 and none on page 2, so pagination is exhausted.
There were no open pull requests, and `main` at `0bf52aba` (the squash of #312)
was green for Tests, Benchmarks, CSharpier, and Pages. The session objective
ranks API surface, Unity compatibility, and performance ahead of Lua-spec work;
the A5 call-throughput gate is the largest measured gap in that set.

## Measurement finding

Sessions 256–258 timed probes pinned to one core. With one core the tiered JIT's
background compiler is starved by the busy VM thread, so every opcode helper that
`ProcessingLoopCore` calls (`ExecEnter`, `ExecIncr`, `ExecJFor`, `ReturnCallFrame`,
…) stays at Tier0: `DOTNET_JitDisasmSummary` for a one-core run listed **zero**
Tier1 methods. An empty 31,000-iteration `for` loop measured 3.7 ms pinned to one
core and 0.83 ms on two. The fib/Hanoi absolute numbers were therefore mostly
Tier0 helper cost, and relative bisects inside that noise (Session 258's "the
retention lock moves `fib(30)` by at most ~1%") were not reliable.
`docs/Performance.md` now documents a tiering-safe probe protocol: at least two
cores and a one-second warm-up, or `DOTNET_TieredCompilation=0` for a
deterministic fully optimized A/B.

Re-measured with that protocol, removing the per-call atomics from the frame
cache alone moved `fib(30)` by ~7%, not ~1%.

## Slice

- **Owner-held call-frame cache.** `RentCallFrame` and `ReturnCallFrame` paid a
  `CompareExchange` plus an `Exchange` on every rent and a `SpinLock` on every
  return so that `LuaEngine.TrimMemory` could drain the cache from any thread.
  The cache is now held by a state word (idle / executing / trimming) that the
  executing thread claims once per outermost `EnterProcessor` and releases in
  `LeaveProcessor`, so rent and return are plain array operations. Trims stay
  safe from any thread: an idle processor (including a suspended coroutine) is
  drained immediately by the trimmer, the executing thread drains its own cache
  directly (for example from a host callback), and a trim from another thread
  while the processor executes leaves a request that the owner honors at its
  next frame return or when its outermost entry leaves. Full fences on both the
  request and the release close the race where the owner goes idle just as a
  trimmer leaves its request. Memory statistics read only the count (never a
  frame), as before. Recycling a dead coroutine's processor claims the cache
  before moving it. The claim and thread ownership follow their own entry count,
  so a host `IDebugger` that re-enters from `SignalExecutionEnded` (after
  `_executionNesting` already reached zero) cannot release them while the outer
  leave is still running, and the trimming claims (trim and coroutine recycle) run inside `finally`,
  so a Unity Mono thread abort cannot leave the cache stuck mid-trim.
- **Inline comparison coercion.** `ByteCode.EmitOperator` follows every `==`/`<`
  with `ToBool` and every `<=` with `CNot` (a marker for the reversed-`__lt`
  fallback). Only metamethod results need either. Comparisons decided without a
  metamethod (numbers, strings, identity, mixed types) now push the final
  boolean and resume after the coercion instead of dispatching it. Metamethod
  results still run the coercion. With a debugger attached, the coercion stays a
  separate instruction so bytecode stepping is unchanged. Skipped coercions are
  no longer charged to the sandbox instruction budget or the auto-yield counter;
  no test pinned exact counts across a comparison.

No Lua-visible behavior changed.

## Measurements

Same host, interleaved `main` (`0bf52aba`) and branch builds of one probe,
pinned to cores 2–3, `DOTNET_TieredCompilation=0`, best of 3 × 3 rounds:

| Scenario | `main` | Branch | Delta |
| --- | ---: | ---: | ---: |
| `fib(30)` | 389.2 ms | 353.9 ms | -9.1% |
| 1,000 × `move(4)` Hanoi | 5,795 µs | 5,517 µs | -4.8% |
| EightQueens | 1,078 µs | 948 µs | -12.1% |
| BinaryTrees | 19,741 µs | 18,586 µs | -5.9% |
| NumericLoops | 1,053 µs | 1,014 µs | -3.7% |
| SpectralNorm | 16,144 µs | 15,826 µs | -2.0% |
| CoroutinePingPong | 211.6 µs | 207.3 µs | -2.0% |
| TableIntFillIter | 607.5 µs | 602.6 µs | -0.8% |
| NBody | 1,749 µs | 1,753 µs | +0.2% (noise) |
| TableMutation | 45.2 µs | 45.2 µs | 0.0% |

Default tiered JIT with a 3 s warm-up, same pinning, interleaved best of 3:
`fib(30)` -8.2%, Hanoi -10.3%, EightQueens -10.0%. In the same session the branch
measured `fib(30)` 331.9 ms vs NLua 56.8 ms (5.8x), Hanoi 5.24 ms vs 0.75 ms
(7.0x), and EightQueens 814 µs vs 154 µs (5.3x). Allocation figures are unchanged
(fib/Hanoi 160 B per run, the probe's own overhead). The earlier frame-cache-only
build measured about -7% on `fib(30)` under the same deterministic protocol; the
comparison change accounts for the rest and for most of the EightQueens gain.

## Verification

- Reference Lua 5.1–5.5 accepted every new fixture (`ComparisonsProduceBooleans`,
  the three cross-thread/re-entry call-frame fixtures).
- `DebuggerReentryAfterExecutionEndsKeepsProcessorHeldUntilLastLeave` fails on its
  trim-request assertion with the old release condition and passes with the
  entry-count fix.
- Full `./scripts/test/quick.sh --full`: 16,930/16,930 passed. Re-run after the
  final test-hook and XML-doc edits: CallStackItemPool 32, ComparisonResult 10,
  ProcessorCoreLifecycle 44, Sandbox 516, Coroutine 928, and Debugger 57 tests
  passed.
- Lua corpus, enforced comparison: 5.1, 5.2, 5.3, and 5.5 have 0 mismatches.
  5.4 reports 2 mismatches, both caused by the devcontainer's Lua 5.4.4 failing
  the fixtures' own assertions where CI's pinned 5.4.7 passes
  ([#315](https://github.com/Ambiguous-Interactive/NovaSharp/issues/315)).
  NovaSharp exits 0 on both.
- `./scripts/build/quick.sh` (0 warnings), `dotnet tool run csharpier check .`,
  `bash scripts/packaging/build-unity-package.sh`,
  `python3 scripts/quality/test_build_gates.py` (15 tests),
  `tools/test_lua_fixture_metadata.py`, PLAN hygiene, and Markdown links/format
  all pass.
- Independent adversarial review (two passes) found no correctness defect in
  the comparison skip. In the frame cache it found a host-debugger re-entry
  window and `Thread.Abort` gaps, both fixed (the re-entry fix is tested; the abort hardening cannot be exercised on .NET Core, which has no `Thread.Abort`). It confirmed
  instruction counts as host-visible, now documented on
  `SandboxOptions.MaxInstructions` and `Coroutine.AutoYieldCounter`.

## Development snags fixed

- **Stale SDK in hooks.** This devcontainer image predates the .NET 10 pin, so `/usr/bin/dotnet` has only 9.0 SDKs. Git hooks then failed with "A compatible .NET SDK was not found", and pre-push reported it as a CSharpier formatting failure. `scripts/dev/check-dotnet-sdk.sh` now runs before any `dotnet` command in both hooks. It names the installed SDKs and the fix: rebuild the container, or put `$HOME/.dotnet` first on `PATH`.
- **Markdown checks walked ignored worktrees.** `format_markdown.py --all` walked the filesystem and checked a gitignored baseline worktree under `scratch/`, which blocked the push. Directory walks now include only tracked and untracked-but-not-ignored files, and fall back to the plain walk outside a git checkout. Unit-tested in `scripts/ci/test_format_markdown.py`.
- **Lint scanned ignored scratch copies.** `scripts/lint/check-platform-testhooks.py` walked the filesystem and failed locally on old session copies under the gitignored `scratch/`. It now scans git-visible files, with the same fallback.
- **Comparison failures were not named.** An enforced `compare-lua-outputs.py` failure printed only counts. It now lists up to 20 mismatch, lua-only, nova-only, and missing-output fixtures with both exit codes.
- Filed rather than fixed:
  - Devcontainer Lua 5.4.4 vs CI's 5.4.7: [#315](https://github.com/Ambiguous-Interactive/NovaSharp/issues/315).
  - The corpus extractor keeps a stale fixture and writes `_1` when a test's inline snippet changes: [#317](https://github.com/Ambiguous-Interactive/NovaSharp/issues/317).
  - Host callbacks are not detected as injected globals: [#99](https://github.com/Ambiguous-Interactive/NovaSharp/issues/99).

## Remaining

- [#314](https://github.com/Ambiguous-Interactive/NovaSharp/issues/314):
  empty block scopes and numeric-for loop control (~27 ns per empty iteration
  vs ~3 ns in NLua; eliding `ENTER`/`LEAVE` alone measured -19%).
- [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307):
  hot/cold or depth-owned frames; re-bisect `CallStackItem.Reset` under the
  tiering-safe protocol first.
- [#315](https://github.com/Ambiguous-Interactive/NovaSharp/issues/315):
  pin reference Lua 5.4.7 in the devcontainer.
- [#318](https://github.com/Ambiguous-Interactive/NovaSharp/issues/318): a
  thread abort between `EnterProcessor` returning and the caller's `try` still
  strands both thread ownership (pre-existing) and the cache claim. PR review
  narrowed the claim itself to one abort-deferred step; the caller gap remains.
- PR review also found two gaps, now fixed:
  - Recycling a coroutine processor now honors a trim request left while its
    cache was claimed.
  - The bytecode-stepping test now asserts that coercions directly after
    built-in comparisons are visited. It fails if they are skipped under a
    debugger.
- Pre-existing, noted by review: `RecycleCoroutine` on one thread can race a
  `Close()` of the same dead coroutine on another. Both already touched
  `_executionStack` without a guard before this change, so it stays out of
  scope here.
- API surface (B5/B6 convergence, Hardwire retirement) and Unity runtime
  evidence (#294) were not attempted: neither fits one session, and the latter
  needs a Unity player.
