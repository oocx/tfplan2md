# Code Review: 171-html-output

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `3b87b3fc` · **Date:** 2026-12-26

## Summary

Reviewed 3b87b3fc...522648e8 for Feature 171, including the traffic matrix, access tree, and the step 3 follow-ups. The report can reveal a hidden parent name through grouping and can show a definite traffic result when the plan leaves rule ownership uncertain. The access tree also omits resources that inherit a role.

## Verification Results

Read-only source review. `git diff --check 3b87b3fc...HEAD` passed. The step 3 handoff records byte-identical Markdown across 245 plans, malformed-plan and masking checks, a 174,406-byte demo, a 4,998,731-byte stress report, and a 2,283,312-byte ARM64 image. Those measurements precede the traffic matrix and access tree. The step 4 diff adds unit, randomized, browser, snapshot, and size tests. Step 4 execution results, coverage, browser and lint results, and final report and image measurements remain unverified.

## Specification Compliance

Options and isolation | `HtmlViewSwitches`, `HtmlViewOptions`, `HelpTextProvider`, and `AzureRMModule` implement defaults, both spellings, and view selection. `HtmlViewOptionTests` covers both output modes, last-wins, early rejection, and help. `HtmlViewSwitchTests` covers all-off, one-view-on, one-view-off, and Markdown equality with the views enabled and disabled. Direct pre-feature HTML equivalence for all plans remains unverified.
Traffic matrix | `SecurityPlan`, `TrafficDirection`, `TrafficMatrix`, `TrafficNotes`, and the HTML matrix and popover writers implement the view. `HtmlTrafficMatrixTests` covers both directions, default rules, before and after results, missing and unreadable values, review notes, and fallback limits. `HtmlTrafficMatrixPacketTests` checks 1,200 randomized rule sets. Ambiguous prior ownership, nested-tag partitioning, and the reason given for an unreadable deciding action lack proving assertions and fail by inspection.
Access tree | `AccessPlan`, `AccessScopes`, `AccessPlans`, and `AccessTreeSection` implement the scope tree, identity selector, role table, and notes. `HtmlAccessTreeTests` covers a role moving to its subscription, conditions and eligibility, masking, and positive and negative note cases. The randomized test checks the scopes already present. It does not prove that all known descendants are present, and no test separates different role IDs that resolve to the same label.
Step 3 follow-ups | `ReportModelBuilder.ParentMatching` and `ReportModelBuilderParentMatchingTests` cover equal names, different groups, IDs, references, and a masked resource group. The raw-name case is uncovered. Network changes have assertions in `HtmlNetworkMapTests`, lifecycle deletion notes in `HtmlLifecycleTimelineTests`, and timeline spacing and policy sign placement in `HtmlResourceViewBrowserTests`.
Accessibility and size | `HtmlSecurityViewBrowserTests` supplies scripts-off keyboard, 390-pixel, contrast, and print checks. `HtmlOutputSizeTests` enforces the demo and 1,000-resource report budgets, and `ManyRulesAndRoles_EachViewStaysSmall` bounds the additions on its fixture. Final report and native-image sizes remain unverified.
Documentation and snapshots | Help, `docs/features.md`, and the release notes describe both options and views. The committed demo still omits both. The four HTML snapshot changes carry `SNAPSHOT_UPDATE_OK`. `CHANGELOG.md` is unchanged.

## What I Tried To Break

Traced both output modes, all-views-off behavior, hidden values in parent and rule matching, absent and malformed rule state, overlapping service tags, role identity, and inheritance through scopes with no direct assignment. Checked the randomized tests for per-card and per-scope assertions, and compared the committed example with the updated snapshots. The traffic oracle samples 1,200 rule sets using per-card assertions, but its generated inline rules do not exercise ambiguous standalone-rule ownership. The access oracle checks scopes already rendered, so an omitted descendant can escape it.

## Issues Found

### Blockers

- **Grouping reveals whether a hidden parent name matches** — `src/Oocx.TfPlan2Md/MarkdownGeneration/ReportModelBuilder.ParentMatching.cs:40`
  The new candidate scan compares raw parent and child names. With two VNets in the same Terraform module, the same readable resource group name, and no comparable IDs, a subnet can be merged into the readable VNet when the second VNet's masked name differs, but left standalone when it equals the readable name. The HTML card placement and Markdown child table therefore disclose equality with the hidden value, contrary to R7. Use masked names for disambiguation and add a regression that changes only the hidden name. The existing sensitivity test varies the resource group, which already uses masked state.
- **Unresolved prior NSG rules can produce a false Blocked result** — `src/Oocx.TfPlan2Md/Providers/AzureRM/OwnerFinder.cs:99`
  `OwnerFinder.Assign` tracks possible ownership only for the after state, and `SecurityPlan` gives those possible rules a null before state. If an existing standalone TCP 22 allow rule has a masked prior owner and no readable ID, the matrix can drop it from the before rules and fall through to Azure's default deny. Adding a readable allow rule then produces `Blocked → Allowed` and can trigger a false opening note even though the prior rule may already have allowed that traffic. Carry possible ownership and rule state independently on both sides. The existing ambiguous-owner test covers creation only.

### Majors

- **The access tree drops scopes whose access is entirely inherited** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Html/AccessTreeSection.cs:120`
  `WriteScope` descends into children without direct assignments only when the current scope either has assignments somewhere below it or is a root, and then caps the children shown. After a role moves from a resource group to its subscription, a sibling resource group with no assignments can appear while its sole VM is omitted, even when the VM's ID is readable and the code has already built its scope. The access table lists assignments and cannot recover that missing scope. Render inherited-only descendants and add a test that asserts the expected scope list before checking the identity highlights.
- **Role display names are used as permission identities** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Access/AccessPlan.cs:173`
  When role resolution returns a name, `AccessPlan.Role` discards the known role definition ID from the comparison key. Two distinct definitions with the same mapped label then compare equal. A same-scope replacement can collapse the lost and gained grants into one entry, and `Covered` can use the unrelated old definition to suppress a review note. Keep the canonical definition ID as the comparison key when it is available and use the label for display.
- **Nested service tags produce overlapping traffic rows** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Traffic/Slices.cs:85`
  The address partition creates one complete row per named service tag. A matrix with rules for `Storage` and `Storage.WestUS` therefore includes the regional addresses in both rows. `Slice.OfTag` already recognizes that containment when it evaluates the rules, but neither the partition nor the row label subtracts the regional slice from the broader one. This violates the explicit disjoint-row requirement. Add a case with nested tags and different decisions, and represent the broader tag's remainder explicitly.
- **The TCP popover can misidentify why a verdict is uncertain** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Html/TrafficPopovers.cs:81`
  A fully matching TCP rule with a sensitive or unknown `access` value becomes `Verdict.Rule`, with a null decision and potentially no `Maybe` rules. The popover treats that combination as proof of the ICMPv6 special case and gives an unrelated explanation. Carry the cause of uncertainty into the explanation and assert the deciding rule's unreadable access reason in `HiddenValue_IsNotCertain`.
- **The committed HTML example predates both new views** — `artifacts/comprehensive-demo.html:1`
  The comprehensive demo identifies its generator as `2c7269b` and contains neither the traffic matrix nor the access tree. The updated snapshot for the same demo contains both. Regenerate the committed example so it satisfies the documentation criterion and reflects the implementation under review.

## Decision

`VERDICT: REWORK`
