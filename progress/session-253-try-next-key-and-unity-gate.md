# Session 253 — TryNextKey API and PR Unity package gate

Issues: [#203](https://github.com/Ambiguous-Interactive/NovaSharp/issues/203),
[#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. PR
[#297](https://github.com/Ambiguous-Interactive/NovaSharp/pull/297) was the only
open pull request; it carried the shared preallocated call-frame stack from
session 251. Its macOS test lane and the Lua comparison report completed green,
CodeRabbit had approved, and the branch merged as `a15525ff`. Main CI was green
for Tests, Benchmarks, CSharpier, and Pages on that commit.

Gameplay-impact ranking keeps Lua-visible semantics first, then host traversal
API shape, then Unity package validation. Issue #203 was the smallest
falsifiable API + performance slice available without weakening Lua behavior.

## Slice

- Replaced the nullable `Table.NextKey` return with the internal
  `TryNextKey(LuaValue, out TablePair)` contract. The three Lua states remain
  distinct: an invalid cursor returns `false`, an exhausted traversal returns
  `true` with `TablePair.Nil`, and a live pair returns `true`.
- Added the public facade `LuaTable.TryGetNext(LuaValue key, out LuaValue
  nextKey, out LuaValue value)` so host traversal no longer depends on the
  legacy nullable `Table` surface or a snapshot allocation.
- Updated `next`, Lua 5.1 `table.foreach`, and the internal table tests to the
  boolean contract, and removed `Table.NextKey` from the shipped public API.
- `next` now fills a processor-owned borrowed pair from
  `Processor.BorrowTuple(2)` instead of allocating a two-element tuple array per
  call. Escaping pairs are copied by the existing direct-call, return, vararg,
  constructor, coroutine, and protected-call boundaries.
- Added a PR CI job that builds the netstandard2.1 Unity package and uploads it,
  closing the gap where the UPM package was only built during publishing.

No Lua-visible behavior changed. The borrowed pair reuses the same
processor-owned tuple lease already used by coroutine resume values and is
copied at every escaping boundary.

## Measurements

`next` traversal probe (384-entry table, 200 full traversals, 153,600 `next`
calls per run, same process, best-of-five, Linux x64):

| Metric | Before | After |
| --- | ---: | ---: |
| Allocated bytes per run | 13,703,288 B | 168,888 B |
| Best elapsed time | 56.4–57.6 ms | 56.4–60.0 ms |

BenchmarkDotNet `TableNextTraversal` on the rebased base (`f0981266`) and this
branch in separate runs on the same host:

| Metric | Before | After |
| --- | ---: | ---: |
| Allocated bytes per operation | 236,256 B | 168,584 B |
| Mean | 381,748 ns | 375,443 ns |

The allocation reduction is the durable result: one 2-element tuple array per
`next` call is gone, while the call path still copies the pair before it can
escape.

## Review follow-up

The automated review caught that the direct-host-call test snapshotted the
first tuple's elements before the second call, so it could not observe buffer
reuse. Holding the tuple itself exposed a real hole: `Script.Call` builds a
dynamic execution context and bypasses the VM's borrowed-tuple copy boundaries.
`next` now allocates an owned pair for `IsDynamicExecution` contexts and keeps
the borrowed pair only for VM-dispatched calls. The test now asserts the first
tuple after the second call and fails against the borrowed host path.

The review also noted that the public `Next(ScriptExecutionContext,
CallbackArguments)` overload is host-callable with a VM-bound context and could
return a borrowed pair. That overload now forces an owned pair; the private
module callback keeps the borrowed pair. A probe callback calls the public
overload twice with the VM-bound context and asserts the first pair is stable.
The Unity job also now declares `contents: read`, disables checkout credential
persistence, and the varargs fixture forces an intervening traversal before
reading the incoming pair. The Unity gate stays in this PR because the session
objective combines host API, Unity compatibility, and performance, and the gate
is the only PR-level proof that the netstandard2.1 package still builds.

## Verification

- Focused TUnit: `TryNextKey` 15/15, `TableNextContract` 57/57,
  `TableIteratorsModule` 11/11, facade `TryGetNext` 5/5, direct host `next`
  copy 5/5, allocation probe 1/1.
- New fixture
  `TableNextContractTUnitTests/NextPairsSurviveEscapingCallBoundaries.lua`
  matches reference Lua 5.1–5.5 and covers assignment, table constructor,
  varargs, Lua return, table store, coroutine create/wrap, `pcall`, and
  `xpcall` boundaries.
- `./scripts/test/quick.sh --full` after rebasing onto `f0981266` — 16,802
  passed, 0 failed (including the hot-path allocation budgets).
- Lua corpus after rebasing: 5.1 1,072 match / 237 both-error / 0 mismatch;
  5.2 862 / 179 / 0; 5.3 1,046 / 293 / 0; 5.4 1,168 / 302 / 2 (the two
  pre-existing local-reference mismatches); 5.5 1,221 / 314 / 0. Every profile
  gained the new fixture plus the two fixtures merged from `f0981266` and
  reported zero new or changed both-error entries.
- `python3 scripts/quality/test_build_gates.py` — 15/15 passed, including the
  public API positive controls.
- `actionlint .github/workflows/tests.yml` — clean.
- `bash scripts/packaging/build-unity-package.sh` — netstandard2.1 Unity package
  built.
- VM hot-path allocation lint and CSharpier — clean.

## Remaining gap

Unity editor, IL2CPP player, and WebGL execution evidence still requires a
licensed Unity runner or CI secrets ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294)).
The PR gate now proves the package still builds; it does not prove player
execution. The A5 throughput gate remains far open; the 2–3x NLua target needs
the compact frame and packed-instruction work, not another allocation-only
change.
