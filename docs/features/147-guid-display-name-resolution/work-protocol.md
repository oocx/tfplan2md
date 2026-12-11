# Work Protocol: 147-guid-display-name-resolution

**Work Item:** `docs/features/147-guid-display-name-resolution/`
**Workflow Type:** feature
**Created:** 2026-12-11

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-11
- **Summary:** Rebuilt feature 147 fresh from origin/main (old draft 5d964a83 stays on origin). Specified identity resolution for generic resources per the Maintainer's 2026-12-11 decisions: A3 on-by-default exact-match resolution with path hints for non-random IDs and --no-resolve-guids opt-out; three sources (mapping file incl. new directoryRoles/applications/namedLocations, plan resources, built-in catalogs for Entra role templates, auth strengths, first-party apps, CA keywords); R3 name-only cells with a per-resource '🆔 Identifiers (N)' legend; S3 msgraph summary kind/state/cross-tenant identity; known-after-apply naming; drift names; U3 --unresolved-guids file plus Graph getByIds lookup script. L1 CA matrix and the #674 item-9 bugs are out of scope. Checked docs/features.md and docs/spec.md: conflicts with feature 148 (names as annotations beside raw values) and feature 159 R4 (--resolve-all-guids) recorded; depends on the separate msgraph displayName summary fix shipping first. Mock-up trigger: the Maintainer asked for it (design page copied as design-options.html). Recorded 12 open questions (8 visible).
- **Artifacts Produced:** specification.md; design-options.html; design-sample-plan.json; design-sample-principals.json; state.json; work-protocol.md
- **Problems Encountered:** The old branch was checked out (clean) in the stale Codex worktree ~/.codex/worktrees/issue-674-guid-readability; detached its HEAD at the same commit to free the branch name. The old draft's files were also on main (merged with an earlier docs commit), so state.json/work-protocol.md/specification.md were replaced in place; the stale release-notes.md placeholder (Release Manager's) was left unchanged.
