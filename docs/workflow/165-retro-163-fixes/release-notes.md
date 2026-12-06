# Workflow Improvements from the 163 Retrospective

Internal workflow tooling changes. The generated tfplan2md output is unchanged.

- **Docker tests can no longer pass silently.** The new `scripts/run-docker-tests.sh` checks Docker (or a podman shim) and both images first. It then runs only `Category=Docker` and prints `Docker tests: ran, N passed`, a failure or timeout, or `NOT RUN LOCALLY (<reason>)`. The Developer, Code Reviewer, `pre-pr-checklist` and `run-dotnet-tests` now require that line, and a Docker-category failure may not be dismissed as unrelated.
- **Accepted review findings need a follow-up.** `wp-append.sh --accept-finding ... --follow-up "#N"` records a finding the Maintainer accepted at the attempt cap. It appears in `workflow-gate.sh status`, the blocked message and the PR body.
- **Visible-output questions come first.** `wp-append.sh --question ... --visible` marks questions whose answer changes the rendered output. They are listed first at a gate.
- **Cost is mandatory.** `workflow-gate.sh work-protocol` fails an entry without a Cost line (items created from 2026-12-06). `--cost-unavailable` records an honest gap.
- **Follow-ups filed:** #706 (Large values headings per resource, MD024), #707 (three untested F2a rules), #708 (Docker tests report Skipped instead of passing).

## 🔗 Commits

- workflow: act on 163 retrospective findings
