# Code Review: 158-name-matched-object-lists

**Reviewer:** Gemini (`pro` fallback subagent, round 3) · **Base:** `origin/main` (`HEAD` `4425673e`) · **Date:** 2026-12-02

## Summary

Feature 158 implements name-based matching for qualifying nested object lists (`NamedListQualifier`, `NamedListAlignment`, `NamedListFlattener`, `NamedElementTree`, `TerraformKeyPath`, ADR-012) across generic attribute tables (layout option B), changed-attribute summaries, large-value sections, and drift; adds the `azurerm_firewall_policy_rule_collection_group` template (layout T1); and hides unchanged items by default in existing resource-specific item tables (U1/U2).

Round 3 (`0fd9db76` and `4425673e`) cleanly resolved both Major findings and the code-owned Minor findings from round 2:

1. **Per-element and descendant sensitivity masking (`FirewallPolicyRuleRowBuilder.cs:166-232`, `FirewallPolicyOtherAttributeChanges.cs:74-83`, `SensitivityHelper.cs:101-121`):** `SensitivityHelper.HasPathOrDescendantSensitivity` safely checks exact paths and `.` / `[` descendants without prefix collisions (`[1]` vs `[10]`, `destination_address` vs `destination_addresses`). `FirewallPolicyRuleRowBuilder.AddAttributeItems` masks whole attributes, scalar descendants, and individual sensitive array elements directly as `(sensitive)` without prepending value-kind icons, and `FirewallPolicyOtherAttributeChanges.Append` checks both sides' flattened sensitivity maps (exact and descendant paths) before calling `Compact`, preventing unchanged sensitive siblings (such as in `http_headers`) from leaking.
2. **Known-after-apply and sensitive placeholders (`FirewallPolicyRuleCells.cs:131-137`, `FirewallPolicyKnownAfterApplyLabels.cs:23-25`):** `FirewallPolicyRuleCells.ItemText` now returns `(sensitive)`, `(known after apply)`, and `(known after apply: <ref>)` unprefixed across all rule attributes without prepending `🌐`, `📄`, `🏷️`, or `📚`.
3. **File size and unknown collection heading fields (`FirewallPolicyRuleCollectionGroupEligibility.cs`, `FirewallPolicyRuleCollectionGroupHeading.cs`, `FirewallPolicyRuleCollectionGroupViewModelFactory.cs`):** Template eligibility and heading formatting were extracted into focused helpers (`123` and `129` lines), bringing `FirewallPolicyRuleCollectionGroupViewModelFactory.cs` down to `203` lines, and `FirewallPolicyRuleCollectionGroupHeading.FormatSide` now resolves `after_unknown` and sensitive marks on collection `priority` and `action` without falling back to prior values.
4. **Tests, artifacts, and preflight:** 8 new targeted tests (`+1` in `SensitivityHierarchyTests.cs`, `+7` in `FirewallPolicyRuleCollectionGroupTemplateTests.cs`) verify the fixes. Full build, formatting, all 1,892 TUnit tests, shell tests, coverage thresholds (`90.13%` line, `82.96%` branch), demo/UAT artifact freshness against `0fd9db7`, snapshot validation, and markdownlint checks pass.

## Verification Results

