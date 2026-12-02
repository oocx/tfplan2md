# Code Review: 158-name-matched-object-lists

**Reviewer:** Gemini (`pro` fallback subagent, round 2) · **Base:** `origin/main` (`HEAD` `df65f9b7`) · **Date:** 2026-12-02

## Summary

Feature 158 implements name-matched object lists (`NamedListAlignment`, `NamedListQualifier`, `NamedListFlattener`, `NamedElementTree`, ADR-012) across generic attribute tables, summaries, large values, and drift; adds the `azurerm_firewall_policy_rule_collection_group` template (layout T1); and hides unchanged items by default in existing resource-specific item tables (U1/U2).

Round 2 (`d31081f9` and `df65f9b7`) resolved all four Major findings and the code/test Minor findings from round 1: `CanUseTemplate` now falls back cleanly on unknown `null`/absent lists and order-only collection/rule changes while retaining the template for primitive rule attribute reordering; `FormatItemListDiff` keeps multi-line and pipe values safe in `InlineDiff` tables; `NamedListAlignment.cs` was split into `NamedListAlignment.cs` (184 lines) and `NamedListAlignment.Walk.cs` (266 lines) with XML doc comments across private members; 26 targeted tests were added (`ExistingTablesUnchangedItemsTests` now covers `azurerm_virtual_network` inline `subnet`s via `ParentChildMerging` and `replace` actions); and `work-protocol.md`, demo artifacts, and UAT reports were updated with exact verification metrics at `d31081f9`.

Independent verification of the full `origin/main...HEAD` diff passes formatting, Release build, all 1,884 tests, coverage thresholds (`90.10%` line, `82.90%` branch), snapshot validation, and workflow preflight. However, closer scrutiny of sensitivity masking and `known after apply` placeholders inside the `azurerm_firewall_policy_rule_collection_group` template uncovered **2 Major issues** that require rework before UAT/release:

1. **Per-element and descendant sensitivity leaks** in `FirewallPolicyRuleRowBuilder` and `FirewallPolicyOtherAttributeChanges` (e.g., `source_addresses: [false, true]`, application `protocols: [{"port": true}]`, or unchanged sensitive siblings inside `http_headers`).
2. **Spurious kind icons on `(known after apply)` placeholders** in `FirewallPolicyRuleCells.ItemText` for `source_addresses`, `destination_addresses`, `destination_address`, `translated_address`, `destination_urls`, `destination_fqdn_tags`, and `web_categories`.

## Verification Results

- **Formatting (`/home/mathias/.dotnet/dotnet format src/tfplan2md.slnx --no-restore --verify-no-changes --verbosity diagnostic`):** PASS (`Formatted 0 of 654 files`).
- **Build (`/home/mathias/.dotnet/dotnet build src/tfplan2md.slnx --no-restore --configuration Release`):** PASS (`0 Warning(s)`, `0 Error(s)`).
- **Test suite (`scripts/test-with-timeout.sh --timeout-seconds 180 -- dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --configuration Release --no-build --results-directory ... -- --report-trx --coverage --coverage-output coverage.cobertura.xml --coverage-output-format cobertura`):** PASS (`total: 1884`, `succeeded: 1884`, `failed: 0`, `skipped: 0`, duration `6s 656ms`). Note: `MarkdownLintIntegrationTests` skip early in-test when Docker is unavailable.
- **Coverage (`CoverageEnforcer` on Cobertura report):** PASS — Line `90.10%` (threshold `84.48%`), Branch `82.90%` (threshold `72.80%`).
- **Workflow preflight (`scripts/workflow-gate.sh preflight`):** PASS — no workflow/agent file changes; all 24 `artifacts/*.md` and `uat-plan.md` are up-to-date against commit `d31081f`.
- **Snapshot validation (`scripts/validate-snapshot-changes.sh`):** PASS — `SNAPSHOT_UPDATE_OK` present in commit `3c8f1222` with per-file justifications matching the diffs.
- **Markdownlint (`/home/linuxbrew/.linuxbrew/bin/markdownlint --config .markdownlint.json`):**
  - PASS (0 errors) on `specification.md`, `uat-plan.md`, `uat-plan-show-unchanged.md`, GitHub renders of `uat-plan.json` (both default and `--show-unchanged-values`), `docs/adr-012-name-keyed-attribute-paths.md`, `artifacts/comprehensive-demo.md`, `artifacts/comprehensive-demo-simple-diff.md`, `artifacts/comprehensive-demo-nested.md`, `name-matched-lists.md`, `name-matched-lists-show-unchanged.md`, `firewall-policy-rule-collection-group.md`, `firewall-policy-rule-collection-group-github.md`, `comprehensive-demo.md`, `comprehensive-demo-full.md`, and the newly added sections of `docs/features.md` and `docs/report-style-guide.md`.
  - Pre-existing/expected Bitbucket `MD047` (no trailing newline from `BitbucketMarkdownPostProcessor`) on `firewall-policy-rule-collection-group-bitbucket.md`.
  - Minor pre-existing errors (`MD033`, `MD056`) remain at `docs/features/158-name-matched-object-lists/design.md:450` (owned by Architect).
