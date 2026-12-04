## Workflow simplification and #155 tooling fixes

Internal workflow and tooling updates (no shipped CLI or user-facing output changes):

- Consolidated pre-implementation feature roles (`Architect` + `Quality Engineer` + `Task Planner` → `Architect` with `design.md`) and folded `Technical Writer` into `Developer`, with global doc verification checked by `Code Reviewer`.
- Moved `Retrospective` directly onto `main` post-release and made it conditional on friction or Maintainer request, aligned `Release Manager` PR-approval rules with prior human gates, and eliminated standalone `state.json` bookkeeping commits.
- Fixed bug-fix UAT artifact ownership and `artifacts/*.md` freshness rules, added `scripts/env-paths.sh`, hardened UAT submodule/retry/credential helpers, and added workflow/agent/freshness pre-flight checks in `scripts/workflow-gate.sh` and `pre-pr-checklist`.
