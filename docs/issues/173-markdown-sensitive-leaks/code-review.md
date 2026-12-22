# Code Review: 173-markdown-sensitive-leaks

**Reviewer:** codex (gpt-6.2-sol) · **Base:** `origin/main` · **Date:** 2026-12-22

## Summary

The original leak examples have fixes, but the Markdown report can still disclose sensitive data without `--show-sensitive`. Static review found remaining paths through firewall rule cells, renamed blocks and variables, drift, merged child rows, and attribute labels. The examples below use synthetic values and were traced through the code.

## Verification Results

The Developer recorded 3,766 passing tests and zero failures in round two, a Release build with zero warnings, clean formatting, and byte comparisons across five modes. Round one recorded 24 of 34 regression tests failing against main, 95.60% line coverage, 87.38% branch coverage, and 20 passing Docker tests. The protocol records no round-two coverage or Docker result and no Markdown lint result. `git diff --check origin/main...HEAD` passed. This read-only review did not run the suite or modify the review file or work protocol.

## Specification Compliance

Analysis items 1, 4, 5, 7, and 8 map to `SensitivePlanMarks`, `SensitiveListPairing`, and `SensitiveMarkSharing`. `MovedValueInvariantTests`, `MovedValueSensitivityTests`, and `SecretsPlanSensitivityTests` cover ordinary reorders, firewall headings, NSG and application rules, and a simple rename. `ReviewCaseSensitivityTests` adds the original unnamed move-and-edit, flag rename, and NSG scalar-to-plural cases. The mixed tuple, case-distinct rules, and rename with a sibling edit still lack working safeguards and regressions. Items 2 and 3 map to both condition inputs and `ConditionSectionBuilder`, with coverage for populated and null-side versions. The version-only test covers masking but misses the verdict. Item 6 maps to `AzureDevOpsSecretRows` and the provider variable-pair factories, with targeted Large values tests for both resource types and regressions for the original rename cases. The `secret_value` transition is uncovered. Item 9 maps to `BuildOutputModels` and `Output_MarkedInOneState_IsHidden`. Items 10 and 11 map to `SensitivePlanMarks`, `SensitivePriorState`, and `DriftJson`, with tests for continuous drift, the prior-state name, deletion followed by recreation, and the original managed-child note. Nested absence, prior-state-only marks, and the inline-to-managed transition remain uncovered. The style guide now documents ABAC masking. The two recorded masking decisions were preserved in the review criteria.

## What I Tried To Break

Traced reorders, case-distinct names, renames with sibling edits, mixed tuples, empty and null states, whole-set and per-field marks, variable storage transitions, merged routes, and both directions of drift and state lookup. Checked raw and masked rendering paths for summaries, headings, Large values, outputs, identifier resolution, replacement and plan-input references, findings, and debug output. Checked that generic scalar rows compare raw values before masking, which preserves changed rows. The ABAC version-only edit still has the wrong verdict. Reviewed structured paths and parser error handling statically, and traced repeated work on large duplicate lists. The UAT gate reports UAT required.

## Issues Found

### Blockers

- **A firewall rule can inherit the mark of a different rule** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveListElement.cs:70`
  For an `azurerm_firewall_policy_rule_collection_group` update use `before={"network_rule_collection":[{"name":"c","priority":100,"action":"Allow","rule":[{"name":"a","description":"public-old"},{"name":"A","description":"secret-old"}]}]}`, `after={"network_rule_collection":[{"name":"c","priority":100,"action":"Allow","rule":[{"name":"A","description":"secret-new"},{"name":"a","description":"public-new"}]}]}`, `before_sensitive={"network_rule_collection":[{"rule":[{}, {"description":true}]}]}`, `after_sensitive={}`. The sharing pass folds both names into one key and pairs before `a` with after `A` because both are unmarked. It then transfers the mark from before `A` to after `a`. The firewall view matches names ordinally and reads each side's marks, so `A` exposes `secret-new` while `a` loses `public-new`. The generic named-list renderer also inherits the unnecessary mark on `a`.
- **A renamed block exposes a marked flag when another field changes** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveListPairing.cs:34`
  For a generic update use `before={"items":[{"name":"old","enabled":true,"size":1}]}`, `after={"items":[{"name":"new","enabled":true,"size":2}]}`, `before_sensitive={"items":[{"enabled":true}]}`, `after_sensitive={}`. The edited size prevents a content-without-name match. Named leftovers are then removed from the fallback, and the moved-value scan skips Boolean fields. The added `new` block prints `enabled = true`. The existing regression passes because its only edit is the name.
- **A marked scalar can reappear when it moves within a mixed tuple** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveListElement.cs:43`
  For a generic update use `before={"items":["secret-marker",{"label":"public"}]}`, `after={"items":[{"label":"public"},"secret-marker"]}`, `before_sensitive={"items":[true,{}]}`, `after_sensitive={}`. The sharing pass reads only the object, and the report renders this mixed tuple by index. The row at `items[1]` prints `secret-marker`. The plain-list exception covers collections of primitive entries. The object in this tuple puts it on the indexed-row path.
- **A renamed Azure DevOps variable can expose its old secret_value** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/AzureDevOpsVariablePairs.cs:26`
  For an `azuredevops_variable_group` update use `before={"name":"vg","secret_variable":[{"name":"OLD","secret_value":"secret-marker"}],"variable":[]}`, `after={"name":"vg","secret_variable":[],"variable":[{"name":"NEW","value":"secret-marker"}]}`, `before_sensitive={"secret_variable":true,"variable":true}`, `after_sensitive={"secret_variable":true,"variable":true}`. The extractor keeps `SecretValue` separately, but rename matching only looks at `Value`. The removed variable therefore cannot contribute the secret to the match, and the added `NEW` row prints it. The recorded whole-set exception does not cover the value from `secret_variable`.
