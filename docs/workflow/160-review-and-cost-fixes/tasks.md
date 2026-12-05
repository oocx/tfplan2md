# Tasks: Review and Cost Fixes from the 159 Retrospective

Source: [159 retrospective](../../features/159-abac-condition-display/retrospective.md).
Maintainer priorities: (1) the cross-family review, (2) token, cost and speed, (3) the
smaller findings.

## Priority 1: Cross-Family Code Review

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | `scripts/code-review.sh`: remove `--print` from the `agy` call. Pipe the prompt on stdin. Add `--print-timeout`. Allow read-only `git`, `ls` and `cat` commands through `--settings permissions.allow`, and run from the repository root. | ✅ Done | `--print` took `--model` as its prompt, so every 159 review fell back to Opus. A real check showed that `--mode plan` also denies all shell commands, so the reviewer could not have read the diff even with the flag fixed. The allow-list restores read access, and writes stay denied (checked with a write probe). |
| High | `code-review.sh`: when the CLI rejects its arguments, exit 3 without retrying and print the CLI's stderr. Exit 2 stays for an absent CLI or a transient failure. | ✅ Done | A misconfigured CLI and an absent CLI used to look the same to the driver. |
| High | `code-review.sh --self-test` and `--print-command`, both built from the same argv as the real review. | ✅ Done | The smoke test runs the exact invocation, and the static test reads it without a network call. |
| High | `scripts/agent-doctor.sh`: check that `claude` and `gemini`/`agy` are present. `--reviewer-smoke` runs `code-review.sh --self-test`. `codex` is now optional, matching `AGENTS.md`. | ✅ Done | The doctor used to check `codex` but not the CLIs the pairing depends on. |
| High | `run-workflow`: run `agent-doctor.sh --reviewer-smoke` before the first Developer attempt. Exit 3 stops the run. Exit 2 needs an open question. | ✅ Done | A broken reviewer is now found before the review is due. |
| High | `scripts/workflow-gate.sh work-protocol` fails when the protocol logs a `same-family-fallback` and no matching open question exists. | ✅ Done | A fallback now shows up at the next gate and in the PR, not only in a retrospective. |
| High | New `scripts/test-review-tooling.sh` with stub CLIs: no bare `--print`, no flag used as a value, plan mode, usage error gives exit 3 with no retry, transient error gives one retry then exit 2, absent CLI gives exit 2, doctor fails on a broken CLI. Runs from `workflow-gate.sh preflight`. | ✅ Done | With `--print` put back, the test fails. |
| High | Real review runs through `agy`, reviewing this branch. | ✅ Done | The first run ended with no verdict: plan mode had denied a shell command, so the diff is now embedded in the prompt. The second run worked; its findings are below. The work-protocol entry has the results. |

## Priority 2: Token, Cost and Speed

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | `check_artifact_freshness` ignores `src/tests/`. | ✅ Done | Test-only commits made `uat-plan.md` stale and caused a UAT rework round (about 195k tokens, 34 min). Covered in `test-review-tooling.sh`. |
| High | `uat_trigger_paths` adds `Providers/`, `Platforms/` and markdown snapshots. Copies of the regex in docs now point to `.agents/workflow.json`. | ✅ Done | 159 was first reported as needing no UAT. Covered in `test-workflow-driver.sh`, together with a test-only change that does not trigger UAT. |
| Medium | `uat-run.sh`: cheap preconditions run before the submodule setup, plus a new `--check-only`. The UAT Tester runs `--check-only` first. | ✅ Done | A blocked UAT Tester should fail in seconds, not after 54k tokens. |
| Medium | `state.json.lock` is git-ignored and ignored by the clean-tree check. | ✅ Done | An empty lock file blocked `uat-run.sh`. |
| Medium | Requirements Engineer: no HTML mock-up unless the Maintainer asks for one or the layout is new. | ✅ Done | The mock-up round cost 187k tokens, and the Architect resolved its findings anyway. Check this over the next few features. |
| Medium | Release Manager: wait for CI with `check-workflow-status.sh watch <run-id> --quiet`, which prints one line, instead of re-reading status. | ✅ Done | The script already existed, but the role did not tell the agent to use it. |
| Medium | Developer: during tasks, run targeted tests. Run the full suite once at the end and once after each rework round. | ✅ Done | Each full run takes minutes and checks nothing new. |
| Medium | `wp-append.sh --tokens/--duration`, used with `--role` or on its own by the driver. `code-review.sh` records the reviewer CLI's own usage. The Retrospective reads the Cost lines. | ✅ Done | Retrospective costs were estimates from the orchestrator. Covered in `test-workflow-driver.sh`. |
| Medium | `Lint_AllTestPlans_PassAllRules` hits the 2-minute timeout on `main`. | ⏭️ Follow-up | This is C# test code in `src/tests/`, which the Developer owns, so it needs a separate fix item. The test lints each plan in its own sequential Docker call. Options: batch all plans into one lint call, give the test its own longer timeout, or run it in CI only. |

