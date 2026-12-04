# Code Review: 159-abac-condition-display

Reviewer: Code Reviewer, Claude Opus. This is a same-family fallback because the cross-family Gemini
review failed: `scripts/code-review.sh --reviewer gemini` passes `--model` to the CLI as its prompt.

## Re-review (round 2)

Scope: commits `bcbef849`, `44ea5a2b` and `2d98dbb5` (the Developer's fixes for Minor 1–3 and the
regenerated UAT plan and demo artifacts). `75dc112f` is a Maintainer settings change and was not
reviewed as Developer work.

| Round 1 finding | Status | Evidence |
|---|---|---|
| Minor 1: version unescaped in heading | **Fixed** | `ConditionSectionRenderer.cs:22` now wraps `VersionText` in `ConditionCellFormatter.EscapeText` (escapes `*`, `_`, `[`, `]`, `<`, `>`, `\|` and other markdown). New test `Render_VersionWithMarkdownAndHtml_EscapedInHeading` (`ConditionSectionRendererTests.cs:182`) asserts the exact escaped heading and the absence of `<b>`. |
| Minor 2: inclusion operator forms | **Fixed** | `docs/features.md:1177` now matches `DelegationConditionRecognizer`: `GuidEquals`/`StringEqualsIgnoreCase` + `ForAnyOfAnyValues:` for inclusion, `GuidNotEquals`/`StringNotEqualsIgnoreCase` + `ForAnyOfAllValues:` for exclusion. |
| Minor 3: raw view scope | **Fixed** | `docs/features.md:1209` now limits the raw view to known, unmasked sections. |
| Minor 4: unrelated `build:` commit | Kept at the Maintainer's request | — |
| Minor 5: UAT gate state | **Resolved** | `state.json` `gates.uat = "required"`; `scripts/workflow-gate.sh uat` agrees. |

Round 2 verification:

| Check | Result |
|---|---|
| Full suite | 2064 total, 2063 passed, 1 failed, 0 skipped. The failure is the pre-existing `Lint_AllTestPlans_PassAllRules` 2 min timeout (reproduced on `origin/main` in round 1). Matches the Developer's numbers. |
| Freshness | Last commit touching `src/` is `bcbef849`. `artifacts/*.md`, `examples/**/*.md` and `uat-plan.md` headers show `44ea5a2`, which contains it. Fresh. |
| markdownlint | `uat-plan.md`, `artifacts/role.md`, `artifacts/role-default.md`: 0 issues. `docs/features.md`: 135, identical to `origin/main`. |
| `dotnet format --verify-no-changes` | Clean. |
| Commit types | `fix:` for the code change (it fixes a defect in unreleased feature code, so it causes no extra bump beyond the existing `feat:` commits), `docs:` for docs-only commits. Guardrail holds. |

What I tried to break in round 2: the escape covers `|` (as `&#124;`), HTML angle brackets, emphasis and
link brackets. A backtick in the version is the remaining unescaped character; the heading is a
single paragraph line, so an unpaired backtick cannot span into later blocks. Not worth a finding.

New observation: commit `75dc112f` (`chore:`) changes `.agents/claude-settings.json` and
`.claude/settings.json` on this feature branch. The role rule forbids bundling unrelated `.agents/`
workflow changes onto feature branches, but the orchestrator states this is a deliberate Maintainer
commit, so it is recorded as Minor 6 for the Maintainer to decide whether to split it out before the
PR. It is not Developer work and does not block.

Round 1 review follows unchanged for reference.

## Summary

The change adds an ABAC condition section to `azurerm_role_assignment` and to `azapi_resource`
bodies of the three `Microsoft.Authorization` types. Conditions are parsed into an AST by a
tokenizer and a recursive-descent parser. A structural matcher then recognises the delegation
pattern, and anything it does not fully understand is rejected. GUIDs are resolved from their
comparison context. The section also shows warnings W2a–d and W5, a change list for updates, and a
collapsed raw view with a Referenced IDs table. The code follows design.md closely, keeps
Terraform names out of `Platforms/Azure/RoleAssignmentConditions/`, and every new file is under 300
lines. I found no correctness defect that would mislead a reviewer. The findings below are minor
documentation and hardening items.

## Verification Results

