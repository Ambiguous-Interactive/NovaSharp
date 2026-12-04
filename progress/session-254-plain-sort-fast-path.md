# Session 254 — Plain integer table.sort fast path

Issues: [#208](https://github.com/Ambiguous-Interactive/NovaSharp/issues/208).

## Starting point

PR [#299](https://github.com/Ambiguous-Interactive/NovaSharp/pull/299) carried
the previous session's `TryGetNext` / borrowed-traversal-pair work. It was green
on `567b25a5`, the only unresolved review thread was the corrected fixture
source, and it merged as `d2b2d6d2`. Main CI (Tests, Benchmarks, CSharpier,
Pages) was green on that merge commit.

The open-issue inventory returned 71 non-PR issues on page 1 and an empty
page 2, so pagination is exhausted. With the API and Unity slices from #299
closed, the next gameplay-impacting item was the plain `table.sort`
throughput regression tracked by #208.

## Slice

Lua 5.3+ keeps the live indexed sort whenever a hook can observe the sequence:
a comparator, a table metatable, or an active sandbox instruction budget. For a
plain table whose elements in `1..#t` are all numbers, `table.sort` now copies
those values into a pooled snapshot, runs the same PUC partition sequence over
the snapshot, and writes the result back. The same algorithm preserves the
visible ordering of equal but distinct values, mixed integer/float
representations, signed zero, and NaN. The snapshot is bounded to 16–4,096
elements so small sorts keep the live path and the shared pool cannot retain a
large array from one large sort. Non-numeric tables and tables with metatables
fail the scan and fall back to the live path without changing behavior.

Coverage added:

- `SortPlainNumericSnapshotPreservesOrderingAndTypes` — 64 mixed integer/float
  values exercise the snapshot path; metatable, object-`__lt`, and number
  `__lt` cases prove the live fallbacks and that numeric pairs never call the
  number metatable.
- `SortPlainNumericSnapshotMatchesLivePathForEqualValues` — 37 values including
  equal integer/float pairs, signed zero, adjacent integers above 2^53, and a
  NaN; the printed order matches reference Lua 5.3–5.5 and the fast/live orders
  agree.
- `SandboxTableSortInstructionLimitTUnitTests` — a 64-element plain numeric
  sort still charges the sandbox instruction budget and trips at the limit.

## Measurements

Same host, Linux x64, pinned CPU, Release CLI, five alternating runs. Workload:
256 sorts of freshly generated 2,048-element integer tables.

| Workload | Main `d2b2d6d2` median | This branch median | Change |
| --- | ---: | ---: | ---: |
| Random integer tables | 0.500 s | 0.305 s | -39% |
| Pre-sorted integer tables | 0.251 s | 0.202 s | -19% |
| Custom comparator | 4.76–5.40 s | 3.55–5.32 s | unchanged within noise |

Allocation probe over 10,000 calls: both main and this branch report
`96.00 B/op` for the generic host call boundary (`noop` baseline) and
`0.00 B/op` additional allocation for `table.sort`. The pooled snapshot adds no
per-sort allocation after warmup.

## Verification

- `./scripts/test/quick.sh --full` — 16,826 passed, 0 failed.
- Focused TUnit: `TableSort` 22/22 and `SandboxTableSort` 3/3.
- Lua corpus, no new mismatches and no new/changed both-error entries:
  - 5.1: 1,073 match / 237 both-error / 0 mismatch
  - 5.2: 863 / 179 / 0
  - 5.3: 1,049 / 293 / 0
  - 5.4: 1,171 / 302 / 2 (the two pre-existing local-reference mismatches)
  - 5.5: 1,224 / 314 / 0
- `python3 scripts/quality/test_build_gates.py` — 15/15 passed.
- CSharpier check and `bash ./scripts/dev/pre-commit.sh` — clean.

## Remaining

The snapshot path intentionally stops at 4,096 elements. Larger plain numeric
tables, string tables, comparator sorts, metatable-backed tables, and
sandbox-bounded sorts keep the live indexed path. Extending the snapshot to
strings or to a bounded larger size is follow-up work only if measurements show
a gameplay need.
