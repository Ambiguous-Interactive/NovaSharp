# Goal

Advance the next ready item in [PLAN.md](PLAN.md) through one green pull request and merge it.

## Run contract

1. Check `main` CI first. If it is red, reproduce, root-cause, and fix that breakage as this run's single outcome.
1. Otherwise take the first `Now` item in `PLAN.md` whose exit check fits one session. If it is already claimed or blocked, move to the next ready item instead of widening scope.
1. Implement one observable outcome, verify it against the repository gates, open or update one PR, address actionable feedback, and merge when required CI is green.
1. Record evidence in `progress/session-NNN-brief-description.md`, update the linked issue, and remove or advance the `PLAN.md` item in the same change.
1. Stop at merge or at the under-two-hour session limit. If the item is incomplete, leave a green checkpoint in `progress/` and keep the remainder in `PLAN.md`.

## Boundaries

- Do not inventory the entire issue tracker on every run. Triage in batches using [issue triage](.llm/workflows/issue-triage.md) when the ready queue runs low.
- Do not create a follow-up issue for every incidental finding. Fix small problems in the current change; file only actionable items with observable impact and evidence.
- Do not stack PRs or bundle unrelated queue items. Follow [AGENTS.md](AGENTS.md) for API, correctness, quality, and Git policy.
- Generated API artifacts and documentation follow the public API baseline defined in [Host API](docs/HostApi.md#api-authority); do not generate them from an unstable sample-only surface.
