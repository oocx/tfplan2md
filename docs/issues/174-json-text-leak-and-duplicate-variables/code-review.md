# Code Review: 174-json-text-leak-and-duplicate-variables

**Reviewer:** gemini (gemini-4-neon) · **Base:** `origin/main` · **Date:** 2026-12-23

## Summary

Round 3 review of issue 174 (AzApi JSON text sensitivity leak, Azure DevOps duplicate/case-differing variable name crash, and the post-PR-Validation CI image size limit update) against `origin/main` and `analysis.md`. No changes were made to `src/`, tests, `artifacts/`, or UAT artifacts since Round 2 and Maintainer UAT approval; Round 3 only raises `MAX_IMAGE_BYTES` to `2,200,000` in `.github/workflows/pr-validation.yml` and records that Maintainer decision in `docs/features/170-reduce-binary-size/measurements.md`. Round 2's Major finding (missing `Cost` line on `Developer (round 2)`) is resolved, all entries in `work-protocol.md` are costed, and `release-notes.md` is valid for both changed work-item folders. One Minor process note (the 2-file Round 3 edit was applied in the driving session rather than an isolated subagent) and one Suggestion (aligning ADR-015's prose about the size-limit margin) are recorded; neither blocks release. Approving for Release Manager.

## Verification Results

Developer recorded complete verification evidence in `work-protocol.md` on commit `bd170d0a` (`src/` has not changed since, confirmed by unchanged `src/` diff and `1.54.3 (bd170d0)` headers in `artifacts/*.md` and `uat-plan.md`):

- Red-green proof: 21 of 23 new tests failed before the fix (the 2 passing cases are the mark-removed and `--show-sensitive` guard cases).
- Full test suite: `3832 passed, 0 skipped`.
- Docker tests: `Docker tests: ran, 20 passed`.
- Coverage (CoverageEnforcer, without Docker category as in CI): `3812 passed, 0 failed, 0 skipped`; line `95.63%` (threshold `84.48%`), branch `87.55%` (threshold `72.80%`).
- Build & formatting on `bd170d0a`: Release build `0 warnings, 0 errors`; `dotnet format --verify-no-changes` clean.
- Markdown lint: `0 issues` in `uat-plan.md` and the 24 regenerated `artifacts/*.md`.
- Regression diff: markdown output across 224 plans in 4 modes identical to 1.54.3.
- UAT: Maintainer approved UAT on 2026-12-23 (`uat-report.md`, `state.json` `gates.uat: "approved"`); GitHub #142 and Azure DevOps #127 closed.
- Round 3 context: PR Validation run `51407824985` measured the native ARM64 image at `1,769,592` bytes (limit `1,760,000`), and the Maintainer directed raising `MAX_IMAGE_BYTES` to `2,200,000`. Note: `Developer (round 3)` did not log a separate markdownlint re-run on `measurements.md` (verified manually clean here).

Could not independently run `git log`, `dotnet test`, CoverageEnforcer, or `markdownlint-cli2` in this read-only sandboxed review pass (the worktree `.git` gitfile resolves outside the sandbox), so commit-type history and local command execution rely on diff/file inspection and `work-protocol.md`.

## Specification Compliance

