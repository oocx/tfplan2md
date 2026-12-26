---
name: run-workflow
description: Drive a work item through the workflow in auto mode - resolve the next stage, run it, advance state, and stop only at gates.
---

# Run Workflow

The driver. Runs a work item from its current stage to completion, stopping only at
the three gates. Read [docs/workflow.md](../../../docs/workflow.md) for the stages and
gate rules, and the `agent-runtime` skill for how roles operate.

## The loop

```bash
scripts/workflow-next.sh --harness <claude|gemini>   # what runs next, and with which model
# ... run that stage; the role appends its own work-protocol entry ...
scripts/workflow-next.sh --harness <claude|gemini>   # repeat
```

**You do not call `wp-append.sh --role`.** The role that ran the stage appends its own
entry before returning, and that append is what advances the stage. A second append
from the driver would advance past whichever role is now current, silently skipping it.
`wp-append.sh` refuses a `--role` that does not match the current stage, so a duplicate
call fails loudly rather than corrupting the run — but the rule is that completion has
exactly one owner.

The driver does use `wp-append.sh` for `--gate` and `--rework`, which are its own
decisions rather than a role's.

`workflow-next.sh` derives everything from the branch name and `state.json`. Note that
it is not purely a query: it advances past a skipped UAT stage and records that UAT is
required, so calling it is part of driving the run rather than inspecting it. Use
`scripts/workflow-gate.sh status` when you only want to look. It costs
almost nothing and needs no memory of previous turns, so a session that compacted or
died resumes by calling it again.

Exit codes: `0` a stage is ready, `2` blocked at a gate.

## Running a stage

The driver must **not** investigate `src/` or author a code-level implementation plan
in-session (including when running in Plan Mode); its plan is only to run
`scripts/workflow-next.sh` and spawn the reported role subagent.

Always spawn the role as an isolated **subagent** with the model (and effort, when
reported) `workflow-next.sh` prints — never adopt implementation, review, UAT, or release
roles in-session. Claude Code picks up `model` and `effort` from `.claude/agents/<stage>.md`. That
isolation is why this workflow is affordable and keeps role boundaries intact. Give it:

> Act as the `<Role>` role. Read `.agents/roles/<stage>.md` and the `agent-runtime`
> skill, then do your stage for the work item in `<work-item-dir>`.

Do not paste the role file into the prompt; the subagent reads it. Do not add your own
instructions about how to do the role's job — if they were needed, they belong in the
role file.

**Record each stage's cost** right after its subagent returns, from the usage the
harness reports for it (the role cannot see its own usage). The line lands under the
entry the role just appended:

```bash
scripts/wp-append.sh --tokens 150k --duration "9 min"
scripts/wp-append.sh --cost-unavailable "<why>"   # when the harness reported no usage
```

This is not optional: `workflow-gate.sh work-protocol` fails the release when any entry
has no Cost line. `code-review.sh` records its own cost from the reviewer CLI's output,
or `unavailable` when the CLI reports none.

**Before the first `developer` attempt**, check that the cross-family reviewer works, so
a broken reviewer is fixed before the review is due rather than discovered by it:

```bash
scripts/agent-doctor.sh --reviewer-smoke --harness <claude|gemini>
```

If it fails, stop and report blocked: the review would otherwise degrade to the same
model family.

**One exception:** the `code-reviewer` stage runs in the paired cross-family CLI via
`scripts/code-review.sh`, not as a subagent:

```bash
scripts/code-review.sh --reviewer claude <work-item-dir>   # when Gemini orchestrates/implements
scripts/code-review.sh --reviewer gemini <work-item-dir>   # when Claude orchestrates/implements
```

Its exit code decides what happens next, and it advances the stage itself:

| Exit | Meaning | What you do |
|------|---------|-------------|
| 0 | APPROVED | Continue the loop |
| 1 | REWORK | Continue the loop — it has already routed back to the Developer |
| 2 | reviewer CLI unavailable, or failed or returned no verdict twice (an empty answer is never REWORK) | Spawn an isolated `Code Reviewer` subagent instead (which reads `.agents/roles/code-reviewer.md` and writes `code-review.md`), pass `--problems "reviewer: same-family-fallback"` on its work-protocol entry, **and** record why with `wp-append.sh --question "Code review ran same-family: <reason>" --assumed "..."`. `workflow-gate.sh work-protocol` fails a fallback without that question |
| 3 | reviewer CLI rejected the script's arguments | Do **not** fall back. The script is broken, not the CLI: stop and report blocked with the printed error, so the Maintainer can start a Workflow Engineer fix |
| 4 | the script itself was called wrongly (unknown flag, missing value, `--base` not an ancestor of HEAD, unwritable report path); no review ran | Fix the call and run it again |

Exit 2, 3 and 4 are **not** rework signals. Treating either as one sends the Developer back
for a review that never happened.

## Starting a new work item

The entry role creates the branch, the folder, `work-protocol.md` and `state.json`:

