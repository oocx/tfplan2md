# Work Protocol: 167-rendering-fixes

**Work Item:** `docs/issues/167-rendering-fixes/`
**Workflow Type:** fix
**Created:** 2026-12-09

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-09
- **Summary:** Reproduced and root-caused #715 (musl main-thread stack bounds break the NativeAOT stack guard; a prototype running the workflow on a 16 MB thread fixes it: 0/40 against 17/20 failures), #716 (list-level sensitivity disables name matching; AzDO factories do not set ChangedAttributesSummary) and #706 (per-resource headings are siblings under the module H3; full emitter inventory; Maintainer chose all headings, keep levels, add module-relative address).
- **Artifacts Produced:** docs/issues/167-rendering-fixes/analysis.md; state.json; work-protocol.md
- **Problems Encountered:** Claude Code refused the subagent's Write of analysis.md twice ('Subagents should return findings as text, not write report files'); with Maintainer approval the driver wrote it verbatim from the handback, with the third #706 answer applied. wp-append.sh cannot record answers to open questions, so the Maintainer's three #706 answers are recorded in analysis.md only.
- **Cost:** 175k tokens, 24 min

### Developer

- **Date:** 2026-12-09
- **Summary:** #715: ProgramEntry.RunOnWorkerThread runs the CLI on a 16 MB thread (musl main-thread stack bounds broke NativeAOT stack guards); Docker regression test runs the issue plan 10x, red before (InsufficientExecutionStack), 0/30 failures after in the rebuilt image. #716: AzDO build definition and variable group summary factories name changed variables (table order, secret_variable label) when list-level sensitivity disabled generic name matching; NamedElementSummaryNames.FormatSummary shared. #706: MarkdownWriter.BeginResource/ResourceHeading append the module-relative address to every per-resource heading (H4/H5/H6, incl. AzApi raw heading); new non-Docker MD024 siblings_only invariant over all plans via the CLI pipeline (red: 30+ dupes in 9 plans), sibling-resource-headings fixture, long-principal fixture un-split, role-assignment MD024 lint allowlist entry removed. Separate test: commits precede each fix: commit. Full suite: 2322 passed, 0 failed, 0 skipped. Docker tests: ran, 18 passed. Docs updated: report-style-guide.md (heading levels, new Resource Section Headings, large value format, examples, variable group summary), features.md (module grouping, heading examples, build definition/variable group summary), architecture.md (Program/ProgramEntry, MarkdownWriter), testing-strategy.md (sibling heading invariant), README.md (two heading examples). Demo artifacts regenerated; uat-plan.json/md created (markdownlint clean).
- **Artifacts Produced:** src/Oocx.TfPlan2Md/ProgramEntry.cs; Program.cs; Providers/AzureDevOps/Models/AzureDevOpsVariableSummary.cs, VariableSummaryFactories.cs; MarkdownGeneration/Rendering/MarkdownWriter.cs; 10 renderers; tests (DockerIntegrationTests, AzureDevOps*Tests, SiblingHeadingInvariantTests) and 6 TestData fixtures; 68 snapshots; artifacts/*.md; examples/*; docs listed in summary; docs/issues/167-rendering-fixes/uat-plan.{json,md}
- **Problems Encountered:** 1) Initial #716 factory overrode already name-matched summaries and changed one snapshot (pipeline_vars order and secret_variable label); fixed in a follow-up fix commit to apply only when generic matching is off (recorded as visible open question). 2) Six artifacts not produced by generate-demo-artifacts.sh (azapi-mapped/mixed/unmapped-resources-demo, feature-122-uat, test-dns, test-nsg) are stale since #661 and still show MD024 (plus MD036/MD012); out of scope, needs a follow-up to regenerate or delete them. details-display-mode-uat.md keeps its 2 expected whole-report MD024. 3) Docs lint baseline: the touched global docs carry ~280 pre-existing markdownlint errors (unchanged count, none added). 4) state.json gates.uat is n/a, but workflow-gate.sh uat reports UAT REQUIRED and analysis.md plans UAT; driver should set the gate.
- **Cost:** 240k tokens, 32 min

### Code Reviewer

- **Date:** 2026-12-09
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 2 Blocker, 1 Major, 2 Minor, 1 Suggestion
- **Artifacts Produced:** docs/issues/167-rendering-fixes/code-review.md
- **Problems Encountered:** None
- **Cost:** 344827 tokens, 341s
