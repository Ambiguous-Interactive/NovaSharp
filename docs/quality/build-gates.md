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
warnings during pull-request restore (`NU1900`-`NU1904` are exempt from
warnings-as-errors), so a newly published advisory or a temporary vulnerability
feed outage does not turn an unrelated change red. The blocking gate is the
weekly `NuGet audit` workflow and `scripts/quality/nuget-audit.sh`:

```bash
dotnet restore src/NovaSharp.sln --locked-mode
./scripts/quality/nuget-audit.sh
```

The audit pins `https://api.nuget.org/v3/index.json` as its vulnerability source
and fails closed when the report is missing that source, contains `problems`, or
does not come from `dotnet list package --vulnerable`. This prevents a feed with
no vulnerability resource from looking like a clean audit.

Policy:

- Any known advisory at low severity or above fails the audit lane.
- Fix the dependency rather than suppressing the advisory.
- If no fixed version exists, record the exception in a dedicated issue with
  the advisory link and the exposure assessment before adding a suppression.

## Banned APIs

Banned symbols are scoped by project so a rule can be precise instead of
global. The runtime interpreter bans nondeterministic `DateTime`/`DateTimeOffset`
and random sources and enum `ToString()` calls in hot paths; test projects ban
direct temp-path and temp-file creation. The infrastructure provider and test
temp-file scopes own the only justified file-level suppressions.

- Add a `BannedSymbols.txt` to the project and list it in `AdditionalFiles`.
- A suppression must name `RS0030`, explain why the code is correct, and use the
  narrowest possible scope.
- The positive control builds a probe that calls `DateTime.Now` and asserts
  `RS0030`; a probe with a documented `#pragma` suppression must build.

## Public API

Every shipped library under `src/runtime` and `src/debuggers` ships
`PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, and
`PublicApiTests.test_every_shipped_library_tracks_its_public_api` fails for a
project there without them. Together the shipped and unshipped files are the
machine-readable inventory of each assembly's public surface. The interpreter's
inventory is exactly the root `NovaSharp` facade, and the implementation
namespaces are internal. Infrastructure has no public API, and each debugger
exposes only its `LuaEngine` attach entry points. A public member added or
removed without an inventory update fails the build with `RS0016`/`RS0017`,
naming the member.
The smaller `NovaSharpFacade.PublicAPI.txt` file remains the contract for the
`NovaSharpFacadeSmokeTUnitTests` reflection check. The `FacadeContractTests` in
`scripts/quality/test_build_gates.py` connect the inventory to the human-readable
contract: every public facade type appears in the [Host API](../HostApi.md)
facade map, every public member is named in its member reference, documented
type/member references and signature type mentions resolve to baseline entries,
and the .NET, shared, and Godot samples stay on the root `NovaSharp` namespace
without friend-assembly access.

- Add new public API lines to `PublicAPI.Unshipped.txt`; the analyzer's RS0016
  code fix can add one symbol or the whole surface from an IDE. Without an IDE,
  `dotnet format analyzers <project>.csproj --diagnostics RS0016 --severity warn`
  writes every missing entry to `PublicAPI.Unshipped.txt`; review the lines
  before moving them to the shipped file.
- Remove deleted lines with the `*REMOVED*` prefix in `PublicAPI.Unshipped.txt`
  when maintaining a release, or update the shipped baseline in the same change
  because NovaSharp is pre-adoption.
- The public projects keep `Nullable` disabled, so the `?` entries in the
  shipped file are value-type `Nullable<T>` signatures, not nullable-reference
  annotations.

### API shape decisions

- `RS0026` and `RS0027` are adopted at `error` for new unshipped APIs.
  `PublicApiAnalyzers` only evaluates optional-parameter shapes while the API is
  unshipped, so the existing pre-adoption overloads are grandfathered. New
  overloads must put optional parameters on the most-parameter overload and must
  not add two optional-parameter overloads of the same name. Positive controls
  assert both diagnostics and a correctly shaped addition.
- The gate also validates the combined shipped and unshipped API files for any
  method group touched by a new API line. Adding a wider overload to a shipped
  optional-parameter overload therefore cannot bypass `RS0027`; the mixed
  shipped/unshipped case has a regression control. Overload groups use the
  declaring type (including its generic arity) and the bare member name, so
  method generic parameter names and arity do not split one overload set.
  Indexer parameter lists are included, with get/set rows deduplicated.
- `RS0036` and `RS0041` are explicitly rejected for the current surface and set
  to `none`. Enabling nullable-reference tracking would require annotating the
  full shipped file and every public signature; that is a dedicated API rewrite,
  not a gate flip, and the projects keep `Nullable` disabled. The decision is
  recorded in
  [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261) and must
  be revisited before any nullable cutover.

The positive control builds a probe with an empty API baseline and asserts
RS0016, then a declared addition passes, and a removed symbol with a stale line
asserts RS0017.

## CI

- Pull requests run the offline positive controls in the `analyzer-report` job;
  the network-dependent audit fixture is skipped there.
- The `unity-package` job builds the netstandard2.1 UPM package on every pull
  request and uploads it. Editor, IL2CPP player, and WebGL execution evidence
  still requires a licensed Unity runner
  ([#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294)).
- The weekly `NuGet audit` workflow runs the full audit positive control and the
  blocking audit for the whole solution, including `LuaBatchRunner`. It is
  intentionally separate from pull-request CI.
- Analyzer time is measured after every gate change. The current baseline and
  budget are in [`analyzer-baseline.json`](analyzer-baseline.json).
