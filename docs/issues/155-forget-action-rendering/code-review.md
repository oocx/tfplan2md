# Code Review: 155-forget-action-rendering

**Reviewer:** claude (opus) · **Base:** `origin/main` · **Date:** 2026-12-01

## Summary

I reviewed fix/155-forget-action-rendering (GitHub #673) against analysis.md. Before this change, a resource with Terraform's `forget` action was shown as `❌ Destroy` and counted in the Destroy row. The fix gives `forget` its own `⏏️` icon and its own `⏏️ Forget` summary row, which still counts toward Total. It adds a shared callout (`ForgetActionNoteRenderer`), shows prior state as a single-column table, and adds `*Removed from state*` to the summary line. It also makes summary, identity, tag and parent-child merge logic, plus the AzApi, AzureRM and AzureDevOps renderers, read Before state for `forget`, and replaces the `(being deleted)` headings with `(removed from state)`. Every acceptance criterion has code and at least one test. Plans that combine `create` and `forget` are still classified as replace. I found no Blockers or Majors: the remaining issues are thin per-renderer assertions in the multi-provider test, a missing entry in the style guide, and a small inconsistency in the role-assignment summary line. I could not write code-review.md or append a work-protocol entry because this pass was read-only, so that step is still open.

## Verification Results

I did not run any tests (read-only pass). The Developer's entry in work-protocol.md records specific results:
- `dotnet format --verify-no-changes`: 0 of 624 files changed.
- Release build with `--no-incremental`: 0 warnings, 0 errors.
- Full test run through `scripts/test-with-timeout.sh`: 1694/1694 passed, 0 failed, 0 skipped, 0 snapshot changes.
- A command-line check on the #673 reproduction plan.

These results still describe the code under review: `git diff 1d2fe056 HEAD -- src` is empty, so every later commit touched only workflow files, scripts and docs. No snapshot files under `src/tests/Oocx.TfPlan2Md.Tests` changed, so no SNAPSHOT_UPDATE_OK commit message is needed. The demo plans contain no `forget` resources, so the demo artifacts did not need regenerating. No coverage figures were recorded, but the developer role does not require them. The fix and its tests are in one commit (1d2fe056), so I cannot confirm the rule that a bug fix starts with a failing test. The old test `Build_ForgetAction_CountedInDestroySummary` asserted the buggy behaviour and was inverted.

## Specification Compliance

1. Distinct `⏏️` icon. Code: `ActionIcons.Forget` and `TerraformActions.GetSymbol` (TerraformActions.cs:68). Test: `Build_ForgetAction_ActionIsForget` checks `ActionSymbol`.
2. Separate Forget summary row, not counted in Destroy but included in Total. Code: `SummaryModel.ToForget`, SummaryEnrichmentStage.cs:53-74, SummaryRenderer.cs:33. Tests: `Render_MixedCreateDeleteForget_CountsDestroyAndForgetSeparately`, `Render_ForgetAction_SummaryTemplate_RendersForgetRow`, `Build_ForgetAction_CountedInForgetSummaryNotDestroy`, `SummaryEnrichmentStage_Build_ProducesExpectedSummary`.
3. Callout text. Code: ForgetActionNoteRenderer.cs, called from DefaultResourceRenderer, the three AzApi renderers, the AzureRM and AzureDevOps base-class helpers (`RenderActionNotes`) and NsgMergedSecurityRulesRenderer. Test: `Render_ForgetAction_TerraformData_...` checks the exact text; the provider test checks the callout appears once per resource (7).
4. Single-value table of prior state, with no `-` targets. Code: DefaultResourceRenderer.AttributeTables.cs:38 and Helpers.cs:153. Test: the terraform_data test checks `| Attribute | Value |` and that `| - |` and `Before | After` are absent.
5. `*Removed from state*` on the summary line, and tags and identity taken from Before state. Code: ResourceSummaryHtmlBuilder `BuildRefactoringContext` and `BuildTagsBadges`, ResourceDisplayIdentityResolver, ResourceSummaryBuilder, ResourceChangeHelpers. Test: `Render_ForgetAction_ResourceWithTagsAndIdentity_UsesBeforeState`.
6. Parent-child merging. Code: ReportModelBuilder.ParentChildMerging.cs:275, 569, 580 and 999. Test: `Build_ForgetAction_InlineChildren_UseForgetIconNotDelete`.
7. Provider renderers say "removed from state" instead of "being deleted". Code: the AzApi, AzureRM and AzureDevOps factories and renderers. Test: `Render_ForgetAction_ProviderRenderers_...`. Its assertions are pooled across all seven resources; see the Minor finding.
8. Plans that combine `create` and `forget` stay classified as replace. Code: ResourceChangeStage.Helpers.cs:181, unchanged. Test: the existing ephemeral-open-plan.json fixture.

Criteria with code but no test that targets them: the `forget` wording in the role-assignment summary, the `forget` branch of AzApi output values, and the `(removed from state)` headings for build-definition triggers, schedules, repositories and jobs. No criterion lacks code entirely.

## What I Tried To Break

- **Action precedence.** `forget` is only chosen after create, delete, update, read, open and no-op have been ruled out. Both orders of `create` and `forget` still become replace.
- **C# precedence.** In AzApiResourceRenderers.cs:318, `change.Action is "delete" or TerraformActions.Forget &amp;&amp; hasBeforeOutput` evaluates as `(is-pattern) &amp;&amp; hasBeforeOutput`, so it is correct.
- **Missed `delete` checks.** I grepped `src` for remaining comparisons against `"delete"` or `DeleteAction`:
  - ReportModelBuilder.Outputs.cs: output changes never carry `forget`.
  - PlanContext.cs:227 (forced-replacement and dependency notes): leaving out `forget` is correct, because forgetting a resource does not affect what depends on it. The test `Build_ForgetAction_DoesNotReceiveForcedReplacementAnnotations` covers this.
  - MsGraphResourceViewModelFactory: with no After state it returns early.
- **Renderer coverage.** Every renderer that shows the import-prior-state note now also shows the forget note.
- **markdownlint risk.** The callout uses the same Paragraph + BlankLine pattern as `ImportPriorStateNoteRenderer`, so it should not add double blank lines.
- **Other consumers of `SummaryModel`.** Only SummaryRenderer reads it outside tests, so no other render target needed the new row. Giving `ToForget` a default of `new(0, [])` keeps existing callers compiling.
- **No-changes behaviour.** A plan containing only `forget` still has Total &gt; 0, so the table is shown rather than "No changes". That matches the old behaviour, where `forget` was counted under Destroy.
- **Role-assignment summary.** `WriteEnrichedDetailsOpen` builds its summary line itself, so `*Removed from state*` is not shown there (see findings).
- **Process.** The work protocol has entries from the Issue Analyst, Developer and Technical Writer, as the bug-fix workflow requires. CHANGELOG.md is untouched. Commit types follow the version-bump rule: `fix:` only for the src change, `workflow:`/`docs:` for the rest. `docs/features.md` is updated. The release-notes.md deleted in d9e5445a belongs to the Release Manager, so removing it is fine.

## Issues Found

### Minors

- **Multi-provider forget test can't tell which renderer produced each assertion** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/ForgetActionRenderingTests.cs:1009`
  `Render_ForgetAction_ProviderRenderers_RenderCalloutAndBeforeStateWithoutDeleteMarkers` runs seven resources through a single `markdown.Should().Contain(...)` check. Both the variable-group and build-definition renderers emit 'Variables (removed from state)', so one Contains check passes if either works. If `RoleAssignmentRenderer` stopped choosing Before state (`useBefore`) and fell back to the default renderer, the callout count and the absence of ❌ would still pass. Several paths have no targeted test: the role-assignment summary text (`forget {role} on {scope} from {principal}`), the AzApi output-values `forget` branch, and the build-definition CI-trigger, PR-trigger, schedule, repository and job headings. Fix: split the test per resource, or check each resource's `&lt;details&gt;` block on its own.
- **Role-assignment summary line lacks '*Removed from state*'** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Renderers/AzureRmResourceRenderers.cs:190`
  `WriteEnrichedDetailsOpen` builds its summary line itself instead of using `change.SummaryHtml`, so a forgotten `azurerm_role_assignment` shows `⏏️ azurerm_role_assignment &lt;b&gt;keep&lt;/b&gt; — forget &lt;role&gt; on &lt;scope&gt; from &lt;principal&gt;` without the `*Removed from state*` marker that every other forgotten resource gets. The ⏏️ icon and the word 'forget' still make the action clear, so this is a consistency issue, not misleading output. Import annotations are dropped on this path too, and were before this change.
- **Report style guide not updated with the new Forget icon and row** — `docs/report-style-guide.md:265`
  docs/report-style-guide.md is the reference for rendering changes. Its Action Icons table (around line 261) still lists only Create, Update, Delete, Replace and No-Op. The change adds a new standard action icon (`⏏️`), the `*Removed from state*` summary marker, the callout, and the '(removed from state)' heading suffix. Only docs/features.md was updated. Add a Forget row and describe the callout and heading conventions.

### Suggestions

- **`ToForget` is not `required`, unlike the other action summaries** — `src/Oocx.TfPlan2Md/MarkdownGeneration/SummaryModel.cs:31`
  `ToAdd`, `ToChange`, `ToDestroy` and `ToReplace` are `required`, but `ToForget` defaults to `new(0, [])`. That avoids touching existing callers, but means a future builder can leave it out without a compile error. Consider making it `required` to match the others.
- **Unrelated workflow tooling is bundled into this fix branch** — `scripts/code-review.sh`
  Commits b01ad474, 06218748 and 726e76a1 add scripts/code-review.sh (276 lines) and change workflow-next.sh, workflow-lib.sh, agent-doctor.sh, the tiers and roles under .agents/, and AGENTS.md. They are correctly typed `workflow:` and do not touch src, but they make the PR diff larger than the #673 fix. Consider splitting them into their own workflow PR before release, if that is wanted.

## Decision

`VERDICT: APPROVED`
