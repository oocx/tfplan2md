# Code Review: 173-markdown-sensitive-leaks

**Reviewer:** Codex (gpt-6.2-sol) · **Base:** `origin/main` · **Date:** 2026-12-23

## Summary

The branch improves per-state masking, but the ABAC renderer still exposes GUIDs from a masked condition. The same-value pass also exposes some older values that become sensitive and masks public values at unrelated paths. I reviewed the diff against the Maintainer’s December 23 rule.

## Verification Results

The Developer recorded 3,804 passing tests at 0391a5d0, including 20 Docker tests, with 95.60% line coverage, 87.44% branch coverage, a zero-warning Release build, clean formatting, and byte-identical reports for plans without sensitive values in five modes. The initial regression batch had 24 failures against main. I did not run the test suite or Terraform in the read-only review. Git diff whitespace checks passed. Markdown lint passed for the changed generated reports and work-item Markdown. The four changed global docs had the same lint findings as origin/main. The UAT gate reports REQUIRED, and the changed demo reports and UAT Markdown identify 0391a5d, the last source commit. I did not write review files or append the work protocol.

## Specification Compliance

Per-state masking in generic rows, MaskedStates, and the provider views is exercised by MovedValueSensitivityTests and MovedValueInvariantTests. The invariant tests use string leaves and skip primitive list entries. The old-value rule is implemented by SensitivePlanMarks and SensitiveSameValue and exercised by SensitiveSameValueTests, but lacks the required boolean and structured-key cases, and its duplicate test currently expects the conflicting behavior. Condition heading and raw text masking are exercised by the role-assignment tests, which use marker strings without a GUID and miss the reference-table leak. Azure DevOps Large values and secret-only build changes are exercised by MovedValueSensitivityTests and ReviewCaseSensitivityTests. The existing secret-variable-removal test expects the exposed name. PlanWideSensitivityTests exercises the selected state for root outputs, drift masking, and drift identity names. ReviewCaseSensitivityTests exercises merged routes, group members, and classified drift, but does not require the older differing public route value to remain visible. SecretsPlanSensitivityTests covers per-resource output across rendering modes and the show-sensitive option for its fixtures.

## What I Tried To Break

I traced positional and name-matched rows through NSG and firewall views, AzApi and Microsoft Graph, Azure DevOps variables and Large values, merged children, drift, summaries, identifier tables, and root outputs. I checked reordered lists, duplicate values, booleans, empty collections, dotted map keys, and one-sided condition marks. Replacement reasons and Other plan inputs consume paths. The ABAC resolver can send GUIDs from masked text to both the Referenced IDs table and resolution diagnostics. I inspected the large-list traversals and the recorded child-matching benchmark. I did not independently verify malformed input handling or runtime.

## Issues Found

### Blockers

- **Masked ABAC conditions expose their GUIDs in Referenced IDs** — `src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/ConditionSectionBuilder.cs:57`
  ConditionSectionBuilder resolves references from both raw texts before choosing the visible side. The raw-condition section then prints GUIDs collected from the masked side, and failed role or principal lookups can also put them in debug output. Minimal azurerm_role_assignment update, with other fields unchanged: before={"condition":"@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7b93efb6-c293-44a7-a598-2cc53a884eee}","condition_version":"2.0"}, after={"condition":"@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {2a2b9908-6ea1-4ae2-8e65-a410df84e7d1}","condition_version":"2.0"}, before_sensitive={"condition":true}, after_sensitive={}. A sensitive condition expression can produce this shape. Resolve references only from the condition sides that can render, and assert the hidden GUID is absent from both the resource block and debug output.
- **A public duplicate in the new state exposes the older sensitive occurrence** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveSameValue.cs:38`
  A public match in the newer state cancels propagation for every older occurrence at that path. Minimal terraform_data update: before={"input":{"items":[{"name":"a","token":"x"}]}}, after={"input":{"items":[{"name":"b","token":"x"},{"name":"c","token":"x"}]}}, before_sensitive={}, after_sensitive={"input":{"items":[{"token":true},{}]}}. Terraform can produce this tuple by using sensitive("x") in b and the plain string in c. The removed a row exposes x. The older occurrence must be hidden because the newer state marks the same value at input.items[].token. The new c row remains public. Assert all three rows separately.
- **An old boolean remains visible when the new tuple marks it** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveSameValue.cs:73`
  The same-value pass skips booleans entirely. Minimal terraform_data update: before={"input":[true]}, after={"input":[false,true]}, before_sensitive={}, after_sensitive={"input":[false,true]}. Terraform can produce the after tuple from [false, sensitive(true)]. The collection compares the old visible true with the new masked entry and prints true as a removal. The older true must be masked at the same attribute path with list positions ignored. The public false must stay visible.
