# Work Protocol: 173-markdown-sensitive-leaks

**Work Item:** `docs/issues/173-markdown-sensitive-leaks/`
**Workflow Type:** fix
**Created:** 2026-12-22

## Agent Work Log

<!-- Each role appends its entry below on completion. -->

### Issue Analyst

- **Date:** 2026-12-22
- **Summary:** Reproduced the six reported leaks on main (994ddec7), found the shared root cause (positional marks against matching by name or content) and audited the other views, drift, outputs, identity names and debug output. Done in the driving session, as the task asked, instead of a subagent.
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/analysis.md
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Developer

- **Date:** 2026-12-22
- **Summary:** Marks are shared between the states of a resource before the report is built (SensitivePlanMarks, SensitiveMarkSharing); condition versions, secret variable rows, outputs, drift and the name index are fixed separately. The new tests without the unit tests of the new class were also run against unmodified main: 24 of 34 failed there (first version of the tests, with plain list entries still included), all pass on the branch. Full suite: 3754 passed, 0 failed. Byte comparison of old and new output over all plans in TestData and examples in 5 modes: only the three new secrets plans differ, and they are identical with --show-sensitive.
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/Sensitive*.cs; Providers/AzureDevOps/Models/AzureDevOpsSecretRows.cs; tests under MarkdownGeneration/Sensitivity; docs/architecture.md; docs/features.md; release-notes.md
- **Problems Encountered:** The first version also shared marks of plain list entries, which broke the recorded decision of feature 148; that part was removed and recorded as an open question.
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Code Reviewer

- **Date:** 2026-12-22
- **Summary:** Reviewed against origin/main in codex (gpt-6.2-sol). Verdict: REWORK. Findings: 8 Blocker, 5 Major
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/code-review.md
- **Problems Encountered:** None
- **Cost:** unavailable (reviewer CLI reported no usage)

### Developer (round 2)

- **Date:** 2026-12-22
- **Summary:** Handled the first review round (Codex, gpt-6.2-sol, verdict REWORK). All seven leaks it reported were reproduced and fixed, each with a test: unnamed blocks that move and change, flags in renamed blocks, renamed secret variables, texts that change their attribute, condition versions beside an empty side, drift before a recreate, and managed children read from the prior state. Pairing no longer takes quadratic time (5000 moved rules: 1.4 s, main 1.0 s). The style guide, the UAT plan and the demo reports were added or updated. Not changed: provider tables still hide the public neighbour of a moved secret, as on main; the reason is in analysis.md. Full suite: 3766 passed, 0 failed. Byte comparison in 5 modes: no existing plan in TestData or examples differs. Coverage in the first round: line 95.60 %, branch 87.38 %. Docker tests: ran, 20 passed (first round). Release build: 0 warnings. dotnet format --verify-no-changes: clean (also as commit hook).
- **Artifacts Produced:** src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/Sensitive*.cs; Providers/AzureDevOps/Models/RenamedSecretVariables.cs; TestData/Sensitivity; ReviewCaseSensitivityTests.cs; uat-plan.json; uat-plan.md; docs/report-style-guide.md
- **Problems Encountered:** The first commit attempts failed because the git hooks and the Debug build of the source generator were missing in the new worktree.
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Code Reviewer (round 2)

- **Date:** 2026-12-22
- **Summary:** Reviewed against origin/main in codex (gpt-6.2-sol). Verdict: REWORK. Findings: 8 Blocker, 4 Major, 1 Minor
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/code-review.md
- **Problems Encountered:** None
- **Cost:** unavailable (reviewer CLI reported no usage)

### Developer (round 3)

- **Date:** 2026-12-22
- **Summary:** Handled the second review round (Codex, gpt-6.2-sol, verdict REWORK). Seven of the eight reported leaks and the quadratic pairing were reproduced and fixed, each with a test. Not changed: names of map keys below a sensitive map stay visible, and the condition verdict says unchanged for a version-only change; both behave the same on main and are proposed as follow-ups in analysis.md. The report-wide test stays broad on purpose; the rows are checked by one test per leak. The UAT plan now also has a build definition, an output, a managed child in drift and a route that moves. Release notes stay on the branch, because the pull request needs them. Full suite: 3774 passed, 0 failed. Byte comparison in 5 modes: no existing plan in TestData or examples differs. A list of 20000 blocks with the same name: 3.9 s, main 2.1 s.
- **Artifacts Produced:** SensitivePriorMarks.cs; SensitiveChildRows.cs; SensitiveState.cs; TestData/Sensitivity; uat-plan.json
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Code Reviewer (round 3)

