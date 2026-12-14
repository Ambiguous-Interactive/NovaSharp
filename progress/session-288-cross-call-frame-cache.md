# Session 288 — cross-call frame-cache reuse and single-reset pool drains

Advances Phase A5 ([#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108))
with a call-path allocation-free/lifecycle improvement for repeated host calls.
No Lua-visible behavior, host API, bytecode, allocation layout, or Unity payload
surface changed.

## Backlog and CI review

- Open issues: 126 across two pages (100 + 26; page 3 returned 0). No open pull
  requests. `main` CI was green at `418062b0` (CSharpier, Tests, Benchmarks,
  Pages, Dependabot).
- Highest gameplay-impact issues remain the host-process crashes and semantic
  divergences: recursive `__tostring` through `string.format`
  ([#393](https://github.com/Ambiguous-Interactive/NovaSharp/issues/393)),
  non-callable `__tostring` escaping `pcall`
  ([#392](https://github.com/Ambiguous-Interactive/NovaSharp/issues/392)),
  `__mode` weak tables ([#415](https://github.com/Ambiguous-Interactive/NovaSharp/issues/415)),
  table-constructor evaluation order
  ([#382](https://github.com/Ambiguous-Interactive/NovaSharp/issues/382)), the
  CLI abort ([#374](https://github.com/Ambiguous-Interactive/NovaSharp/issues/374)),
  and the `io.open` mode matrix ([#362](https://github.com/Ambiguous-Interactive/NovaSharp/issues/362)).
  They stay queued behind the active A5 performance lane.

## Profile and change

The deterministic OneResultCall profile attributed 1.7M instructions to
`CallStackItem.Reset`, 1.6M to `CallStackItemPool.Rent`/`Return`, and 135k to
`DrainHeldCallFrameCache`. Two causes:

1. `ReturnCallFrame` drained the processor-local spare-frame cache whenever the
   execution stack became empty, i.e. after every top-level host call. Repeated
   `LuaFunction.Call`/`engine.Run` calls bounced both frames through the
   process-wide pool's spin lock on every call.
2. Frames cached locally were already reset by `CallStackItem.Reset`, then
   reset a second time when the cache was drained into `CallStackItemPool`.

Changes:

- `Processor.ReturnCallFrame` now keeps the main processor's bounded local cache
  across top-level host calls. Frames stay reset while cached, remain counted in
  `Processor` memory statistics, and are drained by `TrimRetainedCallFrames`
  (every explicit `TrimMemory` level and cross-thread trim requests). Coroutine
  processors drain at their dead boundary in `ResumeCoroutine`/`CloseCoroutine`
  so finished coroutine handles cannot retain spare frames.
- `CallStackItemPool.ReturnAlreadyReset` (internal) publishes an already-reset
  frame without calling `CallStackItem.Reset` a second time.
  `DrainHeldCallFrameCache` and the recycle handoff drain use it; public
  `CallStackItemPool.Return` still resets frames on entry.
- `DetachCallFrameCache` now returns any displaced frames to the shared pool
  while holding its cache claim instead of handing them to the replacement
  processor, removing the trim/handoff ownership transfer window.
- `Processor.RecycleCoroutine` acquires the dead processor's cache state through
  the same interlocked handshake as trim/entry: a concurrent finalization on
  another thread releases the cache before recycling proceeds, while a same-thread
  recycle from inside the execution-end callback is rejected with
  `InvalidOperationException`.
- `Script.TrimMemory` drains processor spare-frame caches for every trim level;
  its `LuaMemoryTrimLevel.Idle`, `LuaEngine.TrimMemory`, retention-research, and
  progress contracts now match that behavior.

## Regression coverage

- New five-version test
  `CallStackItemPoolReuseTUnitTests.TopLevelCallsRetainReusableFramesUntilTrimmed`
  asserts a top-level call leaves reusable frames in the processor cache, repeated
  host calls reuse the same cache count without touching the shared pool, `Idle`
  trim moves the frames to the shared pool, the drain path exercises
  `ReturnAlreadyReset` and yields clean frame fields/local scopes when rented
  again, `Critical` trim lowers retained bytes, and calls continue to work
  afterwards. The warmup retention assertion is red on the old stack-empty drain.
- New extracted fixtures
  `CallStackItemPoolReuseTUnitTests/TopLevelCallsRetainReusableFramesUntilTrimmed.lua`
  (self-testing local arithmetic plus a reusable global `compute` function) and
  `FinishedCoroutineDrainsSpareFrames.lua` match reference Lua 5.1–5.5.
- New five-version test `FinishedCoroutineDrainsSpareFrames` covers normal
  completion, uncaught Lua error death, and `Close()` of a suspended coroutine
  with nested call frames; it asserts spared frames are retained while suspended,
  all three Dead boundaries drain the cache, and recycling during the execution
  end callback is rejected before a successful post-close recycle.
- Existing lifecycle, trim, concurrency, allocation-baseline, and Lua corpus
  suites cover frame reuse isolation, retained scope clearing, coroutine trim,
  and the zero-allocation call gates.

## Evidence

### Deterministic instruction counts

Saved-arm callgrind run (`scripts/benchmarks/instruction-deltas.py --enforce`,
four baseline runs and one candidate run per scenario, identical output digests):

| Scenario | Baseline quiet median | Candidate quiet median | Quiet delta | Total delta | Native delta | Outputs | Gate |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- |
| `ExecIncr` | 12,764,135 | 12,749,527 | −0.114% | −0.128% | −0.227% | equal | **PASS** |
| `OneResultCall` | 21,358,479 | 18,392,794 | **−13.885%** | **−13.712%** | +0.244% | equal | **IMPROVEMENT** |
| `CoroutineResume` | 17,408,494 | 17,404,249 | −0.024% | −0.170% | −0.213% | equal | **PASS** |
| `TableGetSet` | 42,538,773 | 42,480,773 | −0.136% | −0.130% | −0.200% | equal | **PASS** |

The `OneResultCall` quiet-sum reduction is 2,965,685 instructions. The largest
removed methods are `CallStackItem.Reset` (−1,081,344),
`CallStackItemPool.Return` (−884,954), `CallStackItemPool.Rent` (−770,048),
`DrainHeldCallFrameCache` (−135,208), and `GetRetainedLocalScopeBytes`
(−106,522); all three host-call scenarios show smaller frame-pool wins, and
`CoroutineResume` stays within the noise gate.

### Timed paired A/B

Saved-arm `ab-arms.py` runs (`--changing`, `OneResultCall --iterations 32768`,
opposite orders, alternating saved binaries, outputs equal, no busy/CPU flags):

| Round | Order | B won pairs | Pair minimum | Pair median |
| --- | --- | ---: | ---: | ---: |
| `s288-final2-r1` | `ABABBABA` | 4/4 | +25.4% | +24.7% |
| `s288-final2-r2` | `BABAABAB` | 4/4 | +24.5% | +22.6% |

`ab-arms.py verdict --changing` reported **qualifies** (last round minimum and
median both above 3%, and B won every pair in both opposite orders).

### Review hardening

- Coroutine processors drain spare frames in the `ResumeCoroutine` and
  `CloseCoroutine` dead-state boundaries; `FinishedCoroutineDrainsSpareFrames`
  pins normal, error, and close death paths plus the recycle guard.
- `Script.TrimMemory` drains processor caches at every level, including `Idle`,
  and the `LuaMemoryTrimLevel.Idle`, `LuaEngine.TrimMemory`, and
  retention-research contracts were updated.
- `DetachCallFrameCache` always drains displaced frames to the shared pool under
  its cache claim, and `Processor.RecycleCoroutine` synchronizes with finalization
  through the cache-state handshake (waiting for another thread, rejecting
  same-thread reentry from the execution-end callback).
- `ReturnAlreadyReset` documents its exclusive-ownership/reset precondition, and
  the top-level-call test rents drained frames from the shared pool to verify
  their state is clean. That test is unconditionally `[NotInParallel]` because
  it asserts exact process-wide pool counts.
- Fixtures were made self-testing and the manifest/source lines, progress counts,
  and trim-level wording were regenerated after review.

### Validation

- `./scripts/test/quick.sh --full -c CallStackItemPoolReuse` — 47/47 passed
  (including both new five-version tests).
- `./scripts/test/quick.sh --full` — 17,172 passed, 0 failed, 0 skipped.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` — corpus
  regenerated to 2,233 snippets with the two new fixtures.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- Both new fixtures were executed by reference `lua5.1`–`lua5.5`:
  `TopLevelCallsRetainReusableFramesUntilTrimmed` returns 42, and
  `FinishedCoroutineDrainsSpareFrames` self-tests normal, error, and suspended
  coroutine paths and returns 1.
- `python3 scripts/lint/check-vm-hotpath-allocations.py` — clean (12
  allowlisted patterns).
- `python3 scripts/lint/check-suppressions.py`, `check-plan-hygiene.py` — clean.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 UPM package
  built with the unchanged runtime payload.
- `bash ./scripts/dev/pre-commit.sh` — passed.
- Final deterministic instruction-count run with the review-hardened candidate:
  all four scenarios passed, outputs equal, `OneResultCall` **−13.885%** quiet
  sum; timed A/B confirms +24.7% / +22.6% pair-median savings across both
  orders.

## Residual

- Deep call stacks above the 32-frame local cache bound still rent/return through
  the process-wide `CallStackItemPool`; that bound is unchanged.
- The plain dispatch loop's instruction fetch remains the largest single
  deterministic cost; `PLAN.md` records it as the next A5 evaluation with the
  instruction-count harness.
- Coroutine creation still allocates the processor at 592 B/op; the A5 exit
  target remains near-zero coroutine create/resume.
