# Session 257 — Clear manually populated call-frame scopes

Follow-up to the adversarial review of
[#306](https://github.com/Ambiguous-Interactive/NovaSharp/pull/306) and issue
[#108](https://github.com/Ambiguous-Interactive/NovaSharp/issues/108).

## Finding

The 24-byte `LuaValue` slice added a high-water `LocalScopeClearCount` so normal
calls no longer clear an entire rented local-scope array. The count was only set
inside `ExecBeginFn`. Internal code and tests that construct a `CallStackItem`
with a populated `LocalScope` but never execute `BeginFn` therefore reset
nothing, while `CallStackItemPool.Return` still published the frame for reuse.

Reproduced with a friend-assembly probe before the fix:

```text
pool: same=True active=True value=secret
lua:  debug.getlocal(1,1) returns: x secret
```

The frame was then rented by a Lua call, and `debug.getlocal` observed the stale
active slot. This is not reachable through the public Lua or host API in #306,
but it violates the `CallStackItem.Reset` contract and can leak Lua values
between tests or future internal pool consumers.

## Fix

- `LocalScopeClearCount` now defaults to `-1` for a frame that has not run
  `BeginFn`.
- `Reset` clears the entire scope when the count is negative, and keeps the
  high-water clear for function frames. `BeginFn` turns `-1` into the function's
  slot count (including the valid zero-local case).
- Added `ResetClearsManuallyPopulatedScopeWhenNoBeginFnRan` for the reset
  contract, `ManualFrameResetKeepsDebugLocalsNil` for the pool + Lua
  `debug.getlocal` injection path, and
  `DebugGetLocalReportsInScopeNilLocal` for a reference-valid executable fixture
  that prints and returns the in-scope local name/value.

The normalized call path is unchanged: normal functions still clear only the
used prefix and the measured `fib(30)` / Hanoi times are unchanged.

## Verification

- Friend-assembly probe against the fix branch:
  `same=True active=False value=nil`; `debug.getlocal(1,1) returns: x nil`.
- `./scripts/test/quick.sh` — **16,869 passed, 0 failed**.
- Focused `CallStackItemPool` — 20/20.
- Same-host pinned CPU probe: `fib(30)` 376.7–377.2 ms, 1,000 × `move(4)`
  Hanoi 5.37–5.40 ms; unchanged from #306.
- Lua corpus:
  - 5.1: 1,075 match / 237 both-error / 0 mismatch; the same two `DoFile*`
    signatures differ only by the worktree root (issue #165).
  - 5.2: 865 / 179 / 0
  - 5.3: 1,052 / 293 / 0
  - 5.4: 1,174 / 302 / 2 — the two pre-existing mismatches reproduce on
    unmodified `main`.
  - 5.5: 1,227 / 314 / 0
  The new `DebugGetLocalReportsInScopeNilLocal` fixture prints `x nil` under
  reference Lua 5.1–5.5 and NovaSharp, with exit code 0.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- `dotnet tool run csharpier check .` and `bash ./scripts/dev/pre-commit.sh` —
  clean.

## Follow-ups

- [#307](https://github.com/Ambiguous-Interactive/NovaSharp/issues/307) tracks
  the next frame-layout experiment. Its IL2CPP spot check should include float,
  `-0.0`, and NaN payload round trips for the compact `LuaValue`.
- [#308](https://github.com/Ambiguous-Interactive/NovaSharp/issues/308) tracks
  the pre-existing `string.unpack("j")` integer-subtype loss found by the same
  review; it is not caused by #306.