- **Date:** 2026-12-23
- **Summary:** Reviewed against origin/main in codex (gpt-6.2-sol). Verdict: REWORK. Findings: 5 Blocker, 4 Major, 1 Minor
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/code-review.md
- **Problems Encountered:** None
- **Cost:** unavailable (reviewer CLI reported no usage)
- **Cost:** unavailable (codex exec reports no usage to the session)

### Developer (round 4)

- **Date:** 2026-12-23
- **Summary:** Worked on the findings of the third review round (Codex, gpt-6.2-sol, verdict REWORK). This was the third rework, so the run is blocked for the Maintainer and no reviewer has seen these fixes. Fixed, with a test each: a mixed list that becomes a plain list, a block renamed together with its secret attribute, an existing variable that takes over a removed secret, and a public text that mentions the placeholder. Reading wide objects no longer takes quadratic time (20000 keys: 2.9 s, main 2.4 s). OPEN, two findings rated Blocker: when only a child resource marks its own name, the block of the same name in the parent still shows that name, in the child table and in the drift section; see 'Not covered' in analysis.md. OPEN, one Major: the report-wide test does not check the rows of each resource; single leaks have their own tests. Evidence for commit 6ed6327f: Release build clean; full suite 3778 passed, 0 failed; coverage line 95.63 %, branch 87.57 %; Docker tests: ran, 20 passed; dotnet format --verify-no-changes: clean. Byte comparison in 5 modes: no existing plan in TestData or examples differs. No UAT pull requests were created.
- **Artifacts Produced:** SensitiveJsonValue.cs; SensitiveMovedValues.cs; SensitiveMarkSharing.cs; SensitiveChildRows.cs; RenamedSecretVariables.cs; TestData/Sensitivity; release-notes.md; uat-plan.md; demo reports
- **Problems Encountered:** Three review rounds each found further leaks of the same kinds.
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Developer (round 5)

- **Date:** 2026-12-23
- **Summary:** The Maintainer granted one more attempt after the third review. Closed the findings that were still open. Names, member ids and values that only a child resource marks are now hidden in the table and in the drift section of the parent; the drift groups stay as they are. This replaces the comparison of table cells, so a public text that mentions the placeholder cannot match any more. The report-wide test now compares each resource section with its --show-sensitive form: no row may disappear, and a section with a secret must show a placeholder. Evidence for commit aac71c73: Release build with 0 warnings; full suite 3785 passed, 0 failed; coverage line 95.62 %, branch 87.60 %; Docker tests: ran, 20 passed; dotnet format --verify-no-changes: clean. Byte comparison in 5 modes: no existing plan in TestData or examples differs. 1500 routes that become resources: 2.1 s, main 1.6 s. No UAT pull requests were created.
- **Artifacts Produced:** SensitiveChildMarks.cs; SensitiveChildElements.cs; SensitiveChildResource.cs; DriftCollectionContext.cs; SecretsPlanSensitivityTests.cs; TestData/Sensitivity; demo reports
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Code Reviewer (round 4)

- **Date:** 2026-12-23
- **Summary:** Reviewed against origin/main in codex (gpt-6.2-sol). Verdict: REWORK. Findings: 5 Blocker, 4 Major, 1 Minor
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/code-review.md
- **Problems Encountered:** None
- **Cost:** unavailable (reviewer CLI reported no usage)
- **Cost:** unavailable (codex exec reports no usage to the session)

### Developer (round 6)

- **Date:** 2026-12-23
- **Summary:** The Maintainer asked to fix two findings of the fourth review and accepted the run time of the child matching. A build definition now shows a variable of which only secret_value changes, with a hidden value; as the value is now read, the secret of a removed build variable is also hidden in a variable that takes it over. A public value is no longer hidden because another block with the same name has a secret. While fixing this, a copy of a secret in another block, with the secret still in its old place, turned out to be shown; it is hidden now. No reviewer has seen these changes. OPEN: the five leaks of the fourth review, which main has too, and its wishes for more test and UAT cases. Evidence for commit c9d31ec3: Release build with 0 warnings; full suite 3790 passed, 0 failed; coverage line 95.63 %, branch 87.61 %; Docker tests: ran, 20 passed; dotnet format --verify-no-changes: clean. Byte comparison in 5 modes: no existing plan in TestData or examples differs. No UAT pull requests were created.
- **Artifacts Produced:** SensitiveListPairing.cs; SensitiveMovedValues.cs; BuildDefinitionExtractors.cs; BuildDefinitionChangeBuilders.cs; AzureDevOpsVariablePairs.cs; ReviewCaseSensitivityTests.cs; TestData/Sensitivity; demo reports
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Code Reviewer (round 5)

