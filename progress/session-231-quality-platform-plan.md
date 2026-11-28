# Session 231 — Quality platform plan and issue state

## Objective

Capture the analyzer/build/benchmark/correctness research as durable GitHub issue
state, make it the highest-priority plan item, and keep `PLAN.md` inside its
20 KiB / 120-line hygiene budget.

## Target clarification

The reported issue number `#255` did not exist in
`Ambiguous-Interactive/NovaSharp`. The matching issue is
[#225 — "chore: Adopt as many static analyzers as posible"](https://github.com/Ambiguous-Interactive/NovaSharp/issues/225),
including its comment about DoxReloaded's callgrind/perf tech. The user confirmed
#225 as the target.

## Research summary

Reviewed the repository, the sibling `unity-helpers` and `DoxReloaded`
checkouts, and current analyzer/benchmark/correctness practice.

Current state:

- Analyzers: SDK `latest-all` + warnings-as-errors; `NS0001`–`NS0007` in the
  interop generator; no third-party packs, analyzer manifest, time budget, or
  release tracking.
- Build: deterministic/locked/SourceLink/CSharpier; no CPM, NuGet audit,
  BannedApi, PublicApi, SARIF/CodeQL, package validation, or AOT lane.
- Benchmarks: BDN `ShortRun` + `MemoryDiagnoser`, same-run external runtimes,
  Phase A0 gates; no instruction counts, saved-binary A/B, null arm, or noise
  floor. Self-baseline is intentionally absent.
- Correctness: ~2,569 fixtures, Lua 5.1–5.5 differential harness, error ratchet,
  40 TAP suites, selected official-suite extracts; no full official suite,
  property tests, fuzzing, or mutation testing.
- Coverage: 87.7% line / 86% branch / 91.4% method overall; interpreter 92.6%
  line; low tooling/debugger coverage; the checked-in summary is stale.

SOTA takeaways:

- Hosted-runner wall clock is noisy (about 2.66% CV; a 2% gate is roughly 45%
  false positives), while callgrind instruction counts varied about 0.13% on the
  same workloads.
- Meziantou is the best immediate third-party analyzer value; Sonar is expensive
  and SSAL-licensed; ErrorProne.NET is stale; Roslynator needs curation.
- Differential fuzzing (RepairFuzz), property-based testing (CsCheck), and
  mutation testing (Stryker MTP, TUnit support in preview) fill the remaining
  correctness gaps.
- Unity Helpers' analyzer policy, shipped-DLL verification, and honest-gate
  controls are directly reusable.

## Decisions

- Analyzer depth first.
- Analyzers are internal-only for now. A client-facing package is gated on a
  later decision and, if pursued, must match Unity's Roslyn/netstandard2.0
  constraints.
- Nightly deep lane; weekly mutation testing and full instruction-count matrix.
- Every adopted analyzer rule is `error`. No long-lived warning baseline; a rule
  PR fixes or narrowly suppresses all existing hits. Large rules split into a
  cleanup PR followed immediately by an enable PR.

## Issue map

Parent epic:
[#242 — Quality platform](https://github.com/Ambiguous-Interactive/NovaSharp/issues/242)

Analyzer foundation:

- [#243 — analyzer baseline, manifest, and time budget](https://github.com/Ambiguous-Interactive/NovaSharp/issues/243)
- [#244 — build-time API and package safety gates](https://github.com/Ambiguous-Interactive/NovaSharp/issues/244)
- [#245 — Meziantou high-value rules at error](https://github.com/Ambiguous-Interactive/NovaSharp/issues/245)
- [#246 — NovaSharp analyzer package and NS1001](https://github.com/Ambiguous-Interactive/NovaSharp/issues/246)
- [#247 — analyzer policy, suppression rules, and positive controls](https://github.com/Ambiguous-Interactive/NovaSharp/issues/247)

Deterministic performance:

- [#248 — callgrind instruction-count and saved-binary A/B harness](https://github.com/Ambiguous-Interactive/NovaSharp/issues/248)
- [#249 — allocation-byte unit tests for hot paths](https://github.com/Ambiguous-Interactive/NovaSharp/issues/249)

Deep verification:

- [#250 — nightly/weekly deep quality lane](https://github.com/Ambiguous-Interactive/NovaSharp/issues/250)
- [#251 — official Lua test suites in the differential harness](https://github.com/Ambiguous-Interactive/NovaSharp/issues/251)
- [#252 — property-based tests with CsCheck](https://github.com/Ambiguous-Interactive/NovaSharp/issues/252)
- [#253 — generated differential Lua fuzzing](https://github.com/Ambiguous-Interactive/NovaSharp/issues/253)
- [#254 — mutation testing with Stryker MTP](https://github.com/Ambiguous-Interactive/NovaSharp/issues/254)
- [#255 — per-assembly coverage ratchet and gate inventory](https://github.com/Ambiguous-Interactive/NovaSharp/issues/255)

Gated:

- [#256 — client-facing Unity analyzer package evaluation](https://github.com/Ambiguous-Interactive/NovaSharp/issues/256)

Issue #225 now carries a comment linking the analyzer workstream and the epic.

## PLAN.md

Added the quality-platform Wave 1 as `Now` priority 1, with links to the epic and
all task issues. Shortened the A5 and B1 entries so the queue stays under the
20 KiB / 120-line hygiene budget. The existing post-`LuaValue` measurement item
remains as priority 2.

## Verification

- `python3 scripts/lint/check-plan-hygiene.py` passes.
- `git diff --check` passes.
- `PLAN.md` is under 20 KiB and 120 lines.
- Epic #242 and tasks #243–#256 are open and linked from #225.

## Next step

Start with
[#243 — analyzer baseline, manifest, and time budget](https://github.com/Ambiguous-Interactive/NovaSharp/issues/243).
It is the measurement prerequisite for #244–#247 and the first shippable slice.

## Environment note

This container has only .NET 9 SDK while `global.json` pins 10.0.100, so a live
`ReportAnalyzer` pass could not be run locally. The baseline task captures the
measurement in CI.