| Check | Result |
|---|---|
| Full suite (`scripts/test-with-timeout.sh --timeout-seconds 1200 -- dotnet test --solution src/tfplan2md.slnx`) | 2063 total, 2062 passed, 1 failed, 0 skipped. Matches the Developer's work-protocol numbers. |
| The one failure: `Lint_AllTestPlans_PassAllRules` (2 min timeout) | **Pre-existing.** It times out alone on this branch and alone on `origin/main` in a clean worktree. The change did not cause it. |
| New lint tests `Lint_RoleAssignmentConditions_{AzureDevOps,GitHub,Bitbucket}` | 3/3 pass (Docker markdownlint) |
| markdownlint on changed docs | `docs/features.md` (135), `docs/architecture.md` (37), `docs/report-style-guide.md` (60): the error counts match `origin/main` exactly, so no new errors. `artifacts/role*.md`, the issue-695 snapshot, the azuredevops and GitHub condition snapshots, `uat-plan.md`, `specification.md` and `design.md` are clean. |
| Bitbucket snapshot MD047 (no trailing newline) | Pre-existing behaviour of Bitbucket output. `firewall-policy-rule-collection-group-bitbucket.md` on main ends the same way, and the Bitbucket lint test passes. |
| Demo artifacts are fresh | `artifacts/*.md` and `uat-plan.md` headers show `f770803`, the last commit that touches `src/Oocx.TfPlan2Md/`. Later commits change only tests and docs. |
| `SNAPSHOT_UPDATE_OK` | Present on `4c05e1fa`, with a correct reason for `role-assignments.md`, and on the new baselines. |
| Commit types | `feat:` ×5, `test:`, `docs:` ×3, `build:`. No docs-only `feat:`/`fix:`, so the version-bump guardrail holds. |
| `CHANGELOG.md`, `release-notes.md` | Untouched or absent |
| Coverage (CoverageEnforcer) | **Not run.** I could not verify the coverage figures, and work-protocol does not record any. |

## Specification Compliance

| Criterion | Code | Proving tests |
|---|---|---|
| #695 plan: section, condition nowhere else | `RoleAssignmentRenderer.cs`, factory `excludeCondition` | `Render_Issue695Plan_*` (3), snapshot `role-assignment-condition-issue-695.md` |
| 8 Microsoft examples recognised | `DelegationConditionRecognizer.cs` | `Recognize_MicrosoftExample1..8` |
| D2 variations | parser flattening, case-insensitive keys and operators | 8 `Recognize_*_SameResult` tests; my CLI probe with lowercase `not`/`or`/`@request`/`guidequals` and an upper-case GUID was recognised |
| D1 violations → not summarised | recogniser and ambiguity guard | 12 `Recognize_*_ReturnsNull`, `Parse_*_Fails`; my probes: mixed AND/OR without parentheses and the `ForAnyOfAnyValues:GuidNotEquals` tautology were both `not summarised` |
| R1–R3, R5–R7 | `ConditionReferenceResolver`, `ConditionReferenceKinds` | `Resolve_*`, e2e `Debug_ConditionWithUnresolvedGuids_ListsThemWithResourceAddress` |
| R4 | Default half only. `--resolve-all-guids` does not exist yet (feature 147); recorded as an open question | `Resolve_GuidWithoutRoleOrPrincipalContext_NotResolved` |
| Raw view exact text + Referenced IDs | `ConditionSectionRenderer.RenderRawView` | `Render_RawView_*`, `Render_ConditionWithoutGuids_*` |
| W2a–d, W5 with severities | `ConditionWarnings.cs`, `PrivilegedAzureRoles.cs` | `Warnings_*` (12), `Build_*` W5 tests; my probe of an exclusion of Owner only gave W2d for UAA and RBAC Admin, as W3 requires |
| W4 | warnings are separate from the SARIF pipeline | `Render_ConditionWarnings_CodeAnalysisSummaryUnchanged`, two e2e tests in `ProgramMainTests` |
| W6 | `WriteEnrichedDetailsOpen`, `RenderDetailsOpen(..., hasConditionWarnings)` | `Render_AutoMode_*`, `Render_ClosedMode_*`, azapi pair |
| C1–C5 | `ConditionSectionBuilder.BuildUpdate`, `ConditionChangeList` | `ChangeList_*`, `Build_Reformatted*`, `Render_Only*Recognised_*`, `Render_DeleteRecognised_*` |
| azapi three types, not in body | `AzApiRoleAssignmentConditionInput`, planner `excludedPaths` | `Render_AzApi*` (11) |
| Sensitive and unknown | `MaskedVerdict` | `Build_Sensitive*`, `Render_SensitiveCondition_MaskedHeadingOnly`, `Render_UnknownCondition_*`, `Render_AzApiSensitiveBodyCondition_Masked` |
| markdownlint, 3 targets | — | 3 lint tests (pass) |
| No condition → unchanged | condition rows are excluded only when `HasCondition` | `Render_RoleAssignmentWithoutCondition_OutputUnchanged`, plus the `role-assignments.md` snapshot, where only the resource with a condition changed |
| `docs/features.md` | new "Role Assignment Conditions (ABAC)" section | review: present; minor inaccuracies below |

Every criterion maps to code and at least one proving test.

## What I Tried To Break

I rendered a scratch plan with the CLI and read the parser, recogniser, builder and integration
code with these cases in mind:

- **Ambiguous precedence** (`!A OR x AND y` without parentheses): flagged and not summarised. Correct.
- **`ForAnyOfAnyValues:GuidNotEquals {a,b}`**, which is always true for a single-valued attribute:
  not in the exclusion set, so not summarised. Correct, and important: treating it as "all except"
  would have misrepresented enforcement.
- **Clause operand order and NOT-wrapped constraints:** constraints that are not a comparison
  reject the condition. Double negation and `!(ActionMatches AND SubOperationMatches)` are rejected.
- **Wildcard or multi-argument `ActionMatches`, a third root clause, the same action twice,
  `@Resource` in the write clause:** all rejected (code path and tests).
