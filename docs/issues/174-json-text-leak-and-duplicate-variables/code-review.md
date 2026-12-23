# Code Review: 174-json-text-leak-and-duplicate-variables

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-23

## Summary

Reviewed the fix for issue 174 (AzApi JSON text sensitivity leak and Azure DevOps duplicate/case-differing variable name crash) across all 18 changed files against `analysis.md`, architecture rules, and workflow gates. The C# implementation and 23 new regression tests are clean, well-structured, and thoroughly address both bugs without introducing regressions or architectural violations. However, the change touches 11 files matching `uat_trigger_paths` (`MarkdownGeneration/` and `Providers/`), so UAT is required — yet `uat-plan.json`/`uat-plan.md` are missing (Blocker), demo `artifacts/*.md` were left stale at `e1d5985` (Major), and `work-protocol.md` omits code coverage and build/format verification numbers (Major). Returning REWORK to add UAT artifacts, refresh demo artifacts, and complete the recorded verification evidence.

## Verification Results

Developer recorded in `work-protocol.md`: red-green proof (21 of 23 new tests failed before the fix; the 2 passing tests are the mark-removed and `--show-sensitive` guard cases), full test suite `3832 passed, 0 skipped`, `Docker tests: ran, 20 passed`, and identical markdown output across 224 plans in 4 modes compared to 1.54.3. Absent from `work-protocol.md`: code coverage percentages (line/branch from CoverageEnforcer), Release build warning count, and `dotnet format --verify-no-changes` / `markdownlint-cli2` results (flagged as Major). Could not run commands in this read-only review pass (`dotnet test`, CoverageEnforcer, `markdownlint-cli2`, or `git log` — the worktree's `.git` gitfile resolves outside the sandbox), so test execution, commit-type history, and markdownlint cleanliness could not be independently executed and rely on code inspection and `work-protocol.md`.

## Specification Compliance

- Bug 1 (Body table unchanged secret hidden on both sides, changed public value visible, azapi_resource & azapi_update_resource, text/object 1.x\<->2.x, mark removed, --show-sensitive, escaped chars & numeric normalization): Implemented in `SensitiveJsonText.cs`, `SensitivePlanMarks.cs`, `SensitiveSameValue.cs`, `SensitiveState.cs`, `SensitiveChildResource.cs`; proved by `AzApiJsonTextSensitivityTests` (`Body_MarkAdded_HidesUnchangedValuesInTheOldText` x4 incl. `--show-unchanged-values`, `Body_SameValueWithOtherEscapes_IsHidden`, `Body_MarkRemoved_ShowsTheNewValues`, `Body_ShowSensitive_ShowsTheValues`).
- Bug 1 (`output` JSON text sensitivity): Implemented in `SensitiveJsonText.cs` (`AzApiPayloads = ["body", "output"]`); proved by `AzApiJsonTextSensitivityTests.Output_MarkAdded_HidesUnchangedValuesInTheOldText`.
- Bug 1 (Role assignment condition section & GUIDs hidden by default, `--show-unchanged-values`, `--debug`): Implemented via `SensitivePlanMarks` -> `AzApiRoleAssignmentConditionInput` / `ConditionSectionBuilder`; proved by `AzApiJsonTextSensitivityTests.RoleAssignmentCondition_MarkAdded_IsHidden` (3 arguments: `""`, `--show-unchanged-values`, `--debug`).
- Bug 1 (Drift section & single-value views hide whole JSON text when it contains a marked value, with marks in drift or only in planned change): Implemented in `SensitiveJsonText.MarkWholeTexts`, `ResourceChangeStage.cs`, and `SensitiveStateMaskWriter.cs`; proved by `AzApiJsonTextSensitivityTests.Drift_TextWithHiddenValue_IsHidden` (2 arguments).
- Bug 2 (Duplicate variable names & case-differing names in `azuredevops_variable_group` and `azuredevops_build_definition` do not crash, pair equal -> exact-name -> case-insensitive, preserve secret/public per-row isolation, handle count changes, summary line, and `--show-unchanged-values`): Implemented in `AzureDevOpsVariableMatches.cs`, `AzureDevOpsVariableSummary.cs`, `BuildDefinitionChangeBuilders.cs`, `VariableGroupChangeBuilders.cs`; proved by `AzureDevOpsRepeatedVariableTests` (5 test methods x 2 resource types = 10 cases).
- Global documentation (`docs/features.md`, `docs/architecture.md`): Updated; skipped docs (`README.md`, `docs/report-style-guide.md`, `docs/testing-strategy.md`) justified in `work-protocol.md`.
- UAT & artifact readiness (`uat-plan.json`, `uat-plan.md`, fresh `artifacts/*.md` for `uat_trigger_paths` changes): Missing `uat-plan.{json,md}` (Blocker) and stale `artifacts/*.md` (Major).

## What I Tried To Break

Actively probed across both fixes, consumers, and workflow gates:

1. AzApi JSON text parsing & sharing (`SensitiveJsonText`, `SensitiveSameValue`, `SensitiveState`, `SensitivePlanMarks`):
   - Malformed JSON, empty string, null, JSON array/scalar text -> `TryParse` returns null safely without throwing.
   - Whole-resource mark (`after_sensitive: true`) vs attribute mark (`{"body": true}`) vs partial object mark -> `marks.IsMarked` propagates into `Visit(parsed, ...)` and granular child marks are written under `before_sensitive.body` without escalating partial marks to whole-body marks.
   - Escaped JSON characters (`\u003c` vs `<`), trailing decimal zeros (`1.0` vs `1` via `"G29"`), string vs number/bool collision (`Comparable` quotes strings), keys containing dots (`PropertyPath` length-prefixing), array order shifts (`path[]`), and AzApi 1.x \<-> 2.x text/object cross-comparison.
   - Non-leakage of spurious `false` nodes when `ResultingMarks()` emits an updated tree (verified `AzApiSensitivityHelper.Flatten`, `SensitiveJsonText.MarkWholeTexts`, `SensitiveStateMaskWriter.ChildMarks`, `JsonFlattener` + `SensitivityHelper.IsSensitiveAttribute`, and `SensitivePriorState` all check for `true` marks).
   - `MarkWholeTexts` on AzApi 2.x object bodies -> checks `value.ValueKind == JsonValueKind.String`, so object bodies retain granular marks in generic tables and drift while JSON-text bodies escalate to whole-text masking in `ResourceChangeStage` (drift & default table) and `SensitiveStateMaskWriter` (`MaskedBeforeJson`/`MaskedAfterJson`).
   - `SensitivePlanMarks.Share` drift + planned change + drift-only paths -> all three pass `resource.Type`.
   - Role assignment ABAC condition (`AzApiRoleAssignmentConditionInput` + `ConditionSectionBuilder`) -> unchanged sensitive condition returns `(sensitive)` early before `ConditionReferenceResolver.Resolve`, so GUIDs never appear in summary, raw condition, referenced IDs, or `--debug`.
2. Azure DevOps duplicate/case-differing variable names (`AzureDevOpsVariableMatches`, `AzureDevOpsVariableSummary`, `BuildDefinitionChangeBuilders`, `VariableGroupChangeBuilders`):
   - Empty `before`, empty `after`, both empty, empty string variable names.
   - Same-name secret + public variables in either list order, verified with `SecretVariableValues.HideIn` (value-based, order-independent) so no secret value leaks regardless of pairing order.
   - Case-differing names (`Dup`/`dup`) with and without sensitivity marks (`NamedListQualifier.HasUniqueNames` uses `Ordinal`; `AzureDevOpsVariableSummary` falls back to `AzureDevOpsVariableMatches` when lists are unmatched or marked).
   - Multiplicity changes (1->2 added, 2->1 removed) and both `variable` + `secret_variable` lists on `azuredevops_variable_group`.
   - Grepped `Providers/AzureDevOps/` and `MarkdownGeneration/` for remaining `ToDictionary` / `.Single(` calls that could throw on duplicate variable names — none remain on the variable path.
3. Architecture, docs & UAT gates:
   - Verified no `MarkdownGeneration -> Providers` namespace dependency (`SensitiveJsonText` uses string prefix only), all new/modified helper files \< 300 lines, XML docs on all members, `docs/features.md` and `docs/architecture.md` updated accurately, `docs/report-style-guide.md` still accurate, no snapshot diffs, no `CHANGELOG.md` / `release-notes.md` / `.agents/` / `scripts/` changes.
   - Checked `.agents/workflow.json` (`uat_trigger_paths`, `uat_gate_after`), `scripts/workflow-lib.sh` (`uat_required`), `scripts/workflow-gate.sh` (`check_preflight`), `scripts/uat-helpers.sh` (`check_artifact_freshness`), `docs/issues/174-json-text-leak-and-duplicate-variables/`, and `artifacts/comprehensive-demo*.md` -> uncovered missing `uat-plan.{json,md}` (Blocker) and stale `artifacts/*.md` headers (Major).

## Issues Found

### Blockers

- **Missing uat-plan.json and uat-plan.md for UAT-triggering rendering changes** — `docs/issues/174-json-text-leak-and-duplicate-variables/work-protocol.md:24`
  The diff modifies 11 files under `src/Oocx.TfPlan2Md/MarkdownGeneration/` and `src/Oocx.TfPlan2Md/Providers/AzureDevOps/`, all of which match `uat_trigger_paths` in `.agents/workflow.json` (`^(src/Oocx\.TfPlan2Md/(MarkdownGeneration|RenderTargets|Providers|Platforms)/|...)`), and the `fix` workflow declares `"uat_gate_after": "uat-tester"`. Therefore `scripts/workflow-gate.sh uat` requires UAT on `origin/main...HEAD` (the Developer entry's claim that `workflow-gate.sh uat reports that no UAT is required` reflects a check run before `src/` was committed, since `uat_required()` diffs `origin/main...HEAD`). Neither `docs/issues/174-json-text-leak-and-duplicate-variables/uat-plan.json` nor `docs/issues/174-json-text-leak-and-duplicate-variables/uat-plan.md` exists. Create `uat-plan.json` covering all changed rendering paths (AzApi `azapi_resource` / `azapi_update_resource` JSON-text `body` and `output` sensitivity masking, role assignment ABAC condition masking, `resource_drift` JSON-text masking, and `azuredevops_variable_group` / `azuredevops_build_definition` duplicate and case-differing variable names with secret/public mixing, count changes, and summary lines), render `uat-plan.md`, and verify it is markdownlint-clean.

### Majors

- **Demo artifacts are stale against branch src/ commits and will fail UAT freshness checks** — `artifacts/comprehensive-demo.md:3`
  `artifacts/comprehensive-demo.md` and `artifacts/comprehensive-demo-simple-diff.md` still carry `Generated by tfplan2md 1.54.2 (e1d5985)` from before this branch's `src/` commits. Although `work-protocol.md` notes the demo artifacts were regenerated and omitted because only the version/commit header differed, `scripts/workflow-gate.sh preflight` and `scripts/uat-run.sh` run `check_artifact_freshness` (`scripts/uat-helpers.sh`), which fails whenever product `.cs` files under `src/` changed after the commit hash embedded in each `artifacts/*.md` header. Regenerate and commit `artifacts/*.md` via `scripts/generate-demo-artifacts.sh` after the final `src/` commit and confirm markdownlint cleanliness.
- **Missing code coverage and build/format verification evidence in work-protocol.md** — `docs/issues/174-json-text-leak-and-duplicate-variables/work-protocol.md:23`
  The Developer entry records test counts (`3832 passed, 0 skipped`), red-green proof (`21 of 23 failed before the fix`), and Docker test results (`Docker tests: ran, 20 passed`), but omits code coverage percentages (line % and branch % from CoverageEnforcer) and Release build / `dotnet format --verify-no-changes` status. Record explicit coverage numbers, Release build warning count, and format/markdownlint results in `work-protocol.md`.

### Minors

- **Duplicate Cost lines in work-protocol.md entries** — `docs/issues/174-json-text-leak-and-duplicate-variables/work-protocol.md:17`
  Both the `Issue Analyst` entry (lines 17-18) and the `Developer` entry (lines 26-27) contain a redundant `- **Cost:** unavailable (...)` line above the measured `- **Cost:**` line. Remove the duplicate placeholder lines so the work protocol audit log stays clean for Retrospective parsing.

## Decision

`VERDICT: REWORK`
