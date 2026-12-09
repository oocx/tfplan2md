# Code Review: 167-rendering-fixes

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-09

## Summary

Round-2 review of fix/167-rendering-fixes (#715 musl NativeAOT stack bounds, #716 AzDO variable summaries under list-level sensitivity, #706 module-relative address suffix on all per-resource headings). All round-1 blockers, the major verification gap, the orphaned XML doc comment minor, and the sibling-heading test suggestion have been cleanly resolved. The per-list variable summary scoping, worker-thread refactor and tests, artifact freshness (all embed final src commit fd39209), docs, and recorded verification evidence (full suite, Docker tests, CoverageEnforcer, format, build, and markdownlint) are complete and ready for UAT/release.

## Verification Results

Developer recorded in docs/issues/167-rendering-fixes/work-protocol.md (round 2):

- Full test suite: 2328 passed, 0 failed, 0 skipped
- Docker tests: ran, 18 passed (plus 0/30 failures in rebuilt Docker image for #715)
- Coverage (non-Docker, CI filter): line 91.83% / branch 85.16% vs thresholds 84.48% / 72.80%, CoverageEnforcer PASS; worker lambda 100% line/branch covered via ProgramEntryWorkerThreadTests
- Format & build: dotnet format --verify-no-changes exit 0; Release solution build 0 warnings, 0 errors
- Markdown lint: markdownlint-cli2 (Docker) on uat-plan.md + 24 changed artifacts, 0 errors
- Red-green commit history verified via git log for all three issues and the round-2 #716 rework (c55b668 -> f7746d1/bfa1077, 6ee2940 -> fab75da, 3e5fe1a -> b0d9680, 46f372e -> ff52c60).

Not directly executed in this read-only review pass: dotnet test, CoverageEnforcer, dotnet format, and markdownlint-cli2 (relying on Developer's recorded results and direct code/diff inspection).

## Specification Compliance

- #715 (musl NativeAOT stack-guard crash): Implemented in src/Oocx.TfPlan2Md/Program.cs:15 and src/Oocx.TfPlan2Md/ProgramEntry.cs:24-67 (RunOnWorkerThread(string[]) delegating to RunOnWorkerThread(Func\<int>) with 16 MB dedicated Thread and catch-all exception handler). Proved by DockerIntegrationTests.Docker_BuildDefinitionUpdate_RendersOnEveryRun (src/tests/Oocx.TfPlan2Md.TUnit/Docker/DockerIntegrationTests.cs:141-159, 10 container runs, red test 6ee2940 before fix fab75da, 0/30 failures in rebuilt image) and in-process unit tests in src/tests/Oocx.TfPlan2Md.TUnit/CLI/ProgramEntryWorkerThreadTests.cs:21-58 (thread isolation, exit code propagation, and exception handling).
- #716 (AzDO variable summaries under list-level sensitivity): Implemented in src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsVariableSummary.cs:40-151, VariableSummaryFactories.cs:11-58, AzureDevOpsModule.cs:84-92, NamedElementSummaryNames.cs:64-82, BuildDefinitionChangeBuilders.cs:116, VariableGroupChangeBuilders.cs:116. Per-list scoping fixes round-1 Blocker 1 so jobs, key_vault, and matched sibling variable lists retain generic ForHtml entries while unmatched variable lists are summarized by variable name. Proved by 7 tests across AzureDevOpsBuildDefinitionTests.cs:186-221 (removal, mixed path+variables, jobs+variables) and AzureDevOpsVariableGroupTests.cs:136-186 (removal, mixed description+variables, key_vault+variables, secret_variable with sibling plain variable and secret non-leak check), with red-green commits (c55b668 -> f7746d1/bfa1077 and 46f372e -> ff52c60).
- #706 (all per-resource headings scoped by module-relative address, keep H4/H5/H6 levels, single shared helper, clean-up): Implemented via ResourceChangeModel.ModuleRelativeAddress (ResourceChangeModel.cs:42-45), MarkdownWriter.BeginResource/ResourceHeading (MarkdownWriter.cs:64-86,325-329), ReportRenderer.cs:202, MarkdownRenderer.cs:174-177, and all 10 renderer/helper files (including AzApi's former raw #### heading in AzApiBodyRenderer.cs:122-127). Proved by SiblingHeadingInvariantTests.cs:26-78 (all-plans MD024 siblings_only invariant, H4/H5/H6 assertions on sibling-resource-headings-plan.json, and module-prefix stripping for module.network), un-split azuredevops-long-principal-mapping-plan.json, and removal of role-assignment-conditions-plan.json MD024 allowlist entry in MarkdownLintIntegrationTests.cs, with red-green commit ordering (3e5fe1a -> b0d9680, expanded in f9d8cd6).
- Docs, snapshots, and UAT readiness: docs/report-style-guide.md, docs/features.md (updated for per-list AzDO summary scoping), docs/architecture.md, docs/testing-strategy.md, and README.md are updated; 68 snapshots carry SNAPSHOT_UPDATE_OK with valid justification in b0d9680; docs/issues/167-rendering-fixes/uat-plan.{json,md} and all 24 regenerated artifacts/*.md and 7 examples/*/*.md embed the final src commit fd39209 and exercise #715, #716 (including jobs, key_vault, secret_variable), and #706.

## What I Tried To Break

1) #716 rework (AzureDevOpsVariableSummary.cs, VariableSummaryFactories.cs, NamedElementSummaryNames.cs, NamedListAlignment.cs, NamedElementTree.cs, BuildDefinitionChangeBuilders.cs, VariableGroupChangeBuilders.cs, ResourceChangeStage.cs, AttributeFilteringStage.cs): Traced UnmatchedLists per variable list (checking element.ParentPath is null and element.ListPath), verified that matched lists (jobs, key_vault, or a non-sensitive sibling variable list) keep their generic NamedElementSummaryNames.ForHtml entries while only unmatched variable lists have their index-based paths replaced; traced dual-unmatched variable+secret_variable updates, variable moved between variable and secret_variable, unchanged variable lists (early return), empty before/after lists, secret_value masking (secret values never enter summary), HTML escaping via FormatCodeSummary, 3-entry cap via FormatSummary, and interaction with AttributeFilteringStage.
2) #715 worker-thread refactor (Program.cs, ProgramEntry.cs, ProgramEntryWorkerThreadTests.cs, DockerIntegrationTests.cs): Checked RunOnWorkerThread(string[]) -> RunOnWorkerThread(Func\<int>) delegation, 16 MB stack size, Join() happens-before visibility for exitCode, worker-thread exception isolation (writes Unexpected error to stderr and returns 1 without terminating the process), [NotInParallel("CLI")] isolation when redirecting Console.Error in tests, and 10-run Docker integration test.
3) #706 per-resource heading scoping (MarkdownWriter.cs, ResourceChangeModel.cs, ReportRenderer.cs, MarkdownRenderer.cs, all 10 renderers/helpers, SiblingHeadingInvariantTests.cs): Ran git grep for Heading( and raw #### prefixes across src/Oocx.TfPlan2Md — verified zero missed per-resource heading emitters and zero raw #### headings; verified BeginResource wraps both ReportRenderer.cs:202 and MarkdownRenderer.cs:174; checked ModuleRelativeAddress stripping and new module.network + H5/H6 unit test assertions in SiblingHeadingInvariantTests.cs.
4) Artifact freshness, UAT readiness, snapshots, and process: Ran git diff --name-only fd39209..HEAD -- src/ (empty — fd39209 is the final src commit) and git grep for 'Generated by tfplan2md' across artifacts/, examples/, and docs/issues/167-rendering-fixes/uat-plan.md — verified all 24 regenerated artifacts, all 7 examples, and uat-plan.md embed fd39209; inspected the newly added jobs/key_vault/secret_variable sections and module.network section in uat-plan.md; verified SNAPSHOT_UPDATE_OK justification on b0d9680, commit types vs version-bump guardrail across all 17 branch commits, global docs updates, and absence of CHANGELOG.md, release-notes.md, .agents/, or scripts/ edits.

## Issues Found

### Minors

- **MarkdownWriter.cs exceeds ~300-line guideline (330 lines)** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/MarkdownWriter.cs:1`
  MarkdownWriter.cs grew from 284 to 330 lines with the addition of BeginResource, ResourceHeading, and ResourceScope, slightly exceeding the ~300-line guideline in AGENTS.md. Non-blocking; consider splitting formatting/normalization helpers into a partial file if touched further.

## Decision

`VERDICT: APPROVED`
