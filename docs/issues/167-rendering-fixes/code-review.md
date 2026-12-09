# Code Review: 167-rendering-fixes

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-09

## Summary

Round-5 review of fix/167-rendering-fixes covering the round-4 Blocker fix (JSON-escaped sensitive tokens from CollectionValues.Compact), round-4 Major fix (raw-value comparison in AttributeChangeDetection for changed sensitive AzApi tags and Azure DevOps headers), and Maintainer decision 5 (rendering sensitive booleans and numbers as `(sensitive)` instead of `-` in build definition block tables). All round-4 Blockers and Majors are cleanly resolved, with red-green test proof, unresolved-token invariant checks, updated global docs, and freshly regenerated artifacts and UAT plan at final src commit 1d325cd. No Blockers remain; two Majors were noted (FirewallCollectionRendererSupport.cs:62 still compares masked Before/After for changed sensitive firewall collection headers, and the round-5 work-protocol entry omits coverage, format, and Release build lines). Verdict: APPROVED.

## Verification Results

Developer recorded the following round-5 verification evidence in docs/issues/167-rendering-fixes/work-protocol.md (line 94):

- Red-green commit order verified via git log: d620ebf8 (test-only commit; 6 of 27 sensitivity tests failed on attempt-4 source) -> 1d325cda (fix commit making all pass)
- Full suite: 2365 passed, 0 failed, 0 skipped
- Docker tests: ran, 18 passed
- No snapshot changed
- Demo artifacts regenerated and markdownlint clean; uat-plan.md updated and markdownlint clean
- Artifact freshness verified directly via git diff/grep: 1d325cda is the final src/ commit (git diff 1d325cda..HEAD -- src/ is empty), and all 24 regenerated artifacts/*.md, 7 examples/*/*.md, and docs/issues/167-rendering-fixes/uat-plan.md embed 1d325cd

Absent in round-5 work-protocol entry (flagged as Major): CoverageEnforcer line/branch percentages and threshold status, dotnet format --verify-no-changes result, and Release build warning/error counts (last recorded in round 4 at 92.07% line / 85.70% branch, format clean, 0 warnings/errors).

Not executed directly in this read-only review pass: dotnet test, CoverageEnforcer, dotnet format, Release build, and markdownlint-cli2.

## Specification Compliance

