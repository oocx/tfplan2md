# Code Review: 171-html-output

**Reviewer:** gemini (gemini-4-neon) · **Base:** `02598551^` · **Date:** 2026-12-22

## Summary

Reviewed commits 02598551^..HEAD for feature 171 (review #11 fixes, native DisplayValue value-formatter refactor removing the markdown bridge, HTML output/drift formatting, beta small-gap fixes, ElementTable file split, ABAC condition tests, and demo regeneration). The DisplayValue refactor and outputs/drift R7 masking are notably clean and well-structured, and all review #11 findings are properly fixed. However, the review returns REWORK due to one Blocker (six updated HTML snapshots lack SNAPSHOT_UPDATE_OK in the reviewed commits) and one Major functional regression (RoleAssignmentHtmlView.PrincipalDisplay runs before Report.Values.Format and suppresses plan-indexed and ambiguous principal resolution on azurerm_role_assignment.principal_id).

## Verification Results

This was a read-only review; tests were not executed here. The handoff in docs/features/171-html-output/decisions.md records for this range:

- Review #11 fixes (02598551): scripts/test-2x.sh --all 4,037/4,056 (19 browser failures after Chromium crash), browser classes alone 57/57; html-validate 11.29.0 passed on 186 reports; dotnet format --verify-no-changes clean; demo 149,105 bytes; 1,000-resource size test passed.
- Beta parity step (dee810b1..8e16b54c): 780 markdown runs across 195 plans with 0 differences from 8914d0bb; 0 horizontal overflow across all 195 HTML reports at 480 px and 1,000 px; html-validate 11.29.0 passed on 585 reports; scripts/test-2x.sh --all 4,071/4,073 (2 browser failures after Chromium crash), browser classes alone 63/63; dotnet format --verify-no-changes clean; demo 150,049 bytes (verified locally via wc -c); 1,000-resource plan 4,111,060 / 4,194,304 bytes.
- Explicitly NOT run locally (deferred to session 2 / PR CI): Docker tests (scripts/run-docker-tests.sh), CoverageEnforcer, NativeAOT binary size gate, and PR Artifacts preview.
- Verified locally via read-only git checks: git diff --check 02598551^..HEAD is clean; artifacts were regenerated at 82a7557 after the last src/ commit (c812e467); all 31 changed markdown artifacts differ only in their generation header.

## Specification Compliance

- R1, R2 (CLI formats & dual output): unchanged in this range; covered by existing CLI tests.
- R3 (§2.4 Parity — values, outputs, drift, provider views): Value formatters natively return DisplayValue (`dee810b1`), removing the markdown-to-HTML bridge (`ValueDisplayFormatter`, `DisplayValueMarkdown`, tested by `DisplayValueTests` and `HtmlValueFormattingTests`). Outputs are formatted by referenced attribute/name (`OutputsSection.WriteValue`, `ValueDisplayFormatter.FormatOutput`, tested by `HtmlOutputsAndDriftTests.Output_ShowsIconsReadableResourceIdAndName` and `outputs.html`). Drifted resources and values resolve names with collisions and per-entry legends (`DriftValues`, `DriftIdentityFormatter`, `DriftByTypeView`, `DriftListView`, `CollectionDriftView`, `ClassifiedDriftView`, tested by `HtmlOutputsAndDriftTests` and `drift.html`). Review #11 Azure DevOps fixes implemented and tested (`HtmlAzureDevOpsViewTests`). ABAC condition updates and warning-triggered open state tested (`HtmlRoleAssignmentConditionTests`). Gap: `RoleAssignmentHtmlView.PrincipalDisplay` / `AttributeTableContext.Display` regresses feature 147 plan-indexed and ambiguous principal resolution on `azurerm_role_assignment.principal_id` (Major finding).
- R4, R6 (self-contained, no network, no external references): preserved; no external URLs, scripts, or network calls added; `ReportingBoundaryTests` tightened to also forbid `HtmlGeneration -> {Providers, Platforms}`.
- R5, R11, R12 (CSS-first, accessible, Chromium target): narrow-screen stacking and preview-width rule-table spacing implemented via layered `@scope` + `@container` CSS (`stacked-table.css`, `counts.css`, `outputs.css`, `rule-table.css`), with no buttons placed inside `<summary>` in scalar drift; proven by scripts-off browser tests `NarrowScreen_NothingWidensThePage` and `ApplicationRuleTable_FitsThePreviewWidth` in `HtmlInteractivityTests`.
- R7 (sensitive masking): `OutputsSection` checks `output.IsMasked` before reading `output.Value` or calling `FormatOutput`; `HtmlValues.FormatDrift` and `DriftIdentityFormatter.Resolve` reject sensitive tokens/placeholders; `CollectionDriftView` hides both sides when either side is masked; `RoleAssignmentViewModelFactory.UnmappedPrincipalDisplay` reads masked state and skips sensitive tokens; proven by `HtmlOutputsAndDriftTests` (`MaskedOutput_ShowsNeitherValueNorName`, `MaskedDrift_ShowsNeitherValueNorName`, `MaskedNameOfADriftedResource_IsNotShown`) and `HtmlValueFormattingTests.UnmappedPrincipal_WithSensitiveType_DoesNotShowTheType`.
- R8 (size budgets): committed `artifacts/comprehensive-demo.html` is 150,049 bytes (\<= 300 KB); 1,000-resource plan recorded at 4,111,060 bytes (\<= 4,194,304 bytes, 98% of budget).
- R9 (markdown compatibility): 780 markdown runs across 195 plans recorded with 0 content differences; all 31 regenerated markdown demo/example files differ only in their generation header (`82a7557`); no markdown snapshot changed.
- R10 (no runtime dependencies): no packages added; NativeAOT size delta deferred to session 2 / CI.

## What I Tried To Break

Traced every commit in 02598551^..HEAD:

1. Review #11 fixes (02598551): verified reordered large plain variable claiming vs SecretPolicy.IsSecret target eligibility in AzureDevOpsVariableTable, build-definition SecretValue rotation comparison without leaking raw secrets, merged membership unknown-after-apply handling in AzureDevOpsMembers.Separate, and new tests in HtmlAzureDevOpsViewTests.
2. Value formatter & summary builder refactor (dee810b1): audited DisplayValue, DisplayPart, DisplayIdentity, DisplayValueMarkdown, ValueDisplayFormatter, SemanticFormatting.Display, IdentityServices, IdentityCollisions, IdentityMarkerTable, SummaryLineIdentity, ResourceSummaryHtmlBuilder, AzureScopeParser, EnrichedAzureScopeFormatter, PimEligibleRoleAssignmentFactory, RoleManagementPolicyFactory, AzureAdSummaryBuilder.Groups, AzureAdGroupSummaryRebuilder, MsGraphSummaryComposer, and ReportingBoundaryTests (confirming MarkupDisplayParser, MarkdownValueDisplayFormatter, IdentityMarkerReader, and ResourceDisplayScope are cleanly removed and HtmlGeneration now forbids Providers and Platforms in addition to MarkdownGeneration and Parsing).
3. Outputs & drift formatting (f0abf1ab): probed R7 sensitive masking across OutputsSection (whole-output, nested object/array partial sensitivity, delete before_sensitive, update after_sensitive), DriftValues, DriftIdentityFormatter, DriftByTypeView, DriftListView, CollectionDriftView (one-sided masked collection collapsing both sides, per-element masking), ClassifiedDriftView (attention and matched), and PlanIdentityIndex (drifted resource display name masking). Checked Popovers.Begin/End pairing across OutputsSection and DriftValues -> IdentityLegendView.Write (always balanced). Checked no interactive buttons inside \<summary> for scalar drift. Checked ambiguous drift GUIDs (raw code + legend candidates, no popover button).
4. Beta small gaps (0b51157f): probed RoleAssignmentHtmlView.PrincipalDisplay + AttributeTableContext.Display (found the Major short-circuit bug for plan-indexed and ambiguous principals; verified sensitive principal_type stays hidden), KnownAfterApplyIdentityLabels + HtmlValues.Format + ValueView.WriteValue + ValuePopovers.TryWriteUnknown (found the Minor cached-name edge case), narrow-screen CSS (@layer/@scope in counts.css, stacked-table.css, outputs.css, rule-table.css, base.css), and ABAC condition tests (8e16b54c).
5. Element table split (c812e467): verified all 8 split files are under 300 lines (46–242 lines) and preserve behavior.
6. Process & hygiene: verified git diff --check 02598551^..HEAD (clean), demo artifacts freshness (commit 82a7557 > last src commit c812e467; all 31 markdown artifacts differ only in header; comprehensive-demo.html is 150,049 bytes), CHANGELOG.md/.agents/scripts untouched, commit types obey version-bump guardrails, and checked commit messages for SNAPSHOT_UPDATE_OK (found missing — Blocker).

## Issues Found

### Blockers

- **HTML snapshot updates lack SNAPSHOT_UPDATE_OK token in the reviewed range** — `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/html/azurerm-role-assignments.html:1`
  Six snapshot files under src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots/html/ were updated across f0abf1ab (drift.html, sensitive-values.html), 0b51157f (azurerm-role-assignment-condition.html, comprehensive-demo.html, outputs.html, sensitive-values.html), and 82a75570 (azurerm-role-assignments.html), but none of the 11 commits in 02598551^..HEAD carries the required SNAPSHOT_UPDATE_OK token. While scripts/validate-snapshot-changes.sh passes against origin/main because earlier branch commits carry the token, AGENTS.md and this branch's review policy (see review #9) require snapshot diffs in the reviewed range to include SNAPSHOT_UPDATE_OK with an explicit justification. Add SNAPSHOT_UPDATE_OK and the justification for the six updated HTML snapshots in a commit message.

### Majors

- **RoleAssignmentHtmlView.PrincipalDisplay short-circuits plan-indexed and ambiguous principal resolution** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/AttributeTableContext.cs:48`
  AttributeTableContext.Display calls RowDisplay?.Invoke(row, beforeSide) before Report.Values.Format(Change, row.SourcePath, value). RoleAssignmentHtmlView.PrincipalDisplay invokes RoleAssignmentViewModelFactory.UnmappedPrincipalDisplay, which checks only IPrincipalMapper (the mapping file). When principal_id is absent from --principal-mapping (or no mapping file is used) but IS resolved by GenericIdentityValueFormatter from PlanIdentityIndex (e.g., an azuread_user, azuread_group, or azuread_service_principal in prior_state or resource_changes, feature 147) — or is ambiguous across multiple candidates — UnmappedPrincipalDisplay sees principal.Name == principal.Id, returns the raw GUID with its type label, and short-circuits Report.Values.Format. This drops the resolved display name, identity popover, and Identifiers legend entry (or ambiguity candidates) on azurerm_role_assignment.principal_id. Run Report.Values.Format(Change, row.SourcePath, value) first and fall back to RowDisplay / UnmappedPrincipalDisplay only when the shared formatter returns null, and add a unit test in HtmlValueFormattingTests covering a plan-indexed principal with principal_type set and no mapping file.

### Minors

- **ValuePopovers.TryWriteUnknown keeps the first cached name when an earlier call lacked displayName** — `src/Oocx.TfPlan2Md/HtmlGeneration/Views/ValuePopovers.cs:96`
  When an unknown reference is already cached in frame.Unknowns, TryWriteUnknown ignores the new displayName argument and reuses entry.Name. If a resource renders a whole-unknown collection referencing a resource first (via ValueView.TryWriteWholeState -> WriteScalar -> WriteUnknown with name: null), entry.Name is set to the Terraform short name; a later scalar row in the same resource referencing the same resource with a resolved displayName will then show the Terraform short name instead of the display name. Prefer displayName ?? entry.Name (updating entry.Name when a displayName is supplied) or resolve KnownAfterApplyIdentityLabels for whole-unknown collection values too.
- **ValueDisplayFormatter.Format does not verify that change matches the active ResourceScope** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Services/ValueDisplayFormatter.cs:47`
  Format(ResourceChangeModel change, string attributePath, string value) delegates directly to _resource.Format(attributePath, value) without checking ReferenceEquals(resource.Change, change). All current callers only format the currently open resource, so nothing fails today, but guarding on the matching resource prevents silent cross-resource cache or ProviderName mismatches if a parent view ever formats a child resource's value directly.

### Suggestions

- **Include SummaryDetails identities in per-resource collision detection** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Services/ValueDisplayFormatter.cs:125`
  DecideCollisions inspects only shownValues collected from AttributeChanges by ShownValues.Of. On an updated resource where an identity attribute is unchanged (omitted from AttributeChanges) while SummaryDetails still renders that resolved name and a changed attribute resolves a different GUID to the same display name, HTML omits the (id) collision suffix on both occurrences (unlike markdown, where IdentityLegendFinalizer scans the whole resource block including summary). Now that SummaryDetails is a structured DisplayValue, including its parts' identities in DecideCollisions would close this minor parity gap cleanly.
- **1,000-resource HTML size is at 98% of the R8 4 MB budget** — `docs/features/171-html-output/decisions.md:812`
  The handoff notes that the 1,000-resource HTML report reached 4,111,060 of 4,194,304 bytes (98% of the R8 PR Artifacts limit), leaving ~83 KB of headroom. Track this closely in the second beta session so further per-resource or table markup does not tip it over 4 MB (for example, stacked-table.css could target .outputs > table, .findings, .plan-context > table directly instead of adding class="stacked" per table).

## Decision

`VERDICT: REWORK`
