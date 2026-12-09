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

### Developer (round 2)

- **Date:** 2026-12-09
- **Summary:** Rework round 1 (code-review.md). Blocker 1 (#716): AzureDevOpsVariableSummary now replaces only the index paths of variable lists without root-level named elements and keeps generic ForHtml entries of every other list (jobs, key_vault, a non-sensitive sibling variable list); red test commit 46f372e (3 tests: build definition + jobs, variable group + key_vault, secret_variable list-level sensitivity) before fix ff52c60. Blocker 2: Release build --no-incremental at the final src commit fd39209, artifacts/*.md, examples/*/*.md and uat-plan.md regenerated (all embed fd39209; only header lines changed, so the fix does not alter demo output); uat-plan.json gained the three new #716 cases. Major: coverage (non-Docker, CI filter) line 91.83% / branch 85.16% vs thresholds 84.48/72.80, CoverageEnforcer PASS; RunOnWorkerThread split into a testable Func<int> overload (refactor fd39209) with 2 in-process tests, worker lambda now 100% line/branch; dotnet format --verify-no-changes exit 0; Release solution build 0 warnings, 0 errors. Minors: RenderPlan XML doc moved back; MarkdownWriter.cs (330 lines) left as is (non-blocking, not touched again). Suggestion: module.network NSG pair added to sibling-resource-headings fixture, new module-prefix-stripping test plus explicit H5/H6 assertions (f9d8cd6). Full suite: 2328 passed, 0 failed, 0 skipped. Docker tests: ran, 18 passed. markdownlint-cli2 (Docker): uat-plan.md + 24 changed artifacts, 0 errors. Docs: features.md (AzDO summary scoping per variable list); report-style-guide/architecture/testing-strategy/README unchanged (no output-format, component or test-pattern change beyond the existing entries).
- **Artifacts Produced:** src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsVariableSummary.cs; src/Oocx.TfPlan2Md/ProgramEntry.cs; src/tests (AzureDevOpsBuildDefinitionTests, AzureDevOpsVariableGroupTests, SiblingHeadingInvariantTests, new CLI/ProgramEntryWorkerThreadTests); 3 new TestData fixtures + sibling-resource-headings-plan.json; docs/features.md; artifacts/*.md; examples/*/*.md; docs/issues/167-rendering-fixes/uat-plan.{json,md}
- **Problems Encountered:** 1) Pre-existing secret leak found while writing the secret_variable fixture (on main too, not introduced here): VariableGroupExtractors puts uncolumned variable attributes into extras, so a variable-group variable with is_secret=true shows its secret_value in plain text in the Variables table (and its value too, since IsSecret comes from the list name, not is_secret). Needs a separate security fix issue. 2) state.json gates.uat is still n/a while workflow-gate.sh uat reports UAT required (carried over from round 1).
- **Cost:** 125k tokens, 16 min

### Code Reviewer (round 2)

- **Date:** 2026-12-09
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 1 Minor
- **Artifacts Produced:** docs/issues/167-rendering-fixes/code-review.md
- **Problems Encountered:** None
- **Cost:** 241699 tokens, 160s

### UAT Tester

- **Date:** 2026-12-09
- **Summary:** Created GitHub UAT PR #135 and Azure DevOps UAT PR #120 with fix test and comprehensive demo comments; awaiting Maintainer decision
- **Artifacts Produced:** docs/issues/167-rendering-fixes/uat-report.md
- **Problems Encountered:** None
- **Cost:** 46k tokens, 1 min
