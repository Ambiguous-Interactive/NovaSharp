# Quality measurement scripts

These scripts measure compiler and analyzer work that the normal build hides
and provide positive controls for the build-time safety gates. They are
intentionally separate from the fast build/test scripts so pull request feedback
stays quick; CI runs the measurement and gate controls in the `analyzer-report`
job.

Policy and ownership: [`docs/quality/analyzer-policy.md`](../../docs/quality/analyzer-policy.md)
and [`docs/quality/build-gates.md`](../../docs/quality/build-gates.md).

## Analyzer report

```bash
dotnet restore src/NovaSharp.sln --locked-mode
./scripts/quality/analyzer-report.sh
```

The script builds `src/NovaSharp.sln` in Release with
`-p:ReportAnalyzer=true -v:diag --no-incremental -m:1`, writes the diagnostic
log to `artifacts/analyzer-report.log`, parses it into
`artifacts/analyzer-report.json`, and enforces
`docs/quality/analyzer-manifest.json` plus the time budget in
`docs/quality/analyzer-baseline.json`. The single-node build keeps Csc task
identifiers unique while each analyzer table is emitted, so attribution does
not depend on MSBuild's parallel scheduling.

Options: `--configuration <name>`, `--output-dir <path>`. The script always
builds the full solution because the manifest covers every project in it.

The report contains `buildMs`, `totalAnalyzerMs`, analyzer share, per-project
totals, aggregated analyzer and source-generator assemblies, any analyzer
tables that could not be associated with a compilation request, and any table
or row that could not be associated with a recognized total line.

## Manifest checker

```bash
python3 scripts/quality/check_analyzer_manifest.py artifacts/analyzer-report.json
python3 scripts/quality/test_analyzer_manifest.py
```

The checker fails when the report is absent or malformed, no analyzers ran, an
expected analyzer assembly is missing from any required project or compiled
target framework, a documented not-loaded analyzer unexpectedly loads, or
analyzer time exceeds the budget. Update the manifest when analyzer references
change; update the baseline only with a deliberate budget decision recorded in
the pull request.

## NuGet audit

```bash
dotnet restore src/NovaSharp.sln --locked-mode
./scripts/quality/nuget-audit.sh
python3 scripts/quality/test_nuget_audit.py
```

The audit reads the restored package graph with
`dotnet list package --vulnerable --include-transitive --format json`, pins
`https://api.nuget.org/v3/index.json` as the vulnerability source, and fails on
any advisory at low severity or above. It also fails closed when the report is
missing the required source, contains `problems`, is not a vulnerability report,
or the restore has no assets. Pull-request restore keeps advisories visible as
warnings; the weekly `NuGet audit` workflow runs the blocking check. The
positive control restores a known vulnerable `Newtonsoft.Json` fixture and
asserts that the audit fails with the advisory URL. Set
`NOVASHARP_SKIP_NETWORK_TESTS=1` to run only the offline parser controls.

## Build gate controls

```bash
python3 scripts/quality/test_build_gates.py
```

The controls verify that package versions are central, a missing central
version fails restore, a banned `DateTime.Now` call fails while a documented
suppression passes, a public API addition or removal fails until the API file is
updated, the facade baseline and [Host API](../../docs/HostApi.md) agree with the
root-namespace samples, and every curated Meziantou rule fires before the rule
scope is removed. See [`docs/quality/build-gates.md`](../../docs/quality/build-gates.md)
and the curated pack section of the
[analyzer policy](../../docs/quality/analyzer-policy.md) for the policy.
