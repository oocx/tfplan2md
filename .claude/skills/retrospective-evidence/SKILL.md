---
name: retrospective-evidence
description: Where to find objective evidence about a completed cycle - work protocol, workflow state, git history and CI.
---

# Retrospective Evidence

A retrospective is only as good as what it can point at. This is where the objective
record lives.

## The highest-signal source is `state.json`

```bash
jq '{attempts, open_questions, gates}' docs/<type>/NNN-<slug>/state.json
```

- **`attempts`** — a stage that ran three times is a workflow defect, not bad luck.
  Look at *why* it repeated: an unclear specification usually shows up as repeated
  Developer rework, not as a Requirements Engineer problem.
- **`open_questions`** — a question nobody answered means a role proceeded on an
  assumption. If the assumption turned out wrong, that is a finding about the gate
  design, not about the role.
- **`gates`** — a gate that was never contested when it should have been, or one that
  fired on something trivial, is a rule worth adjusting.

## The work protocol

`work-protocol.md` carries each role's own account, including the
**Problems Encountered** field. Read those first: they are the closest thing to a
first-hand incident report, and a problem that was logged and then ignored is a worse
finding than the problem itself.

Entries carry a **Cost** line (`<tokens> tokens, <duration>`, or `unavailable (<why>)`)
recorded by the driver or by `code-review.sh`; `workflow-gate.sh work-protocol` requires
one on every entry of items created from 2026-12-06. Use those figures for cost analysis;
where one is missing or unavailable, say so rather than estimating it.

`state.json` → `accepted_findings` lists review findings the Maintainer accepted at the
attempt cap, each with its follow-up item. Check that the follow-up exists.

## Git history

Start with the retained work item's Release Manager entry to identify the merged PR and
published release. Use the merged PR's recorded base and head commits to inspect the
delivery commit range, and corroborate it with the release and CI history:

```bash
git log --oneline <pr-base>..<pr-head>          # how often delivery work was redone
git log --format='%s' <pr-base>..<pr-head> | cut -d: -f1 | sort | uniq -c
```

Repeated commits touching the same file, or a string of `fix:` commits after a
`feat:`, tell you where the work actually went.

Do not use `origin/main..HEAD` for a post-release retrospective running directly on `main`.
At that point the delivery commits are already on `main` (so `origin/main..HEAD` is empty
once synced with `main` and hides the cycle being reviewed). If the Release Manager entry,
merged PR, release, or CI record does not establish a fact, say the evidence is
unavailable rather than reconstructing it from memory.

## CI

```bash
scripts/check-workflow-status.sh list
```

What failed, and *how late* it failed. A failure caught in PR Validation that a role
could have caught locally is an argument for moving the check earlier.

## What this skill replaced

Retrospectives used to be driven by VS Code chat exports, parsed by
`scripts/analyze-chat.py`. Those exports do not exist outside VS Code, and the metrics
they produced (model usage, tool invocation counts, approval friction) measured the
harness rather than the workflow. The sources above measure the work.

## Writing the finding

Every improvement opportunity needs three things or it is a wish:

1. The evidence — which of the above, quoted.
2. The change location — the file that would change.
3. The verification — how you would know it worked.
