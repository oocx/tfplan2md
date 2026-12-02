# Code Review: 158-name-matched-object-lists

**Reviewer:** Gemini (`pro` fallback subagent) · **Base:** `origin/main` · **Date:** 2026-12-02

## Summary

Feature 158 implements name-matched object lists (`NamedListAlignment`, `NamedListQualifier`, `NamedListFlattener`, `NamedElementTree`, ADR-012) across generic attribute tables, summaries, large values, and drift; adds the `azurerm_firewall_policy_rule_collection_group` template (layout T1); and hides unchanged items by default in existing resource-specific item tables (U1/U2).

The core matching architecture, ADR-012 `Name`/`SourcePath` split, path escaping, sensitivity masking, and summary/drift integration are solid, well-structured, and pass all 1,858 unit/snapshot tests and coverage thresholds (`90.03%` line, `82.72%` branch). However, the review uncovered **4 Major issues** that require rework before UAT/release:

1. Missing/vague verification numbers in `work-protocol.md` (Major per `code-reviewer.md`).
2. Silent data loss in `FirewallPolicyRuleCollectionGroupViewModelFactory.CanUseTemplate` / `FirewallPolicyRuleCollectionGroupRenderer` when a collection list or `rule` list is `null` with `after_unknown: true`, or when a collection/rule list has an order-only change.
3. Broken Markdown tables in `MarkdownHelpers.FormatItemListDiff` (`InlineDiff` mode) when any diff item contains a newline (`\n` / `\r\n` / `\r`).
4. Test gap for U1/U2 inline parent-child hiding and `replace` action (`ExistingTablesUnchangedItemsTests.BuildInlineRows_*` tests `NsgRenderer` instead of `ParentChildMerging`/`DefaultResourceRenderer` child tables).

## Verification Results

- **Formatting (`dotnet format src/tfplan2md.slnx --no-restore --verify-no-changes --verbosity diagnostic`):** PASS (0 of 653 files formatted; note `.dotnet` 11 SDK was invoked explicitly because system PATH defaulted to `.dotnet` 10).
- **Build (`dotnet build src/tfplan2md.slnx --no-restore --configuration Release`):** PASS (0 warnings, 0 errors).
- **Test suite (`scripts/test-with-timeout.sh --timeout-seconds 180 -- dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --configuration Release --no-restore`):** PASS (`1858` passed, `0` failed, `0` skipped).
- **Coverage (`CoverageEnforcer` on Cobertura report):** PASS — Line `90.03%` (threshold `84.48%`), Branch `82.72%` (threshold `72.80%`).
- **Workflow preflight (`scripts/workflow-gate.sh preflight`):** PASS — all `artifacts/*.md` and `uat-plan.md` are up-to-date against commit `3c8f122`.
- **Snapshot validation (`scripts/validate-snapshot-changes.sh`):** PASS — `SNAPSHOT_UPDATE_OK` present in commit `3c8f122` with per-file justifications matching the diffs.
- **Markdownlint (`markdownlint --config .markdownlint.json` via local Homebrew CLI, since `docker` is unavailable in the sandbox):**
  - PASS (0 errors) on `uat-plan.md`, `uat-plan-show-unchanged.md`, GitHub & summary renders of `uat-plan.json`, `artifacts/comprehensive-demo.md`, `specification.md`, `docs/adr-012-name-keyed-attribute-paths.md`, all new/changed non-Bitbucket snapshots, and all changed sections of `docs/features.md` and `docs/report-style-guide.md`.
  - Pre-existing/expected Bitbucket `MD047` (no trailing newline from `BitbucketMarkdownPostProcessor.TrimEnd()`) on `firewall-policy-rule-collection-group-bitbucket.md`.
  - Minor errors (`MD033`, `MD056`) in `docs/features/158-name-matched-object-lists/design.md:450` from unescaped `api|v2 <beta>` in a Markdown table.
- **Not run in sandbox:** Docker container smoke tests and `MarkdownLintIntegrationTests` (Docker daemon/CLI not available in sandbox).

## Specification Compliance

