# Code Review: 167-rendering-fixes

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-09

## Summary

Round-6 review of fix/167-rendering-fixes covering the round-5 Majors (changed sensitive Firewall rule collection headers and complete verification evidence), the round-5 Developer-owned Minor (direct forks.enabled assertion), and the Developer's proactive audit of masked-value change detection (FirewallPolicyRuleCollectionGroupHeading changed sensitive priority/action and modified Azure DevOps variable extras via VariableExtrasMasking). All round-5 Majors are fully resolved with clean red-green test proof, complete test/coverage/format/build/Docker evidence at final src commit f13bc69b, updated global docs, and freshly regenerated artifacts and UAT plan. No Blockers or Majors remain; three non-blocking Minors are noted. Verdict: APPROVED.

## Verification Results

Developer recorded complete round-6 verification evidence at final src commit f13bc69b in docs/issues/167-rendering-fixes/work-protocol.md (line 110):

- Red-green commit order verified via git show: 6feed4aa (test-only commit; 5 of 8 new SensitiveChangeDetectionTests failed on round-5 source) -> f13bc69b (fix commit making all pass)
- Full solution suite (Debug): 2373 passed, 0 failed, 0 skipped
- Release non-Docker suite with coverage: 2355 passed, 0 failed, 0 skipped
- CoverageEnforcer: line 92.13% / branch 85.71% vs thresholds 84.48% / 72.80% (PASS)
- dotnet format --verify-no-changes: exit 0
- Release build --no-incremental: 0 warnings, 0 errors
- Docker tests: ran, 18 passed
- No snapshot changed
- Demo artifacts regenerated and markdownlint-cli2 clean on uat-plan.md and all 31 changed artifacts/examples
- Artifact freshness verified directly via git diff/grep: git diff f13bc69b..HEAD -- src/ is empty, and all 24 regenerated artifacts/*.md, 7 examples/*/*.md, and docs/issues/167-rendering-fixes/uat-plan.md embed f13bc69

Not executed directly in this read-only review pass: dotnet test, CoverageEnforcer, dotnet format, Release build, and markdownlint-cli2.

## Specification Compliance

