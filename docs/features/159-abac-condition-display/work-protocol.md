# Work Protocol: 159-abac-condition-display

**Work Item:** `docs/features/159-abac-condition-display/`
**Workflow Type:** feature
**Created:** 2026-12-04

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-04
- **Summary:** Wrote the specification for readable Azure ABAC role assignment conditions (issue #696, ideas 1-4 and 6): a dedicated condition section with GUID resolution, a summary table for the recognised write/delete delegation pattern, five warnings (unrestricted write or delete, differing constraints, privileged role allowed, condition removed), a per-action change list for updates, and a collapsed raw view with a Referenced IDs table. Idea 5 (generic tree) is out of scope. Checked docs/features.md and docs/spec.md: depends on open bug #695; consistent with feature 147's known-meaning resolution rule, code analysis findings (kept separate) and --details auto. Recorded 9 open questions with assumptions.
- **Artifacts Produced:** docs/features/159-abac-condition-display/specification.md, state.json, work-protocol.md
- **Problems Encountered:** The ABAC grammar was taken from Microsoft Learn (delegation examples and condition format pages); markdownlint-cli2 is not installed locally and was run via npx.

### Architect

- **Date:** 2026-12-04
- **Summary:** Designed the condition section: tokenizer + recursive-descent parser and AST matcher for the D1 delegation pattern in Platforms/Azure/RoleAssignmentConditions (no provider names there); extraction in Providers/AzureRM and Providers/AzApi; render-time section built before the details tag so warnings expand the resource (W6). Resolved the nine spec gaps: bold label + plain verdict (MD036), bulleted warnings, empty attribute table and empty azapi Body Changes omitted, version from the sides that have a condition, one wording scheme for C2, W2c per dimension. Verified against live data: all 8 Microsoft examples fit D1; only Owner, UAA and RBAC Admin grant roleAssignments/write without a built-in condition (23 other roles grant it conditionally), so W3 uses those three and Microsoft's 'all except' example raises nothing. Confirmed GitHub large-value diff is a whole-block replace (existing, kept per P3). arch_contested=false.
- **Artifacts Produced:** docs/features/159-abac-condition-display/design.md, state.json
- **Problems Encountered:** Feature 147 (--resolve-all-guids), which R4 depends on, is specified but not implemented; only the default half of R4 is designed. The built-in role name catalog is stale (473 of 995 roles). Three open questions recorded.
