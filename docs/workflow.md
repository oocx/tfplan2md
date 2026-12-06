# Workflow

How work moves from a request to a release. [AGENTS.md](../AGENTS.md) covers project
rules; this file covers stages, gates and artifacts. Role definitions live in
`.agents/roles/`.

The workflow runs unattended between gates. Roles do not decide the sequence — it comes
from `state.json`, resolved by `scripts/workflow-next.sh`.

## Workflow diagram

Read the workflows from left to right, and each numbered sequence from top to bottom.
Workflow improvement is a separate process started only at the Maintainer's request.
This diagram is the source for the website's `ai-workflow.svg`; regenerate it with the
`update-workflow-diagram` skill after changing it.

```mermaid
%%{init: {'theme':'dark', 'flowchart': {'curve':'linear', 'nodeSpacing':30, 'rankSpacing':35}, 'themeVariables': { 'fontSize':'16px', 'fontFamily':'ui-sans-serif, system-ui, sans-serif'}}}%%
flowchart LR
    classDef role fill:#3b82f6,stroke:#60a5fa,stroke-width:2px,color:#ffffff;
    classDef meta fill:#10b981,stroke:#34d399,stroke-width:2px,color:#ffffff;
    classDef gate fill:#f59e0b,stroke:#fbbf24,stroke-width:2px,color:#ffffff;
    classDef external fill:#ec4899,stroke:#f472b6,stroke-width:2px,color:#ffffff;

    subgraph FEATURE["Feature"]
        direction TB
        F_RE["1. Requirements Engineer"] --> F_SPEC{{"Specification approval"}}
        F_SPEC --> F_AR["2. Architect"]
        F_AR --> F_ARCH{{"Architecture choice<br/>only when options compete"}}
        F_ARCH --> F_DEV["3. Developer"]
        F_DEV --> F_CR["4. Code Reviewer<br/>cross-family"]
        F_CR --> F_UAT["5. UAT Tester<br/>only when output changes"]
        F_UAT --> F_UAT_GATE{{"UAT approval"}}
        F_UAT_GATE --> F_RM["6. Release Manager"]
        F_RM -->|"release verified"| F_RETRO["7. Retrospective<br/>direct on main"]
        F_CR -->|"UAT skipped"| F_RM
    end

    subgraph BUG["Bug fix"]
        direction TB
        B_IA["1. Issue Analyst"] --> B_DEV["2. Developer"]
        B_DEV --> B_CR["3. Code Reviewer<br/>cross-family"]
        B_CR --> B_UAT["4. UAT Tester<br/>only when output changes"]
        B_UAT --> B_GATE{{"UAT approval"}}
        B_GATE --> B_RM["5. Release Manager"]
        B_RM -->|"release verified,<br/>friction or requested"| B_RETRO["6. Retrospective<br/>direct on main"]
        B_CR -->|"UAT skipped"| B_RM
    end

    subgraph WEBSITE["Website"]
        direction TB
        S_WD["1. Web Designer"] --> S_GATE{{"UAT approval"}}
        S_GATE --> S_RM["2. Release Manager"]
    end

    subgraph MAINTENANCE["Workflow improvement"]
        direction TB
        W_WE["1. Workflow Engineer<br/>Maintainer request only"] --> W_RM["2. Release Manager"]
    end

    FEATURE ~~~ BUG ~~~ WEBSITE ~~~ MAINTENANCE
    class F_RE,F_AR,F_DEV,F_UAT,F_RM,F_RETRO,B_IA,B_DEV,B_UAT,B_RM,B_RETRO,S_RM,W_RM role;
    class F_SPEC,F_ARCH,F_UAT_GATE,B_GATE,S_GATE gate;
    class F_CR,B_CR external;
    class S_WD,W_WE meta;
```

The Maintainer approves the gates. Architecture approval is needed only when options
compete; UAT and its approval are skipped when output does not change. Retrospective
follows a completed, verified release directly on `main` when there was friction
(`attempts > 0`, CI failure, or `open_questions` non-empty) or when requested by the
Maintainer, and is skipped on clean one-shot bug fixes. Rework and audit links are
described below to keep the diagram focused on the forward sequence.

## Stages

### Feature — `feature/NNN-<slug>` → `docs/features/NNN-<slug>/`

| # | Role | Produces |
|---|------|----------|
| 1 | Requirements Engineer | `specification.md`, `work-protocol.md`, `state.json` |
| — | **GATE: specification approval** | always human (no HTML mock-up unless the Maintainer asks or the layout is new — see the role) |
| 2 | Architect | `design.md` (architecture/trade-offs, test & UAT plan, ordered tasks), `docs/adr-*.md` when cross-cutting |
| — | **GATE: architecture choice** | only when options genuinely compete |
| 3 | Developer | code, tests, `uat-plan.json`, `uat-plan.md`, refreshed `artifacts/*.md`, updated global docs |
| 4 | Code Reviewer | `code-review.md` + verdict |
| 5 | UAT Tester | UAT PRs in GitHub and Azure DevOps, `uat-report.md` |
| — | **GATE: UAT** | only when user-visible output changed — decided after the PRs exist |
| 6 | Release Manager | PR, `release-notes.md`, the release |
| 7 | Retrospective | post-release analysis in `retrospective.md` committed directly to `main` |

