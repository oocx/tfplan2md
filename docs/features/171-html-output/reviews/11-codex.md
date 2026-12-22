# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `83f5e47d` · **Date:** 2026-12-22

## Summary

Reviewed 83f5e47d...HEAD for feature 171. The new Azure DevOps variable table can abort HTML generation when a large plain value moves into an index previously occupied by a secret variable. The review also found that the new views can hide build-variable secret rotations and report unconfirmed membership removals.

## Verification Results

The decision log records 4,041 of 4,045 tests passing for the earlier Azure AD and MsGraph fixes, followed by 57 of 57 browser tests passing in isolation. It also records HTML validation on 179 reports, clean formatting, and a passing 1,000-resource size check for that revision. I found no recorded test, coverage, or validation results for the Azure DevOps implementation at HEAD. This read-only review did not execute the suite. I verified that the committed demo is 149,105 bytes and was generated from the last source commit. All 31 changed Markdown artifacts differ only in their generation headers. The HTML snapshot commit includes `SNAPSHOT_UPDATE_OK` and a justification.

## Specification Compliance

R3 and R5 are implemented for the changed provider views by `VariableGroupHtmlView`, `BuildDefinitionHtmlView`, `AzureDevOpsMembersHtmlView`, and the shared member and payload views. The Azure DevOps snapshots cover the main rendered paths. `HtmlEntraViewTests` covers unknown members, replacement markers, and duplicate display names. `JsonPayloadBuilderTests` covers retained and colliding properties prefixes. The findings identify remaining correctness and coverage gaps. R4 and R6 use the existing `HtmlWriter`, embedded assets, and file-backed formatters, with `AllTestDataPlans_HtmlIsSelfContained` covering the output. R7 has `AzureDevOpsProviderSecrets_NeverReachHtml`, which checks sentinel absence across four option combinations. R8 has both size tests, and the committed demo meets its limit. R9 has the existing Markdown compatibility and snapshot suites, with no Markdown snapshot changes in this range. R11 and R12 have semantic tables and the scripts-off Chromium member-table test, with no new Azure DevOps browser case. R1 and R2 remain covered by `HtmlOutputProgramTests` and the CLI path is unchanged. R10 adds no runtime package, and the packed binary delta was unverified.

## What I Tried To Break

Traced reordered variables with mixed secrecy, secret-only updates, and merged membership lists whose final values are unknown. Compared create, update, replace, delete, and empty-state paths against the committed snapshots. The demo and three new Azure DevOps snapshots had unique IDs, no duplicate attributes, and no broken internal targets in a static parse. Both embedded asset hashes match the demo's CSP. `git diff --check` reported a trailing blank line in AzureAdGroupMembers.cs.

## Issues Found

### Blockers

- **A reordered large variable can abort HTML generation** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsVariableTable.cs:215`
  The variable table selects a large-value link using its per-name masking and `row.IsSensitive`. The report registers link targets using the Azure DevOps secret policy as well. If a changed large plain variable moves into an index that held a secret variable before the change, that policy classifies its indexed source row as secret and skips target registration. `AttributeCellView.WriteLargeLink` then looks up the missing ID and throws `KeyNotFoundException`. Use the same eligibility decision for the link and its target, and cover a reordered set containing a large plain value and a secret variable.

### Majors

- **Build-definition secret rotations disappear from the report** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsVariableTable.cs:94`
  Build-definition variables set `SecretValue` to null, so a change confined to `secret_value` produces an unchanged variable row. The table still claims the generic attribute row, and the default view then omits the variable entirely. Preserve the fact that the secret changed while keeping both values masked, and assert that behavior with unchanged values hidden.
- **Merged membership tables show unconfirmed removals** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsMembers.cs:114`
  When a merged membership resource has a wholly unknown after-side list, `Separate` appends one unknown placeholder and compares it against the previous list. Every existing member is labeled removed even though Terraform has yet to determine whether any member will leave. Keep the comparison in the child card for unresolved lists, as the inline path already does for updates, and test the parent table and child card separately.
- **Azure DevOps parity coverage leaves jobs and entitlement summaries unverified** — `src/tests/Oocx.TfPlan2Md.TUnit/HtmlGeneration/HtmlSnapshotTests.AzureDevOps.cs:33`
  The build-definition snapshot covers variables, triggers, schedules, and repositories, but its fixture has no jobs. User entitlements use the existing shared summary builder, but there is no HTML snapshot asserting the principal, license type, and licensing source in the resource summary. Add focused HTML cases for both and update the committed parity checklist once they pass.
- **The handoff has no verification results for the Azure DevOps changes** — `docs/features/171-html-output/decisions.md:752`
  The latest recorded counts and validation results cover the preceding Azure AD and MsGraph work. Record the test counts, coverage or explicit coverage skip, formatting, and HTML validation for the Azure DevOps revision, including the final member-table fix.

## Decision

`VERDICT: REWORK`