| Area | Status | Notes |
|---|---|---|
| G1–G3 Qualification, pairing, recursion | Satisfied | Verified in `NamedListQualifier.cs`, `NamedListAlignment.cs`, `NamedListFlattener.cs`, and `NamedListAlignmentTests.cs`. |
| G4–G6 Element groups, create/delete, show-unchanged | Satisfied | Verified in `NamedElementTree.cs`, `DefaultResourceRenderer.NamedElements.cs`, `NamedListRenderingTests.cs`, and snapshots. |
| G7 Order-only changes | Satisfied (generic) / Gap (RCG template) | Generic tables report order-only changes cleanly; see Major #2 for `azurerm_firewall_policy_rule_collection_group`. |
| G8 Existing value/collection/filter/unknown/large rules | Satisfied | All registry, sensitivity, unknown, filter, and large-value classification calls use `SourcePath` or per-side indexed paths. |
| G9 Name-keyed paths & escaping | Satisfied | `TerraformKeyPath.FormatKey` and `MarkdownHelpers.EscapeAttributePath` / `EncodeKeyedPathText` protect tables, headings, and summaries. |
| G10–G11 Resource summary & drift | Satisfied | `NamedElementTree.ChangedEntries` and `NamedElementSummaryNames` count/name elements correctly; drift inherits keyed paths. |
| G12 Scope | Satisfied | Resource-specific layouts kept; `RemoveInlineAttributeChanges` prunes inline `NamedElements`. |
| F1–F8, F11–F15 Firewall policy RCG template | Mostly satisfied | Layout T1, ordering, headings, merged columns, IP group names, target snapshots, and summary work as specified; see Major #2 for unknown/order edge cases. |
| F9 Changed rule cells & uncolumned attributes | Partial | Single-line diffs and `http_headers` work; multi-line values in `InlineDiff` break tables (Major #3). |
| F10 Known-after-apply nested references | Partial | End-to-end reference resolution works when lists are populated, but whole-list `null` + `after_unknown: true` drops `(known after apply)` (Major #2). |
| U1–U2 Hiding unchanged items in existing tables | Code satisfied / Test gap | Implemented in `AzureRmResourceRenderers.cs`, `AzureDevOpsResourceRenderers.cs`, and `ReportModelBuilder.ParentChildMerging.cs`; see Major #4 for missing parent-child U2 and `replace` tests. |
| Global documentation & UAT artifacts | Satisfied | `README.md`, `docs/features.md`, `docs/architecture.md`, `docs/report-style-guide.md`, `CLI/HelpTextProvider.cs`, `artifacts/*.md`, `uat-plan.{json,md}`, and `uat-plan-show-unchanged.md` are updated and fresh. |

## What I Tried To Break

1. **Special characters in element names (``a|b`c&lt;b&gt;](x)*.[\"``, `a\"].b[\"c`, `\n`, `${x}`):** Checked `NamedListAlignment.ElementOf`, `AttributePathEscaping.EscapeAttributePath`, `EncodeKeyedPathText`, and `TerraformKeyPath.FormatKey`. Key boundary detection properly skips `\"` and avoids false element matches on escaped quotes.
2. **Multi-line values and pipes inside Firewall Policy RCG rule cells:** Probed `azurerm_firewall_policy_rule_collection_group` with `\n` and `|` in `description` under `InlineDiff` mode. Found that `MarkdownHelpers.FormatItemListDiff` (`ItemListDiff.cs:47`) leaves raw newlines in table rows, breaking Markdown tables (`MD055`/`MD056`).
3. **Unknown collection or rule lists on `azurerm_firewall_policy_rule_collection_group`:** Probed `create` with `network_rule_collection: null` + `after_unknown: {"network_rule_collection": true}`, and with a collection whose `rule: null` + `after_unknown: {"network_rule_collection": [{"rule": true}]}`. Found that `CanUseTemplate` returns `true` and `IsCollectionPath` / `RenderCollections` silently drop the `(known after apply)` value.
4. **Order-only change on `azurerm_firewall_policy_rule_collection_group`:** Probed reordered `network_rule_collection` blocks with identical content. Found that the `<summary>` counts `1 🔧 network_rule_collection` while `excludePath` strips the order row from the attribute table and `RenderCollections` renders nothing, leaving an empty `&lt;details&gt;` block.
5. **All-unchanged inline children on a `DefaultResourceRenderer` parent-child resource:** Probed `azurerm_virtual_network` with an added `address_space` and unchanged inline `subnet`s. Verified runtime output correctly omits the `Subnets` heading/table without leaking `subnet` into the generic attribute table.
6. **Per-side sensitivity & `after_unknown` lookups on shifted indices:** Verified `NamedListQualifier`, `SensitivityHelper.IsSensitiveAttribute(beforeKey, afterKey, ...)`, `ResourceChangeStage.Collections.cs`, and `FirewallPolicyRuleRowBuilder` never pass keyed paths to sensitivity or `after_unknown` parsers.
7. **Azure AD group member count with hidden unchanged rows:** Verified `ChildResourceGroup.HiddenUnchangedRows` is included in `AzureAdGroupSummaryRebuilder.cs:56` and `MergeGroupsByLabel`.

## Issues Found

### Blockers

None.

### Major

- **Missing and vague verification evidence in `work-protocol.md`** — `docs/features/158-name-matched-object-lists/work-protocol.md:28`
  The Developer entry states `~150 new tests; full suite green except the pre-existing Docker lint timeout` without exact passed/failed/skipped counts, coverage percentages, or `dotnet format` / Release build results. Per `.agents/roles/code-reviewer.md` Step 2, missing or vague recorded evidence is a Major finding.

- **`FirewallPolicyRuleCollectionGroup` template silently drops unknown lists and order-only collection changes** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyRuleCollectionGroupViewModelFactory.cs:52-77`
  `CanUseTemplate` only checks `collections.Count > 0` and `Items(rule).Count > 0`. When a collection list or `rule` list is `null`/absent in `before`/`after` and marked `true` in `after_unknown`, `CanUseTemplate` returns `true`, `IsCollectionPath` excludes it from the generic attribute table, and `RenderCollections` renders no `(known after apply)` entry. Likewise, an order-only change on `nat_rule_collection` / `network_rule_collection` / `application_rule_collection` leaves an empty `&lt;details&gt;` block while the summary counts `1 🔧`. Fall back to the generic renderer (or surface the order/`(known after apply)` row) when a collection or `rule` list is unknown-after-apply or has a `NamedListOrderChange` (and add tests covering `create` with `after_unknown` `null` lists and order-only collection changes).

- **`MarkdownHelpers.FormatItemListDiff` breaks Markdown tables on multi-line items in `InlineDiff` mode** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/MarkdownHelpers/ItemListDiff.cs:46-47`
  `StyledItem` passes `item` through `HtmlEncode(item)` without converting `\r\n`, `\n`, and `\r` to `&lt;br&gt;` (or `&lt;br/&gt;`), unlike `SimpleDiff` (`FormatCodeTable` via `EscapeMarkdown`) and `BuildInlineDiffTable` (`DiffFormatting.cs:112`). Any multi-line rule `description` or uncolumned attribute breaks the Markdown table (`MD055`/`MD056`). Also consider encoding `|` as `&#124;` inside HTML `&lt;code&gt;` spans (matching `EscapeHtmlForCode`) so pipes do not render as literal `\|` inside `InlineDiff` spans. Add unit/render tests covering multi-line items in `FormatItemListDiffTests.cs`.

- **Test gap for U1/U2 inline parent-child hiding and `replace` action** — `src/tests/Oocx.TfPlan2Md.TUnit/Providers/ExistingTablesUnchangedItemsTests.cs:120-141`
  `BuildInlineRows_UnchangedInlineChild_HiddenByDefault`, `BuildInlineRows_UnchangedInlineChild_ShownWithShowUnchangedValues`, and `BuildInlineRows_AllInlineChildrenUnchanged_GroupNotAdded` test `azurerm_network_security_group` without separate child resources, which executes `NsgRenderer` (`NetworkSecurityGroupViewModelFactory`) rather than `ReportModelBuilder.ParentChildMerging.BuildInlineRows` / `DefaultResourceRenderer.RenderChildResources`. Add tests on a `DefaultResourceRenderer` parent-child resource (for example `azurerm_virtual_network` with inline `subnet`s) covering all-unchanged inline children omitted with heading while still excluded from the generic table, and cover `replace` (`["delete", "create"]`) for U1/U2 tables.

### Minor

- **Markdownlint errors in `design.md`** — `docs/features/158-name-matched-object-lists/design.md:450`
  Unescaped `api|v2 &lt;beta&gt;` inside the UAT table triggers `MD033` (inline HTML `&lt;beta&gt;`) and `MD056` (extra table column from `|`).
- **File size over ~300 lines** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/NamedListAlignment.cs:1-336`
  `NamedListAlignment.cs` is 336 lines (exceeds the ~300-line guideline in `AGENTS.md`).
- **Missing XML doc comments on private members** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/NamedListAlignment.cs` (and other new files)
  Private fields and helper methods in `NamedListAlignment.cs`, `NamedListQualifier.cs`, `NamedListFlattener.cs`, `NamedElementTree.cs`, `AttributePathEscaping.cs`, `ItemListDiff.cs`, and `FirewallPolicy*.cs` omit XML doc comments (`AGENTS.md`: XML doc comments on all class members, including private).
- **Direct unit/render coverage for `translated_fqdn` and end-to-end `KnownAfterApply` references in template unit test class** — `src/tests/Oocx.TfPlan2Md.TUnit/Providers/AzureRM/FirewallPolicyRuleCollectionGroupTemplateTests.cs`
  Both are exercised by the snapshot tests (`firewall-policy-rule-collection-group*.md`), but adding targeted assertions in `FirewallPolicyRuleCollectionGroupTemplateTests` would keep unit coverage self-contained.

### Suggestions

- In a future workflow item (not on this feature branch), update `scripts/update-test-snapshots.sh` to include `InlineRelevantAttributeSnapshotTests` (noted by the Developer in `work-protocol.md`).

## Decision

`VERDICT: REWORK`