- **Date:** 2026-12-23
- **Summary:** Closed the stage by decision of the Maintainer (2026-12-23), not by an approving review. The last review (round 4, codex, gpt-6.2-sol) ended with REWORK. Two of its findings were fixed afterwards in commit c9d31ec3, which no reviewer has seen. The Maintainer accepted the run time of the child matching, and the five open leaks and two test wishes as follow-ups in issue 724, and asked to open the pull request.
- **Artifacts Produced:** state.json (accepted_findings)
- **Problems Encountered:** Four review rounds each found rarer variants of the same kind of leak.
- **Cost:** unavailable (no review was run for this entry)

### Developer (round 7)

- **Date:** 2026-12-23
- **Summary:** The Maintainer decided on 2026-12-23: sensitive values must always be hidden, values that are not sensitive must always be visible, everywhere. Every view now hides a value only in the state that marks it. An old value that the plan marks as sensitive without changing it is hidden too, because it is the sensitive value now. The rules that shared marks both ways are removed. Outputs behave as on main again. This also answers the open question about entries of plain lists: they follow the same rule. Of the five accepted leaks, the drift of a parent with a new secret child is fixed; in the other four the new value is not marked, so it is visible on purpose. Evidence for commit 0391a5d0: Release build 0 warnings; full suite 3804 tests, 0 failed (3784 without Docker, 20 Docker tests ran and passed); coverage line 95.60 %, branch 87.44 %; format clean; markdown of all plans in TestData and examples without sensitive values byte-identical to main in five modes; MovedValueInvariantTests checks for every string attribute of every resource type that the secret is hidden and the public value in the other state is visible; amd64 image 1,924,825 bytes against 1,903,901 for 1.54.2.
- **Artifacts Produced:** SensitiveSameValue.cs; SensitivityHelper.cs; MaskedStates.cs; SecretVariableValues.cs; provider views; tests; docs; demo reports
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)

### Code Reviewer (round 6)

- **Date:** 2026-12-23
- **Summary:** Reviewed against origin/main in codex (gpt-6.2-sol). Verdict: REWORK. Findings: 6 Blocker, 3 Major, 2 Minor, 1 Suggestion
- **Artifacts Produced:** docs/issues/173-markdown-sensitive-leaks/code-review.md
- **Problems Encountered:** None
- **Cost:** unavailable (reviewer CLI reported no usage)

### Developer (round 8)

- **Date:** 2026-12-23
- **Summary:** Fixed the valid findings of the fifth review in commit e1d59857: IDs of a sensitive role condition are no longer listed as referenced IDs; flags count as values when a plan marks an old value; names with a dot are not mistaken for nested attributes; an empty public list is visible when the other side is sensitive; the drift section shows a public value that differs from the secret of the managed child; unused helpers removed; style guide corrected; the UAT plan has a role condition with an ID, a named value, a msgraph resource, a route name and a group member. Not changed: (1) a removed old value that the new state also shows without a mark is public; (2) API Management named values with secret=false stay visible although the provider marks every value (decision of issue 167, D6); (3) names in secret_variable stay visible although the provider marks the whole set (decision of issue 167, D2); (4) the Maintainer asked for the model change in the same session. No reviewer has seen commit e1d59857. Evidence: full suite 3809 tests, 0 failed, 20 Docker tests among them; coverage line 95.62 %, branch 87.51 %; markdown of plans without sensitive values byte-identical to main.
- **Artifacts Produced:** ConditionSectionBuilder.cs; SensitiveSameValue.cs; ObjectCollectionClassifier.cs; ResourceChangeStage.CollectionSensitivity.cs; uat-plan.json; tests; demo reports
- **Problems Encountered:** None
- **Cost:** unavailable (work was done in the driving session, which reports no usage per role)