- **Formatting (`/home/mathias/.dotnet/dotnet format src/tfplan2md.slnx --no-restore --verify-no-changes --verbosity diagnostic`):** PASS (`Formatted 0 of 656 files`).
- **Build (`/home/mathias/.dotnet/dotnet build src/tfplan2md.slnx --no-restore --configuration Release --no-incremental`):** PASS (`0 Warning(s)`, `0 Error(s)`).
- **TUnit test suite (`scripts/test-with-timeout.sh --timeout-seconds 180 -- dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --configuration Release --no-build --results-directory /home/mathias/git/tfplan2md/.tmp/test-results -- --report-trx --coverage --coverage-output coverage.cobertura.xml --coverage-output-format cobertura`):** PASS (`total: 1892`, `succeeded: 1892`, `failed: 0`, `skipped: 0`, duration `7s 092ms`). Note: `MarkdownLintIntegrationTests` return early in-test because the Docker daemon is unavailable in this environment (`MarkdownLintFixture.IsDockerAvailable == false`).
- **Shell tests (`src/tests/shell/test_with_timeout_test.sh` and `src/tests/shell/validate_release_notes_test.sh`):** PASS (all cases passed).
- **Coverage (`CoverageEnforcer` on `.tmp/test-results/coverage.cobertura.xml`):** PASS — Line `90.13%` (threshold `84.48%`), Branch `82.96%` (threshold `72.80%`).
- **Snapshot validation (`scripts/validate-snapshot-changes.sh`):** PASS — `SNAPSHOT_UPDATE_OK` present in commit `3c8f1222` with per-file justifications matching the diffs.
- **Workflow preflight (`scripts/workflow-gate.sh preflight`):** PASS — no workflow/agent file changes; all 24 `artifacts/*.md` and `docs/features/158-name-matched-object-lists/uat-plan.md` are up-to-date against commit `0fd9db7`.
- **Markdownlint (`/home/linuxbrew/.linuxbrew/bin/markdownlint --config .markdownlint.json`):**
  - PASS (0 errors) on `specification.md`, `uat-plan.md`, `uat-plan-show-unchanged.md`, GitHub renders of `uat-plan.json` (`.tmp/uat-github.md` and `.tmp/uat-github-unchanged.md`), `docs/adr-012-name-keyed-attribute-paths.md`, `artifacts/comprehensive-demo.md`, `artifacts/comprehensive-demo-simple-diff.md`, `artifacts/comprehensive-demo-nested.md`, `name-matched-lists.md`, `name-matched-lists-show-unchanged.md`, `firewall-policy-rule-collection-group.md`, `firewall-policy-rule-collection-group-github.md`, `comprehensive-demo.md`, and `comprehensive-demo-full.md`.
  - Expected Bitbucket `MD047` (no trailing newline from `BitbucketMarkdownPostProcessor`) on `firewall-policy-rule-collection-group-bitbucket.md`.
  - Pre-existing Minor lint errors in `design.md:450` (`MD033`, `MD056`) and `work-protocol.md:28` (`MD033`).
- **Protected paths (`CHANGELOG.md`, `.agents/`, `scripts/`, `release-notes.md`):** Untouched (`git diff origin/main...HEAD --stat` empty).
- **Not run in sandbox:** Docker container smoke tests (`smoke-container-platforms.sh`) and Docker-based `MarkdownLintIntegrationTests` (Docker daemon unavailable in sandbox; belongs to CI PR validation).

## Specification Compliance

| Area | Status | Notes |
|---|---|---|
| G1–G3 Qualification, pairing, recursion | Satisfied | Verified in `NamedListQualifier.cs`, `NamedListAlignment.cs`, `NamedListAlignment.Walk.cs`, `NamedListFlattener.cs`, and `NamedListAlignmentTests.cs`. |
| G4–G6 Element groups, create/delete, show-unchanged | Satisfied | Verified in `NamedElementTree.cs`, `DefaultResourceRenderer.NamedElements.cs`, `NamedListRenderingTests.cs`, and `name-matched-lists*.md`. |
| G7 Order-only changes | Satisfied | Generic tables emit order rows cleanly (`NamedListAlignment.Walk.cs:179-182`, `ResourceChangeStage.NamedLists.cs:47-71`); RCG template falls back when collections or rules are order-only (`FirewallPolicyRuleCollectionGroupEligibility.cs:105-122`). |
| G8 Existing value/collection/filter/unknown/large rules | Satisfied | Verified `SourcePath` and per-side indexed lookups in `ResourceChangeStage.cs`, `ResourceChangeStage.Collections.cs`, `ResourceChangeStage.CollectionSensitivity.cs`, `AttributeFilteringStage.cs`, and `DefaultResourceRenderer.AttributeTables.cs`. |
| G9 Name-keyed paths & escaping | Satisfied | Verified in `TerraformKeyPath.cs`, `AttributePathEscaping.cs`, `LargeValueSummary.cs`, `TerraformKeyPathTests.cs`, and `EscapeAttributePathTests.cs`. |
| G10–G11 Resource summary & drift | Satisfied | Verified in `NamedElementTree.cs`, `NamedElementSummaryNames.cs`, `ResourceSummaryHtmlBuilder.cs`, `ResourceSummaryBuilder.cs`, and `NamedListModelTests.cs`. |
| G12 Scope | Satisfied | Resource-specific layouts kept; `RemoveInlineAttributeChanges` prunes inline `NamedElements` (`ReportModelBuilder.ParentChildMerging.cs:543-548`). |
| F1–F15 Firewall policy RCG template | Satisfied | Verified automatic selection, fallback, NAT→Network→Application ordering, headings (including unknown/sensitive priority & action), merged cells, IP group resource names, `-`/`+` diffs with multiline/pipe `InlineDiff` escaping, uncolumned `http_headers`, per-element/descendant sensitivity masking, F10 nested block references without kind prefixes, `--show-unchanged-values`, create/delete tables, summary entries, and Azure DevOps/GitHub/Bitbucket snapshots. |
| U1–U2 Hiding unchanged items in existing tables | Satisfied | Verified across classic network/application firewall rules, NSG security rules, Azure DevOps variable group/build definition variables, and inline parent-child tables (including `azurerm_virtual_network` inline subnets on update and replace, `HasMixedSources`, and `AzureAdGroupSummaryRebuilder` member counts). |
| Global docs & UAT readiness | Satisfied | `README.md`, `docs/features.md`, `docs/architecture.md`, `docs/report-style-guide.md`, `CLI/HelpTextProvider.cs`, all 24 `artifacts/*.md`, `uat-plan.json` (10 required entries incl. drift), `uat-plan.md`, and `uat-plan-show-unchanged.md` are updated and verified. |

