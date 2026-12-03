# Session 246 — API-shape gates and the nullable decision

Issue: [#261](https://github.com/Ambiguous-Interactive/NovaSharp/issues/261)
(quality-platform Wave 1 follow-up to
[#242](https://github.com/Ambiguous-Interactive/NovaSharp/issues/242)).

## Inventory and baseline

`gh api .../issues?state=open&per_page=100&page=1` returned 72 non-PR issues and
page 2 returned `0`, so the inventory is pagination-exhausted. `gh pr list
--state open` returned no pull requests. The latest `main` commit `79ee9fd5`
was green for Tests, Benchmarks, CSharpier, and Pages.

Gameplay-impact ranking keeps Lua-visible semantics first, then host API shape,
then quality gates. This session closes the API-shape portion of the Wave 1
follow-up without touching Lua behavior.

## Decisions

### Optional-parameter overloads: adopted

`RS0026` (“do not add multiple public overloads with optional parameters”) and
`RS0027` (“API with optional parameters should have the most parameters amongst
its public overloads”) are now `error`.

The PublicApiAnalyzers implementation only reports these rules while an API is
unshipped. The existing pre-adoption surface is shipped and therefore
grandfathered; enabling the rules does not require reshaping shipped overloads.
New unshipped APIs must use one optional-parameter overload, and it must carry
the widest parameter list. This is the API-evolution policy applied at the point
where new surface enters the repository.

### Nullable reference annotations: rejected for the current surface

`RS0036` (“declared public API is missing nullable annotations”) and `RS0041`
(“public API uses oblivious reference types”) are explicitly set to `none`.
The public projects keep `<Nullable>disable</Nullable>`, and the 2,646-line
shipped API file is oblivious. Enabling nullability would require annotating
the entire public surface and every public signature in one cutover; that is a
dedicated API rewrite, not a gate flip, and the repository has no external
consumers requiring a compatibility window. The decision is recorded in
`docs/quality/build-gates.md` and guarded by a test that prevents an accidental
`#nullable enable` in the API files while tracking remains disabled.

`PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` remain the single API
authority.

## Implementation

- `.editorconfig`: `RS0026`/`RS0027` at `error`; `RS0036`/`RS0041` at `none` with
  the rationale comment.
- `docs/quality/build-gates.md`: a new “API shape decisions” section documents
  the adopted and rejected rules, grandfathering, and the nullable cutover
  boundary.
- `scripts/quality/test_build_gates.py`: the committed-rule assertion covers the
  new severities; a positive control builds an unshipped probe that asserts
  RS0026, another that asserts RS0027, a correctly shaped addition that passes,
  and a shipped overload pair that is grandfathered. A second control locks the
  nullable-off decision. A combined shipped+unshipped parser also rejects a new
  wider overload that would otherwise bypass the shipped grandfathering.
- `PLAN.md`: the completed #261 item is removed from the Wave 1 follow-ups.

## Verification

- `python3 scripts/quality/test_build_gates.py PublicApiTests` — 5/5 passed;
  full gate suite 15/15 passed.
- `./scripts/build/quick.sh --all` — 0 warnings, 0 errors; no existing shipped
  API triggers RS0026/RS0027.
- `./scripts/quality/analyzer-report.sh` — 16 analyzer assemblies, 53.9s
  analyzer time, 66.5s build (81% share), manifest check passed against the
  263,000 ms budget.
- `./scripts/test/quick.sh --full` — 16,752 passed, 0 failed.
- `dotnet tool run csharpier check .` — clean (861 files).
- `python3 tools/test_lua_fixture_metadata.py` — 6/6 passed.
- `python3 scripts/quality/test_analyzer_manifest.py` — 34/34 passed.
- `check-plan-hygiene.py` and pre-commit — pending.
