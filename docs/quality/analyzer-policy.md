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
   evaluate. Do not suppress a rule project-wide; the file-scoped exceptions are
   listed under [Suppression](#suppression).
1. **Enable.** Add the rule at `error` and commit the updated manifest when a new
   analyzer assembly becomes required.
1. **Positive control.** Add a test that fails when the rule stops firing. The
   analyzer manifest check, the build gates, the curated Meziantou probe, and the
   interop generator's `NS0001`-`NS0007` tests are such controls. The
   `NS1001` analyzer tests are the control for the custom analyzer package.

## NS1001 hot-path allocations

`src/analyzers/WallstopStudios.NovaSharp.Analyzers` is an internal-only analyzer
package referenced by the interpreter build. `NS1001` is `error` and reports
allocations in the VM opcode and Lua-call hot paths:

- `LuaValue` array creation (`new LuaValue[...]`, implicit `new[]`, collection
  expressions, and target-typed initializers);
- `List<LuaValue>` construction, including collection expressions; and
- `ScriptExecutionContext` construction **when it allocates**: either the type is
  a class, or a value-type context is boxed to `object`/an interface. Constructing
  an unboxed value-type context is allocation-free and is not reported.

The reported file scope mirrors the former regex guard: `DataTypes/CallbackFunction.cs`,
`Execution/ScriptExecutionContext.cs`, and every file under `Execution/VM/`.
Detection uses `IOperation`, so target-typed `new(...)`, collection initializers,
collection expressions, and implicit array creation are covered without regex
matching. Implicit zero-length `params` arrays, empty array collection
expressions, and empty read-only interface collection expressions are excluded
because the compiler lowers them to `Array.Empty<T>()`; empty
`List`/`IList`/`ICollection` expressions allocate a list and are reported.
Non-empty `Span<LuaValue>` and `ReadOnlySpan<LuaValue>` collection expressions
are reported because the `netstandard2.1` target lowers them to a heap array;
empty span expressions lower to `default` and are ignored. The semantic analysis
also found two `LuaValue` array initializers in `Processor.ToTuple` that the
regex guard missed; both are suppressed at the allocation site.

Existing A5 debt remains visible as line-scoped
`#pragma warning disable NS1001` directives with a specific reason. A new
allocation in a hot path fails the interpreter build. Fix the allocation or add
a narrowly justified suppression; suppressions are reviewed like production
code.

The source-level `scripts/lint/check-vm-hotpath-allocations.py` check remains as
a secondary guard for allocation patterns in inactive preprocessor branches,
such as Unity-only blocks, that a normal interpreter build does not compile. It
covers the `new` forms plus brace array initializers and array/list collection
expressions in those branches, including split and multi-line collection
expressions that start from a declaration, `return`, or expression-bodied
member. It does not track `ScriptExecutionContext` construction: the context is
a value type, so the compiled `NS1001` class check is the complete guard. Empty collection expressions are ignored because the compiler lowers
them to `Array.Empty<T>()`. The lint is textual, so inferred lambda return types
and type aliases remain outside its scope; the compiled branches stay covered by
`NS1001`, and inactive branches rely on review for those shapes.

`HotPathAllocationAnalyzerTUnitTests` is the positive control for every tracked
allocation kind, collection expressions, empty `params` expansion, the
file-scope boundary, non-hot-path allocation types, and both suppression forms.
Analyzer release tracking is kept in `AnalyzerReleases.Shipped.md` and
`AnalyzerReleases.Unshipped.md`, and `RS2008` is not suppressed.

## Build-time safety packs

`Microsoft.CodeAnalysis.BannedApiAnalyzers` and
`Microsoft.CodeAnalysis.PublicApiAnalyzers` are adopted under this policy and
enforced at `error`. Their symbol files, project scope, severity decisions, and
positive controls are documented in [build-time safety gates](build-gates.md).
Optional-parameter shape rules are not adopted yet and nullable tracking can be
revisited once the public projects enable nullable reference types; tracking is
in [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261).

## Curated third-party packs

`Meziantou.Analyzer` is adopted under this policy. The package is a global package
reference, but `MeziantouAnalysisMode=None` turns every rule off by default; the
curated rules below are enabled at `error` in `.editorconfig`. This keeps the
pack to the rules whose failures map to Lua-visible behavior or to this
repository's correctness invariants, and it avoids a warning baseline for the
remaining rules.

| Rule   | Why it is adopted                                                                                        |
| ------ | -------------------------------------------------------------------------------------------------------- |
| MA0002 | String-keyed collections must state their comparer; Lua string keys are ordinal.                         |
| MA0009 | Regular expressions need a match timeout so debugger and tooling input cannot cause a denial of service. |
| MA0011 | Numeric parsing must be invariant; culture-sensitive parsing changes Lua numeric behavior.               |
| MA0024 | `Comparer<string>.Default` is culture-sensitive; explicit comparers keep ordering deterministic.         |
| MA0065 | Default `ValueType` equality in hot structs is expensive and hides equality bugs.                        |
| MA0066 | Hash-table keys that fall back to default `ValueType` equality have the same cost and correctness risk.  |
| MA0074 | Culture-sensitive string methods must select an explicit comparison.                                     |
| MA0075 | Implicit culture-sensitive concatenation can change user-visible text.                                   |
| MA0076 | Implicit culture-sensitive interpolation can change user-visible text.                                   |
| MA0082 | Comparing against `NaN` is always false and diverges from Lua numeric semantics.                         |
| MA0150 | Calling `ToString()` on a type with no override yields a type name instead of content.                   |

`MA0150` has one documented narrow suppression in
`UndisposableStreamTUnitTests`, which verifies the default object `ToString`
fallback on purpose. `MA0009` has two narrow suppressions in the LuaPort format
parser: Lua format strings are not .NET regex input, and a wall-clock timeout
would replace deterministic formatting with an exception. Test interpolations
are fixed with invariant formatting like production code; assertion and
Lua-source text must not depend on the runner's culture. Debugger error-filter
regexes keep the timeout and treat a match timeout as an unmatched filter.

`python3 scripts/quality/test_build_gates.py` builds a probe with all adopted
rules and asserts every rule fires, then removes the rule scope and asserts the
build is clean. That is the positive control for the whole curated set. The
analyzer manifest covers the pack, and `analyzer-baseline.json` records its
measured cost.

## Suppression

- Suppress at the narrowest possible scope: one line or one symbol first, one
  file only when the file is generated, a documented legacy port, or a dedicated
  interop fixture whose subject is the suppressed construct.
- Every suppression must name the rule and explain why the code is correct.
  The `src/` tree is audited by
  `python3 scripts/lint/check-suppressions.py`, which fails when:
  - a `#pragma warning disable` names no warning or analyzer rule ID;
  - a pragma has no same-line justification comment (`//` or `/* */`) of at
    least 12 characters;
  - a `[SuppressMessage]` has no rule ID in its `CheckId` argument; or
  - a suppression attribute has no literal `Justification` of at least 12
    characters.
    The audit ignores literal text in comments, strings, characters,
    interpolated strings, interpolation format specifiers, and raw strings;
    ignores preprocessor directive text, inactive literal `#if false`/`#elif false`/`#if true` branches (unknown conditions scan every branch), and collection expressions; audits code inside interpolation
    holes; handles escaped/verbatim and Unicode-escaped identifiers and alias
    targets, qualified, namespace-alias-qualified and chained, local, or global
    aliased attribute names; accepts non-empty literal or constant-expression
    rule IDs and resolves same-file string constants; handles
    target-prefixed, comma-combined, colon-form, lambda, and generic
    type-parameter attribute lists; compares decoded regular, verbatim, and
    multiline raw string values; decodes UTF-8/UTF-16 BOM-detected source,
    normalizes CR/CRLF newlines, and fails on undecodable files; scopes global
    aliases to their project; reports unreadable source directories; skips
    `bin/` and `obj/` only inside the source tree; and prints counts per rule
    (use `--json` for a machine-readable report). CI runs the audit and its
    positive controls (`python3 scripts/lint/test_check_suppressions.py`) in the
    lint job, and the pre-commit hook audits a materialized Git index snapshot:
    only staged paths are audited, and alias declarations are read from that
    same snapshot (`--staged`). The test suite includes a repository-wide
    control, so a new unjustified suppression fails both the audit and its
    tests.
- `#pragma warning disable` and `SuppressMessage` require review like production
  code.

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