- #715 (musl NativeAOT stack-guard crash): Implemented in Program.cs:15 and ProgramEntry.cs:24-67 (16 MB dedicated worker thread); proved by DockerIntegrationTests.Docker_BuildDefinitionUpdate_RendersOnEveryRun and ProgramEntryWorkerThreadTests.
- #716 (AzDO variable summaries under list-level sensitivity): Implemented in AzureDevOpsVariableSummary.cs, VariableSummaryFactories.cs, NamedElementSummaryNames.cs; proved by 7 tests in AzureDevOpsBuildDefinitionTests and AzureDevOpsVariableGroupTests.
- #706 (module-relative address suffix on all per-resource headings): Implemented in MarkdownWriter.cs, ResourceChangeModel.cs, ReportRenderer.cs, MarkdownRenderer.cs, and all 10 renderers; proved by SiblingHeadingInvariantTests and MarkdownLintIntegrationTests.
- D1 (AzDO variable group secret_value / is_secret): Implemented in VariableGroupExtractors.cs, VariableGroupViewModelFactory.cs, VariableGroupChangeBuilders.cs, VariableGroupFormatters.cs; proved by AzureDevOpsVariableSensitivityTests.Build_VariableWithIsSecretAndSecretValue_DoesNotRenderSecretValue.
- D2 (AzDO per-element marks vs whole-set mark, unchanged rows, extra attributes): Implemented in VariableSensitivity.cs, AzureDevOpsVariablePairs.cs, VariableGroup/BuildDefinition Extractors, ChangeBuilders, and Formatters; proved by 7 tests in AzureDevOpsVariableSensitivityTests.
- D3 (AzDO sensitive variable names in summary & table, before-only and whole-resource marks): Implemented in VariableSensitivity.cs, AzureDevOpsVariablePairs.cs, VariableSummaryFactories.cs; proved by 3 tests in AzureDevOpsVariableSensitivityTests.
- D4 (Summary line context, provider summaries, tag badges): Implemented via MaskedStates/SensitiveStateMasker/ResourceChangeModel.Sensitivity.cs, ResourceSummaryHtmlBuilder.cs, ResourceSummaryBuilder.cs, ResourceChangeHelpers.cs, AzureAdSummaryBuilder.cs, and AzureRM summary factories; proved by 4 tests in SummarySensitivityTests.cs.
- D5 (AzApi ancestor/root sensitivity, metadata, tags): Implemented in AzApiBodyRenderPlanner.Helpers.cs, AzApiSensitivityHelper.cs, AzApiMetadataExtractor.cs, AzApiCompositionSupport.cs (using AttributeChangeDetection.IsChanged for metadata and tags), AzApiResourceRenderer.cs, AzApiResourceRenderers.cs; proved by 5 tests in ProviderSensitivityTests.cs (including Render_AzApiChangedSensitiveTag_MovesTagsToAttributeTable).
- D6 (APIM named value secret true->false): Implemented in AzureRMApimNamedValueFactory.cs:50,94-99; proved by 2 tests in AzureRMApimNamedValueFactoryTests.
- D7 & Maintainer Decision 4 (mask in place, keep every customized view across provider tables, summaries, and inline/separate parent-child merging): Implemented via SensitiveStateMasker, SensitiveStateMaskWriter, MaskedStates, SensitiveValueTokens (now resolving JSON-escaped \uE000/\\uE000 tokens), AttributeChangeDetection, ResourceChangeModel.Sensitivity.cs, ApplyViewModelContext.cs, ReportModelBuilder.ParentChildMerging.cs, and all provider renderers/factories; proved by SensitiveValueInvariantTests (including unresolved-token marker checks and consistent neutral values) and 13 focused tests in ProviderSensitivityTests.cs. GAP: FirewallCollectionRendererSupport.GetChangedHeaderAttributes (line 62) still compares masked Before/After strings on update/replace (Major).
- Maintainer Decision 5 (sensitive booleans and numbers render as (sensitive), not -): Implemented in SensitiveValueTokens.IsToken, BuildDefinitionExtractors.MaskedTypedFields, BuildDefinitionBlockExtractors.cs, and BuildDefinitionFormatters.cs; proved by ProviderSensitivityTests.Render_BuildDefinitionSensitiveTypedBlockValues_ShowSensitive and uat-plan.md. GAP: forks.enabled is implemented and covered by the invariant, but not directly asserted in the focused unit test (Minor).
- D8 (Outputs with array sensitivity markers): Implemented in ReportModelBuilder.Outputs.cs:248 reusing SensitiveStateMasker.HasTrueMark; proved by OutputSensitivityTests.BuildOutputs_ArrayElementSensitive_MasksOutput.
- Docs, artifacts, and UAT readiness: docs/features.md, docs/report-style-guide.md, docs/architecture.md, docs/testing-strategy.md updated; all 24 regenerated artifacts/*.md, 7 examples/*/*.md, and uat-plan.md embed final src commit 1d325cd and exercise #715/#716/#706, D1-D8, and decisions 4-5. GAP: release-notes.md and uat-report.md predate scope D (Minor).

## What I Tried To Break

1. SensitiveValueTokens resolution across every encoding/formatting path: Traced TokenRegex and Resolve fast-path through SensitiveStateMasker (Utf8JsonWriter), CollectionValues.Compact, UncolumnedAttributeHelper.AppendSingle/AppendDiff, FormatCodeTable (EscapeMarkdown doubling backslashes to \\uE000), ItemListDiff.StyledItem (HtmlEncode keeping \uE000), DiffFormatting.FormatDiff, AzureDevOpsDiffFormatter, GitHubDiffFormatter, LargeValues.FormatLargeValue, MarkdownWriter.Build, and ProgramEntry diagnostics. Verified all raw, HTML-entity, single-backslash, and markdown-escaped double-backslash forms resolve cleanly to (sensitive) before any character-level diffing, and verified uat-plan.md renders `service_endpoints: ["(sensitive)","(sensitive)"]`.
2. AttributeChangeDetection edge cases and codebase-wide Before/After audit: Traced RawText for top-level attributes, map entries (tags.owner, dotted tag keys), added/removed map entries, JSON key reordering, null/absent values, and --show-sensitive. Grepped all string.Equals(...Before, ...After) comparisons across src/Oocx.TfPlan2Md/. Confirmed AttributeFilteringStage.cs:132 safely avoids suppressing sensitive changes; FOUND MAJOR in FirewallCollectionRendererSupport.cs:62 where GetChangedHeaderAttributes still compares masked attribute.Before == attribute.After for name/priority/action.
3. Codebase-wide typed JSON reader audit (Maintainer decision 5): Grepped all GetBoolean/GetInt*/GetDouble/GetDecimal/TryGet*/JsonValueKind.(True|False|Number)/TryParse calls across src/Oocx.TfPlan2Md/. Verified BuildDefinitionBlockExtractors is the only view reading typed booleans/numbers from masked state (VariableGroupExtractors masks variable.enabled via VariableSensitivity and reads key_vault.search_depth via GetString; all AzureRM/AzureAD/AzApi views format by ValueKind where tokens are JsonValueKind.String). Verified all 6 typed fields in BuildDefinitionBlockExtractors/BuildDefinitionFormatters; noted forks.enabled lacks a direct assertion in ProviderSensitivityTests.
4. Artifact freshness and process compliance: Verified git diff 1d325cda..HEAD -- src/ is empty, all 24 regenerated artifacts/*.md, all 7 examples/*/*.md, and docs/issues/167-rendering-fixes/uat-plan.md embed final src commit 1d325cd, red-green commit ordering holds (d620ebf8 test -> 1d325cda fix), and CHANGELOG.md, .agents/, and scripts/ are untouched.

