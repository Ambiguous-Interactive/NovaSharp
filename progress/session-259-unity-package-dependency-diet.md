# Session 259 — Unity package dependency diet

Issues: [B2 Unity package](../PLAN.md), [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294).

## Inventory and baseline

`gh issue list --state open --limit 100` returned 73 non-PR issues with no
pagination link, so the page is exhausted. `gh pr list --state open` returned no
pull requests. `main` at `9801c024` was green for Tests, Benchmarks, CSharpier,
and Pages.

The session objective prioritizes API surface, Unity compatibility, and
performance ahead of Lua-spec work. The previous session's `PLAN.md` A5 refresh
is already in `main` (`git show 9801c024:PLAN.md` contains the Session 258
bisect note), so this session extends the Unity B2 queue item instead.

## Finding

The interpreter project declared four runtime package references, but two had
no reference anywhere in `src/`:

- `CommunityToolkit.HighPerformance` — 0 `using` directives or type uses.
- `Microsoft.Extensions.ObjectPool` — 0 uses.

`System.Text.Json` had exactly two uses, both in `Modding/`, for a three-string
manifest. All three assemblies (plus `System.Text.Json`'s
`System.Text.Encodings.Web`, `System.IO.Pipelines`, and
`Microsoft.Bcl.AsyncInterfaces` transitives) shipped in the UPM package, so
every Unity consumer paid for them and could collide with host-provided copies.

## Slice

- Deleted the unused `CommunityToolkit.HighPerformance` and
  `Microsoft.Extensions.ObjectPool` package references from the interpreter
  project and `Directory.Packages.props`.
- Replaced the `System.Text.Json` manifest serializer with
  `Modding/ModManifestJson.cs`: a strict, allocation-light reader for the
  manifest schema. It keeps the previous accepted syntax (skipped comments,
  case-insensitive property names, unknown properties of any JSON type,
  duplicate keys last-wins, `null` string values) and rejects single quotes,
  trailing commas, unterminated strings/comments, bad escapes, trailing
  content, non-string known keys, and nesting deeper than 64 with a positional
  `InvalidDataException`. Unknown values are validated and skipped without
  materializing strings, and root keys are matched from a span.
- Removed the three DLLs from the Unity runtime asmdef, refreshed the NuGet
  lock files, and recorded ZString in `docs/ThirdPartyLicenses.md`.
- Added `RuntimeDependencySurfaceTUnitTests`, which fails if the interpreter
  references anything beyond `netstandard`, the infrastructure assembly, and
  ZString, or declares a runtime `PackageReference` outside the explicit
  ZString/analyzer allow-lists (so `PrivateAssets="All"` cannot hide a new
  runtime package).
- Extended `ModManifestTUnitTests` with a parsing matrix covering comments,
  key casing, unknown values of every JSON type, escapes/unicode, duplicate
  keys, BOM streams, malformed documents, and the depth limit. Review follow-ups
  added strict UTF-8 decoding (invalid bytes and UTF-16 BOMs are rejected),
  surrogate-pair validation, CR-terminated line comments, U+2028/U+2029
  rejection, comment-free `name:` separators, `null` trailing-content
  diagnostics, root-inclusive depth counting, unbounded stream reads (a
  >1 MiB manifest test prevents introducing a new cap, and a 2 MiB leading
  whitespace prefix is scanned in buffered blocks, discarded without buffering,
  and counted in stream/UTF-8 diagnostics), and unpaired surrogate
  escapes inside skipped unknown values (still accepted, matching the previous
  serializer, which never decodes skipped values), raw unpaired UTF-16
  surrogates in `Parse` input (rejected, as the previous serializer's strict
  transcode did), and U+2028/U+2029 in block comments (accepted, matching the
  serializer; still rejected in line comments).
- Fixed a pre-existing parallel-console race surfaced by CI:
  `ConsoleRedirectionScope` now uses the existing `ThreadSafeStringWriter`
  instead of a plain `StringWriter`, matching `ConsoleCaptureScope`.
- Updated the `PLAN.md` B2 bullet with the new payload budget.

## Measurements

Same host, Release, CPU time (`Process.TotalProcessorTime`), a representative
manifest with comments, escapes, nested unknown objects, and arrays:

| Metric | System.Text.Json | New reader |
| --- | ---: | ---: |
| `ModManifest.Parse` CPU | 0.85 µs/op | 0.60–0.64 µs/op |
| `ModManifest.Parse` allocation | 256 B/op | 248 B/op |
| `new Script(Complete)` retained | 71,635 B | 71,635 B |

Unity UPM runtime payload (`scripts/packaging/build-unity-package.sh`):

| Metric | Before | After |
| --- | ---: | ---: |
| Runtime DLLs | 9 | **4** |
| Runtime folder | 5,556 KB | **4,272 KB** |
| Removed assemblies | — | `CommunityToolkit.HighPerformance`, `Microsoft.Extensions.ObjectPool`, `System.Text.Json`, `System.Text.Encodings.Web`, `System.IO.Pipelines`, `Microsoft.Bcl.AsyncInterfaces` |

The remaining payload is the interpreter, infrastructure, ZString, and ZString's
`System.Runtime.CompilerServices.Unsafe` dependency.

## Verification

- `./scripts/test/quick.sh` — **16,913 passed, 0 failed**.
- Focused `ModManifest` 51/51 and `RuntimeDependencySurface` 1/1.
- Interpreter assembly references: `netstandard`,
  `WallstopStudios.NovaSharp.Interpreter.Infrastructure`, `ZString` only.
- `bash scripts/packaging/build-unity-package.sh` — package built; runtime folder
  contains 4 DLLs and the asmdef lists only shipped assemblies.
- `dotnet tool run csharpier check .` — clean.
- `python3 scripts/quality/test_build_gates.py`, `python3
  tools/test_lua_fixture_metadata.py`, `bash ./scripts/dev/pre-commit.sh` —
  clean.
- Lua corpus 5.1–5.5 unchanged (no Lua-visible behavior changed).

## Remaining

- `docs/coverage/latest` still contains pre-change coverage HTML that mentions
  the old `System.Text.Json` usings; those generated files refresh on the next
  coverage run.
- The Unity Mono/IL2CPP/WebGL execution evidence in
  [#294](https://github.com/Ambiguous-Interactive/NovaSharp/issues/294) is still
  blocked on a licensed runner; this slice reduces what such a runner must load
  but does not replace that evidence.