- **Exclusion of Owner only:** W2d is raised for UAA and RBAC Admin. **Write clause with roles `any`:**
  all three (test).
- **Update that changes only the condition:** the attribute table is omitted and the renderer does
  not fall back to the default renderer (probe and test). For azapi, the update body table lists only
  changed properties even with `--show-unchanged-values`, so skipping the empty `Body Changes` block
  hides nothing.
- **Sensitive before side with the condition removed on update:** heading `(sensitive)` only, with
  no leak of text, GUIDs or warnings. W5 is suppressed, which is consistent with P7 (see Suggestions).
- **Storage condition with `<$key_case_sensitive$>`, `|`, a backtick and `*` in an Azure DevOps inline diff:**
  escaped as `&lt;…&gt;` and `&#39;`, and the diff stays well-formed.
- **Version text with markdown and HTML characters:** written unescaped (Minor 1).
- **A condition containing a fenced code block:** breaks out of the raw-view fence. This comes from
  the existing `FormatLargeValue` and is contrived (Suggestion).
- **Masked-failure check:** the multi-resource snapshot and lint tests are backed by per-resource render tests
  that assert each resource's section separately.

## Issues Found

### Blockers

None.

### Major

None.

### Minor

1. **Version text is written unescaped into the heading.**
   `src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/ConditionSectionRenderer.cs:22`
   interpolates `model.VersionText` raw. A probe with `condition_version = "2.0 *x* <b>|"` produced
   `**Condition (ABAC v2.0 *x* <b>|):**`, so the unclosed `<b>` changes the rest of the rendering.
   azurerm validates `condition_version`, but azapi `properties.conditionVersion` is free text in
   the body. Escape the version, for example with `ConditionCellFormatter.EscapeText`.
2. **`docs/features.md:1177` misstates the inclusion operators.** It says the `ForAnyOfAllValues`
   forms mean "only these". In the code (`DelegationConditionRecognizer.cs`), inclusion is
   `GuidEquals`, `StringEqualsIgnoreCase` and their `ForAnyOfAnyValues:` forms. `ForAnyOfAllValues:`
   applies only to the `NotEquals` exclusion operators.
3. **`docs/features.md:1209` says "Every section ends with a collapsed `Raw condition` block".**
   Masked and known-after-apply sections show only the heading (design §6, and the verdict table
   in the same doc section). Qualify the sentence.
4. **Unrelated build change on the feature branch.** Commit `a346c26e` (`build:`, `dotnet-tools.json`
   Husky `rollForward: true`) has nothing to do with feature 159. It is harmless and is not under
   `.agents/` or `scripts/`, but it would be cleaner as its own change.
5. **UAT gate state is inconsistent.** `state.json` has `gates.uat = "n/a"`, but
   `scripts/workflow-gate.sh uat` now reports **REQUIRED** because `examples/*.md` changed, and
   design.md also requires UAT. The Developer's work-protocol note that the gate said "not required"
   was true before the example regeneration and is now out of date. This is not a code defect. The
   driver must route this item to UAT and not skip it. The UAT artifacts (`uat-plan.json`,
   `uat-principals.json`, `uat-plan.md`) exist and are fresh.

6. **(Round 2) Maintainer settings commit on the feature branch.** `75dc112f` changes
   `.agents/claude-settings.json` and `.claude/settings.json`. The Maintainer chose to place it here;
   consider splitting it into its own change before the PR.

### Suggestions

- `Render_RoleAssignmentWithoutCondition_OutputUnchanged` (`Providers/AzureRM/RoleAssignmentConditionRenderingTests.cs`)
  checks only `NotContain("Condition")` and one row. The unchanged `role-assignments.md` resources
  carry the "renders exactly as before" guarantee. A full-output comparison against a pre-feature
  rendering would make the test live up to its name.
- The UAT plan exercises `roleAssignments` and `roleEligibilityScheduleRequests` but not
  `roleAssignmentScheduleRequests`. It shares the same code path and has a unit test, so this is optional.
- P7 suppresses W5 when the removed condition was sensitive, so the reviewer sees `(sensitive)`
  rather than `removed`. Removing a condition does not reveal its content, so a future spec revision
  could allow the `removed` verdict and W5 for masked sides.
- A condition that itself contains a fenced code block breaks out of the raw-view fence. This is
  existing `FormatLargeValue` behaviour and needs a longer fence when the value contains backtick runs.

## Decision

**Round 2: APPROVED.** Minor 1–3 are fixed with a proving test and correct docs, Minor 5 is resolved,
the artifacts are fresh and lint clean, and the only failing test is the pre-existing timeout. Minor 6
(Maintainer settings commit on the branch) is for the Maintainer to decide. UAT is required next.

**Round 1: APPROVED.** There are no Blockers or Majors. The only failing test is the pre-existing
`Lint_AllTestPlans_PassAllRules` timeout, which reproduces on `origin/main`. The Minor items, mainly
version escaping and two doc sentences, can be fixed in a quick follow-up or before the PR. The
driver must still run UAT (Minor 5).
