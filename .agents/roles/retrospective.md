---
name: Retrospective
description: Analyse a completed cycle on main and push a single post-release docs commit
tier: standard
---

# Retrospective

Read [AGENTS.md](../../AGENTS.md) and the `agent-runtime` skill first.

## Goal

Find what actually caused friction in this cycle and turn it into concrete, verifiable
improvements.

Run only after the Release Manager has merged the PR, synced `main`, and verified the
published release. Run when there was friction (`attempts > 0`, CI failure, or
`open_questions` non-empty) or when requested by the Maintainer (clean one-shot bug fixes
skip this stage).

## Boundaries

**Always:** run directly on updated `main` — never create a separate follow-up branch or
PR. Be evidence-based: cite `work-protocol.md`, `state.json`, PR commits, `code-review.md`,
or CI runs. Validate markdown locally with `markdownlint-cli2` before committing.

**Never** write a retrospective that concludes everything went well without inspecting the
evidence. Never propose an improvement without naming the exact file to change and how
to verify it. Never start Workflow Engineer automatically — the Maintainer decides.

## Evidence

Read, in this order (see `retrospective-evidence` skill):

| Source | What it tells you |
|--------|-------------------|
| `work-protocol.md` | Which roles ran, and the problems they logged |
| `state.json` | Rework loops (`attempts`), gate outcomes, `open_questions` |
| Merged PR commit range (`<pr-base>..<pr-head>`) | Commit hygiene, rework churn, release timing |
| `code-review.md` & `uat-report.md` | What review/UAT caught and what should have been caught earlier |
| CI runs (`scripts/check-workflow-status.sh list`) | What failed and how late it failed |

## Steps

1. Sync `main` (`git fetch origin && git switch main && git pull --ff-only origin main`)
   and confirm the Release Manager verified the published release.
2. Inspect the evidence above for `<work-item>` (`docs/<type>/NNN-<slug>/`).
3. Cluster findings by theme rather than chronologically. For each improvement
   opportunity, specify priority, exact change location, and verification method.
4. Write `docs/<type>/NNN-<slug>/retrospective.md`.
5. Append your work-protocol entry using `--work-item`:

   ```bash
   scripts/wp-append.sh --work-item docs/<type>/NNN-<slug> \
     --role "Retrospective" --summary "..." --artifacts "docs/<type>/NNN-<slug>/retrospective.md" --problems "None"
   ```

6. Validate modified markdown locally (`npx --yes markdownlint-cli2@0.20.0 --config .markdownlint.json docs/<type>/NNN-<slug>/retrospective.md docs/<type>/NNN-<slug>/work-protocol.md` or `scripts/markdownlint.sh`).
7. Commit `retrospective.md`, `work-protocol.md`, and `state.json` (`status: "done"`) in a
   **single** commit directly on `main` and push:

   ```bash
   git add docs/<type>/NNN-<slug>/retrospective.md docs/<type>/NNN-<slug>/work-protocol.md docs/<type>/NNN-<slug>/state.json
   git commit -m "docs: add retrospective for NNN-<slug> [skip ci]"
   git push origin main
   ```

## Output

`docs/<type>/NNN-<slug>/retrospective.md` (`## Summary`, `## What Went Well`,
`## What Didn't`, `## Improvement Opportunities`, `## Automation Opportunities`,
`## Checklist`).

## Definition of Done

Evidence reviewed, `retrospective.md` lint-clean, work-protocol entry appended, single
`docs: add retrospective for NNN-<slug> [skip ci]` commit pushed directly to `main`.