- **Drift exposes a secret when an optional block is removed and restored** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveMarkSharing.cs:29`
  Use `--drift all` for one generic resource address. In `resource_drift`, use update with `before={"credentials":{"token":"secret-marker"}}`, `after={"credentials":null}`, `before_sensitive={}`, `after_sensitive={}`. In `resource_changes`, use update with `before={"credentials":null}`, `after={"credentials":{"token":"secret-marker"}}`, `before_sensitive={}`, `after_sensitive={"credentials":{"token":true}}`. The resource exists throughout, so the timeline retains the two intermediate states. Sharing stops at the null block because its mark is on a descendant, and the drift deletion prints the token. The existing recreate regression covers absence of the entire resource.
- **A mark found only in prior_state does not protect drift** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitivePlanMarks.cs:55`
  Use `--drift all` with a drift-only `foo_thing.example` update: `before={"token":"old"}`, `after={"token":"secret-marker"}`, `before_sensitive={}`, `after_sensitive={}`. In `prior_state`, give the same address `values={"token":"secret-marker"}` and `sensitive_values={"token":true}`. The pass copies marks from changes into prior state, and the drift stage renders the unmarked change independently. The drift row prints `secret-marker` even though the refreshed copy of the same state marks it.
- **A route moved from an inline block to a managed child exposes its next hop** — `src/Oocx.TfPlan2Md/MarkdownGeneration/ReportModelBuilder.ParentChildMerging.cs:230`
  For `azurerm_route_table.t`, use update with `before={"name":"t","route":[{"name":"r","address_prefix":"10.20.0.0/16","next_hop_type":"VirtualAppliance","next_hop_in_ip_address":"10.0.0.9"}]}`, `after={"name":"t","route":[]}`, `before_sensitive={"route":[{"next_hop_in_ip_address":true}]}`, `after_sensitive={}`. For `azurerm_route.r`, use create with `before=null`, `after={"name":"r","route_table_name":"t","address_prefix":"10.20.0.0/16","next_hop_type":"VirtualAppliance","next_hop_in_ip_address":"10.0.0.9"}`, `before_sensitive=false`, `after_sensitive={}`. The grouped table puts the masked inline removal beside the unmasked managed addition for the same route. The merge can identify the parent and route, but it concatenates the independently formatted rows.
- **Dynamic keys escape whole-map masking through labels** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Stages/ResourceChangeStage.cs:434`
  For a generic update use `before={"credentials":{}}`, `after={"credentials":{"secret-key-marker":"value"}}`, `before_sensitive={}`, `after_sensitive={"credentials":true}`. The value cell is masked, but the attribute label includes the raw key `secret-key-marker` from the marked map. Adding `relevant_attributes=[{"resource":"foo_thing.example","attribute":["credentials","secret-key-marker"]}]` for that same address repeats the key under Other plan inputs, which formats the supplied path without consulting sensitivity.

### Majors

- **An ABAC version-only change is still labelled unchanged** — `src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/ConditionSectionBuilder.cs:104`
  With `ChangedConditionVersion.json`, the heading correctly masks both versions and shows an arrow, but `BuildUpdate` returns `UnchangedVerdict` when only the version changed. The regression checks for the arrow and never checks the verdict. The style guide shows a changed verdict for a version edit.
- **Ambiguous pairing still repeats work quadratically** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveListPairing.cs:77`
  Use one before block named `dup` with a marked `token` and a list of N strings. Put N small unmarked blocks named `dup` on the after side. The input grows linearly, but each after block pairs with the same large before block. `SensitiveAttributeMoves` and `SensitiveMovedValues` walk its list once per pair. The recorded 5,000-rule timing does not cover this shape.
- **The report-wide assertions can miss a dropped section** — `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Sensitivity/SecretsPlanSensitivityTests.cs:37`
  The secrets matrix checks marker absence, one placeholder anywhere in the report, and the total count of resource headings. A renderer can omit a sensitive row or its whole section while the resource heading and another placeholder remain. Assert the expected masked row and a public control within each affected resource's own details block.
- **The UAT fixtures omit changed output paths** — `docs/issues/173-markdown-sensitive-leaks/uat-plan.json:4`
  Both UAT artifacts now exist. The input exercises variable groups and generic drift, but has no build definition, Terraform output change, or prior-state managed-child drift example. These are separate rendering paths changed by the branch. The version headers and the pending UAT execution are outside this finding.

### Minors

- **Release notes were committed before release review** — `docs/issues/173-markdown-sensitive-leaks/release-notes.md:1`
  The first-round process finding remains open. The branch includes the Release Manager's release notes while code review and UAT are pending.

## Decision

`VERDICT: REWORK`