## Priority 3: Smaller Findings

| Priority | Task | Status | Rationale |
|---|---|---|---|
| Medium | `update-test-snapshots.sh`: after regenerating, restore any snapshot that no listed class rewrote. The 11 copies of the same block are now one loop. | ✅ Done | A run on a clean tree restored 113 snapshots, which the old script would have deleted. Afterwards `git status` showed no changes under `src/`. |
| High | `validate-snapshot-changes.sh` checked `Oocx.TfPlan2Md.Tests/TestData/Snapshots/`, a path with no tracked files. Fixed to the TUnit path in the script, `AGENTS.md` and two skills. | ✅ Done | Found while doing this item. The CI check for `SNAPSHOT_UPDATE_OK` never matched a snapshot change, so it did nothing. |
| Medium | `generate-release-screenshots.sh` crops to the size limit when the output is too large. | ✅ Done | 159's screenshot failed validation and was cropped by hand. |
| Medium | Release Manager: run `validate-release-notes.sh` on the committed tree before pushing. Rebase on `main`, never merge it in. Files the Maintainer should view go in `.tmp/<NNN>/`. | ✅ Done | Three 159 release-step findings. |
| Low | Developer: settings and tooling fixes stay off feature branches. Log them as a problem instead. | ✅ Done | 159 review Minor 6. |
| Low | Husky hooks on a machine with only .NET 11 | ✅ Done earlier | Already fixed on `main` (d91a6fc3). |
| Low | `update-test-snapshots.sh` regenerates only 11 hard-coded test classes. 113 tracked snapshots come from classes that are not in the list. | ⏭️ Follow-up | The restore step makes this safe. Building the list from the code, for example every `*SnapshotTests` class, belongs to the Developer. |
| Low | `code-review.sh` (about 390 lines) and `codex-review.sh` both contain the same report rendering. | ⏭️ Follow-up | Moving it into a shared helper would bring `code-review.sh` under the 300-line guideline. It was left out to keep this change focused on behaviour. |
| Low | The `gemini` CLI branch of `code-review.sh` has never been run. | ⏸️ Deferred | No `gemini` CLI is installed here. `agy` is the path that runs. `--print-command` shows the argv for when the CLI is available. |

## Findings from the Real Review (round 1)

