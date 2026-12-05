# Work Protocol: 159-abac-condition-display

**Work Item:** `docs/features/159-abac-condition-display/`
**Workflow Type:** feature
**Created:** 2026-12-04

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Requirements Engineer

- **Date:** 2026-12-04
- **Summary:** Wrote the specification for readable Azure ABAC role assignment conditions (issue #696, ideas 1-4 and 6): a dedicated condition section with GUID resolution, a summary table for the recognised write/delete delegation pattern, five warnings (unrestricted write or delete, differing constraints, privileged role allowed, condition removed), a per-action change list for updates, and a collapsed raw view with a Referenced IDs table. Idea 5 (generic tree) is out of scope. Checked docs/features.md and docs/spec.md: depends on open bug #695; consistent with feature 147's known-meaning resolution rule, code analysis findings (kept separate) and --details auto. Recorded 9 open questions with assumptions.
- **Artifacts Produced:** docs/features/159-abac-condition-display/specification.md, state.json, work-protocol.md
- **Problems Encountered:** The ABAC grammar was taken from Microsoft Learn (delegation examples and condition format pages); markdownlint-cli2 is not installed locally and was run via npx.

### Architect

- **Date:** 2026-12-04
- **Summary:** Designed the condition section: tokenizer + recursive-descent parser and AST matcher for the D1 delegation pattern in Platforms/Azure/RoleAssignmentConditions (no provider names there); extraction in Providers/AzureRM and Providers/AzApi; render-time section built before the details tag so warnings expand the resource (W6). Resolved the nine spec gaps: bold label + plain verdict (MD036), bulleted warnings, empty attribute table and empty azapi Body Changes omitted, version from the sides that have a condition, one wording scheme for C2, W2c per dimension. Verified against live data: all 8 Microsoft examples fit D1; only Owner, UAA and RBAC Admin grant roleAssignments/write without a built-in condition (23 other roles grant it conditionally), so W3 uses those three and Microsoft's 'all except' example raises nothing. Confirmed GitHub large-value diff is a whole-block replace (existing, kept per P3). arch_contested=false.
- **Artifacts Produced:** docs/features/159-abac-condition-display/design.md, state.json
- **Problems Encountered:** Feature 147 (--resolve-all-guids), which R4 depends on, is specified but not implemented; only the default half of R4 is designed. The built-in role name catalog is stale (473 of 995 roles). Three open questions recorded.

### Developer

- **Date:** 2026-12-04
- **Summary:** Implemented all 12 design.md tasks test-first: ABAC parser and delegation recogniser, GUID resolution with --debug reporting, warnings W2a-d/W5, change list, condition section model and renderer, azurerm_role_assignment and azapi (roleAssignments, roleEligibilityScheduleRequests, roleAssignmentScheduleRequests) integration with W6 auto-open. Added 4 snapshots (issue-695; conditions plan for azuredevops/github/bitbucket), 3 Docker lint tests, 3 e2e CLI tests (R7, W4). UAT plan (13 resources) plus principal mapping are linked into TestData as the single source for snapshot and lint tests. Full suite: 2063 tests, 2062 passed, 0 skipped, 1 failed (pre-existing Lint_AllTestPlans timeout, also on main). Docs updated: docs/features.md (new Role Assignment Conditions section), docs/architecture.md (Platforms tree, provider Models tree, 8.4 condition pipeline), docs/report-style-guide.md (condition section format). Skipped: README.md (no CLI option), docs/testing-strategy.md (no new test pattern; UAT plan linking follows features 146/148). examples/comprehensive-demo/plan.json not changed (not required by design; skill forbids editing it); demo artifacts regenerated (role.md/role-default.md gain the section for the client-IP condition).
- **Artifacts Produced:** src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/*, src/Oocx.TfPlan2Md/Providers/AzureRM/{Models/RoleAssignmentConditionInput.cs,Renderers/RoleAssignmentRenderer.cs}, src/Oocx.TfPlan2Md/Providers/AzApi/{Helpers/AzApiRoleAssignmentConditionInput.cs,Renderers/AzApiResourceRenderer.cs}, tests under src/tests/Oocx.TfPlan2Md.TUnit (Platforms/Azure/RoleAssignmentConditions, Providers, MarkdownGeneration/RoleAssignmentConditionSnapshotTests.cs, CLI/ProgramMainTests.cs), 5 snapshots, docs/features/159-abac-condition-display/{uat-plan.json,uat-principals.json,uat-plan.md}, artifacts/*.md, examples/**/*.md, docs/features.md, docs/architecture.md, docs/report-style-guide.md
- **Problems Encountered:** 1) Lint_AllTestPlans_PassAllRules times out at 2 min (verified identical on main in a clean worktree); the 3 new targeted lint tests pass with Docker. 2) scripts/update-test-snapshots.sh deleted many unrelated relevant-attrs-*.md snapshots it did not regenerate; restored via git checkout (workflow tooling, not fixed on this branch). 3) scripts/workflow-gate.sh uat reports 'not required' because .agents/workflow.json uat_trigger_paths covers only MarkdownGeneration/RenderTargets/examples/website, not Providers/ or Platforms/ where rendering changed here; UAT artifacts produced anyway per design.md. 4) R4 depends on feature 147 --resolve-all-guids, which is not implemented; other GUIDs are listed as not resolved. 5) Pre-existing oversized files touched: RoleAssignmentViewModelFactory.cs (657+ lines), AzApiResourceRenderers.cs (split partially; AzApiResourceRenderer moved out).

