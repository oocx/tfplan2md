# Work Protocol: 165-retro-163-fixes

**Work Item:** `docs/workflow/165-retro-163-fixes/`
**Workflow Type:** workflow
**Created:** 2026-12-06

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Workflow Engineer

- **Date:** 2026-12-06
- **Summary:** Implemented 163 retrospective workflow improvements: new scripts/run-docker-tests.sh checks Docker/podman and both images before running Category=Docker and prints 'Docker tests: ran, N passed' or 'NOT RUN LOCALLY (reason)'; Developer, Code Reviewer, pre-pr-checklist and run-dotnet-tests require that line and forbid calling Docker-category failures unrelated. wp-append.sh --accept-finding/--follow-up records Maintainer-accepted review findings at the attempt cap (follow-up required), shown by workflow-gate status, workflow-next blocked message and the Release Manager PR body. wp-append.sh --question --visible marks visible-output questions; workflow-next lists them first at a gate; Requirements Engineer and run-workflow updated. Cost line now mandatory: workflow-gate work-protocol fails entries without one (items created from 2026-12-06), --cost-unavailable records a gap, review-report.sh writes it when the reviewer CLI reports no usage. docs/workflow.md updated. Product items filed as GitHub issues #706 (Large values headings per resource, MD024), #707 (three untested F2a rules), #708 (Docker tests report Skipped instead of passing). Verified: test-workflow-driver 104/104 (6 new cases fail on old scripts), test-review-tooling 47/47, run-docker-tests under podman 15 passed, validate-agents 0 errors, sync --check in sync, workflow-gate preflight pass, markdownlint 0 issues. No C# changed; dotnet test not run.
- **Artifacts Produced:** scripts/run-docker-tests.sh, scripts/wp-append.sh, scripts/workflow-gate.sh, scripts/workflow-next.sh, scripts/review-report.sh, scripts/test-workflow-driver.sh, scripts/test-review-tooling.sh, .agents/roles/{developer,code-reviewer,requirements-engineer,release-manager}.md, .agents/skills/{pre-pr-checklist,run-dotnet-tests,run-workflow,retrospective-evidence}/SKILL.md, .claude/ (regenerated), docs/workflow.md, docs/workflow/165-retro-163-fixes/tasks.md, GitHub issues #706 #707 #708
- **Problems Encountered:** Worktree commit failed until .husky/_/husky.sh was copied from the main checkout (untracked helper, not committed). Retro improvement 4 named developer.md as the change location; the acceptance is recorded by the driver, so the change went into wp-append.sh, run-workflow and the Release Manager instead. This item is the first under the mandatory Cost rule: the driver must record this entry's cost (--tokens/--duration or --cost-unavailable) before workflow-gate.sh all will pass.
- **Cost:** 150k tokens, 12 min

### Release Manager

- **Date:** 2026-12-06
- **Summary:** Wrote release-notes.md, ran workflow-gate.sh all (pass) and validate-release-notes.sh (pass). Maintainer approved the PR title/body; created PR #709 (workflow: act on 163 retrospective findings). PR Validation run 47643201435 succeeded; UAT artifact validation passed; CodeQL analyses were still pending at last check. Not merged: the Maintainer has not approved merging.
- **Artifacts Produced:** docs/workflow/165-retro-163-fixes/release-notes.md, PR #709
- **Problems Encountered:** None. Untracked .husky/_/ helper left uncommitted as instructed.
- **Cost:** unavailable (role cannot see its own usage; driver to record)
