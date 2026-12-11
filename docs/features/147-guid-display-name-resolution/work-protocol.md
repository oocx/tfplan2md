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
- **Cost:** 169k tokens, 8.5 min

### Requirements Engineer (round 2)

- **Date:** 2026-12-11
- **Summary:** Rework after the specification gate (2026-12-11). Recorded the Maintainer's answers to Q1-Q8 as resolved in state.json and the spec. Q1 reversed: existing resolutions (principal_id/object_id, role_definition_id, app_role_id, tenant_id, subscription_id and subscriptions in readable scopes, management groups, Azure DevOps entities) now render icon and name only in every table (generic, azapi body, fallback, azurerm_role_assignment, member/administrator and build definition repository tables) with the ID in the per-resource Identifiers legend; existing resolvers keep choosing the same names; summary lines and the ABAC condition section keep their presentation. Wove Q2-Q8 into scope, UX examples (role assignment before/after, same-name exception, drift legend) and success criteria; listed superseded formats of features 005/042/043/086/098/124/163-F2, snapshot/artifact/example/website impact, and a docs search criterion with its 16 hits on main. Added 4 visible open questions (Q13 scopes, Q14 Azure DevOps, Q15 summary lines, Q16 --no-resolve-guids for existing resolutions). No mock-up (none requested; the change reuses the existing R3 layout).
- **Artifacts Produced:** specification.md; state.json; work-protocol.md
- **Problems Encountered:** scripts/workflow-next.sh lists every open question with visible == true at a gate and does not filter answered ones, so Q1-Q8 (now marked resolved: true with a decision) will be listed again at the next spec gate unless the driver skips them. No wp-append option exists to resolve a question, so state.json open_questions entries were updated with jq on the caller's instruction.
- **Cost:** 166k tokens, 7.5 min

### Architect

- **Date:** 2026-12-11
- **Summary:** Designed feature 147. One provider-neutral IIdentityResolver (eligibility, RFC 4122 v4 randomness, path hints incl. snake_case, precedence mapping > plan > built-in, ambiguity, self-exclusion) plugged into ValueFormatterRegistry as the lowest-specificity formatter. ADR-014: deferred identity markers (eager escaped name text plus invisible marker) finalized per resource/drift-entry scope give exact first-appearance legend order and per-resource same-name ID suffixes across build-time and render-time formatting; options B (structured model), C (resource-bound ledger), D (plan-wide collisions) rejected. Existing resolvers keep choosing names and switch to R3 via IdentityPresenter, legacy formats with --no-resolve-guids. Plan index from prior_state + resource_changes before/after incl. data sources; Entra catalogs as embedded JSON in Platforms/Azure/Identity; msgraph kinds/state/cross-tenant in Providers/MsGraph; KAA naming via structured reference on AttributeChangeModel; unresolved file from a report-model walk; lookup script scripts/lookup-unresolved-guids.py (python3 + az rest). Test plan maps every criterion to TUnit tests incl. frozen main baselines for --no-resolve-guids; UAT plan; 22 ordered tasks gated on the #674 item-9 bug-fix. arch_contested=false.
- **Artifacts Produced:** design.md; docs/adr-014-identity-resolution-and-legend-markers.md; state.json (arch_contested, Q17-Q19)
- **Problems Encountered:** Spec conflicts found and recorded as open questions: legend vs Provider settings order for msgraph with Large values (Q17, visible); README documents array shape for users/groups/servicePrincipals but the parser rejects it (verified: 'DeserializeUnableToConvertValue ... $.users'), and the spec's mapping example uses that shape (Q18). A background grep over artifacts/ timed out (slow tree); not needed.
- **Cost:** 333k tokens, 19.6 min
