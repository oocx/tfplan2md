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

### Developer

- **Date:** 2026-12-12
- **Summary:** Implemented design tasks 0-21 over three runs. Last run: finished Task 20 (README, docs/features.md incl. new Identity Resolution section, architecture.md, report-style-guide.md, testing-strategy.md, ADR-014 accepted; IdentityDocumentationTests) and Task 21 (demo artifacts, UAT inputs for design items 1-9, uat-plan.md markdownlint clean). Two defects found while building the UAT plan and fixed: an unmapped partner tenant shown only on a summary line was missing from --unresolved-guids (test commit first), and a name with a backtick ended its code span so the rest was read as HTML (now an HTML code element with encoded characters, also for &). Fix 168 review findings: case-insensitive Id/DisplayName and null names in the object-map shape were already fixed and tested in 4e0721f9; ResourceSummaryHtmlBuilder.cs over 300 lines stays open. Verified at 06415eaf: full Release suite 2621 total, 2621 succeeded, 0 failed, 0 skipped; Docker tests: ran, 20 passed. Both acceptance greps of the specification pass. Deviations: (a) summary lines of existing types add no legend markers; (b) Q18 partly obsolete, fix 168 already accepts array sections; (c) components without identity services render as with --no-resolve-guids; (d) msgraph Provider settings move after the legend only when resolution is on; (e) only 4 first-party apps in the catalog come from the Microsoft page, the others are well-known IDs not checked against it; (f) diagnostics for new sections are part of the existing Found line; (g) known-after-apply naming parses the label at render time, and firewall policy rule item cells are not named; (h) MD034 for attribute names containing @ is out of scope; (i) drift identities show the kind icon only; (k) the special-character invariant resolves in few plans, threshold is more than 2; (l) the build definition repository table was converted late, in be61a0b2; (m) the design's test name Repository_NoResolveAllGuids... was changed because it matched the acceptance grep itself; (n) the UAT named location uses plain CIDR strings plus a long description, because a list is a large value only when one element is long.
- **Artifacts Produced:** src/Oocx.TfPlan2Md (MarkdownGeneration/Identity, Platforms/Azure/Identity, providers, CLI), tests and snapshots, scripts/lookup-unresolved-guids.py, README.md, docs/features.md, docs/architecture.md, docs/report-style-guide.md, docs/testing-strategy.md, docs/adr-014-identity-resolution-and-legend-markers.md, artifacts/, examples/, uat-plan.json, uat-principals.json, uat-plan.md
- **Problems Encountered:** Tasks 17-19 and the backtick fix had no separate failing-test commit; the backtick test existed but asserted the broken output. The first run was cut off by the usage limit. Cost so far: first run unknown (cut off), second run 130k tokens and 107 min, third run recorded by the driver. The new export commands (az rest for directory roles and named locations, az ad app list) were not run against a tenant, and the lookup script was tested only with a stub az. Values other than identity names still use a code span that a backtick ends (existing behaviour, follow-up).
- **Cost:** 408k tokens, 38 min

### Developer (round 2)

- **Date:** 2026-12-12
- **Summary:** Corrects the previous Developer entry: deviation (a) no longer applies. Existing summary lines keep their text and their resolved identities are listed in the legend (specification Q15), for azuread_group_member, azuread_app_role_assignment, azuread_directory_role_assignment, azuread_service_principal_delegated_permission_grant, azurerm_role_assignment, azurerm_role_management_policy and azurerm_pim_eligible_role_assignment. The open question that assumed deviation (a) is obsolete. Commits: f20a0fa8 (failing tests), eb323464 (fix, eight snapshots, legend changes only), 5486e76a (docs, demo artifacts, UAT). Verified at 5486e76a: full Release suite 2640 total, 2640 succeeded, 0 failed, 0 skipped; Docker tests: ran, 20 passed. Legend rows follow first appearance including the summary line (ADR-014 rule 1), so role assignment legends now start with principal and role; the specification's rg_reader example still lists the subscription first.
- **Artifacts Produced:** AzureSummaryMarkers.cs, EnrichedAzureScopeFormatter, AzureAD and AzureRM summary factories, SummaryLineLegendTests.cs, eight snapshots, docs/features.md, docs/report-style-guide.md, six artifacts/ files, two examples/ files, uat-plan.json, uat-plan.md
- **Problems Encountered:** The first hand-off recorded a deviation from an answer the Maintainer had already confirmed. Two no-legend assertions in ExistingResolutionConversionTests compared a plain space with the non-breaking space and could not fail; fixed. wp-append.sh cannot remove or correct a recorded question.
- **Cost:** 237k tokens, 38 min

### Code Reviewer

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 5 Major, 5 Minor, 1 Suggestion
- **Artifacts Produced:** docs/features/147-guid-display-name-resolution/code-review.md
- **Problems Encountered:** None
- **Cost:** 621760 tokens, 433s

### Developer (round 3)

