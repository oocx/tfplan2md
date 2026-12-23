# Work Protocol: 174-json-text-leak-and-duplicate-variables

**Work Item:** `docs/issues/174-json-text-leak-and-duplicate-variables/`
**Workflow Type:** fix
**Created:** 2026-12-23

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-23
- **Summary:** Confirmed both bugs on 1.54.3 (772e980f) with synthetic plans, including the role assignment condition, build definitions and names that differ only in case. Found one more place of the leak: the drift section shows the whole old JSON text. Documented the shared root cause and one fix per bug.
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/analysis.md
- **Problems Encountered:** None
- **Cost:** 97k tokens, 2 min

### Developer

- **Date:** 2026-12-23
- **Summary:** Fixed the JSON text leak in the shared marks step (SensitivePlanMarks): body and output of AzApi resources are compared value by value, and views that show the text as one value hide it when it contains a marked value. Fixed the crash with one pairing helper (AzureDevOpsVariableMatches) for the variables table and the summary line. Tests written first: 21 of 23 failed before the fix. Full suite: 3832 passed, 0 skipped. Docker tests: ran, 20 passed. The markdown of 224 plans in 4 modes is identical to 1.54.3.
- **Artifacts Produced:** src/, AzApiJsonTextSensitivityTests, AzureDevOpsRepeatedVariableTests, docs/features.md, docs/architecture.md. Skipped: README.md, docs/report-style-guide.md and docs/testing-strategy.md (no new option, format or test pattern); demo artifacts were regenerated but differ only in the version line, so they are not committed; workflow-gate.sh uat reports that no UAT is required
- **Problems Encountered:** None. The fix also covers the output attribute, which has the same leak as body. After the merge into feature/171-html-output, AzureDevOpsVariableTable there still pairs by name with ToDictionary and should use AzureDevOpsVariableMatches; SensitiveState now needs the resource type, which AzApiJsonTextExpander.Marks does not pass (it can be dropped)
- **Cost:** 181k tokens, 12 min

### Code Reviewer

- **Date:** 2026-12-23
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: REWORK. Findings: 1 Blocker, 2 Major, 1 Minor
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/code-review.md
- **Problems Encountered:** None
- **Cost:** 284894 tokens, 375s

### Developer (round 2)

- **Date:** 2026-12-23
- **Summary:** Rework after the first review, process findings only, no change in src/. Added the UAT plan: 17 updates and one drift entry; values that must be hidden start with SENTINEL-174, values that must be visible start with OPEN-174, and the rendered plan contains no SENTINEL value and no GUID of the condition. Committed the demo artifacts generated from bd170d0a; only their version line changed. Correction to the entry above: UAT is required; that gate check ran before src/ was committed. Verification on bd170d0a: Release build 0 warnings, 0 errors; dotnet format --verify-no-changes clean; coverage by CoverageEnforcer line 95.63% (threshold 84.48%), branch 87.55% (threshold 72.80%), measured without the Docker category as in CI (3812 passed, 0 failed, 0 skipped); markdownlint 0 issues in uat-plan.md and the 24 regenerated artifacts.
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/uat-plan.json, docs/issues/174-json-text-leak-and-duplicate-variables/uat-plan.md, artifacts/, examples/
- **Problems Encountered:** Found and not fixed, because this branch did not cause it: an azapi_resource update without a body writes the line 'Body: (no changes or missing data)' directly below the attribute table, without a blank line (MD055, MD056). The UAT plan avoids it by giving that resource a body. Removed the duplicate 'Cost: unavailable' lines, which came from the driver.
- **Cost:** 205k tokens, 4 min (the resumed subagent still had the first round in its context)

### Code Reviewer (round 2)

- **Date:** 2026-12-23
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 1 Major
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/code-review.md
- **Problems Encountered:** None
- **Cost:** 170684 tokens, 175s

### UAT Tester

- **Date:** 2026-12-23
- **Summary:** Created the UAT pull requests GitHub #142 and Azure DevOps #127 (create-only, left open). Preconditions passed; the Maintainer's decision is pending.
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/uat-report.md
- **Problems Encountered:** None
- **Cost:** unavailable (the hand-back reported no usage)

### Developer (round 3)

- **Date:** 2026-12-23
- **Summary:** Raised MAX_IMAGE_BYTES to 2,200,000 after PR Validation run 51407824985 failed on size (1,769,592 bytes, limit 1,760,000). The Maintainer decided this on 2026-12-23: 'Raise the limit to 2,200,000, just like in the 2.0 branch'. A subagent had started to make the code smaller; it was stopped, and its unfinished edits were discarded, so src/ is the reviewed and UAT-approved code. The limit change was made in the driving session.
- **Artifacts Produced:** .github/workflows/pr-validation.yml; docs/features/170-reduce-binary-size/measurements.md
- **Problems Encountered:** With the larger reserve the size check no longer finds a returned Regex, JsonSerializer or Brotli by itself.
- **Cost:** unavailable (stopped subagent and driving session report no usage)

### Code Reviewer (round 3)

- **Date:** 2026-12-23
- **Summary:** Reviewed against origin/main in gemini via agy (gemini-4-neon). Verdict: APPROVED. Findings: 1 Minor, 1 Suggestion
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/code-review.md
- **Problems Encountered:** None
- **Cost:** 152737 tokens, 130s

### UAT Tester (round 2)

- **Date:** 2026-12-23
- **Summary:** No new UAT run: the Maintainer approved UAT on 2026-12-23 ('UAT passed'), and src/ and artifacts/ have not changed since then (git diff 293ab5f0). Only the CI size limit and documentation changed. Recorded by the driver.
- **Artifacts Produced:** None
- **Problems Encountered:** None
- **Cost:** unavailable (no UAT run, recorded by the driving session)

### Release Manager

- **Date:** 2026-12-23
- **Summary:** Wrote the release notes, retired UAT PRs GitHub #142 and Azure DevOps #127, recorded the UAT approval and opened PR 726 with the title and body the Maintainer approved ('Create and merge'). Merge follows a green PR Validation run on the final head.
- **Artifacts Produced:** docs/issues/174-json-text-leak-and-duplicate-variables/release-notes.md; docs/issues/174-json-text-leak-and-duplicate-variables/uat-report.md; https://github.com/oocx/tfplan2md/pull/726
- **Problems Encountered:** PR Validation run 51407824985 failed: job 'Validate Native ARM64 AOT Container', step 'Smoke test native ARM64 scratch image', image 1769592 bytes over the 1760000 limit. Not re-run; the Maintainer raised the limit to 2,200,000.
- **Cost:** unavailable (recorded before the merge, usage not known yet)
