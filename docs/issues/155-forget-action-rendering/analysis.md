# Issue: removed block with destroy = false ("forget" action) is rendered as Destroy

GitHub issue: [#673](https://github.com/oocx/tfplan2md/issues/673)

## Problem Description

When a Terraform configuration removes a resource using a `removed` block with `lifecycle { destroy = false }`, Terraform emits `"actions": ["forget"]` in the JSON plan (with prior state in `before` and `after: null`). Terraform CLI reports that the object "will no longer be managed by Terraform, but will not be destroyed".

**Observed:** `tfplan2md` renders a `forget` resource as `❌ Destroy`:
- Summary table counts it in `❌ Destroy` and omits any `Forget` row.
- Resource `<summary>` uses `❌` with no indication that the resource is only being removed from state.
- Default attribute table renders a three-column `| Attribute | Before | After |` diff showing every attribute changing from its prior value to `-`, identical to a destruction.
- Provider-specific renderers/helpers (`AzureRM`, `AzApi`, `AzureDevOps`, `ResourceDisplayIdentityResolver`, `ResourceSummaryBuilder`, `ResourceChangeHelpers`, parent-child merging) only branch on `"delete"` when selecting `Before` state, causing `forget` resources to lose identity/tags/bodies or show `(being deleted)` / `❌` indicators.

**Expected:** `forget` is rendered as a distinct action (`⏏️ Forget` / `*Removed from state*`) with its own summary row separate from `❌ Destroy`, an explicit callout (`> ⏏️ This resource will no longer be managed by Terraform, but will not be destroyed.`), and a single-value attribute table showing the prior state without `-` targets or delete wording.

## Steps to Reproduce

1. Create a Terraform plan JSON containing a `terraform_data` resource with `"actions": ["forget"]`, `"action_reason": "delete_because_no_resource_config"`, prior state in `"before"`, and `"after": null`.
2. Run `tfplan2md` on the plan JSON.
3. Observe `| ❌ Destroy | 1 | 1 terraform_data |` in the summary table, `<summary>❌ terraform_data <b><code>example</code></b></summary>`, and `| Attribute | Before | After |` with `-` in the `After` column.

## Root Cause

1. `src/Oocx.TfPlan2Md/MarkdownGeneration/TerraformActions.cs:68` maps `Forget` to `ActionIcons.Delete` (`❌`).
2. `src/Oocx.TfPlan2Md/MarkdownGeneration/Stages/SummaryEnrichmentStage.cs:53` aggregates `ForgetAction` into `ToDestroy` (`change.Action is DeleteAction or ForgetAction`), and `SummaryModel.cs` / `SummaryRenderer.cs:27-35` have no `ToForget` / `Forget` row.
3. `src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/DefaultResourceRenderer.AttributeTables.cs:38` and `DefaultResourceRenderer.Helpers.cs:152` only treat `"create"` and `"delete"` as single-sided tables, sending `"forget"` to the two-sided `Before`/`After` diff table.
4. `src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/DefaultResourceRenderer.cs:62` has no note renderer explaining that `forget` keeps the real-world object intact.
5. `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/ResourceSummaryHtmlBuilder.cs:156-177,251-260`, `Summaries/ResourceSummaryBuilder.cs:70-77`, `Summaries/ResourceDisplayIdentityResolver.cs:77`, `ReportModelBuilder.ParentChildMerging.cs:275,578,997`, `Providers/ResourceChangeHelpers.cs:20`, `Providers/AzApi/Helpers/AzApiMetadataExtractor.cs:53`, `Providers/AzApi/Renderers/AzApiResourceRenderers.cs:232,315`, `Providers/AzureRM/Models/RoleAssignmentViewModelFactory.cs:114-126,259-264`, `Providers/AzureRM/Renderers/AzureRmResourceRenderers.cs:135,231,303,414`, `Providers/AzureDevOps/Models/VariableGroupViewModelFactory.cs:36-37`, `Providers/AzureDevOps/Models/BuildDefinitionViewModelFactory.cs:59-60`, and `Providers/AzureDevOps/Renderers/AzureDevOpsResourceRenderers.cs` only check for `"delete"`, not `"forget"`.

## Suggested Fix Approach

1. Add `ActionIcons.Forget = "⏏️"`, map `TerraformActions.Forget` to `ActionIcons.Forget`, add `SummaryModel.ToForget` and a `⏏️ Forget` row in `SummaryRenderer`, and count `forget` in `ToForget` (included in `Total`, separate from `ToDestroy`).
2. Add `ForgetActionNoteRenderer` emitting `> ⏏️ This resource will no longer be managed by Terraform, but will not be destroyed.` and invoke it in `DefaultResourceRenderer` and all custom provider renderers.
3. Treat `forget` as single-value (`Before` state) in `DefaultResourceRenderer`, `ResourceSummaryHtmlBuilder` (`*Removed from state*` and tag badges), `ResourceDisplayIdentityResolver`, `ResourceSummaryBuilder`, `ReportModelBuilder.ParentChildMerging`, and all provider helpers/factories/renderers (using `Removed from state` headings/icons rather than `being deleted` / `❌`).
4. Preserve compound `["create", "forget"]` and `["forget", "create"]` classification as `replace`.

## Related Tests

- `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ReportModelBuilderActionClassificationTests.cs` (`Build_ForgetAction_CountedInDestroySummary` previously codified the buggy `ToDestroy` grouping).
- `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Stages/SummaryEnrichmentStageTests.cs` (`SummaryEnrichmentStage_Build_ProducesExpectedSummary` previously counted `"forget"` in `ToDestroy`).
- New regression test suite `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ForgetActionRenderingTests.cs` covering the Issue #673 reproduction, summary counts/rows, callout, single-value tables, tags/identity, parent-child merging, relevant attributes exclusion, and provider renderers.
