# Retrospective: 159 ABAC Condition Display

## Summary

Feature 159 shipped as v1.51.0 (PR #700, 21 commits, 2026-12-04). The product work
went well: one Developer pass, review findings were all Minor, and UAT was approved.
The cycle cost far more than it needed to, for two reasons.

1. The cross-family code review never ran. `scripts/code-review.sh --reviewer gemini`
   has a flag-ordering defect on the `agy` path, so both reviews were done by a
   same-family Opus subagent (about 270k tokens that should have gone to Gemini).
2. Tooling friction (permissions, hooks, UAT gating, UAT freshness, a timing-out lint
   test, snapshot script, release screenshot) cost one UAT rework round and several
   manual workarounds, none of them product-related.

Evidence: `state.json` (`attempts.developer: 1`, 12 `open_questions`, all gates
resolved), `work-protocol.md` (Problems fields for Developer, both Code Reviewer
entries, Release Manager), `code-review.md`, `uat-report.md`, and the PR range
`622248dc..d1dbe535` (21 commits, 18:19 to 21:06 on 2026-12-04). Per-stage token and
duration figures are the orchestrator's approximations and are not recorded in the
repo.

## What Went Well

- Test-first Developer pass with all 12 design tasks done in one attempt; the
  review found 0 Blockers and 0 Major.
- The Architect resolved the spec gaps and verified claims against live Microsoft data
  (only Owner, UAA and RBAC Admin grant `roleAssignments/write` unconditionally). That
  prevented a design that would have raised 23 false High warnings.
- Reviewer probes (ambiguous AND/OR, sensitive removal) and the round-2 re-review were
  cheap (65k, 4 min) because they were scoped to the fix commits.
- Open questions were recorded with assumptions instead of blocking.
- The driver handled the UAT freshness block by regenerating artifacts at the last
  `src/` commit and the gate state was corrected.

## What Didn't

### 1. Cross-family review silently degraded (Maintainer focus 1)

Both Code Reviewer entries log `reviewer: same-family-fallback`. The fallback is by
design, but a deterministic defect in the script turned it into the only path.

**Root cause.** `gemini` is not installed on this machine, so
`scripts/code-review.sh` takes the `agy` branch (`command -v gemini` fails, `agy`
exists). That branch builds:

```bash
agy_args=( --print --model "$MODEL" --mode plan --sandbox --output-format json --json-schema "$SCHEMA" )
build_prompt | agy "${agy_args[@]}"
```

In `agy`, `--print` (alias `--prompt`, `-p`) is a string flag that takes the prompt as
its value. With the prompt arriving on stdin, `--print` consumes the next token,
`--model`, as its prompt. `agy` rejects this with exactly the reported message. The
script's retry then repeats the identical call, so the failure is deterministic, and
`exit 2` tells the orchestrator to fall back to Opus. The same failure
reproduces in isolation: `echo hi | agy --model gemini-4-neon --output-format json --print`
gives `flag needs an argument: -print`.

**Verified fix.** Without `--print`, `agy` reads the prompt from stdin and runs
non-interactively. I ran
`echo "reply ok" | agy --model gemini-4-neon --output-format json` and got
`{"status":"SUCCESS","response":"ok\n",...}` in about 3 seconds. `gemini-4-neon` is a
valid model id (`agy models` lists `gemini-4-neon-*` variants as well). The `.response`
string envelope is already handled by `extract_review_json`. Also verified:
`agy --model gemini-4-neon --effort high --output-format json --print="..."` works, so
`--print=<prompt>` is the alternative.

**Recommended change** (Workflow Engineer, `scripts/code-review.sh`, `agy` branch of
`run_reviewer`): delete `--print` from `agy_args` and keep `build_prompt | agy ...`.
Alternative: pass `--print="$(build_prompt)"` and drop the pipe, which is robust to a
future `agy` that stops reading stdin but is subject to argv size limits. Two further
points for the same change:

- Verify that `--mode plan`, `--sandbox` and `--json-schema "$SCHEMA"` are accepted in
  stdin mode on a real review (only the minimal call was exercised here) and that the
  review stays read-only. `--json-schema` takes a path or string; the envelope may put
  the verdict in `.response` as a JSON string, which the extractor handles.
- Do not retry a deterministic usage error. Distinguish exit codes: if the CLI exits
  with a usage error on the first attempt (stderr matches `flag needs|Error: --`),
  fail loudly with a different exit code (for example 3, "reviewer CLI misconfigured")
  and print the stderr, rather than the generic retry-then-"fall back" path. Today a
  broken CLI and an absent CLI are indistinguishable to the orchestrator.
- The `gemini` branch is unexercised here (CLI absent). It pipes the prompt to
  `gemini --model ... --output-format json` without `-p`; check against the real CLI
  before relying on it.

**Detecting this earlier.**

- `scripts/agent-doctor.sh` checks `codex` but not `gemini`, `agy` or `claude`, even
  though the cross-family pairing in `agent-runtime` depends on them. Add a reviewer
  check: require `claude` or the Gemini CLI as appropriate and run a one-shot smoke
  call: `echo 'reply with the word ok' | agy --model "$(jq -r .tiers.deep.gemini .agents/tiers.json)" --output-format json`,
  asserting a SUCCESS status. It costs about 15k tokens and 3 s.
- Add `scripts/code-review.sh --self-test` (or `--dry-run`) that builds the exact
  argument array and runs the same minimal smoke prompt, so the real invocation shape
  is what gets tested. A static unit test in `scripts/tests/` that asserts `--print`
  is never followed by another flag would also have caught this without network access.
- Run the doctor check at the start of the `developer` stage in `run-workflow`, not
  just at setup, so a broken reviewer is found before the review is due, and record
  the result in `work-protocol.md`.
- Make the fallback loud: when the script exits 2, `workflow-gate.sh` should require
  an `open_questions` entry (the review file already mentions it) so the Maintainer
  sees it at the next gate.

### 2. UAT gating and freshness caused avoidable rework

- `.agents/workflow.json` `uat_trigger_paths` covers `MarkdownGeneration`,
  `RenderTargets`, `examples/` and `website/` only. Feature 159 changed rendering in
  `Providers/` and `Platforms/`, so state first said UAT n/a (Developer problem 3,
  Code Review Minor 5).
- `check_artifact_freshness` in `scripts/uat-helpers.sh` flags any `*.cs`, `*.sbn`,
  `*.csproj` change under `src/` since the artifact hash, including test-only commits.
  Round-1 test commits made `uat-plan.md` stale, so the UAT Tester was blocked
  (about 54k tokens and 21 min), the Developer had to rerun (76k, 9 min) and the code
  was re-reviewed (65k, 4 min) for no product reason. Attempt 2 also escalated model
  tier.
- An empty untracked `state.json.lock` blocked `uat-run.sh`'s clean-tree check.

### 3. Environment and permission friction

- Project settings denied all `git push`, blocking the number reservation
  (fixed in a7061dfa, broadened in 75dc112f; the latter then landed on the feature
  branch and became Minor 6 in review).
- Husky hooks failed on a .NET-11-only machine (a346c26e on the feature branch,
  d91a6fc3 on main).
- `Lint_AllTestPlans_PassAllRules` times out at 2 minutes on `main` too, so every full
  test run ends with one known-red test and each role must re-prove it is pre-existing
  (Developer, Reviewer, and Reviewer round 2 all did).
- `scripts/update-test-snapshots.sh` deleted unrelated `relevant-attrs-*.md`
  snapshots it never regenerates; restored by hand.

### 4. Release step

- The screenshot generator output exceeded the validator's 580x400 limit and was
  cropped by hand; the PR was opened before the validator ran on the committed tree.
- A merge commit from `main` was pushed to the PR branch during release, against the
  linear-history preference.
- Viewable files were first written outside the workspace where Claude Desktop cannot
  open them (already recorded in memory; role files do not say so).

### 5. Spec gate cost

The Requirements Engineer ran twice (128k/7 min, then 187k/5 min for HTML mock-ups).
The mock-ups surfaced 8 spec gaps, but the Maintainer approved the spec as is and the
Architect (259k/12 min) resolved all 8. The mock-up round bought information the
Architect produced anyway.

## Improvement Opportunities

| # | Priority | Change location | Change | Verification |
|---|----------|-----------------|--------|--------------|
| 1 | High | `scripts/code-review.sh` (`agy` branch) | Drop `--print`; keep stdin prompt. Fail fast with a distinct exit code on CLI usage errors instead of retry-then-fallback. | Run `scripts/code-review.sh --reviewer gemini docs/features/159-abac-condition-display` on a branch; header shows `Reviewer: gemini`; no `same-family-fallback` in `work-protocol.md`. |
| 2 | High | `scripts/agent-doctor.sh` | Add `agy`/`gemini`/`claude` presence checks and a one-shot smoke call using the tier model; run from `run-workflow` before the review stage. | Rename `agy` temporarily: doctor reports FAIL. Reintroduce `--print` before `--model`: doctor reports FAIL. |
| 3 | High | `scripts/uat-helpers.sh` `check_artifact_freshness` | Ignore paths under `src/tests/` (and `*Tests.cs`) when deciding staleness; keep product paths. | Add a test-only commit after generating artifacts; `uat-run.sh` proceeds. Add a product-file commit; it still refuses. Cover in `scripts/tests/`. |
| 4 | High | `.agents/workflow.json` `uat_trigger_paths` | Add `Providers/`, `Platforms/`, `Models/`. Better: trigger on snapshot (`*.md` under `src/tests/**/Snapshots/`) or demo-artifact changes. | `scripts/workflow-gate.sh uat` on a branch changing only `Providers/AzureRM` reports REQUIRED. |
| 5 | Medium | `scripts/uat-run.sh` | Ignore `state.json.lock` in the clean-tree check, and add it to `.gitignore`. | `touch state.json.lock` in a work item; `uat-run.sh` passes the clean-tree check. |
| 6 | Medium | `scripts/update-test-snapshots.sh` | Only delete snapshots that it also regenerates, or stop deleting entirely. | Run on a clean tree; `git status` shows no deletions. |
| 7 | Medium | `src/tests/` Lint_AllTestPlans test | Shard or parallelise it, or give it its own timeout and run it in CI only; mark it explicitly so reviewers stop re-proving it is pre-existing. | `scripts/test-with-timeout.sh` full run green on `main`. |
| 8 | Medium | `.agents/roles/release-manager.md`, `scripts/generate-release-screenshots.sh` | Make the generator crop to the limit, and run `scripts/validate-release-notes.sh` before opening the PR. Say "rebase, never merge main" and that viewable files go in `.tmp/`. | Release screenshot passes validation first time; `git log --merges` on PR range is empty. |
| 9 | Low | `.agents/roles/developer.md` / settings | Keep Maintainer settings commits off feature branches (land on `main` first), so review does not carry them. | No `.claude/` or `.agents/` settings changes in a feature PR range. |

## Automation Opportunities

### Token and time reduction without lowering quality (Maintainer focus 2)

Rough cost of the cycle (orchestrator view): about 1.25M tokens and about 2h40 of
subagent time. By stage: Architect 259k, Code Reviewer 203k, Requirements 128k+187k,
Developer 150k+76k, Release Manager 81k, Re-review 65k, UAT 54k+50k. Ranked by
saving per unit of quality risk:

1. **Fix the cross-family review (about 270k Opus tokens moved off the Claude budget).**
   Both reviews ran on Opus (deep tier) in this repo's own harness. With the fix, the
   review runs through `agy` on Gemini, and the Claude orchestrator only parses JSON.
   This also restores the independence the pairing exists for, so quality goes up.
2. **Remove the UAT rework loop (about 54k + 76k + 65k tokens, about 34 min).** Items
   3 and 4 above. The round existed only because test-only commits were treated as
   product changes. Also, a stage that is blocked by a precondition should fail in
   seconds: have `uat-run.sh` run its freshness and clean-tree checks first, so a
   blocked UAT Tester costs about 1k tokens, not 54k over 21 minutes (the 21 minutes is
   mostly waiting and probing).
3. **Make the HTML mock-up optional (about 187k tokens and 5 min).** Require it only
   when the spec introduces a new visual layout that cannot be derived from existing
   report patterns, and let the Architect resolve gaps instead. Here the Maintainer
   skipped acting on its 8 findings. Change `.agents/roles/requirements-engineer.md`
   (and the spec-gate text in `docs/workflow.md`) to make mock-ups a Maintainer
   request or a stated trigger. Check by counting spec-gap findings per work item
   for the next few features; if the Architect still resolves them cleanly, keep the
   rule. Quality risk is low: the gate the Maintainer approves is the same spec.
4. **Cheaper tiers for mechanical stages.** UAT Tester and Release Manager are already
   `standard`; most of their tokens are polling, CI waits (Release Manager 24 min) and
   script output. Move waiting out of the model: use `Monitor` or a script loop
   (`scripts/check-workflow-status.sh` with a wait flag, `uat-watch-*.sh`) and have the
   script print a one-line verdict, rather than the agent re-reading logs on each turn.
   Release screenshot and validation (item 8) removes another round trip.
5. **Developer time (50 min).** Most wall time is the full test suite, which always
   ends in a 2 minute timeout on `Lint_AllTestPlans`. Fix item 7, and have the
   Developer run targeted tests during tasks and the full suite once at the end (the
   role already says last step; make it explicit that the full suite is run once, plus
   once after rework). Each avoided full run saves 2+ minutes of clock; it does not
   change what is verified.
6. **Scope the re-review.** Round 2 at 65k/4 min was well scoped (three commits,
   a finding table). Keep that pattern; do not change.
7. **Do not trim** the Architect's live-data verification. It paid for itself (it
   removed the 23 false High warnings), so the 259k is the right place to spend deep
   effort.

Cost and duration should be recorded rather than approximated: add an optional
`--tokens` and `--duration` pair to `scripts/wp-append.sh` so the next retrospective
reads them from `work-protocol.md` instead of the orchestrator's memory. Verify by
checking the next work item's protocol has the figures.

## Checklist

- [x] Synced `main` and confirmed v1.51.0 released (`chore(release): 1.51.0`)
- [x] Reviewed `work-protocol.md`, `state.json`, `code-review.md`, `uat-report.md`
- [x] Reviewed PR #700 range `622248dc..d1dbe535` (21 commits)
- [x] Root cause for the failed cross-family review identified and the fix verified
  against the real `agy` CLI
- [x] Each improvement names a file and a verification
- [ ] Workflow Engineer follow-up: Maintainer decides (not started automatically)