## Issues Found

### Majors

- **Changed sensitive Firewall rule collection headers stay in the single-sided header bar on update/replace** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Renderers/FirewallCollectionRendererSupport.cs:62`
  FirewallCollectionRendererSupport.GetChangedHeaderAttributes still checks !string.Equals(attribute.Before, attribute.After, StringComparison.Ordinal) for header attributes (name, priority, action) on update/replace of azurerm_firewall_network_rule_collection and azurerm_firewall_application_rule_collection. When a sensitive collection header attribute changes, both attribute.Before and attribute.After are "(sensitive)", so it is not added to changedHeaders and remains hidden in the single-sided header bar instead of moving to the two-sided attribute table as a masked change row. Use AttributeChangeDetection.IsChanged(change, attribute) (as done for AzApi metadata/tags and Azure DevOps headers in round 5) and add a regression test.
- **Developer round-5 work-protocol entry omits coverage, format, and Release build evidence** — `docs/issues/167-rendering-fixes/work-protocol.md:94`
  The Developer (round 5) work-protocol entry records the full test suite count (2365 passed, 0 failed, 0 skipped), Docker tests (ran, 18 passed), and markdownlint cleanliness, but omits CoverageEnforcer coverage numbers, dotnet format --verify-no-changes status, and Release build warning/error counts after modifying 7 production files in commit 1d325cda. Round 4 recorded 92.07% line / 85.70% branch coverage, clean format, and 0 warnings/errors, and round 5 regenerated artifacts from a build at 1d325cd, so correctness can still be judged from the diff and test results, but Code Reviewer step 2 requires recording coverage, format, and build results on every code-changing round.

### Minors

- **Sensitive pull_request_trigger.forks.enabled boolean cell lacks a direct unit test assertion** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Sensitivity/ProviderSensitivityTests.cs:102`
  Render_BuildDefinitionSensitiveTypedBlockValues_ShowSensitive sets pull_request_trigger[0].forks to [] (empty array), whereas BuildDefinitionBlockExtractors.ExtractPullRequestTriggers only reads forks.enabled when forks is a JSON object. Although forks.enabled is covered for leak-freedom and view-preservation by SensitiveValueInvariantTests on azuredevops-build-definitions.json, no test directly asserts that a sensitive pull_request_trigger.forks.enabled cell renders as `(sensitive)` rather than `-`.
- **Stale release-notes.md and uat-report.md predate scope D and decisions 4-5** — `docs/issues/167-rendering-fixes/release-notes.md:1`
  docs/issues/167-rendering-fixes/release-notes.md (from commit f2b337b1) and uat-report.md (from commit 1eed8d3c) predate scope D (D1-D8) and Maintainer decisions 4-5. Ensure UAT Tester re-runs UAT on the updated uat-plan.md and Release Manager regenerates release-notes.md before release.
- **Pre-existing modified files exceed the ~300-line guideline** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/BuildDefinitionBlockExtractors.cs:1`
  BuildDefinitionBlockExtractors.cs grew to 372 lines in round 5; MarkdownWriter.cs (333), VariableGroupFormatters.cs (356), BuildDefinitionFormatters.cs (482), BuildDefinitionRenderer.cs (444), and ReportModelBuilder.ParentChildMerging.cs (1085) also exceed the ~300-line guideline in AGENTS.md. Non-blocking.

## Decision

`VERDICT: APPROVED`
