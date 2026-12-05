# Work Protocol: 160-review-and-cost-fixes

**Work Item:** `docs/workflow/160-review-and-cost-fixes/`
**Workflow Type:** workflow
**Created:** 2026-12-05

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Workflow Engineer

- **Date:** 2026-12-05
- **Summary:** Implemented the 159 retrospective's recommendations. Priority 1: scripts/code-review.sh no longer passes a bare --print to agy. It allows read-only shell commands in plan mode, embeds the diff in the prompt, exits 3 without retrying on CLI usage errors, adds --self-test and --print-command, and records the reviewer's cost. agent-doctor.sh checks claude and gemini/agy and has --reviewer-smoke [--harness]. run-workflow runs the smoke test before the first Developer attempt. workflow-gate.sh requires an open question for a 'reviewer: same-family-fallback'. Priority 2: UAT freshness ignores src/tests/. uat_trigger_paths adds Providers/, Platforms/ and snapshots. uat-run.sh has --check-only and runs its preconditions first. state.json.lock is ignored. wp-append.sh takes --tokens/--duration. Role changes: optional mock-ups (Requirements Engineer), scripted CI waits (Release Manager), targeted test runs (Developer). Priority 3: update-test-snapshots.sh restores snapshots it does not regenerate. validate-snapshot-changes.sh now watches the real TUnit path; it had been a no-op. Release screenshots are cropped to the size limit. Release Manager and Developer boundary rules added. Verification: three real cross-family agy reviews of this branch. Round 1 REWORK (1 Blocker, 4 Major), round 2 REWORK (1 Blocker; 199,705 tokens, 304 s), round 3 APPROVED (191,236 tokens, 330 s). All findings fixed except a diff-size cap, which is a follow-up. agy self-test: 8 s. Reintroducing --print gives exit 3 and fails test-review-tooling.sh. test-review-tooling.sh 22/22 (also from a detached-HEAD worktree), test-workflow-driver.sh 93/93, validate-agents.py 0 errors, sync-agent-config.sh --check OK, render-workflow-diagram.py --check OK, markdownlint 0 errors. update-test-snapshots.sh on a clean tree left no changes under src/ (it restored 113 snapshots). Follow-ups in tasks.md: the Lint_AllTestPlans timeout (C# test, Developer-owned), a derived snapshot class list, shared review-report rendering (code-review.sh is about 390 lines), lint-clean code-review.md, and a diff-size cap.
- **Artifacts Produced:** docs/workflow/160-review-and-cost-fixes/{tasks.md,state.json,work-protocol.md}; scripts/{code-review.sh,agent-doctor.sh,workflow-gate.sh,workflow-next.sh,wp-append.sh,uat-helpers.sh,uat-run.sh,update-test-snapshots.sh,validate-snapshot-changes.sh,generate-release-screenshots.sh,test-workflow-driver.sh,test-review-tooling.sh}; .agents/workflow.json; .agents/roles/{code-reviewer,developer,release-manager,requirements-engineer,uat-tester}.md; .agents/skills/{run-workflow,pre-pr-checklist,retrospective-evidence,update-test-snapshots}/SKILL.md; .claude/ (regenerated); AGENTS.md; docs/workflow.md; .gitignore; .github/workflows/pr-validation.yml
- **Problems Encountered:** In plan mode, agy denies every shell command that is not allow-listed, and a denial ends a print-mode turn without a verdict. The first real review returned no verdict for that reason, so the diff is now embedded in the prompt. The gemini CLI branch is still unverified, because no gemini CLI is installed here. Found in passing: validate-snapshot-changes.sh had checked a path with no tracked files, so the CI check for SNAPSHOT_UPDATE_OK did nothing. update-test-snapshots.sh would have deleted 113 snapshots that it never regenerates.

### Release Manager

- **Date:** 2026-12-05
- **Summary:** Created PR #701 with the Maintainer-approved title and body. PR Validation failed at the Release notes guardrail, because CI requires release-notes.md for every docs/workflow item. The Maintainer had agreed none was needed, and scripts/workflow-gate.sh all does not check for it. Wrote a short release-notes.md and committed it with this entry. The other red steps (coverage report, thresholds, tests ran) followed from that failure.
- **Artifacts Produced:** docs/workflow/160-review-and-cost-fixes/{release-notes.md,work-protocol.md,state.json}; PR #701
- **Problems Encountered:** workflow-gate.sh passes without release-notes.md although validate-release-notes.sh in PR Validation requires it for docs/workflow items; cost one CI round. Suggest adding the check to workflow-gate.sh preflight.
