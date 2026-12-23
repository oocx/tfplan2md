# Code Review: 173-markdown-sensitive-leaks

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `origin/main` · **Date:** 2026-12-23

## Summary

The third-round fixes cover the prior review’s original examples, but Markdown can still disclose sensitive values without `--show-sensitive`. Static tracing found disclosures when tuple shape changes, a block and its attribute are renamed together, an existing Azure DevOps variable takes over a secret, and a sensitive route name appears through the parent resource.

## Verification Results

The round-three Developer entry records 3,774 passing tests, zero failures, unchanged output for existing fixtures in five modes, and 3.9 seconds for 20,000 same-name blocks versus 2.1 seconds on main. Earlier rounds record 24 of 34 regression tests failing against main, 95.60% line coverage, 87.38% branch coverage, 20 passing Docker tests, a warning-free Release build, and clean formatting. The final source revision has no recorded coverage, Docker result or explicit skip, build, format, or Markdown lint result. `git diff --check origin/main...HEAD` passed. The review was read-only, so the test suite and the leak examples were not executed and the review file and work protocol were left untouched.

## Specification Compliance

Analysis items 1, 4, 5, 7, and 8 map to `SensitivePlanMarks`, `SensitiveListPairing`, and `SensitiveMarkSharing`. `MovedValueInvariantTests`, `MovedValueSensitivityTests`, and `ReviewCaseSensitivityTests` cover ordinary reorders, firewall headings, case-distinct rules, mixed tuples that retain an object on both sides, and renames with sibling edits. The tuple shape transition and simultaneous attribute and block rename lack working protection and regressions. Items 2 and 3 map to the AzAPI and AzureRM condition inputs and `ConditionSectionBuilder`. The sensitivity matrix, `RoleAssignment_ConditionVersionMarkedInOneState_IsHidden`, and the removed- and changed-version fixtures cover heading masking. Item 6 maps to `AzureDevOpsSecretRows` and `RenamedSecretVariables`, with Large values tests for both resource types and a `secret_value` rename fixture. The transfer to an existing variable remains uncovered. Item 9 maps to `BuildOutputModels` and `Output_MarkedInOneState_IsHidden`. Items 10 and 11 map to `SensitivePlanMarks`, `SensitivePriorMarks`, `SensitivePriorState`, and `DriftJson`, with tests for continuous drift, deleted and recreated resources, removed and restored blocks, prior-state-only marks, and the managed-child annotation. `SensitiveChildRows` has route next-hop tests in both masking directions. A sensitive child name still escapes through child merging and matched drift, with no regression for either path. The earlier dynamic-map-key disclosure and ABAC version-only verdict remain documented follow-ups. The two recorded masking decisions are preserved. The expanded UAT input contains the previously missing build definition, output, managed-child drift, and route migration cases. UAT is required and follows review.

## What I Tried To Break

Traced case-distinct names, reordered rules, renames, mixed and empty collections, null blocks, prior-state-only marks, resource recreation, inline and separate children, and matched drift. Followed values into summaries, headings, Large values, outputs, identifier legends, replacement and plan-input paths, findings, and debug output. Checked that generic scalar rows compare unmasked values before deciding whether a change is unchanged. Found a new case where child merging replaces a public cell with another row’s text. The duplicate-name pairing no longer creates the prior cross-product, but the timing leaves wide objects and unique-name lists untested.

## Issues Found

### Blockers

- **A marked tuple entry becomes visible when the other side contains only scalars** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveListElement.cs:49`
  Minimal `terraform_data.example` update: `before={"input":{"items":["secret-marker",{"label":"public"}]}}, after={"input":{"items":["public","secret-marker"]}}, before_sensitive={"input":{"items":[true,{}]}}, after_sensitive={}`. Terraform can produce this by applying the first tuple with `sensitive("secret-marker")` on its first entry and then changing `input` to the second tuple. `ReadAll` discards every element of the scalar-only side, so the mark cannot reach index 1. `PrimitiveCollectionDiffer` requires both sides to be primitive for compact rendering. The indexed row at `input.items[1]` therefore prints `secret-marker`. The existing mixed-tuple test keeps an object on both sides.
- **Renaming a block and its sensitive attribute together exposes the value** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveMovedValues.cs:26`
  Minimal `terraform_data.example` update: `before={"input":{"items":[{"name":"old","token":"secret-marker"}]}}, after={"input":{"items":[{"name":"new","credential":"secret-marker"}]}}, before_sensitive={"input":{"items":[{"token":true}]}}, after_sensitive={}`. Terraform accepts both input objects and can mark the original `token` with `sensitive()`. The elements fail both the name and content match and are excluded from positional pairing. The moved-value scan requires the same relative attribute path, so `.token` cannot match `.credential`. The name-matched Markdown renders the added `new` block with the raw credential. Add a regression that combines the two moves.