- Bug 1 (AzApi JSON text `body` unchanged secrets hidden on both sides, changed public value visible, `azapi_resource` & `azapi_update_resource`, 1.x\<->2.x text/object, mark removed, `--show-sensitive`, escape & numeric equivalence): Implemented in `SensitiveJsonText.cs`, `SensitivePlanMarks.cs`, `SensitiveSameValue.cs`, `SensitiveState.cs`, `SensitiveChildResource.cs`; proved by `AzApiJsonTextSensitivityTests` (`Body_MarkAdded_HidesUnchangedValuesInTheOldText` x4 incl. `--show-unchanged-values`, `Body_SameValueWithOtherEscapes_IsHidden`, `Body_MarkRemoved_ShowsTheNewValues`, `Body_ShowSensitive_ShowsTheValues`) and UAT-verified in `uat-plan.json`/`uat-plan.md`.
- Bug 1 (AzApi JSON text `output` sensitivity): Implemented in `SensitiveJsonText.cs` (`AzApiPayloads = ["body", "output"]`); proved by `AzApiJsonTextSensitivityTests.Output_MarkAdded_HidesUnchangedValuesInTheOldText` and `uat-plan.md` (`output_text`).
- Bug 1 (AzApi role assignment ABAC condition & GUIDs hidden across default, `--show-unchanged-values`, `--debug`): Implemented via shared marks read by `AzApiRoleAssignmentConditionInput.cs`; proved by `AzApiJsonTextSensitivityTests.RoleAssignmentCondition_MarkAdded_IsHidden` (3 modes) and `uat-plan.md` (`role_condition`).
- Bug 1 (Drift & single-value views hide whole JSON text when it contains a marked value, with marks in drift or only in planned change): Implemented in `SensitiveJsonText.MarkWholeTexts`, `ResourceChangeStage.cs`, and `SensitiveStateMaskWriter.cs`; proved by `AzApiJsonTextSensitivityTests.Drift_TextWithHiddenValue_IsHidden` (2 modes) and `uat-plan.md` (`drifted` + `## 🌀 Drift Detected`).
- Bug 2 (Azure DevOps repeated and case-differing variable names in `azuredevops_variable_group` and `azuredevops_build_definition` do not crash, pair equal -> exact-name -> case-insensitive, preserve secret/public isolation, handle count changes, summary line, and `--show-unchanged-values`): Implemented in `AzureDevOpsVariableMatches.cs`, `AzureDevOpsVariableSummary.cs`, `BuildDefinitionChangeBuilders.cs`, `VariableGroupChangeBuilders.cs`; proved by `AzureDevOpsRepeatedVariableTests` (5 test methods x 2 resource types = 10 cases) and `uat-plan.md` (10 resources).
- Round 3 CI size limit rework (Maintainer decision 2026-12-23: raise `MAX_IMAGE_BYTES` to `2,200,000` matching 2.0 branch after PR Validation run `51407824985` measured `1,769,592` bytes): Implemented in `.github/workflows/pr-validation.yml` (`MAX_IMAGE_BYTES: "2200000"`) and documented in `docs/features/170-reduce-binary-size/measurements.md`; no unit test applies (verified by PR Validation `validate-arm64-native` job on push).
- Documentation, UAT & release readiness: `docs/features.md`, `docs/architecture.md`, `uat-plan.json`, `uat-plan.md`, `uat-report.md` (UAT passed), `release-notes.md`, `work-protocol.md` (all entries costed), and regenerated `artifacts/*.md` / `examples/**/*.md` are complete and aligned.

## What I Tried To Break

Actively probed all Round 3 additions and re-verified the full branch diff:

1. Round 3 CI limit and documentation changes:
   - Inspected .github/workflows/pr-validation.yml lines 487-505 and lines 1-300: verified YAML indentation (10 spaces matching neighbors), valid integer string "2200000" for bash `-gt` comparison against 1,769,592 bytes, accurate explanatory comment documenting the Maintainer decision (2026-12-23, fix 174) and the loss of single-component auto-detection, and verified the `changes` job triggers `code=true` on edits to `.github/workflows/pr-validation.yml`.
   - Grepped `.github`, `docs`, `src`, and `scripts` for `1760000`, `1,760,000`, and `MAX_IMAGE_BYTES` to confirm no other workflow, test, or script hardcodes the old limit.
   - Inspected `docs/features/170-reduce-binary-size/measurements.md` and `docs/adr-015-size-sensitive-framework-features.md`: confirmed the new limit note is consistent and valid markdown, and noted ADR-015's narrower margin prose as a Suggestion.
   - Checked `scripts/validate-release-notes.sh` logic against both changed work-item directories (`docs/features/170-reduce-binary-size/` and `docs/issues/174-json-text-leak-and-duplicate-variables/`): verified both contain `release-notes.md` and `work-protocol.md` with no invalid screenshot references.