- #715 (musl NativeAOT stack-guard crash): Implemented in src/Oocx.TfPlan2Md/Program.cs:15 and ProgramEntry.cs:24-67 (16 MB dedicated worker thread); proved by DockerIntegrationTests.Docker_BuildDefinitionUpdate_RendersOnEveryRun and ProgramEntryWorkerThreadTests.
- #716 (AzDO variable summaries under list-level sensitivity): Implemented in AzureDevOpsVariableSummary.cs, VariableSummaryFactories.cs, NamedElementSummaryNames.cs; proved by 7 tests in AzureDevOpsBuildDefinitionTests and AzureDevOpsVariableGroupTests.
- #706 (module-relative address suffix on all per-resource headings): Implemented in MarkdownWriter.cs, ResourceChangeModel.cs, ReportRenderer.cs, MarkdownRenderer.cs, and all 10 renderers; proved by SiblingHeadingInvariantTests and MarkdownLintIntegrationTests.
- D1 (AzDO variable group secret_value / is_secret): Implemented in VariableGroupExtractors.cs, VariableGroupViewModelFactory.cs, VariableGroupChangeBuilders.cs, VariableGroupFormatters.cs; proved by AzureDevOpsVariableSensitivityTests.Build_VariableWithIsSecretAndSecretValue_DoesNotRenderSecretValue.
- D2 (AzDO per-element marks vs whole-set mark, unchanged rows, extra attributes): Implemented in VariableSensitivity.cs, VariableExtrasMasking.cs, AzureDevOpsFormatterHelpers.cs, AzureDevOpsVariablePairs.cs, VariableGroup/BuildDefinition Extractors, ChangeBuilders, and Formatters; proved by 7 tests in AzureDevOpsVariableSensitivityTests and 3 tests in SensitiveChangeDetectionTests (changed and unchanged masked variable extras).
- D3 (AzDO sensitive variable names in summary & table, before-only and whole-resource marks): Implemented in VariableSensitivity.cs, AzureDevOpsVariablePairs.cs, VariableSummaryFactories.cs; proved by 3 tests in AzureDevOpsVariableSensitivityTests.
- D4 (Summary line context, provider summaries, tag badges): Implemented via MaskedStates/SensitiveStateMasker/ResourceChangeModel.Sensitivity.cs, ResourceSummaryHtmlBuilder.cs, ResourceSummaryBuilder.cs, ResourceChangeHelpers.cs, AzureAdSummaryBuilder.cs, and AzureRM summary factories; proved by 4 tests in SummarySensitivityTests.cs.
- D5 (AzApi ancestor/root sensitivity, metadata, tags): Implemented in AzApiBodyRenderPlanner.Helpers.cs, AzApiSensitivityHelper.cs, AzApiMetadataExtractor.cs, AzApiCompositionSupport.cs, AzApiResourceRenderer.cs, AzApiResourceRenderers.cs; proved by 5 tests in ProviderSensitivityTests.cs.
- D6 (APIM named value secret true->false): Implemented in AzureRMApimNamedValueFactory.cs:50,94-99; proved by 2 tests in AzureRMApimNamedValueFactoryTests.
- D7 & Maintainer Decision 4 (mask in place, preserve every customized view and change detection): Implemented via SensitiveStateMasker, SensitiveStateMaskWriter, MaskedStates, SensitiveValueTokens, AttributeChangeDetection, ResourceChangeModel.Sensitivity.cs, ApplyViewModelContext.cs, ReportModelBuilder.ParentChildMerging.cs, FirewallCollectionRendererSupport.cs:54-72, FirewallPolicyRuleCollectionGroupHeading.cs:70-108, VariableExtrasMasking.cs, and all provider renderers/factories; proved by SensitiveValueInvariantTests, 13 tests in ProviderSensitivityTests.cs, and 8 tests in SensitiveChangeDetectionTests.cs.
- Maintainer Decision 5 (sensitive booleans and numbers render as (sensitive), not -): Implemented in SensitiveValueTokens.IsToken, BuildDefinitionExtractors.MaskedTypedFields, BuildDefinitionBlockExtractors.cs, and BuildDefinitionFormatters.cs; proved by ProviderSensitivityTests.Render_BuildDefinitionSensitiveTypedBlockValues_ShowSensitive (including direct forks.enabled assertion) and uat-plan.md.
- D8 (Outputs with array sensitivity markers): Implemented in ReportModelBuilder.Outputs.cs:248 reusing SensitiveStateMasker.HasTrueMark; proved by OutputSensitivityTests.BuildOutputs_ArrayElementSensitive_MasksOutput.
- Docs, artifacts, and UAT readiness: docs/features.md, docs/report-style-guide.md, docs/architecture.md, docs/testing-strategy.md, and README.md updated; all 24 regenerated artifacts/*.md, 7 examples/*/*.md, and docs/issues/167-rendering-fixes/uat-plan.md embed final src commit f13bc69 and cover #715/#716/#706, D1-D8, decisions 4-5, and round-6 change-detection cases.

## What I Tried To Break

