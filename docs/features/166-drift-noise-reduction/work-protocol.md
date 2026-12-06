# Work Protocol: 166-drift-noise-reduction

**Work Item:** `docs/features/166-drift-noise-reduction/`
**Workflow Type:** feature
**Created:** 2026-12-06

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-06
- **Summary:** Specified Feature 166 (Drift Noise Reduction), bundling #683 (classify drift on azurerm NSG security_rule / route table route / VNet subnet inline collections against managed child resources in prior_state: ⚠️ not-managed/differs elements first, 🔁 matching elements grouped last) and the remaining part of #669 (proposal 3: group null -> value scalar drift per type and path as 📖 likely provider read-back). Found that #669 proposals 1 and 2 already shipped in Feature 145, and that 145's value-inclusive grouping key leaves read-back noise (distinct after values) ungrouped; verified current output by rendering a probe plan with tfplan2md 1.52.0. Recorded 7 open questions (4 visible, with output examples in the spec). No HTML mock-up: neither trigger applied (not requested; output reuses the existing collapsed drift-entry pattern).
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/specification.md, docs/features/166-drift-noise-reduction/state.json, docs/features/166-drift-noise-reduction/work-protocol.md
- **Problems Encountered:** Maintainer request described #669 as grouping plus configurable drift, but both shipped in Feature 145; scope reconciled to #669 proposal 3 and recorded as an open question. Conflicts with Feature 145's decision (different value transitions not grouped) and Feature 148 (collection drift never combined across resources) recorded as visible questions.
- **Cost:** 694k tokens, 16 min (108k spec + 159k HTML preview + 207k scope revision + 220k Q9 JSON file at spec gate)

### Architect

- **Date:** 2026-12-06
- **Summary:** Designed Feature 166 in design.md (uncontested, arch_contested=false, no ADR). Drift pipeline after today's selection: ignore filter -> parent-collection classifier (prior_state + ParentChildRelationship.DriftMatching descriptors set in AzureRM/AzureAD/AzureDevOps modules, keeping provider isolation) -> read-back grouper (new AttributeChangeModel.IsNullToValue flag from the flattener) -> unchanged Feature 145/148 grouping. prior_state parsed as JsonElement with a defensive walker so malformed state never fails a run. Drift code moves out of the oversized PlanContext.cs and ReportRenderer.cs. Test plan maps all 38 success criteria plus 15 edge cases to TUnit tests; UAT plan with 14 drift resources; 14 ordered tasks.
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/design.md, docs/features/166-drift-noise-reduction/state.json
- **Problems Encountered:** Spec's illustrative ⚠️ collides with the unknown-action icon, which spec §4 forbids; chose 🚩 and recorded it as a visible question. Spec says azurerm children match by name in the same resource group, but the existing grouping matches by name only; classification adds the resource-group check without changing planned-change grouping. Six assumptions recorded (3 visible).
- **Cost:** 199k tokens, 9 min

### Developer

