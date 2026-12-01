# Session 240 — protected-call CLR tail-call boundaries

## Scope

- Close the gameplay-visible protected-call gap in
  [#274](https://github.com/Ambiguous-Interactive/NovaSharp/issues/274):
  `pcall`/`xpcall` rejected CLR callbacks that return a `TailCallRequest` carrying
  a continuation or error handler.
- Keep the fix in the error-boundary path; no Lua-visible error text changed.
- Carry forward no in-progress branches: `main` was clean at `6c899b06` and no
  open pull requests existed.

## Issue inventory

`gh api --paginate "repos/Ambiguous-Interactive/NovaSharp/issues?state=open&per_page=100"`
returned 69 open issues (excluding pull requests). Page 2 of the same query
returned length 0, so pagination is exhausted even though the first page held
fewer than 100 entries. `gh pr list --state open` returned `[]`.

Gameplay-impact ranking used for this session: Lua-visible semantic and
error-boundary parity first (#274, #217, #169, #212), then corpus/tooling
defects (#266, #223), then quality-platform work that prevents regressions
(#271, #259, #261). #274 was the highest-impact issue that fits one session.

## Main CI baseline

`gh run list --branch main` showed the latest `main` commit `6c899b06` green for
Tests, CSharpier, Benchmarks, Pages, and NuGet audit. No main-branch RCA was
needed.

## Reproduction and root cause

The original issue text measured:

```lua
function tostring(v) return {} end
print(pcall(print, 1))
```

Reference Lua 5.1–5.3 errors on the **outer** `print` there, because the
unconditional override also breaks printing the pcall result. The recorded
expected `false 'tostring' must return a string to 'print'` only appears when
the override leaves non-number values alone:

```lua
local original = tostring
function tostring(v)
    if type(v) == 'number' then return {} end
    return original(v)
end
print(pcall(print, 1))
```

That corrected form already worked at `0ccf2fdf` and at `6c899b06`, so it was
not the pcall gap. The actual protected-call gap is the built-in `tostring`
target:

```lua
local value = setmetatable({}, { __tostring = function() return {} end })
return pcall(tostring, value)
```

`BasicModule.ToString` returns a `TailCallRequest` with a continuation that
validates the `__tostring` result. `ErrorHandlingModule.SetErrorHandlerStrategy`
treated any tail request with a continuation or error handler as unsupported and
raised:

```text
the function passed to pcall cannot be called directly by pcall. wrap in a script function instead.
```

Reference behavior measured with `lua5.1`–`lua5.5`:

| Call                                                  | 5.1                     | 5.2                     | 5.3–5.5                       |
| ----------------------------------------------------- | ----------------------- | ----------------------- | ----------------------------- |
| `pcall(tostring, good)` (`__tostring` returns string) | `true, "good"`          | `true, "good"`          | `true, "good"`                |
| `pcall(tostring, bad)` (`__tostring` returns table)   | `true, table: 0x...`    | `true, table: 0x...`    | `false, '__tostring' must return a string` |
| `xpcall(tostring, h, good)` (5.2+ extra args)         | error caught (no args)  | `true, "good"`          | `true, "good"`                |
| `xpcall(tostring, h, bad)`                            | error caught (no args)  | `true, table: 0x...`    | `false, h(error)`             |

Additional measured edge cases:

| Case | Reference Lua 5.2–5.5 |
| ---- | --------------------- |
| `coroutine.create(function() return pcall(pcall, function() coroutine.yield('pause') end) end)` | first resume `true, "pause"`, second resume `true, true` |
| `__tostring` calls `coroutine.yield` under `tostring`/`pcall(tostring, ...)` | yield is an error; the coroutine does not suspend |
| `xpcall(tostring, h, value)` where `__tostring` raises while holding a `<close>` local | handler runs before the close handler (`handler, close`) |

## Fix

`ErrorHandlingModule` now forwards every callback-owned tail request through the
VM with composed continuation/error-handler wrappers instead of completing it
synchronously:

- A callback continuation runs first and its result is wrapped with `pcall`'s
  `true` prefix. Continuation failures are turned into the version-correct
  `false, error` tuple (running an `xpcall` handler before any unwind).
- A callback-owned error handler runs first and its recovery result is wrapped
  with the protected call's success prefix; the callback's continuation is
  skipped, matching the callback's own tail-frame semantics.
- A callback-owned pre-unwind handler stays outermost; an enclosing `xpcall`
  handler is installed on the VM frame only when the callback has no error
  handler to catch the failure first.

Forwarding preserves coroutine suspension and Lua 5.4+ close ordering. The VM
now invokes a continuation attached to a CLR call frame, dispatches tail
requests returned by continuations, and carries a CLR frame's continuation and
error handler forward when its tail target returns another tail request.

`TailCallData.CannotYield` marks the `tostring` tail as a C-call boundary. The
VM now rejects a yield raised by the tail target or its continuation with
`CannotYield()` instead of suspending, matching reference Lua for direct
`tostring` and `pcall(tostring, ...)`. `ScriptExecutionContext.CompleteTailCall`
also rejects a returned `YieldRequest` instead of handing it to a pending
continuation, closing the same gap for the synchronous `print` completion path.
`YieldRequest` returned directly by the protected callback still raises the
existing direct-call error.

## Coverage

- `PcallCompletesClrTailCallWithContinuation` and
  `PcallCompletesCallbackViewTailCallWithContinuation` replace the tests that
  asserted the old rejection and now assert the completed result.
- `PcallCompletesBuiltInTostringTailCall`,
  `PcallCatchesBuiltInTostringContinuationError`,
  `XpcallCompletesBuiltInTostringTailCall`, and
  `XpcallHandlesBuiltInTostringContinuationError` cover the real built-in path
  across Lua 5.1–5.5, including the version-specific `__tostring` result rules.
- `PcallCompletesNestedPcallTailCall` covers a protected callback whose own
  tail request carries both a continuation and an error handler, proving the
  inner pcall handler and continuation run inside the outer protection.
- `PcallUsesCallbackOwnedTailErrorHandler` covers a callback-owned tail error
  handler that recovers; `pcall` wraps the recovered value with `true`.
- `PcallAllowsNestedProtectedCallToYield` proves nested `pcall(pcall, ...)`
  tail calls suspend and resume instead of completing synchronously.
- `PcallTostringRejectsMetamethodYield`, `TostringRejectsMetamethodYield`, and
  `TostringRejectsCallableMetamethodYield` prove a yield from `__tostring`
  (including a callable-table metamethod) is reported as an error rather than
  suspending the coroutine.
- `XpcallRunsHandlerBeforeClosingTailTargetFrames` proves a Lua 5.4+ `xpcall`
  handler runs before a `<close>` variable in the failing `__tostring` frame.
- `PcallCompletesTailRequestFromCallbackContinuation` covers a tail request
  returned by a callback-owned continuation.
- `PcallPreservesContinuationThroughClrTailChain` covers a CLR tail target that
  returns another tail request; the owner continuation and protected prefix are
  preserved.
- `PcallAllowsCallbackContinuationTailToYield` covers a continuation-returned
  tail that suspends the coroutine and resumes through the protected
  continuation.
- `PcallCatchesFailingCallbackOwnedTailErrorHandler` covers a failing callback
  error handler, including the outer `xpcall` handler after the failure.
- `PcallCompletesTailRequestFromCallbackErrorHandler` covers a callback-owned
  error handler that recovers through a tail request.
- `PcallPreservesContinuationThroughClrTailErrorHandler` covers an inner tail
  error handler that recovers before the outer continuation runs.
- `TostringRejectsClrTailChainYield` covers the non-yieldable boundary carried
  through a CLR tail chain.
- `XpcallKeepsExplicitNilHandlerAfterPreUnwindHandler` covers the Lua 5.1/5.2
  explicit-nil handler when a callback pre-unwind handler is composed.
- `XpcallComposesCallbackPreUnwindHandler` covers composing a callback pre-unwind
  handler with the enclosing `xpcall` handler.
- `PcallCatchesClrCallbackErrorAfterNestedLuaCall` keeps the corrected
  #274-style overridden-`tostring`/`print` case as a regression.
- Synthetic fixtures that require host-injected `tailing` globals are marked
  NovaSharp-only so they are not counted as meaningful reference comparisons.
- Fixtures were regenerated for every new and renamed test; the corpus
  extractor and metadata checks are clean.

## Verification

- `./scripts/build/quick.sh --all` — clean build, 0 warnings, 0 errors.
- `./scripts/test/quick.sh --full` — 16,541 passed, 0 failed.
- Focused: `ErrorHandlingModule` 274/274, `TableIteratorMetamethods` 30/30,
  `PairsMetamethodCanYieldStartingInLua54` 4/4,
  `CallbackCannotForwardChildAutoYield` 5/5, `Coroutine` 871/871.
- Lua fixture comparison over the full corpus against reference Lua:
  5.1 match 1045 / both-error 237 / mismatch 0; 5.2 match 835 / both-error 179 /
  mismatch 0; 5.3 match 1019 / both-error 293 / mismatch 0; 5.4 match 1139 /
  both-error 302 / mismatch 2 (pre-existing fixtures, reproduced with the
  `0ccf2fdf` runner); 5.5 match 1192 / both-error 314 / mismatch 0.
- `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py` regenerated the
  corpus and manifest.
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `dotnet tool run csharpier check .` — clean.

## Follow-ups

- [#274](https://github.com/Ambiguous-Interactive/NovaSharp/issues/274) is
  covered by this change; the issue text needs the corrected reproduction
  recorded in the pull request.
- [#217](https://github.com/Ambiguous-Interactive/NovaSharp/issues/217) still
  tracks protected calls to `coroutine.yield`; the forwarded no-continuation
  tail path preserves the current yield behavior.
- [#271](https://github.com/Ambiguous-Interactive/NovaSharp/issues/271),
  [#259](https://github.com/Ambiguous-Interactive/NovaSharp/issues/259), and
  [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261) remain
  the next quality-platform Wave 1 slices.