- **Date:** 2026-12-12
- **Summary:** Rework round 3 (code review): checked all 11 findings against the code. (1) Mapping keys differing only by case: the reported ArgumentException does not exist (ToFrozenDictionary keeps the last entry), but case-sensitive Azure DevOps descriptors were merged and duplicate list entries used the first name here and the last name elsewhere; both fixed. (2) Known-after-apply property now comes from the references of the attribute itself and is left out when an expression uses several properties. (3) All 24 generated artifacts, 7 example reports and uat-plan.md regenerated at cca181a0; only the version line changed. (4) Evidence below. (5) Added proving tests: legend collapsed with --details open, Bitbucket legend, masked plan identities and IDs. Minors fixed: msgraph_update_resource kind, forget reads prior state, code formatting of subscription/management group/tenant names in scope cells (also the role assignment table), line breaks in drift names, marker guard tests; split EnrichedAzureScopeFormatter (351 to 260 lines), MarkdownWriter (403 to 341) and ProgramEntry (333 to 303). Suggestion taken: the lookup script refuses flat mapping files and skips non-GUIDs. Evidence at cca181a0: Release build of the solution 0 warnings, 0 errors; dotnet format --verify-no-changes exit 0; CI coverage run (without Docker category) 2654 passed, CoverageEnforcer line 92.03% (threshold 84.48%), branch 85.52% (threshold 72.80%), thresholds met. Evidence at 4bd74ae9 (no src/ change since cca181a0): full Release suite 2674 total, 2674 succeeded, 0 failed, 0 skipped; Docker tests: ran, 20 passed. No snapshot changed. Docs: docs/features.md updated; README, architecture, style guide and testing strategy need no change.
- **Artifacts Produced:** MappingSectionBuilder.cs, KnownAfterApplyIdentityLabels.cs, IdentityServices.cs, EnrichedAzureScopeFormatter(.Identity).cs, MarkdownHelpers.Azure.cs, MarkdownWriter.IdentityScopes.cs, ProgramEntry.UnresolvedGuids.cs, MsGraphObjectKinds.cs, MsGraphSummaryComposer.cs, DriftSectionRenderer.cs, DriftIdentityFormatter.cs, scripts/lookup-unresolved-guids.py, tests, docs/features.md, 24 artifacts, 7 example reports, uat-plan.md
- **Problems Encountered:** The obsolete visible open question about summary-line legend rows in state.json stays, because no tool can resolve it; the driver handles it at the gate. Left above 300 lines: MarkdownWriter, ResourceSummaryHtmlBuilder, ReportRenderer, RoleAssignmentViewModelFactory and others that were already over the limit on main. Two Azure DevOps descriptors that differ only by case and also have the same display name still share one legend row.
- **Cost:** 326k tokens, 25 min

### Code Reviewer (round 2)

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 1 Minor, 1 Suggestion
- **Artifacts Produced:** docs/features/147-guid-display-name-resolution/code-review.md
- **Problems Encountered:** None
- **Cost:** 220414 tokens, 151s

### UAT Tester

- **Date:** 2026-12-12
- **Summary:** Created GitHub PR #138 and Azure DevOps PR #123 from artifacts built at cca181a0; posted comments checked as complete (legends present). Left open, awaiting Maintainer decision.
- **Artifacts Produced:** docs/features/147-guid-display-name-resolution/uat-report.md
- **Problems Encountered:** None
- **Cost:** 50k tokens, 1 min

### Developer (round 4)

- **Date:** 2026-12-12
- **Summary:** UAT rework (Maintainer decision on Q15, 2026-12-12): summary lines of existing resource types show resolved names without IDs; the IDs are in the legend and the summary marker takes part in the same-name suffix. Principal icons on summary lines follow the mapped kind (service principal 💻 instead of 👤), with today's icon when the kind is unknown. Affected: azuread_group_member, azuread_app_role_assignment, azuread_directory_role_assignment, azuread_service_principal_delegated_permission_grant, azurerm_role_management_policy, azurerm_role_assignment (tenant root scope only), azurerm_pim_eligible_role_assignment (icon only, when principal_type and the mapped kind differ). Decisions: an ID whose name comes from the resource's own attributes (principal_display_name, resource_display_name) stays on the line; resource_object_id keeps 🎯, as in the Maintainer's example; summary lines that show only a raw ID today are not named. Evidence at e51119ec (last src/ commit f811258a, artifacts built there): clean Release build 0 warnings, 0 errors; dotnet format --verify-no-changes exit 0; coverage run without the Docker category 2670 total, 2670 succeeded, 0 failed, 0 skipped; CoverageEnforcer line 92.03% (threshold 84.48%), branch 85.53% (threshold 72.80%), thresholds met; full Release suite 2690 total, 2690 succeeded, 0 failed, 0 skipped; Docker tests: ran, 20 passed. No snapshot changed. check_artifact_freshness passes for all 31 demo artifacts and example reports and uat-plan.md; their only content change besides the version line is the azuread_group_member line in azuread-enhancements-demo.md. Docs: features.md, report-style-guide.md, testing-strategy.md, ADR-014, specification.md and design.md (with UAT test instructions) updated; README.md and architecture.md need no change.
- **Artifacts Produced:** AzureSummaryMarkers.cs, EnrichedAzureScopeFormatter(.Identity).cs, IdentityServices.cs, AzureAD and AzureRM summary factories, SummaryLineLegendTests.cs, ExistingResolutionParityTests.cs, specification.md, design.md, uat-plan.json, uat-plan.md, 31 regenerated artifacts and example reports, docs/features.md, docs/report-style-guide.md, docs/testing-strategy.md, docs/adr-014-identity-resolution-and-legend-markers.md
- **Problems Encountered:** The scope cell of a tenant root management group still shows the tenant ID in the table (🗂️ Tenant Contoso (id) root), although the specification asks for name-only cells; left unchanged because this round covers summary lines only. No snapshot contains a mapped name with an ID on a summary line, so the new rule is proven by tests and the UAT report, not by snapshots. specification.md and design.md were edited by the Developer on the Maintainer's instruction.
- **Cost:** 340k tokens, 21 min

