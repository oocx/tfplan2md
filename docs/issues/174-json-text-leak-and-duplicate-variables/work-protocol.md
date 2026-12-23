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
- **Cost:** unavailable (the harness reported no usage for the subagent)
- **Cost:** 97k tokens, 2 min

### Developer

- **Date:** 2026-12-23
- **Summary:** Fixed the JSON text leak in the shared marks step (SensitivePlanMarks): body and output of AzApi resources are compared value by value, and views that show the text as one value hide it when it contains a marked value. Fixed the crash with one pairing helper (AzureDevOpsVariableMatches) for the variables table and the summary line. Tests written first: 21 of 23 failed before the fix. Full suite: 3832 passed, 0 skipped. Docker tests: ran, 20 passed. The markdown of 224 plans in 4 modes is identical to 1.54.3.
- **Artifacts Produced:** src/, AzApiJsonTextSensitivityTests, AzureDevOpsRepeatedVariableTests, docs/features.md, docs/architecture.md. Skipped: README.md, docs/report-style-guide.md and docs/testing-strategy.md (no new option, format or test pattern); demo artifacts were regenerated but differ only in the version line, so they are not committed; workflow-gate.sh uat reports that no UAT is required
- **Problems Encountered:** None. The fix also covers the output attribute, which has the same leak as body. After the merge into feature/171-html-output, AzureDevOpsVariableTable there still pairs by name with ToDictionary and should use AzureDevOpsVariableMatches; SensitiveState now needs the resource type, which AzApiJsonTextExpander.Marks does not pass (it can be dropped)