## What I Tried To Break

1. **Per-element and descendant sensitivity in `FirewallPolicyRuleRowBuilder` (`FirewallPolicyRuleRowBuilder.cs:166-232`) and `SensitivityHelper.HasPathOrDescendantSensitivity` (`SensitivityHelper.cs:101-121`):** Checked sibling prefix collisions (`destination_address` vs `destination_addresses`, `[1]` vs `[10]`), partial array sensitivity (`[false, true]`), object-list descendant sensitivity (`protocols: [{"port": true}]`), scalar descendant sensitivity (`translated_address: {"nested": true}`), and whether `(sensitive)` passes through `ItemText` unprefixed. Verified all cases render `(sensitive)` without kind markers or plain-text leaks.
2. **Unchanged sensitive siblings in uncolumned attributes (`FirewallPolicyOtherAttributeChanges.cs:74-83`):** Checked symmetric and asymmetric `before_sensitive` / `after_sensitive` maps when `http_headers` contains an unchanged sensitive header alongside a changed non-sensitive sibling. Both sides' paths and descendants are checked before `Compact` runs, masking the attribute safely.
3. **Known-after-apply placeholders across all RCG attributes (`FirewallPolicyRuleCells.cs:131-137`, `FirewallPolicyKnownAfterApplyLabels.cs:23-25`):** Checked `nat_rule_collection`, `network_rule_collection`, and `application_rule_collection` with whole-attribute and partial-element `after_unknown` for `source_addresses`, `destination_addresses`, `destination_address`, `translated_address`, `destination_urls`, `destination_fqdn_tags`, and `web_categories` (both with and without nested configuration references). No kind markers are prepended.
4. **Element names with special characters and nested order-only changes (`NamedListAlignment.cs:142-165`, `ResourceChangeStage.Helpers.cs:109-133`):** Verified `ElementOf` does not falsely match inside escaped `\"` or without a trailing `.` / `[` delimiter, `BuildOrderRow` resolves nested `rule` order rows cleanly inside parent elements, and `IsUnderCollection` accurately matches primitive collections inside elements whose names contain `[` or `]`.
5. **Template fallback and heading placeholders (`FirewallPolicyRuleCollectionGroupEligibility.cs:27-122`, `FirewallPolicyRuleCollectionGroupHeading.cs:35-128`):** Verified fallback triggers for null/absent unknown collection or rule lists, whole-resource unknown, duplicate names, and collection/rule order-only changes, while keeping the template when only a rule's primitive list reorders; verified unknown/sensitive collection `priority` and `action` render `(known after apply)` / `(sensitive)` rather than falling back to `before`.
6. **Bitbucket & UAT rendering (`uat-plan.json`, `uat-plan.md`, `uat-plan-show-unchanged.md`, `.tmp/uat-github*.md`, `firewall-policy-rule-collection-group-bitbucket.md`):** Verified all 10 required UAT plan resources/drift items, `&emsp;` to `\u2003` conversion, and markdownlint cleanliness.

## Issues Found

### Blockers

None.

### Major

None.

### Minor

- **Pre-existing markdownlint errors in `design.md`** — `docs/features/158-name-matched-object-lists/design.md:450`
  Unescaped `api|v2 &lt;beta&gt;` inside the UAT table triggers `MD033` and `MD056` (owned by Architect; non-blocking).
- **Markdownlint `MD033` in `work-protocol.md`** — `docs/features/158-name-matched-object-lists/work-protocol.md:28`
  Raw `<beta>` inside the Developer round 1 log summary triggers `MD033` (append-only work protocol; non-blocking).
- **Orphaned XML doc comment in snapshot test file** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownSnapshotTests.cs:288-290`
  An orphaned `/// <summary>Creates a ProviderRegistry with AzureRM module for testing.</summary>` block sits immediately above the doc comment of `Snapshot_NameMatchedLists_MatchesBaseline` (likely left over above `CreateProviderRegistry` at line 355).

### Suggestions

- Remove the orphaned XML `<summary>` lines at `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/MarkdownSnapshotTests.cs:288-290` when next touching snapshot tests.

## Decision

`VERDICT: APPROVED`
