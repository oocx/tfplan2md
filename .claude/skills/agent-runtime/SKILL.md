---
name: agent-runtime
description: Operating conventions shared by every role - delegating, committing, asking, running tests, model tiers, and artifact ownership. Load this before acting as any role.
---

# Agent Runtime

Conventions every role obeys. Role files under `.agents/roles/` state only what is
specific to their role and defer everything here. [AGENTS.md](../../../AGENTS.md)
carries the project-wide coding, commit and terminal rules; this skill covers how a
role *operates*.

This is also the only file that needs to change to support a second harness.

## Running as a role

Always **spawn each workflow stage as an isolated subagent** (or run
`scripts/code-review.sh` for `code-reviewer`). Never adopt implementation, review,
UAT, or release roles in-session. The isolated context is the main reason this workflow
is affordable and keeps role boundaries clean: a stage's file reads, test output and
search results never enter the parent thread.

Read the role file before acting as one. Do not improvise a role's boundaries — they
exist to keep artifact ownership clean, and the work-protocol gate checks that the
right roles ran.

## Model tiers

`.agents/tiers.json` is the single source of truth. Role files declare `tier:` (and
optional `effort:`), never a model name.

| Tier | Claude | Gemini | Antigravity `invoke_subagent` | Codex | Default effort (Claude / Gemini) |
|------|--------|--------|-------------------------------|-------|----------------------------------|
| deep | `opus` (Opus 5.5+) | `gemini-4-neon` | `pro` | `gpt-5.6-sol` | `medium` / `high` (`requirements-engineer`, `architect`: `high` / `high`) |
| standard | `sonnet` (Sonnet 5.5+) | `gemini-4-hydrogen` | `flash` | `gpt-5.6-terra` | session default |
| cheap | `sonnet` (Sonnet 5.5+) | `gemini-4-hydrogen` | `flash` | `gpt-5.6-luna` | session default |

Role frontmatter `effort:` overrides the tier's per-harness default in `.agents/tiers.json`.
In Claude Code, `scripts/sync-agent-config.sh` writes resolved `model:` and `effort:` into
`.claude/agents/*.md`, and `scripts/code-review.sh` passes `--effort` to `claude` and `agy`.
Antigravity `invoke_subagent` accepts only `Model` (`pro` / `flash`); `gemini-4-neon` (`pro`)
defaults to `high` effort.

**Cross-family code review pairing:**

| Orchestrator & implementer | Code Reviewer | Invoked via |
|----------------------------|---------------|-------------|
| `gemini` | `claude` (`opus`) | `scripts/code-review.sh --reviewer claude` (`claude` CLI) |
| `claude` | `gemini` (`gemini-4-neon`) | `scripts/code-review.sh --reviewer gemini` (`gemini` / `agy` CLI) |

Codex needs the full model slug. Bare `sol` / `terra` / `luna` are rejected by the API
("not supported when using Codex with a ChatGPT account").

**Escalation:** on rework attempt 2 or later, run the role one tier deeper (`cheap` ->
`standard` -> `deep`). Escalation stays pinned at `deep` for hard cases.

Delegate to the **cheap** tier for work whose output you do not need verbatim:
codebase search, "does this file exist", build and test runs where only pass/fail
matters. Do not delegate single file reads or one grep — the spawn costs more than
the call.

## Committing

Commit with `git` directly. Conventional Commits, types per AGENTS.md.

- **Commit before handing off.** The next role must see complete work.
- **Amend, don't stack fixups.** To correct work you just committed, use
  `git commit --amend`. Never create a "fix the previous commit" commit.
- Commit only files your role owns (see below).
- **Never create standalone `state.json`-only bookkeeping commits** (e.g., `docs: record
  gate` or `docs: route rework`). When `--gate`, `--rework`, `--question`, or a stage
  skip updates `state.json`, leave it in the working tree for the next role to commit
  alongside its real deliverable.

## Asking

The workflow runs unattended. There are exactly three gates — specification approval,
a genuinely contested architecture choice, and UAT for user-visible output changes.
They are defined in [docs/workflow.md](../../../docs/workflow.md).

**Away from a gate, do not block.** Record the question *and the assumption you are
proceeding on* in `state.json` → `open_questions`, then continue:

```bash
scripts/wp-append.sh --question "Should X do Y?" --assumed "Yes, matching Z"
```

The accumulated list surfaces at the next gate and in the PR description. This is a
deliberate inversion of the old "ask one question at a time and wait" rule, which made
unattended runs impossible.

**At a gate**, ask one question at a time and wait. If you offer alternatives, give
pros and cons and a recommendation with its reason.

When genuinely blocked: say you are blocked in one sentence, summarise what is done,
state what remains, and ask one question.

## Running tests

Use the `run-dotnet-tests` skill. Never call `dotnet test` directly — the .NET 11 SDK has two
test runners and a direct call from the repo root fails with `MSB1001`.

Test naming: `MethodName_Scenario_ExpectedResult`. TUnit is the only test framework in
this project.

## Work protocol

Every role appends an entry to `<work-item>/work-protocol.md` after completing its work
and before handing off:

```bash
scripts/wp-append.sh --role "Developer" \
  --summary "..." --artifacts "..." --problems "None"
```

Record problems honestly — the Retrospective reads them, and a problem that was never
logged cannot be fixed. `scripts/workflow-gate.sh` blocks release when a required role
has no entry.

## Artifact ownership

Each artifact has exactly one owning role. Do not edit another role's artifacts; hand
back instead.

| Artifact | Owner |
|----------|-------|
| `src/`, `src/tests/` | Developer |
| `docs/`, `README.md` (global docs affected by code changes) | Developer |
| `docs/workflow.md`, `AGENTS.md` | Workflow Engineer |
| `specification.md` | Requirements Engineer |
| `analysis.md` | Issue Analyst |
| `design.md`, `docs/adr-*.md` | Architect (Developer checks off task items in `design.md`) |
| `docs/workflow/NNN-<slug>/tasks.md` | Workflow Engineer |
| `code-review.md` | Code Reviewer |
| `uat-plan.json`, `uat-plan.md` | Developer (to `design.md`'s UAT plan on features, or `analysis.md` on fixes) |
| `uat-report.md` | UAT Tester |
| UAT PRs and their comments | UAT Tester |
| `release-notes.md`, the PR, the release | Release Manager |
| `retrospective.md` | Retrospective |
| `.agents/`, `AGENTS.md`, `scripts/` workflow tooling | Workflow Engineer |
| `website/src/` | Web Designer |

`work-protocol.md` is append-only, and only through `scripts/wp-append.sh`.

`state.json` belongs to the driver. Roles never write `stage`, `status` or `gates.*`
directly — a role that could write a gate field could clear a rejection the Maintainer
had already made. The one field a role sets is `arch_contested`, and only the Architect
sets it.

If `scripts/wp-append.sh` or `scripts/workflow-next.sh` cannot run (for example,
because a required dependency such as `jq` is missing), **stop and report blocked** —
never hand-edit `state.json` or `work-protocol.md`.

## Reporting

End a turn with what changed, what is next, and what you need — or "Nothing" if
unblocked. Keep it short; the work-protocol entry is the durable record, not the chat.

When handing off, state what you completed, which files you touched, and the specific
next action for the receiving role.
