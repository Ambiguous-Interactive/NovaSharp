# Analyzer policy

NovaSharp treats static analysis as a correctness gate. This policy applies to the
SDK analyzers enabled by `AnalysisLevel=latest-all`, the interop generator's
Roslyn analyzer, and every analyzer pack adopted under
[quality platform #242](https://github.com/Ambiguous-Interactive/NovaSharp/issues/242).
The measurement that backs this policy is produced by
`./scripts/quality/analyzer-report.sh`.

## Severity

- Every adopted rule is `error`. `TreatWarningsAsErrors=true` already turns a
  warning into a build failure, but the rule's configured severity must also be
  `error` so suppressions and rule enablement stay explicit.
- A rule is adopted only when the current tree has zero violations or when every
  violation is fixed or narrowly suppressed in the same pull request.
- No long-lived warning baseline and no "enable later" switches. If a rule is too
  large for one pull request, land a cleanup pull request first, then enable the
  rule as `error` immediately afterward.
- A rule that is intentionally not adopted is set to `none` and, when API shape
  or a future cutover could change that decision, tracked in a dedicated issue.
  That is an explicit scope decision, not a warning baseline.

## Lifecycle

1. **Measure.** Run `./scripts/quality/analyzer-report.sh` and inspect
   `artifacts/analyzer-report.json` for analyzer time, project coverage, and the
   analyzer share of the build.
1. **Clean up.** Fix every hit, or suppress only what the rule cannot reasonably
   evaluate. Do not add a file- or project-wide suppression.
1. **Enable.** Add the rule at `error` and commit the updated manifest when a new
   analyzer assembly becomes required.
1. **Positive control.** Add a test that fails when the rule stops firing. The
   analyzer manifest check and its tests are the first such control; custom
   analyzer controls are tracked in
   [#247](https://github.com/Ambiguous-Interactive/NovaSharp/issues/247).

## Build-time safety packs

`Microsoft.CodeAnalysis.BannedApiAnalyzers` and
`Microsoft.CodeAnalysis.PublicApiAnalyzers` are adopted under this policy and
enforced at `error`. Their symbol files, project scope, severity decisions, and
positive controls are documented in [build-time safety gates](build-gates.md).
Optional-parameter shape rules are not adopted yet and nullable tracking can be
revisited once the public projects enable nullable reference types; tracking is
in [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261).

## Suppression

- Suppress at the narrowest possible scope: one line or one symbol first, one
  file only when the file is generated or a documented legacy port.
- Every suppression must name the rule and explain why the code is correct.
- `#pragma warning disable` and `SuppressMessage` require review like production
  code. The suppression audit is tracked in
  [#247](https://github.com/Ambiguous-Interactive/NovaSharp/issues/247).

## Time budget

- `docs/quality/analyzer-baseline.json` carries the committed budget. The budget
  starts at twice the first representative single-node measurement and is
  refreshed from the first CI run; tighten it after two weeks of CI data.
- CI runs the report on every pull request and on `main`, enforces the manifest
  and budget, and uploads `artifacts/analyzer-report.json`. The report build is
  single-node (`-m:1`) so analyzer tables and task identifiers stay attributable;
  it is a measurement build, not the normal parallel developer build.
- A budget breach fails the pull request that triggered the run, which is
  normally the change that increased cost. Reduce analyzer cost, narrow the rule
  set, or deliberately update the baseline in a dedicated change with the new
  measurement in the description. Because analyzer timings use elapsed wall
  time, a severely contended host can inflate them; confirm an unexpected breach
  with an idle rerun before changing the budget, and record the observation if
  the runner was at fault.
- Analyzer time is summed across parallel compilation tasks, so the reported
  share can exceed 100% of wall-clock build time. Treat it as a cost trend, not a
  wall-clock percentage.

## Ownership and review

- The analyzer manifest is owned by the quality platform workstream. Any change
  to expected analyzers must include the report that motivated it.
- Review the manifest and baseline whenever a project is added, removed, or
  retargeted, and whenever an analyzer package changes.
- Client-facing analyzers remain gated on
  [#256](https://github.com/Ambiguous-Interactive/NovaSharp/issues/256); they must
  respect Unity's Roslyn and `netstandard2.0` constraints and use
  consumer-safe severities.