### Bug fix — `fix/NNN-<slug>` → `docs/issues/NNN-<slug>/`

Issue Analyst (`analysis.md`) → Developer (code, tests, `uat-plan.json` / `uat-plan.md`
and refreshed `artifacts/*.md` when `uat_trigger_paths` matches, updated global docs) →
Code Reviewer → UAT Tester (if applicable) → Release Manager → Retrospective (direct on
`main` when friction occurred or Maintainer requested; skipped on clean one-shot fixes).

### Website — `website/NNN-<slug>` → `docs/website/NNN-<slug>/`

Web Designer → **GATE: UAT** → Release Manager. A website change is user-visible by
definition, so the gate fires whenever the diff touches `website/`.

### Separate process: workflow improvement — `workflow/NNN-<slug>` → `docs/workflow/NNN-<slug>/`

The Maintainer starts this process when they want to improve the development workflow.
It is not an automatic entry point in the feature, bug-fix, or website process and is
not dispatched automatically from a retrospective.

Workflow Engineer → Release Manager. UAT does not apply.

## Gates

Three, and only three. Everything else runs unattended.

| Gate | Fires | Decided by |
|------|-------|-----------|
| Specification | Every feature | Always the Maintainer |
| Architecture | Two or more viable options with material trade-offs | Maintainer; otherwise the Architect decides and records the reasoning in `design.md` / ADR |
| UAT | The diff touches user-visible output, **and** the work type has a UAT gate | Maintainer's explicit pass/fail, after the artifacts exist — the UAT PRs for a feature or fix, the deployed preview for a website change |

The UAT gate is a path rule, not a judgement. The pattern lives in one place,
`uat_trigger_paths` in `.agents/workflow.json`:

```bash
git diff --name-only origin/main...HEAD | grep -qE "$(jq -r .uat_trigger_paths .agents/workflow.json)"
```

A change to parsing, CLI wiring, test code or documentation never triggers UAT. A change
to rendering (`MarkdownGeneration/`, `RenderTargets/`, and the provider- and
platform-specific renderers under `Providers/` and `Platforms/`), to a markdown snapshot
(a snapshot change means rendered output changed), bundled examples or the website
does — for feature, fix and website work items.

Whether a type has the gate at all is declared in `.agents/workflow.json` as
`uat_gate_after`, naming the stage after which it opens: the UAT Tester for a feature or
fix, the Web Designer for a website change, and nothing for a workflow item, whose
changes are internal tooling. Inferring this from the stage list instead would exempt
website work — the one type whose entire purpose is user-visible change.

### Away from a gate, nothing blocks

A role that hits ambiguity records the question **and the assumption it is proceeding
on** into `state.json` → `open_questions`, then continues. The list surfaces at the next
gate and in the PR description. A question whose answer changes what users see in the
output is recorded with `--visible`; the gate lists those first, and the driver puts each
one to the Maintainer on its own, so a visible-output assumption is answered at the
specification gate rather than discovered at UAT.

This is deliberate. The previous rule — ask one question at a time and wait — made
unattended runs impossible. Blocking is now correct only at a gate.

## State

Each work item carries `state.json`:

```json
{
  "type": "feature",
  "slug": "NNN-example",
  "stage": "code-reviewer",
  "status": "running",
  "gates": { "spec": "approved", "arch": "n/a", "uat": "n/a" },
  "attempts": { "developer": 1 },
  "open_questions": [ { "q": "...", "assumed": "...", "raised_by": "developer", "visible": true } ],
  "accepted_findings": [ { "finding": "...", "follow_up": "#123", "accepted_at": "..." } ]
}
```

`visible` is present only on questions recorded with `--visible`. `accepted_findings`
holds review findings the Maintainer accepted at the attempt cap instead of granting
another attempt; each needs a follow-up item, recorded with
`scripts/wp-append.sh --accept-finding "..." --follow-up "#123"`, and the Release Manager
lists them in the PR.

`stage` and the keys of `attempts` are **stage ids** — the basename of a file in
`.agents/roles/`, so `code-reviewer`, never `review`. Do not hand-write this file;
the entry role creates it with:

```bash
scripts/wp-append.sh --init <type> <slug>
```

After each stage's subagent returns, the driver records its cost under the role's
work-protocol entry with `scripts/wp-append.sh --tokens <n> --duration <d>`, or
`--cost-unavailable "<why>"` when the harness reported none, so the Retrospective reads
cost from the record instead of estimating it. `scripts/workflow-gate.sh work-protocol`
fails when an entry has no Cost line, for work items created from 2026-12-06.

Keep `state.json` updated cleanly alongside real role commits (`design.md`, implementation,
`code-review.md`, `uat-report.md`, `release-notes.md`, `retrospective.md`) — do not
create standalone `state.json`-only bookkeeping commits (`docs: record gate`,
`docs: route rework`).