- **Protected paths (`CHANGELOG.md`, `.agents/`, `scripts/`):** Untouched (`git diff origin/main...HEAD --stat -- CHANGELOG.md .agents/ scripts/` empty); no premature `release-notes.md`.
- **Not run in sandbox:** Docker container smoke tests and Docker-based `MarkdownLintIntegrationTests` (Docker daemon unavailable in sandbox).

## Specification Compliance

| Area | Status | Notes |
|---|---|---|
| G1–G3 Qualification, pairing, recursion | Satisfied | Verified in `NamedListQualifier.cs`, `NamedListAlignment.cs`, `NamedListAlignment.Walk.cs`, `NamedListFlattener.cs`, and `NamedListAlignmentTests.cs`. |
| G4–G6 Element groups, create/delete, show-unchanged | Satisfied | Verified in `NamedElementTree.cs`, `DefaultResourceRenderer.NamedElements.cs`, `NamedListRenderingTests.cs`, and `name-matched-lists*.md`. |
| G7 Order-only changes | Satisfied | Generic tables report order-only changes cleanly; RCG template falls back to generic on collection/rule order-only changes (`FirewallPolicyRuleCollectionGroupViewModelFactory.cs:133-149`). |
| G8 Existing value/collection/filter/unknown/large rules | Satisfied | Verified `SourcePath` and per-side indexed lookups in `ResourceChangeStage.cs`, `ResourceChangeStage.Collections.cs`, `ResourceChangeStage.CollectionSensitivity.cs`, and `AttributeFilteringStage.cs`. |
| G9 Name-keyed paths & escaping | Satisfied | `TerraformKeyPath.FormatKey` and `MarkdownHelpers.EscapeAttributePath` / `EncodeKeyedPathText` verified. |
| G10–G11 Resource summary & drift | Satisfied | `NamedElementTree.ChangedEntries` and `NamedElementSummaryNames` verified; drift inherits keyed paths. |
| G12 Scope | Satisfied | Resource-specific layouts kept; `RemoveInlineAttributeChanges` prunes inline `NamedElements`. |
| F1–F8, F11–F15 Firewall policy RCG template | Mostly satisfied | Layout T1, headings, ordering, merged cells, IP group names, target snapshots, fallback on unknown/reordered lists, and multi-line/pipe `InlineDiff` cells work; see Major #1 for sensitivity edge cases. |
| F9 Changed rule cells & uncolumned attributes | Gap (sensitivity) | Unchanged sensitive siblings inside uncolumned attributes such as `http_headers` can leak through `Compact(...)` (Major #1). |
| F10 Known-after-apply nested references | Gap (non-IP-group cells) | Works for `destination_ip_groups`, but `FirewallPolicyRuleCells.ItemText` prepends `🌐`/`📄`/`🏷️`/`📚` onto `(known after apply...)` for other rule attributes (Major #2). |
| U1–U2 Hiding unchanged items in existing tables | Satisfied | Verified across classic firewall, NSG, Azure DevOps variable group/build definition, and `azurerm_virtual_network` inline `subnet`s (update and replace, plus mixed-sources warning and Azure AD member counts). |
| Global documentation & UAT artifacts | Satisfied | `README.md`, `docs/features.md`, `docs/architecture.md`, `docs/report-style-guide.md`, `CLI/HelpTextProvider.cs`, `artifacts/*.md`, `uat-plan.{json,md}`, and `uat-plan-show-unchanged.md` are updated and fresh. |

## What I Tried To Break

1. **Element-level and descendant sensitivity in `azurerm_firewall_policy_rule_collection_group`:** Traced `FirewallPolicyRuleRowBuilder.Items` (`FirewallPolicyRuleRowBuilder.cs:140-156`) with `after_sensitive` set to `{"network_rule_collection":[{"rule":[{"source_addresses":[false,true]}]}]}` and `{"application_rule_collection":[{"rule":[{"protocols":[{"port":true}]}]}]}`. Because `SensitivityHelper.IsSensitiveAttribute(attributePath, ...)` only checks `attributePath` and its ancestors, it returns `false`, exposing the sensitive element/protocol port in clear text.
2. **Unchanged sensitive sibling in `FirewallPolicyOtherAttributeChanges`:** Traced `FirewallPolicyOtherAttributeChanges.Append` (`FirewallPolicyOtherAttributeChanges.cs:50-73`) with `http_headers` containing one unchanged sensitive header (`X-Auth`, `value` marked sensitive) and one changed non-sensitive header (`X-Env`). `rule.Children` filters out `Unchanged` elements, so `others` reports `IsSensitive == false` and `Compact(...)` prints the full JSON array including the sensitive header's value.
3. **Known-after-apply values in non-IP-group RCG columns:** Traced `FirewallPolicyRuleRowBuilder.Items` (`FirewallPolicyRuleRowBuilder.cs:148-155`) and `FirewallPolicyRuleCells.ItemText` (`FirewallPolicyRuleCells.cs:131-148`) when `destination_addresses`, `source_addresses`, `translated_address`, `destination_urls`, `destination_fqdn_tags`, or `web_categories` are unknown after apply. `ApplyUnknown` substitutes `"(known after apply)"` / `"(known after apply: <ref>)"`, and `ItemText` prepends `🌐`, `📄`, `🏷️`, or `📚` before the placeholder instead of leaving it plain per F10.
4. **Element names containing escaped `"]` boundaries in `NamedListAlignment.ElementOf`:** Verified mathematically and via `EscapeAttributePathTests` / `NamedListAlignmentTests` that `TerraformKeyPath.FormatKey` always leaves an odd number of backslashes before internal `\"` and an even number before closing `"]`, so `_elementsByPath.TryGetValue` in `ElementOf` cannot match a false internal boundary.
5. **Order-only `http_listener` / `network_rule_collection` / `rule` interactions with `--show-unchanged-values` and `DefaultResourceRenderer`:** Verified `NamedTreeOrder.Order` places the order row (`Group = 0`) before `⏺️` element groups (`Group = 1`), and `HasOrderOnlyCollectionOrRuleChange` falls back for collection/rule reorders while keeping the template for primitive rule attribute reorders.
6. **Non-qualifying nested lists, `replace` actions, and mixed-source parent-child child tables:** Verified in `ExistingTablesUnchangedItemsTests` and `NamedListRenderingTests`.

## Issues Found

### Blockers

None.

### Major

- **Per-element and descendant sensitivity leaks in `azurerm_firewall_policy_rule_collection_group` template** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyRuleRowBuilder.cs:140-156` and `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyOtherAttributeChanges.cs:50-74`
  In `FirewallPolicyRuleRowBuilder.Items`, `SensitivityHelper.IsSensitiveAttribute(attributePath, sensitivity, _noSensitivity)` only checks `attributePath` and its ancestors. When `before_sensitive` or `after_sensitive` marks individual elements or nested fields sensitive (for example `"source_addresses": [false, true]`, `"destination_ip_groups": [false, true]`, or application `"protocols": [{"port": true}]`), `IsSensitiveAttribute` returns `false` and the sensitive element is rendered in clear text without `--show-sensitive`. Similarly, `FirewallPolicyOtherAttributeChanges.Append` checks sensitivity only on `rule.Children.Where(c => c.Status != NamedElementStatus.Unchanged)` and `rule.Rows.Where(r => !r.IsUnchanged)`: if an uncolumned attribute such as `http_headers` has an unchanged sensitive element alongside a changed non-sensitive sibling, `IsSensitive` evaluates to `false` and `Compact(before/after, group.Key)` serializes the entire raw JSON value including the sensitive entry.
  Check per-element / descendant sensitivity marks under `attributePath` on each side in `FirewallPolicyRuleRowBuilder.Items` (masking sensitive indices/descendants as `(sensitive)` rather than passing `(sensitive)` through `ItemText`), and check both sides' flattened sensitivity maps (exact path or descendant prefix `${sourcePath}.${attr}.` / `${sourcePath}.${attr}[`) in `FirewallPolicyOtherAttributeChanges` before calling `Compact`. Add tests covering per-element `source_addresses`/`protocols` sensitivity and unchanged sensitive sibling elements in `http_headers`.

- **Kind markers prepended onto `(known after apply)` placeholders in rule cells** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyRuleCells.cs:131-148` and `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyRuleRowBuilder.cs:148-155`
  `FirewallPolicyRuleRowBuilder.Items` passes every string returned by `FirewallPolicyKnownAfterApplyLabels.ApplyUnknown` through `FirewallPolicyRuleCells.ItemText`. While `BuildIpGroupItem` leaves `"(known after apply...)"` unprefixed because it does not start with `/subscriptions/`, `ItemText` unconditionally prepends `🌐`, `📄`, `🏷️`, or `📚` for `source_addresses`, `destination_addresses`, `destination_address`, `translated_address`, `destination_urls`, `destination_fqdn_tags`, and `web_categories` (for example producing `🌐 (known after apply: azurerm_public_ip.fw)` instead of `(known after apply: azurerm_public_ip.fw)`). Spec F10 requires `(known after apply: <ref>)` or plain `(known after apply)` without a value-kind prefix. Leave known-after-apply placeholders (and `(sensitive)` placeholders) unprefixed in `ItemText` / `FirewallPolicyRuleRowBuilder`, and add tests covering unknown `destination_addresses` / `translated_address` / `destination_urls` with and without configuration references.

### Minor

- **File size over ~300 lines** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyRuleCollectionGroupViewModelFactory.cs:1-316`
  Adding `HasUnknownCollectionOrRuleList` and `HasOrderOnlyCollectionOrRuleChange` brought `FirewallPolicyRuleCollectionGroupViewModelFactory.cs` to 316 lines (slightly over `AGENTS.md`'s ~300-line guideline). Consider extracting template eligibility checks (`CanUseTemplate` and its helpers) into a small focused helper class.
- **Markdownlint errors in `design.md`** — `docs/features/158-name-matched-object-lists/design.md:450`
  Pre-existing unescaped `api|v2 &lt;beta&gt;` inside the UAT table triggers `MD033` and `MD056` (owned by Architect).
- **Unknown collection heading fields** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/FirewallPolicyRuleCollectionGroupViewModelFactory.cs:195-202`
  If a collection's `priority` or `action` is `null` in `after` because it is `after_unknown`, `FormatHeadingValue` falls back to `before` rather than showing `(known after apply)`.

### Suggestions

- None.

## Decision

`VERDICT: REWORK`
