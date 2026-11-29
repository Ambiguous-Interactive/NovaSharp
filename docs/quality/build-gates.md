# Build-time safety gates

These gates make package and API changes visible at build time. They are
complements to the [analyzer policy](analyzer-policy.md); the analyzer manifest
and time budget still cover every adopted analyzer assembly.

| Gate                       | Enforcement                                                                                                               | Positive control                              |
| -------------------------- | ------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------- |
| Central Package Management | `ManagePackageVersionsCentrally=true` in `Directory.Packages.props`; every `PackageReference` resolves a central version. | `python3 scripts/quality/test_build_gates.py` |
| NuGet audit                | Every restore audits direct and transitive packages. The scheduled `NuGet audit` workflow fails on any advisory.          | `python3 scripts/quality/test_nuget_audit.py` |
| Banned APIs                | `Microsoft.CodeAnalysis.BannedApiAnalyzers` with one `BannedSymbols.txt` per project scope.                               | `python3 scripts/quality/test_build_gates.py` |
| Public API                 | `Microsoft.CodeAnalysis.PublicApiAnalyzers` with `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`.                   | `python3 scripts/quality/test_build_gates.py` |

## Central Package Management

Package versions live only in `Directory.Packages.props`. Add a new
`PackageVersion` there before referencing the package, and leave the
`PackageReference` without a `Version` attribute. Lock files are committed and
CI restores with `--locked-mode`.

Regenerate lock files deliberately after a version change:

```bash
dotnet restore src/NovaSharp.sln --force-evaluate
```

A missing central version fails restore with `NU1010`; a version on the
`PackageReference` fails with `NU1008`.

## NuGet audit

`Directory.Build.props` enables `NuGetAudit`, audits the full graph
(`NuGetAuditMode=all`), and reports low severity and above. Audit warnings stay
warnings during pull-request restore, so a newly published advisory does not
turn an unrelated change red. The blocking gate is the weekly `NuGet audit`
workflow and `scripts/quality/nuget-audit.sh`:

```bash
dotnet restore src/NovaSharp.sln --locked-mode
./scripts/quality/nuget-audit.sh
```

Policy:

- Any known advisory at low severity or above fails the audit lane.
- Fix the dependency rather than suppressing the advisory.
- If no fixed version exists, record the exception in a dedicated issue with
  the advisory link and the exposure assessment before adding a suppression.

## Banned APIs

Banned symbols are scoped by project so a rule can be precise instead of
global. The runtime interpreter bans nondeterministic time and random sources
and enum `ToString()` calls in hot paths. The infrastructure provider and test
temp-file scopes own the only justified file-level suppressions.

- Add a `BannedSymbols.txt` to the project and list it in `AdditionalFiles`.
- A suppression must name `RS0030`, explain why the code is correct, and use the
  narrowest possible scope.
- The positive control builds a probe that calls `DateTime.Now` and asserts
  `RS0030`; a probe with a documented `#pragma` suppression must build.

## Public API

`WallstopStudios.NovaSharp.Interpreter` ships `PublicAPI.Shipped.txt` and
`PublicAPI.Unshipped.txt`. The shipped file is the complete current public
surface, including the root `NovaSharp` facade and the legacy interpreter API.
The smaller `NovaSharpFacade.PublicAPI.txt` file remains the contract for the
`NovaSharpFacadeSmokeTUnitTests` reflection check.

- Add new public API lines to `PublicAPI.Unshipped.txt`; the analyzer's RS0016
  code fix can add one symbol or the whole surface from an IDE.
- Remove deleted lines with the `*REMOVED*` prefix in `PublicAPI.Unshipped.txt`
  when maintaining a release, or update the shipped baseline in the same change
  because NovaSharp is pre-adoption.
- The file starts with `#nullable enable` because parts of the assembly enable
  nullable annotations. Optional-parameter and nullable-completeness rules
  (`RS0026`, `RS0027`, `RS0036`, `RS0041`) are not adopted yet; tracking is in
  [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261).

The positive control builds a probe with an empty API baseline and asserts
RS0016, then a declared addition passes, and a removed symbol with a stale line
asserts RS0017.

## CI

- Pull requests run the positive controls in the `analyzer-report` job.
- The weekly `NuGet audit` workflow runs the audit positive control and the
  blocking audit. It is intentionally separate from pull-request CI.
- Analyzer time is measured after every gate change. The current baseline and
  budget are in [`analyzer-baseline.json`](analyzer-baseline.json).