| Request | Entry role | Branch |
|---------|-----------|--------|
| New feature | Requirements Engineer | `feature/NNN-<slug>` |
| Bug | Issue Analyst | `fix/NNN-<slug>` |
| Workflow improvement requested by the Maintainer | Workflow Engineer | `workflow/NNN-<slug>` |
| Website change | Web Designer | `website/NNN-<slug>` |

Reserve `NNN` with the `next-issue-number` skill. Do not ask which role to start with —
determine it from the request and delegate; the entry role asks the clarifying
questions, because that is its job and not yours.

## Gates

When `workflow-next.sh` exits 2, stop and put the question to the Maintainer, along with
any `open_questions` accumulated since the last gate. It prints questions marked
`--visible` (the answer changes what users see) first: put each of those to the
Maintainer on its own and record the answer, rather than folding them into "approve the
spec". Then record the decision:

```bash
scripts/wp-append.sh --gate spec --decision approved
```

Do **not** create a standalone `state.json` commit (`docs: record gate ...`) after
recording the decision — leave `state.json` in the working tree so the next role commits
it alongside its real deliverable.

`arch` is only pending when the Architect wrote `arch_contested: true`. `uat` is skipped
automatically when the diff does not touch user-visible output — the driver reports the
skip and moves on.

## After release

For features and bug fixes, the Release Manager merges the PR, switches to `main` and
pulls (`git pull --ff-only origin main`), and verifies the published release before
checking whether Retrospective applies:

```bash
scripts/workflow-next.sh --work-item docs/features/NNN-<slug>
```

Use `docs/issues/NNN-<slug>` for a bug fix. Retrospective runs when there was friction
(`attempts > 0`, CI failure, or `open_questions` non-empty), on features, or when
requested by the Maintainer (`--force-retrospective`) — and skips automatically on clean
one-shot bug fixes.

When Retrospective runs, it operates directly on updated `main` (no separate follow-up
branch or PR), validates markdown locally with `markdownlint-cli2`, appends its entry
via `scripts/wp-append.sh --work-item <path> --role "Retrospective" ...`, and commits +
pushes a single `docs: add retrospective for NNN-<slug> [skip ci]` commit to `main`.
Start Workflow Engineer only when the Maintainer asks for workflow improvements.

## Rework

**The code reviewer routes its own rework.** `code-review.sh` (and `codex-review.sh`) calls
`--rework` itself before exiting 1, so do not call it again — a second call counts the
same rejection twice and can block the run after two failed reviews instead of three.

For a UAT failure, use the gate; for a build failure, call rework yourself:

```bash
scripts/wp-append.sh --gate uat --decision rejected      # UAT failed
scripts/wp-append.sh --rework release-manager --reason "PR validation failed"
```

Do **not** create a standalone `state.json`-only commit (`docs: route rework ...`) — let
the Developer commit the updated `state.json` together with the rework fix. After
`scripts/code-review.sh` runs, commit `code-review.md`, `work-protocol.md`, and
`state.json` together (or let Developer carry `state.json` on rework if no report changed).

Both route back to the Developer and increment `attempts`, which escalates the model
one tier. Escalating forever is not a strategy: **after three attempts at the same
stage, stop and involve the Maintainer.** Repeated failure at one stage is usually a
specification problem wearing an implementation costume.

If the Maintainer then accepts an open review finding instead of granting another
attempt, the gap still needs an owner. File a follow-up item for it (a GitHub issue with
the finding, the review round and the work item), then record both:

```bash
scripts/wp-append.sh --accept-finding "Round 3 Major: no tests for X" --follow-up "#123"
```

`--accept-finding` refuses to run without `--follow-up`. The Release Manager lists the
accepted findings in the PR. On feature 163 three untested rules were accepted this way
with only an open question to show for it, and shipped with no item to fix them.

## Before release

```bash
scripts/workflow-gate.sh all
```

Non-zero means a required role never logged its work, and the release does not proceed.

## What not to do

- Do not investigate `src/` or write a code-level implementation plan in the driver
  session (including in Plan Mode). Only plan and execute the workflow loop.
- Do not do a role's work yourself. If the Developer's stage is next, spawn the
  Developer — writing the code yourself defeats the isolation the workflow is built on.
- Do not skip a stage because it seems unnecessary. The work-protocol gate will refuse
  the release, and you will have lost the intervening work.
- Do not hand-edit `state.json` or `work-protocol.md` when `scripts/workflow-next.sh`
  or `scripts/wp-append.sh` fails — stop and report blocked instead.
- Do not create standalone `state.json`-only bookkeeping commits (`docs: record gate`,
  `docs: route rework`). Keep `state.json` updated alongside real role commits.
- Do not bundle unrelated `.agents/` or `scripts/` workflow changes or premature
  `release-notes.md` edits onto `feature/` or `fix/` branches.
- Do not self-review or log a `Code Reviewer` entry without running
  `scripts/code-review.sh` or an isolated `Code Reviewer` subagent that writes
  `code-review.md`.
- Do not block on a question away from a gate. Record it with an assumption
  (`wp-append.sh --question ... --assumed ...`) and continue.