2. Process, gates, and markdown cleanliness:
   - Audited `work-protocol.md` against `scripts/workflow-gate.sh` (`check_work_protocol`): confirmed Round 2's Major is fixed—all 7 role entries (`Issue Analyst`, `Developer`, `Code Reviewer`, `Developer (round 2)`, `Code Reviewer (round 2)`, `UAT Tester`, `Developer (round 3)`) now have a `- **Cost:**` line, and all required `fix` roles are present.
   - Confirmed `release-notes.md` is not premature (produced after UAT approval on the way to PR Validation run 51407824985 prior to the Round 3 rework) and checked `release-notes.md`, `uat-report.md`, `measurements.md`, and `work-protocol.md` against `.markdownlint.json` rules.
   - Verified `scripts/uat-helpers.sh` (`check_artifact_freshness`) checks only `src/` (excluding `src/tests/`) changes since the artifact commit (`bd170d0`), so all 24 `artifacts/*.md` and `uat-plan.md` remain fresh with `src/` unchanged since `bd170d0a`.
   - Verified `CHANGELOG.md` is untouched, no snapshot diffs exist, and no `.agents/` or `scripts/` workflow changes are bundled.
3. Code & edge-case re-verification (`src/` unchanged since Round 2):
   - Re-checked `SensitiveJsonText.cs`, `SensitivePlanMarks.cs`, `SensitiveSameValue.cs`, `SensitiveState.cs`, `SensitiveStateMaskWriter.cs`, `SensitiveChildResource.cs`, `SensitivePriorState.cs`, `SensitivePriorMarks.cs`, `ResourceChangeStage.cs`, `AzApiBodyRenderPlanner.Helpers.cs`, and `AzApiRoleAssignmentConditionInput.cs` for null/empty/malformed/non-object JSON, `false`-only mark subtrees, escape/numeric normalization, 1.x\<->2.x text/object mixing, and drift/prior_state propagation.
   - Grepped `src/Oocx.TfPlan2Md/Providers/AzureDevOps` for remaining `ToDictionary` calls (`VariableExtrasMasking.cs` and `VariableSensitivity.cs` only copy already-keyed `ExtraAttributes` dictionaries, not variable names) and verified `AzureDevOpsVariableMatches.cs`, `AzureDevOpsVariableSummary.cs`, `BuildDefinitionChangeBuilders.cs`, and `VariableGroupChangeBuilders.cs` handle duplicates, case-differing names, count changes, secret/public isolation, and whole-list marks.
   - Confirmed no `MarkdownGeneration -> Providers` dependency (`SensitiveJsonText` matches `"azapi_"` string prefix only), all changed files are under 300 lines, and XML docs cover all members.

## Issues Found

### Minors

- **Developer (round 3) limit edit was applied in the driving session rather than an isolated subagent** — `docs/issues/174-json-text-leak-and-duplicate-variables/work-protocol.md:62`
  Developer (round 3) logs that "The limit change was made in the driving session" after stopping a subagent. AGENTS.md states that implementation roles should always run as isolated subagents rather than in-session. Because the change is a small CI-limit and documentation update explicitly directed by the Maintainer, transparently logged in work-protocol.md, and independently audited in this cross-family review, it does not warrant rework, but should be recorded in the post-release Retrospective.

### Suggestions

- **ADR-015 still describes the narrower single-component size-limit margin** — `docs/adr-015-size-sensitive-framework-features.md:59`
  ADR-015 states that "The limit sits just above the measured size, below the size with any one component added back." With MAX_IMAGE_BYTES raised to 2,200,000 against a 1,769,592-byte image (~430 KB reserve), the guard no longer catches a single re-introduced component (Regex ~70 KB, JsonSerializer ~177 KB, Brotli ~292 KB) automatically. This caveat is clearly documented in .github/workflows/pr-validation.yml and the new limit is recorded in measurements.md; consider adding a brief note in ADR-015 as well (now or when aligning with the 2.0 branch) so readers of the ADR do not rely on the narrower threshold assumption.

## Decision

`VERDICT: APPROVED`