- **Date:** 2026-12-06
- **Summary:** Implemented all 14 design tasks: drift ignore rules (--drift-ignore, --drift-ignore-file with a hand-walked JSON reader and the spec's error messages), likely provider read-back grouping (📖), prior_state indexing, and classification of parent-collection drift against managed children for the seven relationships (🚩 attention, 🔁 matched), with the section order 🚩, 🌀, 🔁, 📖, 🔕. Drift building and rendering moved into ReportModelBuilder.Drift.cs and DriftSectionRenderer.cs first (pure refactor). New snapshots drift-noise-reduction.md and drift-ignore.md; the existing drift snapshots are byte-identical (update-test-snapshots.sh wrote only the two new files). Full suite: 2304 passed, 0 failed, 0 skipped. Docker tests: ran, 17 passed. Demo artifacts regenerated (metadata line only, since the demo plan has no prior_state or collection drift, so examples/comprehensive-demo/plan.json is unchanged). uat-plan.json, uat-drift-ignore.json and uat-plan.md written to the design's UAT plan (rendered with --drift-ignore-file uat-drift-ignore.json --drift-ignore '*.etag'), markdownlint-clean. Docs: docs/features.md (Drift Noise Reduction subsection, rules file format and example, CLI table rows), docs/report-style-guide.md (🚩 🔁 📖 🔕 icon rows, new Drift Detected section with order and wording), README.md (option rows, feature bullet). docs/architecture.md skipped: no new stage or layer, only new classes inside MarkdownGeneration. docs/testing-strategy.md skipped: no new test pattern.
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Drift/*, src/Oocx.TfPlan2Md/MarkdownGeneration/ReportModelBuilder.Drift.cs, src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/DriftSectionRenderer.cs, src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/ClassifiedDriftRenderer.cs, src/Oocx.TfPlan2Md/CLI/DriftIgnoreFileReader.cs, src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Drift/*, src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/DriftNoiseReductionSnapshotTests.cs, TestData/Snapshots/drift-noise-reduction.md, TestData/Snapshots/drift-ignore.md, docs/features.md, docs/report-style-guide.md, README.md, uat-plan.json, uat-drift-ignore.json, uat-plan.md, artifacts/*.md
- **Problems Encountered:** (1) Test-first was not kept for every task: for Tasks 5, 6 and 8-10 the implementation was written before the tests were run red; the tests were then run and cover the criteria. Tasks 3+4 and 8-11 each landed as one commit. (2) The Write tool and heredocs turned \u00A0 escapes in C# sources into literal NBSP characters once; a python replace then missed its anchor and attention entries silently did not render until the escapes were restored. (3) Existing test FirewallPolicyRuleCollectionGroupTemplateTests.Render_UnchangedRulesAndCollections_HiddenByDefault failed once because the commit hash in the report metadata (7c1cdea) contained 'c1', which the test asserts is absent; it passed after the next commit. The test is flaky by commit hash. (4) Snapshot rendering showed a real MD009 bug: attention attribute lines with an empty value ended in a trailing space; fixed with a regression test (red verified). (5) design.md UAT row 3 is internally inconsistent (its two elements are both 'differs', so 'need review' cannot appear); recorded as an open question, fixture keeps a third route.
- **Cost:** 152k tokens, 49 min

### Code Reviewer

- **Date:** 2026-12-06
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 4 Major, 3 Minor
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/code-review.md
- **Problems Encountered:** None
- **Cost:** 319789 tokens, 426s

### Developer (round 2)

- **Date:** 2026-12-06
- **Summary:** Rework round 1 (code review): fixed all 4 Majors and 3 Minors, test first (11 new test cases, each run red before the fix). (1) Evidence: dotnet format --verify-no-changes exit 0; Release build --no-incremental 0 warnings, 0 errors; coverage line 91.65% (threshold 84.48%) and branch 84.99% (threshold 72.80%), CoverageEnforcer PASS. (2) Read-back lines with an empty after value are trimmed, matching attention lines. (3) A differing attribute whose managed value is null or empty says '(managed resource has no value)'. (4) Ignore rules reject a resource type that is not '*' or Terraform type characters (letters, digits, '_', '-'), and the path tokenizer rejects '"' in bare names. Minors: DriftJson.ValueAt returns compact JSON for collection values; added elements compare every property both sides have (recorded as a visible question, since it replaces design.md §5's 'empty counts as not present'); uat-plan.md re-rendered after the fix commit (content unchanged apart from the metadata line). Full suite: 2315 passed, 0 failed, 0 skipped. Docker tests: ran, 17 passed. No snapshot changed. Demo artifacts regenerated (metadata lines only). Docs: docs/features.md (rule type characters, invalid-rule examples, 'no value' wording), docs/report-style-guide.md ('managed resource has no value'). README.md, docs/architecture.md and docs/testing-strategy.md skipped: no option, component or test-pattern change.
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Drift/{DriftIgnoreRule,DriftPathTokenizer,DriftJson,ObjectCollectionClassifier}.cs, src/Oocx.TfPlan2Md/MarkdownGeneration/Rendering/{DriftSectionRenderer,ClassifiedDriftRenderer}.cs, src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Drift/{DriftIgnoreRuleTests,ReadBackDriftTests,DriftSectionRenderingTests,DriftCollectionClassifierTests}.cs, docs/features.md, docs/report-style-guide.md, uat-plan.md, artifacts/*.md, examples/**/*.md
- **Problems Encountered:** The round-1 entry omitted coverage, format and Release build evidence, which the review counted as a Major; now recorded. The added-element comparison fix changes an Architect assumption (design.md §5); design.md left unchanged as the Architect owns it.
- **Cost:** 109k tokens, 8 min

### Code Reviewer (round 2)

- **Date:** 2026-12-06
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/code-review.md
- **Problems Encountered:** None
- **Cost:** 186804 tokens, 188s

### UAT Tester

- **Date:** 2026-12-06
- **Summary:** Created GitHub PR #134 and Azure DevOps PR #119 with feature and comprehensive demo comments; awaiting Maintainer decision
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/uat-report.md
- **Problems Encountered:** None
- **Cost:** 45k tokens, 1 min

### Release Manager

- **Date:** 2026-12-06
- **Summary:** Wrote release notes, retired UAT PRs, workflow-gate all passed, created PR #710; PR Validation run 47670090330 succeeded with no re-runs or flakes. Merge held pending Maintainer approval per coordinator.
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/release-notes.md
- **Problems Encountered:** None
- **Cost:** 73k tokens, 10 min

### Retrospective

- **Date:** 2026-12-06
- **Summary:** Reviewed 166 cycle (1 rework loop, v1.53.0 released); six findings: incomplete round-1 evidence, test-first drift, design UAT row inconsistency, flaky c1 commit-hash test, NBSP escape hazard, stale uat-report
- **Artifacts Produced:** docs/features/166-drift-noise-reduction/retrospective.md
- **Problems Encountered:** None