### Developer (round 5)

- **Date:** 2026-12-12
- **Summary:** UAT rework, second round: (1) a tenant root management group in a scope cell shows its name only, with the ID in the legend; (2) a summary line names an ID exactly when the attribute's table cell names it, because the line now asks the formatter that writes the cell (ValueFormatterRegistry.TryResolveName, SummaryLineIdentity). Ambiguous IDs stay raw and list their candidates. Lines changed: azuread_directory_role_assignment, azuread_group_member, azuread_app_role_assignment, azuread_service_principal_delegated_permission_grant, azuread_service_principal (application_id), azurerm_pim_eligible_role_assignment, and the standard line (subscription_id, configured name attribute). Checked without a change: azurerm_role_assignment and azurerm_role_management_policy (line and cell already use the same data), API Management, private DNS, msgraph, azuread_user, azuread_group, azuread_invitation, Azure DevOps. Tests first (c6ef1092), fix ec3bfdce, docs and artifacts bf96e094. Checks on bf96e094: clean Release build 0 warnings, 0 errors; dotnet format check passed; coverage run 2692 passed, 0 failed, 0 skipped; line 92.05%, branch 85.56%, thresholds met; full Release suite 2712 passed, 0 failed, 0 skipped; Docker tests: ran, 20 passed. No snapshot changed.
- **Artifacts Produced:** SummaryLineIdentity.cs, SummaryLineCellAgreementTests.cs, updated specification.md, design.md (Task 23, UAT instructions), ADR-014, docs/features.md, docs/report-style-guide.md, docs/testing-strategy.md, uat-plan.json and uat-plan.md (5 new resources), regenerated artifacts and examples. README, docs/architecture.md: no change needed (no option or component layer changed).
- **Problems Encountered:** No snapshot plan contains a summary line whose raw ID the cell names; only the new tests and the UAT plan cover that. In the fix commit three test expectations were corrected (cell suffix '(Management Group)', name attribute order, one mapping that had made an ID ambiguous). azurerm_role_assignment still shows a principal that only the plan knows as a raw ID, in the cell and on the line; the specification keeps today's format there. Rendering on GitHub and Azure DevOps is not verified.
- **Cost:** 286k tokens, 44 min

### Code Reviewer (round 3)

- **Date:** 2026-12-12
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 3 Minor, 2 Suggestion
- **Artifacts Produced:** docs/features/147-guid-display-name-resolution/code-review.md
- **Problems Encountered:** None
- **Cost:** 348223 tokens, 309s

### UAT Tester (round 2)

- **Date:** 2026-12-12
- **Summary:** Round 2: closed #138/#123 (no Maintainer comments), created GitHub #139 and Azure DevOps #124; verified comment completeness and summary-line IDs; awaiting Maintainer decision
- **Artifacts Produced:** docs/features/147-guid-display-name-resolution/uat-report.md
- **Problems Encountered:** None
- **Cost:** unavailable (not yet reported by the harness when recorded)

### Release Manager

- **Date:** 2026-12-12
- **Summary:** Combined release of feature 147 and fix 168 as one PR #719 (supersedes #718 of fix 168, which this PR replaces; the 168 work-protocol entry that names #718 is historical). Wrote release-notes.md covering both items, retired UAT PRs (GitHub tfplan2md-uat #139, Azure DevOps #124) with uat-run.sh --cleanup-last, workflow-gate.sh all and validate-release-notes.sh passed. Pushed local branch feature/147-identity-resolution (same commit as feature/147-guid-display-name-resolution) because origin/feature/147-guid-display-name-resolution holds an unrelated old draft. No merge performed; waiting for Maintainer approval. Accepted follow-ups listed in PR: azurerm_role_assignment raw principal and unescaped < >; az export commands and lookup script not run against a real tenant.
- **Artifacts Produced:** release-notes.md, PR #719
- **Problems Encountered:** None
- **Cost:** 84k tokens, 14 min