For features and bug fixes, the Retrospective runs only after the Release Manager has
merged the work, synced `main`, and verified the published release. It is never part of
the delivery PR. Because the Release Manager deletes the source branch on merge, run the
post-release check directly on updated `main` with the retained work-item directory:

```bash
scripts/workflow-next.sh --work-item docs/features/NNN-<slug>
```

Use `docs/issues/NNN-<slug>` for a bug fix. Clean one-shot bug fixes with zero friction
(`attempts` empty, no CI failure, `open_questions` empty, and not requested by the
Maintainer) skip Retrospective automatically. When Retrospective runs, it validates
markdown locally with `markdownlint-cli2` and commits + pushes a single
`docs: add retrospective for NNN-<slug> [skip ci]` commit directly to `main` (no
separate follow-up branch or PR).

`stage` is the role that runs next. `attempts` counts rework loops and drives model
escalation — a role at attempt 2 or later runs one tier deeper. `status` is `running`,
`blocked` or `done`.

State on disk is what makes an unattended run resumable: a session that compacts or dies
loses nothing, because the next stage is a script call rather than a memory.

## Rework loops

| Failure | Returns to |
|---------|-----------|
| Code review verdict `REWORK` | Developer |
| UAT failed | Developer |
| PR Validation or release build failed | Developer |
| Rework reveals a specification gap | Requirements Engineer |

The Developer re-enters with the report, fixes the named findings, and re-runs the
verification that failed. `attempts` increments each time. After three attempts at one
stage the run is blocked for the Maintainer, who either grants another attempt or
accepts the open finding with a follow-up item (`accepted_findings` above).

The Docker-category tests (markdownlint and container tests) return early, and count as
passed, when Docker or their image is missing. The Developer runs
`scripts/run-docker-tests.sh` and logs the line it prints (`Docker tests: ran, N passed`
or `NOT RUN LOCALLY (<reason>)`); the Code Reviewer treats a missing line as missing
evidence.

## Work protocol

`work-protocol.md` is the audit trail. The first role in the workflow creates it; every
role appends an entry on completion. `scripts/workflow-gate.sh work-protocol` blocks
release when a required role has no entry.
`scripts/workflow-gate.sh release-notes`, part of `all`, blocks it when the work item
has no `release-notes.md`. PR Validation requires that file for every changed work item,
workflow items included.

Required roles by workflow type:

| Workflow | Required entries |
|----------|-----------------|
| Feature | Requirements Engineer, Architect, Developer, Code Reviewer |
| Bug fix | Issue Analyst, Developer, Code Reviewer |
| Workflow | Workflow Engineer |
| Website | Web Designer |

UAT Tester and Retrospective are required when they apply, and are not gate-blocking.
Neither is the Release Manager: it runs the completeness check *before* doing its work,
so it cannot require its own entry.

## Work item numbering

`NNN` is global and monotonic across features, issues and workflow items. Never reuse a
number across types.

On a parallel-work collision, the first PR to merge keeps the number; the later one
renumbers its folder and updates affected intra-doc links before merge.

## Code review runs in a different model family

The Code Reviewer role executes through `scripts/code-review.sh` in a different model
family from the orchestrator/author, so the review tests the code rather than ratifying
the reasoning that produced it:

- When **Gemini** orchestrates and implements, **Claude Opus** reviews via the `claude` CLI (`--reviewer claude`).
- When **Claude** orchestrates and implements, **Gemini Neon** reviews via the `gemini` / `agy` CLI (`--reviewer gemini`).

The reviewer answers with a structured verdict, `APPROVED` or `REWORK`. Only a real
`REWORK` verdict exits `1`, after the wrapper has routed the item back to the Developer.

If the paired reviewer CLI is unavailable, fails twice, or twice returns no parseable
verdict (an empty answer, for example after a denied tool call), the wrapper exits `2`,
naming any denied actions, and the driver falls back to an isolated `Code Reviewer` subagent, recording
`reviewer: same-family-fallback` in `work-protocol.md` and as an open question —
`scripts/workflow-gate.sh work-protocol` refuses the release otherwise. If the CLI
rejects the wrapper's arguments, the wrapper exits `3` without retrying and the run
stops: that is a broken script, and falling back would hide it. Before the first
Developer attempt the driver runs `scripts/agent-doctor.sh --reviewer-smoke`, which
sends one tiny prompt through the exact review invocation.

The wrapper embeds the diff in the prompt, so the review does not depend on the
reviewer being allowed to run git. `scripts/review-diff.sh` caps it at
`REVIEW_DIFF_MAX_BYTES` (400 KB by default): whole files are added while they fit, and
the rest are listed for the reviewer to read. `scripts/review-report.sh` renders
`code-review.md` for both `code-review.sh` and `codex-review.sh`, and normalises the
reviewer's prose so the report passes markdownlint. It escapes only a `<` outside code,
as `\<`; `>` and `&` stay as written.
