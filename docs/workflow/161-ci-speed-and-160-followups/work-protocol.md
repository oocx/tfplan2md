# Work Protocol: 161-ci-speed-and-160-followups

**Work Item:** `docs/workflow/161-ci-speed-and-160-followups/`
**Workflow Type:** workflow
**Created:** 2026-12-05

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Workflow Engineer

- **Date:** 2026-12-05
- **Summary:** Part 1 (160 follow-ups): new scripts/review-report.sh renders code-review.md, prints verdict and cost, and records the Code Reviewer entry for both code-review.sh (390 -> 297 lines) and codex-review.sh (189 -> 104). It normalises reviewer prose (blank lines around lists/headings/fences, one list marker, headings demoted to level 4, indented finding details) so reports pass markdownlint. New scripts/review-diff.sh caps the embedded diff at REVIEW_DIFF_MAX_BYTES (400 KB), whole files first, and lists the rest. workflow-gate.sh release-notes (in all) requires release-notes.md; PR Validation runs that guardrail for every PR. The workflow-tooling path regex is single-sourced as workflow_tooling_paths in .agents/workflow.json. gemini CLI branch stays deferred (not installed; installing it was refused by the permission policy; agy self-test passed). Lint_AllTestPlans timeout and snapshot-class discovery handed off to the next Developer-owned feature item. Part 2 (CI speed): measured 5 recent runs; Validate PR took 524-691 s, all steps in sequence (format 96 s, build 92 s, image 151 s, QEMU ARM64 55 s, test 82 s). Split into parallel jobs (changes, checks, website, format, test-image, container-smoke, docker-tests, build-test, native ARM64) with a shared .github/actions/dotnet-restore composite action and NuGet cache; image built once and shared as an artifact; build-test runs Category!=Docker, docker-tests runs Category=Docker and fails if the image is missing; --no-build for test, coverage enforcer and demo. Expected wall time about 5.5-6 min instead of 9-12; the actual figure comes from this item's PR run. Part 3: workflow-owned .NET 10 wording updated to .NET 11 (run-dotnet-tests, agent-runtime, generate-release-screenshots net11.0 paths, test-with-timeout.sh, AGENTS.md); .claude/ regenerated. Verification: test-review-tooling.sh 31/31 (markdownlint test and heading test fail with the normaliser disabled), test-workflow-driver.sh 95/95, workflow-gate.sh preflight OK, validate-agents.py 0 errors, sync-agent-config.sh --check OK, render-workflow-diagram.py --check OK, markdownlint 0 errors on changed workflow docs, code-review.sh --self-test via agy OK, workflow YAML parses (js-yaml); local Category=Docker filter selects 13 tests.
- **Artifacts Produced:** docs/workflow/161-ci-speed-and-160-followups/{tasks.md,state.json,work-protocol.md}; .github/workflows/pr-validation.yml; .github/actions/dotnet-restore/action.yml; scripts/{review-report.sh,review-diff.sh,code-review.sh,codex-review.sh,workflow-gate.sh,test-review-tooling.sh,test-workflow-driver.sh,test-with-timeout.sh}; .agents/workflow.json; .agents/roles/release-manager.md; .agents/skills/{run-dotnet-tests,agent-runtime,generate-release-screenshots}/SKILL.md; .claude/ (regenerated); AGENTS.md; docs/workflow.md; docs/testing-strategy.md (one CI paragraph)
- **Problems Encountered:** actionlint could not be run (the Docker invocation was refused by the permission policy), so the new workflow is only checked by a YAML parse until its own PR run. Coverage in PR Validation is now measured without the Docker category (as coverage-data.yml already does on main); compare against 90.46% line / 83.45% branch in the PR run. Lint_AllTestPlans_PassAllRules timed out at 2:00 locally (known, handed off). docs/testing-strategy.md has pre-existing markdownlint errors (MD056, MD031) and .NET 10 wording, left for the Developer item.
- **Cost:** 205k tokens, 19 min

### Release Manager

- **Date:** 2026-12-05
- **Summary:** Wrote release notes, ran workflow-gate all (pass), got Maintainer approval of PR title/body, created PR 702 (not merged). First PR Validation run 47523818133 failed: docker-tests lacked pull-requests: write, so the test result comment got 403 (tests passed). Added the permission in a follow-up commit. Second run 47524496740 succeeded in 342 s total (before 524-691 s). Per-job times and coverage (90.46% line / 83.45% branch, unchanged) are recorded in tasks.md.
- **Artifacts Produced:** docs/workflow/161-ci-speed-and-160-followups/{release-notes.md,tasks.md,work-protocol.md}; .github/workflows/pr-validation.yml (permission fix); PR 702
- **Problems Encountered:** The new workflow's first run failed on a missing pull-requests: write permission in docker-tests (actionlint could not catch it). Fixed with a separate follow-up commit instead of an amend because the branch was already pushed and the PR open.