### Code Reviewer

- **Date:** 2026-12-04
- **Summary:** Reviewed feature 159 (same-family fallback, Claude Opus). Full suite 2063/2062 passed, 1 failed: Lint_AllTestPlans_PassAllRules timeout, reproduced on origin/main in a clean worktree (pre-existing). 3 new condition lint tests pass; no new markdownlint errors. Every success criterion maps to code and tests. CLI probes (ambiguous AND/OR, ForAnyOfAnyValues:GuidNotEquals, exclusion of Owner, sensitive removal, storage inline diff, lowercase keywords) behaved correctly. 0 Blockers, 0 Major, 5 Minor (unescaped version text in heading, two docs/features.md inaccuracies, unrelated build: commit, UAT gate state n/a although workflow-gate reports REQUIRED). APPROVED.
- **Artifacts Produced:** docs/features/159-abac-condition-display/code-review.md
- **Problems Encountered:** reviewer: same-family-fallback. CoverageEnforcer not run; coverage not verified.

### Developer (round 2)

- **Date:** 2026-12-04
- **Summary:** Rework (UAT Tester: stale uat-plan.md built at f770803). Fixed code review Minor 1 test-first: ConditionSectionRenderer now escapes the condition version with ConditionCellFormatter.EscapeText (new test Render_VersionWithMarkdownAndHtml_EscapedInHeading, red then green). Fixed Minor 2 and 3 in docs/features.md (inclusion = GuidEquals/StringEqualsIgnoreCase and ForAnyOfAnyValues: forms, exclusion = NotEquals and ForAnyOfAllValues: forms; raw view only for known, unmasked sections). Minor 4 kept at the Maintainer's request; Minor 5 handled by the driver. Full suite: 2064 total, 2063 passed, 0 skipped, 1 failed (pre-existing Lint_AllTestPlans_PassAllRules timeout, also on main). As the last step, regenerated all demo artifacts and uat-plan.md (with --principal-mapping uat-principals.json) after the final src change; only header hashes changed; markdownlint clean on uat-plan.md, role.md, role-default.md. Docs: docs/features.md updated; architecture.md, report-style-guide.md, README.md, testing-strategy.md not affected.
- **Artifacts Produced:** src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/ConditionSectionRenderer.cs, src/tests/Oocx.TfPlan2Md.TUnit/Platforms/Azure/RoleAssignmentConditions/ConditionSectionRendererTests.cs, docs/features.md, docs/features/159-abac-condition-display/uat-plan.md, artifacts/*.md, examples/**/*.md
- **Problems Encountered:** uat-plan.md was not regenerated after the later test-only commits in round 1, so uat-run.sh refused it; the freshness check counts any .cs under src/, including tests.

### Code Reviewer (round 2)

- **Date:** 2026-12-04
- **Summary:** Round 2 re-review of Developer round 2 (bcbef849, 44ea5a2b, 2d98dbb5). Minor 1 (version escaping) fixed with proving test Render_VersionWithMarkdownAndHtml_EscapedInHeading; Minor 2 and 3 docs corrections accurate; Minor 5 resolved (gates.uat=required). Full suite 2064 total, 2063 passed, 1 failed (pre-existing Lint_AllTestPlans_PassAllRules timeout), 0 skipped. Artifacts and uat-plan.md built at 44ea5a2, after the last src commit bcbef849; markdownlint clean; dotnet format clean. New Minor 6: Maintainer settings commit 75dc112f (.agents/, .claude/) on the feature branch. APPROVED; UAT next.
- **Artifacts Produced:** docs/features/159-abac-condition-display/code-review.md
- **Problems Encountered:** reviewer: same-family-fallback. CoverageEnforcer not run; coverage not verified.

### UAT Tester

- **Date:** 2026-12-04
- **Summary:** Created GitHub PR 131 and AzDO PR 116 with uat-plan.md and comprehensive demo; left open for Maintainer decision
- **Artifacts Produced:** docs/features/159-abac-condition-display/uat-report.md
- **Problems Encountered:** None

### Release Manager

- **Date:** 2026-12-04
- **Summary:** Wrote release notes and one cropped screenshot, retired UAT PRs, opened PR #700 with PR Validation green. Noted the two intentional non-feature commits (a346c26e, 75dc112f) in the PR body. First release-notes screenshot exceeded 580x400 and failed validation; cropped and re-pushed.
- **Artifacts Produced:** release-notes.md, abac-escalation.png, work-protocol.md, state.json
- **Problems Encountered:** Screenshot generator output was larger than the 580x400 limit and needed a manual crop; PR was created before the validator was re-run on the committed tree.

### Retrospective

- **Date:** 2026-12-05
- **Summary:** Analysed feature 159. Root cause of failed cross-family review: agy branch of code-review.sh passes bare --print before --model while piping the prompt on stdin; verified dropping --print works. Recommended doctor smoke test, UAT freshness and trigger path fixes, and token/time reductions.
- **Artifacts Produced:** docs/features/159-abac-condition-display/retrospective.md
- **Problems Encountered:** None
