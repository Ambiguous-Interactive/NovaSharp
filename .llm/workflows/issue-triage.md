# Issue triage

Use this workflow when `PLAN.md` has fewer than three ready `Now` items or
when the open backlog has not been reviewed in the last month. Do not run a full
inventory on every goal run.

## Inputs and scope

- Batch 20–30 issues at a time, oldest untriaged first, then newly opened issues.
- Use [github-interaction](github-interaction.md) for reads and writes.
- Confirm an item is still present on `main` and whether a linked PR or newer
  issue supersedes it before changing state.

## Decisions

For every issue in the batch, record one outcome:

- **Ready leaf** — has observable player, host, or client impact; includes a
  reproduction, reference-Lua evidence, or measured gate; and states an exit
  check that fits one session. Keep it open and eligible for `PLAN.md`.
- **Epic or research** — groups related work but cannot exit in one session.
  Keep the detail in the issue, link its leaf issues, and do not put the epic in
  `PLAN.md`.
- **Needs information** — add one comment naming the missing reproduction,
  version, platform, or decision; label it and stop.
- **Duplicate, superseded, or obsolete** — close with a comment linking the
  surviving issue, change, or rationale. Do not keep unactionable backlog.

Use the smallest label set: existing type labels (`bug`, `enhancement`) plus
area labels `api`, `correctness`, `performance`, `quality`, `unity`, `godot`,
and `tooling`. Ordering and priority live in `PLAN.md`, not in another field.

## Finish

1. Add at most five ready leaf issues to the active queue in `PLAN.md`, ordered
   by observable impact. Link each to its issue; do not copy the issue body.
1. Apply or remove labels and close or comment only on issues whose state you
   verified. Batch writes and keep comments concise.
1. Report what changed by category and what remains untriaged. Judge health by
   passing host scenarios, ready defects, API baseline churn, and age of
   untriaged bugs—not by the total open-issue count.