- **A dotted key can cause a different public attribute to be masked** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveSameValue.cs:61`
  The same-value pass builds paths by joining raw property names with dots, so a literal key and a nested path can collide. Minimal terraform_data update: before={"input":{"a.b":"shared","a":{"b":"old"}}}, after={"input":{"a.b":"changed","a":{"b":"shared"}}}, before_sensitive={}, after_sensitive={"input":{"a":{"b":true}}}. Terraform object expressions support both keys. The old literal a.b value is masked because the newer nested a.b value is marked. Match structured path segments and discard only array indices.
- **APIM named values override explicit Terraform sensitivity** — `src/Oocx.TfPlan2Md/Providers/AzureRM/Models/AzureRMApimNamedValueFactory.cs:78`
  The APIM factory restores the raw value whenever secret is false, even if Terraform explicitly marks the value. Minimal azurerm_api_management_named_value update, with other fields unchanged: before={"secret":false,"value":"old"}, after={"secret":false,"value":"new"}, before_sensitive={"value":true}, after_sensitive={"value":true}. A value supplied by a sensitive expression can have this shape with secret=false. Both texts reach the report and a long one can reach Large values. The analysis and an existing test explicitly retain this override, which conflicts with the December 23 rule for values Terraform marks.
- **A marked Azure DevOps secret_variable set exposes secret variable names** — `src/Oocx.TfPlan2Md/Providers/AzureDevOps/Models/VariableSensitivity.cs:52`
  ElementMarks discards a whole-set mark for both variable and secret_variable. Minimal azuredevops_variable_group update: before={"secret_variable":[{"name":"private-name","value":"old-secret"}]}, after={"secret_variable":[]}, before_sensitive={"secret_variable":true}, after_sensitive={"secret_variable":true}. The repository’s secret-variable-removal plan fixture has this mark shape, and its test explicitly expects the removed name in the summary. The name also reaches the variable table. The D2 exception preserves non-secret variables under the whole variable set mark. Preserve that exception while honoring a whole secret_variable set mark for the name and other fields.

### Majors

- **A marked collection masks an empty public collection on the other side** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Stages/ResourceChangeStage.CollectionSensitivity.cs:56`
  ReadSensitivity treats zero entries as absence, then copies the opposite side’s mask. Minimal terraform_data update: before={"input":["old-secret"]}, after={"input":[]}, before_sensitive={"input":true}, after_sensitive={}. Both cells display (sensitive). The new state explicitly contains a public empty tuple, which should display as []. Test the reverse transition as well.
- **The UAT plan omits changed rendering paths** — `docs/issues/173-markdown-sensitive-leaks/uat-plan.json:1`
  The UAT plan covers route values, but has no Microsoft Graph resource, APIM named value, or group member. The ABAC example marks a version and does not exercise a GUID in a one-sided sensitive condition. Add the ABAC minimal update above and representative per-state cases for the omitted renderers before UAT.
- **The branch includes unrelated agent model changes** — `.agents/tiers.json:8`
  Commit a90229cc changes the Codex model tiers and both agent-runtime skill copies. This is separate from the renderer fix and violates the review’s branch-scope requirement. No plan is needed to reproduce this finding.

### Minors

- **Classified route drift hides public values that differ from the managed secret** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Drift/ObjectCollectionClassifier.cs:160`
  The classifier masks both inline values whenever the refreshed managed child marks the property, without comparing values. Minimal constructed route-table drift: before={"name":"t","resource_group_name":"rg","route":[{"name":"r","next_hop_in_ip_address":"10.0.0.1"}]}, after={"name":"t","resource_group_name":"rg","route":[{"name":"r","next_hop_in_ip_address":"10.0.0.2"}]}, before_sensitive={}, after_sensitive={}. Add a refreshed azurerm_route for t/r in rg with next_hop_in_ip_address=10.0.0.2 and sensitive_values={"next_hop_in_ip_address":true}. The classifier masks the old public .1 as well as .2. Keep the public .1 visible. I traced this using the shape of the existing synthetic drift fixture.
- **The style guide still describes a sensitivity-only change as a removal and addition** — `docs/report-style-guide.md:261`
  Minimal terraform_data update: before={"input":{"items":["x"],"revision":1}}, after={"input":{"items":["x"],"revision":2}}, before_sensitive={}, after_sensitive={"input":{"items":[true]}}. The revised rule masks the matching old x before comparison, so the collection has no changed row by default. Update the style guide to match the issue analysis and close the superseded plain-list question in state.json.

### Suggestions

- **Remove helpers left unused by the revised masking logic** — `src/Oocx.TfPlan2Md/MarkdownGeneration/Helpers/SensitiveMarkNode.cs:84`
  SensitiveMarkNode.Signature and FirewallPolicyOtherAttributeChanges.SubtreeRows have no callers outside their own recursion. No plan invokes either helper.

## Decision

`VERDICT: REWORK`
