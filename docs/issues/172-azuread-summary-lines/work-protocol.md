# Work Protocol: 172-azuread-summary-lines

**Work Item:** `docs/issues/172-azuread-summary-lines/`
**Workflow Type:** fix
**Created:** 2026-12-22

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-22
- **Summary:** Reproduced all four Azure AD summary line bugs on v1.54.2 with the CLI, documented root causes, fix approach and a 19-case test plan. Checked attribute names against the azuread provider schema.
- **Artifacts Produced:** docs/issues/172-azuread-summary-lines/analysis.md
- **Problems Encountered:** The feature 124 specification and the existing tests use attribute names that the provider does not have, which hid bugs 1 and 2. The snapshot prediction (no existing snapshot changes) was not verified by running a fix.