The first real `agy` review of this branch returned REWORK with 1 Blocker, 4 Major,
3 Minor and 1 Suggestion. All findings were fixed except the suggestion to cap the
size of the embedded diff (see the last row).

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | `generate-release-screenshots.sh`: `read` on `identify` output that has no trailing newline aborted the script under `set -e`. Fixed with a here-string and a numeric guard. | ✅ Done | Blocker. Rechecked under `set -euo pipefail` with an image that is too large and one that fits. |
| High | `code-review.sh`: `sed \| head` under `pipefail` could exit 141 instead of 3 or 2. The pipeline is now `head \| sed`. | ✅ Done | Major. |
| High | `agent-doctor.sh --harness`. The test pins the harness and checks the smoke-test FAIL line, not only the exit code. | ✅ Done | Major. The old test also passed on any machine that was missing a tool. |
| High | Tests for `uat-run.sh --check-only` (lock file, dirty tree, stale artifact), reviewer cost extraction, and `validate-snapshot-changes.sh`. | ✅ Done | Major. With the old lock filter restored, the lock-file test fails. |
| Medium | The fallback gate matches `reviewer: same-family-fallback`, not every mention of the word. | ✅ Done | Minor. This item's own protocol would otherwise have tripped it. |
| Medium | `test-review-tooling.sh` added to `pre-pr-checklist` and PR Validation, together with the wider workflow-script path filter. | ✅ Done | Minor. |
| Low | `workflow-next.sh` prints the meaning of exit 3. `code-review.sh` always prints `Cost:`. | ✅ Done | Minor and Suggestion. |
| Low | Cap the size of the diff embedded in the review prompt. | ⏭️ Follow-up | No cap is needed yet. 159's diff fits easily. Revisit if a review hits the context limit. |

## Findings from the Real Review (round 2)

Round 2 returned REWORK with 1 Blocker, 1 Major, 2 Minor and 2 Suggestions. It cost
199,705 tokens and 304 s on Gemini, as recorded by the new Cost output.

| Priority | Task | Status | Rationale |
|---|---|---|---|
| High | The cost test ran review mode against this repository's live work-item state and failed on a detached HEAD. It now runs in a throwaway repository. `code-review.sh` reads and advances the state of the work item it was given (`WORK_ITEM_OVERRIDE`), not the state the branch name points to. | ✅ Done | Blocker. Also rechecked from a detached-HEAD worktree, as PR Validation runs it. |
| High | Workflow Engineer work-protocol entry with the verification evidence. | ✅ Done | Major. The entry is the last step of this stage. |
| Medium | `validate-snapshot-changes` added to both workflow-script path filters. The `--work-item` example in `wp-append.sh` usage is back in the right place. | ✅ Done | Minor. |
| Low | `agent-doctor.sh --harness` accepts only `claude` or `gemini`. The screenshot crop falls back to ImageMagick 6 `convert`. | ✅ Done | Suggestions. |

## Findings from the Real Review (round 3)

Round 3 returned **APPROVED** with 1 Major, 2 Minor and 1 Suggestion. It cost 191,236
tokens and 330 s on Gemini. The Major was the missing work-protocol entry again. That
entry is written last because appending it moves the stage on to the Release Manager.
The three reports are kept out of the repository, because a workflow item has no
Code Reviewer stage. Reviewer prose also failed markdownlint MD032 (see the follow-up
below).

| Priority | Task | Status | Rationale |
|---|---|---|---|
| Low | The `--help` line ranges in `code-review.sh` and `agent-doctor.sh` printed `set -euo pipefail`. | ✅ Done | Minor. |
| Low | `code-review.sh` resolves the work-item path to an absolute path, so a relative path works from any directory. | ✅ Done | Minor. |
| Low | `code-review.sh` can write a `code-review.md` that fails markdownlint, for example MD032 when reviewer prose contains a list with no blank line before it. | ⏭️ Follow-up | Run `markdownlint-cli2 --fix` on the report, or normalise blank lines around lists when rendering. PR Validation lints `docs/`, so this can fail a feature PR. |
| Low | Static check that the `claude` reviewer argv uses plan mode and has no edit tools. | ✅ Done | Suggestion. A stub for Claude's cost envelope was not added: the `claude` binary name is fixed, so a stub would need a PATH override. |

Still open from earlier workflow items: the arc42 installer warning
(`docs/workflow/152-skill-frontmatter/tasks.md`, deferred).