- **An existing Azure DevOps variable can expose a retired variable’s secret** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/RenamedSecretVariables.cs:33`
  Minimal `azuredevops_variable_group.example` update: `before={"name":"vg","variable":[{"name":"OLD","is_secret":true,"secret_value":"secret-marker"},{"name":"PUBLIC","value":"old"}]}, after={"name":"vg","variable":[{"name":"PUBLIC","value":"secret-marker"}]}, before_sensitive={"variable":true}, after_sensitive={"variable":true}`. This uses the provider’s regular secret variable block and whole-set mark. `RenamedSecretVariables` considers only names that disappear or appear, so `PUBLIC` is excluded as a destination. Its modified row prints the retired secret as the new value. The whole-set decision can be preserved by sharing the mark when a matched variable actually changes to the retired secret.
- **Child merging misses a route when the route name itself is sensitive** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveChildRows.cs:40`
  Minimal changes for an inline-to-separate migration. `azurerm_route_table.t` update: `before={"name":"t","route":[{"name":"secret-route","address_prefix":"10.20.0.0/16","next_hop_type":"VnetLocal"}]}, after={"name":"t","route":[]}, before_sensitive={}, after_sensitive={}`. `azurerm_route.r` create: `before=null, after={"name":"secret-route","route_table_name":"t","address_prefix":"10.20.0.0/16","next_hop_type":"VnetLocal"}, before_sensitive=false, after_sensitive={"name":true}`. Terraform can mark the standalone `name` argument through `sensitive()`. The separate row has a masked name and is excluded from the lookup, so the inline removal still prints `secret-route`. Pair the rows by their raw identity internally and carry sensitivity separately from display text.
- **Matched drift repeats the sensitive name of a managed route** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Drift/ObjectCollectionClassifier.cs:86`
  With `--drift all`, use an `azurerm_route_table.t` drift update: `before={"name":"t","resource_group_name":"rg","route":[]}, after={"name":"t","resource_group_name":"rg","route":[{"name":"secret-route","address_prefix":"10.20.0.0/16","next_hop_type":"VnetLocal"}]}, before_sensitive={}, after_sensitive={}`. In `prior_state`, include `azurerm_route.r` with `values={"name":"secret-route","route_table_name":"t","resource_group_name":"rg","address_prefix":"10.20.0.0/16","next_hop_type":"VnetLocal"}` and `sensitive_values={"name":true}`. A targeted apply of a standalone route with a sensitive `name` can leave the table state stale until the next refresh. The classifier finds the child, then retains the unmarked name from the parent read-back. The matched drift summary prints `secret-route` even though the child’s state marks it. The existing managed-child regression covers the value in the discrepancy annotation.

### Majors

- **Literal placeholder text replaces public data in merged child rows** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveChildRows.cs:73`
  Move an inline NSG rule `web` whose public description is `handles (sensitive) traffic` to a separate rule with the same name and public description `public replacement`. With empty sensitivity maps, `IsHidden` treats the first description as masked and `Hide` copies that entire cell into the new rule. The report loses `public replacement` and shows the old description on both rows. Merging also runs with `--show-sensitive`. Use masking metadata to decide which cells to redact.
- **Mark sharing scans wide JSON objects once per key** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveMarkSharing.cs:60`
  `ShareObjects` enumerates the distinct names and then performs two linear JSON property lookups for each name. A list containing a marked block with a map of N keys adds O(N²) work inside the new pass. The recorded benchmark uses many small duplicate-name blocks and misses this shape. Index each side’s properties once and check scaling with one wide map inside a list.
- **The renderer matrix can pass when a resource loses its sensitive rows** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Sensitivity/SecretsPlanSensitivityTests.cs:37`
  Marker absence, one report-wide placeholder, and an unchanged count of resource headings can all pass if one provider drops its affected table or heading. The individual regressions cover selected rows in their default render path. In the matrix, assert the expected masked row and a public control within each affected resource’s own details section.
- **The final Developer entry lacks Docker and coverage evidence** — `docs/issues/173-markdown-sensitive-leaks/work-protocol.md:55`
  Round three changes the rendering source and fixtures. Its entry needs a Docker result or an explicit `NOT RUN LOCALLY` reason because the full-suite count can include Docker-category tests that returned early. The recorded coverage, build, and format results also predate the final source revision.

### Minors

- **Release notes were committed before the release stage** — `docs/issues/173-markdown-sensitive-leaks/release-notes.md:1`
  The Developer’s rationale explains why the eventual pull request needs release notes. The review procedure assigns that artifact to the Release Manager, and review and UAT are still pending.

## Decision

`VERDICT: REWORK`
