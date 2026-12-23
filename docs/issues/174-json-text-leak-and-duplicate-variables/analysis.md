# Issue: secrets in AzApi JSON text are shown, and variables with the same name crash the report

Both bugs were reproduced on this branch at `772e980f` (1.54.3). They block 2.0.0-beta.1.
Line numbers refer to that commit; paths are relative to `src/Oocx.TfPlan2Md/`.

## Problem Description

### Bug 1: an unchanged secret in JSON text is shown

The `body` of an `azapi_resource` or `azapi_update_resource` is JSON text (`jsonencode`). The plan marks it only in
`after_sensitive` (`{"body": true}`), and another value in the body changes. Secrets that did not change are then shown:

| # | Where | What is shown |
|---|-------|---------------|
| 1 | Body table, "Before" column | The unchanged secret |
| 2 | Condition section of a role assignment | The unchanged condition and its GUIDs. It needs no option: a changed `description` and `conditionVersion` are enough. `--show-unchanged-values` and `--debug` show it too |
| 3 | Drift section (found in this analysis) | The whole old JSON text, including the secret, when the drift has the same states and marks |

Expected is the rule of item 173: a value is hidden in the state that marks it, a mark added to an unchanged value hides
both sides, and a public value stays visible. In the body table, `pin` = `OPEN-OLD` must therefore stay visible.

### Bug 2: variables with the same name end the run

An `azuredevops_variable_group` or `azuredevops_build_definition` whose before state has two variables with the same name
ends with `Unexpected error: Argument_AddingDuplicateWithKey, dup` and writes no report. Names that differ only in case
(`Dup`, `dup`) crash too. Release 1.54.2 is reported to crash as well; this was not run again.

Expected is a report that shows every variable and no secret value.

## Steps to Reproduce

`dotnet run --project src/Oocx.TfPlan2Md -- <plan>` with these resource changes (action `update`, `after_unknown: {}`):

1. `azapi_resource`, `before_sensitive: {}`, `after_sensitive: {"body": true}`
   - before `body`: `"{\"properties\":{\"password\":\"SENTINEL-SAME\",\"pin\":\"OPEN-OLD\"}}"`
   - after `body`: the same with `pin` = `SENTINEL-NEW`
   - Result: `| password | SENTINEL-SAME | (sensitive) |`
2. As 1, type `Microsoft.Authorization/roleAssignments@2022-04-01`, with an unchanged `properties.condition` that contains
   a GUID, and a changed `conditionVersion` and `description`. Result: the raw condition and the GUID table are shown.
3. As 1, with the same entry also in `resource_drift`. Result: the drift summary shows the whole old text.
4. `azuredevops_variable_group`, no marks
   - before `variable`: `dup` = `SENTINEL-old` (`is_secret: true`), `dup` = `OPEN-x`
   - after `variable`: `dup` = `OPEN-new`, `dup` = `OPEN-x` (both `is_secret: false`)
5. `azuredevops_build_definition` with the variables `Dup` and `dup` in both states.

## Root Cause

### Bug 1 (verified)

`SensitivePlanMarks.Share` runs once before every view (`MarkdownGeneration/ReportModelBuilder.Build.cs:30`). It hides an
old value when a newer state marks an equal value in the same attribute. `SensitiveSameValue.Visit` does not look into
JSON text: a string is one value. The two texts differ, so no mark is added to the before state.

The AzApi views parse the text later, each on its own, and use the unshared marks:

- `AzApiBodyRenderPlanner.Compare` (`Providers/AzApi/Helpers/AzApiBodyRenderPlanner.Helpers.cs:112`)
- `AzApiRoleAssignmentConditionInput.ReadSide` (`Providers/AzApi/Helpers/AzApiRoleAssignmentConditionInput.cs`)

The drift section shows the text as one value and has no mark for it either.

### Bug 2 (verified)

`ToDictionary` by name with `OrdinalIgnoreCase` on the before variables throws for a repeated name:

- `Providers/AzureDevOps/Models/AzureDevOpsVariableSummary.cs:120`
- `Providers/AzureDevOps/Models/BuildDefinitionChangeBuilders.cs:78` and `:101`
- `Providers/AzureDevOps/Models/VariableGroupChangeBuilders.cs:78` and `:101`

`BuildAdded` and `BuildRemoved` use name sets. They do not crash, but they would lose a variable when the number of
variables with one name changes.

## Suggested Fix Approach

### Bug 1

Share the marks once, in the `SensitivePlanMarks` step, instead of in each view:

1. For the `body` of AzApi resources, compare the parsed form when the value is JSON text that holds an object. Handle text
   on one side and an object on the other (azapi 1.x to 2.x). Drift and planned change go through the same step.
2. Write the new marks as a tree below `body`. Both AzApi views already read such a tree, so they need no change.
3. **Do not miss this:** views that show the text as one value look only at the path itself and its parents
   (`SensitivityHelper.IsSensitiveAttribute`). A mark below a string does not hide the string there. These views must hide
   the whole text when it contains a mark. This is what fixes the drift section.

`AzApiJsonTextExpander.Marks` on `origin/feature/171-html-output` solves the same problem for HTML, but per view and after
parsing. The 2.0 branch can drop it once this fix is merged there.

### Bug 2

Pair the variables once, in one helper that all five places and the added and removed rows use. Within one name (ignoring
case), pair in this order:

1. variables that are equal, with the exact name first;
2. the remaining ones with the exact name, in list order;
3. the remaining ones that differ only in case, in list order.

What is left over is added or removed. Names that occur once behave as today. Every row must take `is_secret` and the
marks from its own variable on each side, not from a lookup by name.

`AzureDevOpsSecretRows` matches secrets by name. With repeated names it can hide a public value of the same name in the
attribute rows. That is the safe direction and needs no change here.

### Not in scope

Issue 724 lists the open findings of item 173. JSON text in other resource types is an open question in `state.json`.

## Related Tests

No test had JSON text with a mark on one side only. The tests of item 173 use object bodies, and the JSON text tests of
feature 028 have no marks. No test had two variables with the same name. Write these first, so that they fail:

| Test class (`src/tests/Oocx.TfPlan2Md.TUnit/`) | Cases |
|------------|-------|
| `MarkdownGeneration/Sensitivity/ProviderSensitivityTests.cs`, plans in `TestData/Sensitivity/` | Body table: `password` hidden on both sides, `OPEN-OLD` visible; mark removed instead of added; text to object; `azapi_update_resource`; `--show-sensitive` shows everything |
| The same | Condition section: no condition and no GUID, by default, with `--show-unchanged-values` and in `--debug` output |
| `MarkdownGeneration/Sensitivity/PlanWideSensitivityTests.cs` | Drift: the old text is hidden, with marks in the drift or only in the planned change |
| `Providers/AzureDevOps/AzureDevOpsVariableGroupTests.cs` and the build definition tests | Same name twice, and names that differ in case: every variable has its row; one more or one fewer of a name; secret and public with the same name; summary line; unchanged rows |

The tests `AzApiJsonText_*` on `origin/feature/171-html-output` can serve as a model.