1. FirewallCollectionRendererSupport + FirewallNetworkRuleRenderer + FirewallAppRuleRenderer: Traced GetChangedHeaderAttributes, WriteHeaderBar, ExcludePath, and AttributeChangeDetection.IsChanged for changed and unchanged sensitive name/priority/action headers on update/replace, single-sided create/delete/forget, and FormatAttributeValueTable("access", token, providerName) formatting of unchanged sensitive action (renders as `(sensitive)` without leaking Allow/Deny icon).
2. FirewallPolicyRuleCollectionGroupHeading: Traced FormatAttribute and IsMaskedChange for changed sensitive priority and action (both masked -> `(sensitive)` -> `(sensitive)`), unchanged sensitive priority/action (single `(sensitive)`), known-after-apply null after-side, --show-sensitive, and single-sided create/delete/forget actions.
3. VariableExtrasMasking + AzureDevOpsFormatterHelpers.AppendMaskedExtrasDiff + UncolumnedAttributeHelper.AppendDiff + ItemListDiff.FormatItemListDiff: Traced changed masked extra (distinct SensitiveValueTokens -> `- note: (sensitive)` and `+ note: (sensitive)` under both SimpleDiff and InlineDiff, resolved in MarkdownWriter.Build), unchanged masked extra (single `(sensitive)` line), added-only / removed-only masked extra, before-only sensitivity mark (either-side propagation via beforeMasked.Union(afterMasked)), and the narrow one-sided absent/empty extra edge case in VariableGroupExtractors.cs:183 / BuildDefinitionExtractors.cs:93 (recorded as Minor).
4. Codebase-wide audit of masked-value comparisons: Grepped AttributeChanges, .Before, MaskedText, and SensitivePlaceholder across src/Oocx.TfPlan2Md/Providers/ and MarkdownGeneration/. Confirmed no remaining provider header/heading/diff helper compares already-masked `(sensitive)` literals to suppress a change.
5. BuildDefinitionBlockExtractors + ProviderSensitivityTests: Verified forks.enabled object-shaped extraction and direct table-row assertion in Render_BuildDefinitionSensitiveTypedBlockValues_ShowSensitive.
6. Artifact freshness, red-green ordering, and process compliance: Verified git diff f13bc69b..HEAD -- src/ is empty; git grep confirmed all 24 regenerated artifacts/*.md, 7 examples/*/*.md, and docs/issues/167-rendering-fixes/uat-plan.md embed final src commit f13bc69; verified 6feed4aa is test-only before fix f13bc69b; verified CHANGELOG.md, .agents/, and scripts/ are untouched; verified all snapshot-modifying commits carry SNAPSHOT_UPDATE_OK.

## Issues Found

### Minors

- **One-sided sensitivity mark on an absent/empty AzDO extra attribute is not propagated by ShareMasks** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/VariableGroupExtractors.cs:183`
  In VariableGroupExtractors.cs:183 and BuildDefinitionExtractors.cs:93, MaskedFields is computed from VariableColumnKeys.Concat(extras.Keys). If an uncolumned extra attribute is absent or empty on the side that marks it sensitive (e.g., before has note=null with before_sensitive.variable[0].note=true or whole-element/whole-resource true) while the other side sets a non-empty value without a sensitivity mark, the key is absent from extras.Keys on the sensitive side and not added to MaskedFields, so ShareMasks does not carry it to the other side. In real Terraform plans schema-sensitive attributes are marked on both sides, so this is a narrow edge case; enumerating marked object properties from marks (and tracking element-wide true) would close it completely.
- **Stale release-notes.md and uat-report.md predate scope D and rounds 4-6** — `docs/issues/167-rendering-fixes/release-notes.md:1`
  docs/issues/167-rendering-fixes/release-notes.md (commit f2b337b1) and docs/issues/167-rendering-fixes/uat-report.md (commit 1eed8d3c) predate scope D (D1-D8) and rework rounds 4-6. UAT Tester should re-run UAT on the updated uat-plan.md and Release Manager should regenerate release-notes.md before release.
- **Pre-existing modified files exceed the ~300-line guideline** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/VariableGroupFormatters.cs:1`
  VariableGroupFormatters.cs (358 lines) and BuildDefinitionFormatters.cs (484 lines) each grew slightly in round 6; BuildDefinitionBlockExtractors.cs (372), BuildDefinitionRenderer.cs (444), MarkdownWriter.cs (333), and ReportModelBuilder.ParentChildMerging.cs (1085) also exceed the ~300-line guideline in AGENTS.md. Non-blocking.

## Decision

`VERDICT: APPROVED`
