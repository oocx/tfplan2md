# Work Protocol: 168-issue-674-review-fixes

**Work Item:** `docs/issues/168-issue-674-review-fixes/`
**Workflow Type:** fix
**Created:** 2026-12-11

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-11
- **Summary:** Reproduced all five #674 item-9 defects and root-caused them: msgraph summary ignores resolved identity for mapped types; title escaped in builder and HeaderRenderer; csproj Exec captures git stderr; empty relevant_attributes path joined with '.'; users/groups/servicePrincipals typed as object maps only.
- **Artifacts Produced:** docs/issues/168-issue-674-review-fixes/analysis.md; state.json; work-protocol.md
- **Problems Encountered:** Harness refused the subagent's Write of analysis.md; the driver wrote it verbatim from the handback with Maintainer approval.
- **Cost:** 186k tokens, 7.8 min

### Developer

- **Date:** 2026-12-11
- **Summary:** Fixed all five #674 defects, each with a separate failing test: commit before its fix commit. (1) msgraph_resource/msgraph_update_resource summary lines show the resolved body.displayName, never url, and keep the explicit mapping (Q1). (2) --report-title is escaped once, in HeaderRenderer; ReportModel.ReportTitle now holds the raw title. (3) SetSourceRevisionId uses git output only when git exits 0 and prints a hex hash, otherwise the version line shows (unknown) (Q2). Checked with a build without .git and a fresh Docker image. (4) PlanInputReferenceFormatter renders whole-object relevant_attributes as the bare address in Other plan inputs, Forced replacement and Depends on. The annotation cases now have tests, which the analysis had only by code reading. (5) MappingSectionJsonConverter accepts both object-map and array shapes for users/groups/servicePrincipals (Q4); feature 147 reuses it. Full suite: 2386 passed, 0 failed, 0 skipped. Docker tests: ran, 19 passed. No snapshot changes. Demo artifacts were regenerated; only the version line changed. uat-plan.json combines the CA msgraph plan with whole-object relevant_attributes cases. uat-plan.md is rendered with --report-title 'example-repo/terraform (__default)' so the title fix is visible, and it passes markdownlint. Global docs: README (mapping shapes) and docs/features.md (146 msgraph rule, report title escaping, unknown commit fallback, whole-object references, mapping shapes) are updated. report-style-guide, architecture and testing-strategy are skipped because no icons, headings, components or test patterns changed. The website docs page needs no change because it shows the array shape, which is now accepted.
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/ResourceSummaryHtmlBuilder.cs; ReportModelBuilder.Build.cs, ReportModel.cs, Stages/IReportAssemblyStage.cs, Stages/ReportAssemblyStage.cs; Oocx.TfPlan2Md.csproj; Rendering/PlanInputReferenceFormatter.cs, ReportRenderer.cs, DefaultResourceRenderer.Helpers.cs; Platforms/Azure/MappingSectionJsonConverter.cs, PrincipalMappingFile.cs; tests: GenericResourceDisplayIdentityTests, MarkdownRendererTests, ReportModelBuilderTests, AssemblyMetadataProviderTests, Docker/DockerIntegrationTests, WholeObjectRelevantAttributeRenderingTests, PrincipalMappingFileTests; README.md; docs/features.md; artifacts/*.md; examples/*; docs/issues/168-issue-674-review-fixes/uat-plan.json, uat-plan.md
- **Problems Encountered:** The UAT plan first failed markdownlint MD034 (bare URL) on msgraph attribute names that contain @odata (body.@odata.type is rendered unescaped in the attribute column). This is a separate, existing rendering defect that is not part of this item. The @odata keys were removed from uat-plan.json, and the defect needs a follow-up work item. Running Docker tests in the background at the same time as Husky's pre-commit Release build risked a clash, so commits were held until each Docker run finished.
- **Cost:** 194k tokens, 37 min

### Code Reviewer

- **Date:** 2026-12-11
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 1 Major, 3 Minor, 1 Suggestion
- **Artifacts Produced:** docs/issues/168-issue-674-review-fixes/code-review.md
- **Problems Encountered:** None
- **Cost:** 271593 tokens, 286s

### UAT Tester

- **Date:** 2026-12-11
- **Summary:** Preconditions passed. Created GitHub UAT PR #137 and Azure DevOps UAT PR #122, each with the uat-plan.md comment and the comprehensive demo comment. PRs left open for Maintainer decision.
- **Artifacts Produced:** docs/issues/168-issue-674-review-fixes/uat-report.md
- **Problems Encountered:** None
- **Cost:** 48k tokens, 1 min

### Release Manager

- **Date:** 2026-12-12
- **Summary:** Branch already on origin/main f1b9ac23, no rebase. Cleaned up UAT PRs (GitHub #137, Azure DevOps #122), wrote release-notes.md, gate and release-notes validation passed, created PR #718 (relates to #674, no closing keyword). PR Validation run 48974592420 succeeded. Stopped before merge at Maintainer request.
- **Artifacts Produced:** release-notes.md, work-protocol.md, state.json
- **Problems Encountered:** None
