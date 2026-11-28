# Quality measurement scripts

These scripts measure compiler and analyzer work that the normal build hides.
They are intentionally separate from the fast build/test scripts so pull request
feedback stays quick; CI runs them in the `analyzer-report` job.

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

Policy and ownership: [`docs/quality/analyzer-policy.md`](../../docs/quality/analyzer-policy.md).
