# Issue: markdown reports show sensitive values when list elements move and in some headings and sections

## Problem Description

`tfplan2md` 1.54.2 shows some values in the markdown report that must be hidden without `--show-sensitive`. All cases
below were reproduced on `main` at `994ddec7` with synthetic plans whose sensitive values contain a marker text.

| # | Where | What was shown | Since |
|---|-------|----------------|-------|
| 1 | AzApi body, list of objects that changes its order | A value marked only at its old (or new) position | 1.50.0 for lists matched by name; earlier for lists compared by position |
| 2 | `Condition (ABAC v…)` of an AzApi role assignment | A sensitive condition version | 1.51.0 |
| 3 | The same for `azurerm_role_assignment` | A sensitive `condition_version` | 1.51.0 |
| 4 | Firewall policy rule collection groups | A field of a rule that moves | 1.50.0 |
| 5 | The same, heading of a moved rule collection | The action, masked on one side only | 1.50.0 |
| 6 | `azuredevops_variable_group`, `azuredevops_build_definition` | The value of an `is_secret` variable in "Large values", while the table hides it | 1.52.0 |
| 7 | Every view with lists: network security groups, route tables, virtual networks, storage accounts, private endpoints, msgraph bodies, generic resources | As 1, found by the audit | as 1 |
| 8 | List elements that are renamed | The value that was hidden under the old name | as 1 |
| 10 | Drift section | A value that the planned change marks as sensitive, in the older states | with the drift section |
| 11 | Drift section, name of the resource | A name that the change or the drift marks, taken from the unmarked prior state | 1.54.0 |

The code review found more cases of the same kind, which are fixed as well:

- a condition version whose mark is on the side without a version;
- the drift of a deleted resource that the plan creates again, and of an optional block that the plan restores;
- a value that only the prior state marks;
- an old public copy of a value that the plan makes sensitive, in another block, list position or pipeline variable;
- a name, member id or value of a child, such as a route or a group member, that only one of its two forms marks: a block
  or member in its parent, and a resource of its own. This includes the drift section of the parent.

"Since" is the first release with the code that causes the leak, found in the git history. Only 1.54.2 was run.

Leak 6 needs a plan that marks no variable. The Azure DevOps provider marks the whole `variable` set as sensitive, and
with that mark the report hides the value on `main` too. So a normal plan does not trigger it. It is fixed in any case.

## Root Cause Analysis

Terraform marks sensitive values **by position** in `before_sensitive` and `after_sensitive`. The report matches list
elements **by name or by content**. When an element moves, a view that finds it at its new position reads the mark of
that position, which can be missing. Each view had its own way to combine the two sides, so each could get it wrong.

The other leaks have separate causes:

- **Condition version (2, 3):** the input of the condition section carried no sensitivity for the version.
- **Large values (6):** the check for secret variables expected paths like `variable[@NAME]`, but since 1.50.0 the paths
  are `variable["NAME"].value`. It never matched.
- **Prior state (11):** `prior_state` can lack the marks that the change has, and the report read names and values from
  it.

## Fix

**The rule (Maintainer, 2026-12-23):** sensitive values must always be hidden, and values that are not sensitive must
always be visible. That applies everywhere.

So a value is hidden exactly in the state that marks it, at its position in that state:

- **Mark removed:** the old value is hidden, the new value is visible.
- **Mark added:** the new value is hidden, a different old value is visible.
- **Mark added, value unchanged:** both are hidden, because the old value is the sensitive value now. A copy that the
  newer state itself shows without a mark is public and stays visible.

An earlier version of this fix hid a value on both sides when one side marked it. That also hid values that are no
longer sensitive, so it was replaced.

All views now read the marks of each side separately (`SensitivityHelper.HiddenSides`, `MaskedStates`). One small pass at
the start of `ReportModelBuilder.Build` covers the values that a newer state marks (`SensitivePlanMarks`,
`SensitiveSameValue`). It compares texts and numbers at the same attribute path and ignores list positions. Flags are left
out, because `true` does not identify a value. The pass also covers the drift of the same resource.
`SensitivePriorState` and `SensitivePriorMarks` align the marks of the prior state with those of the changes, because
both describe the same moment. `SensitiveChildMarks` does the same for the two forms of a child.

With `--show-sensitive` the pass does not run. A plan without marks is passed through unchanged.

`AzureDevOpsSecretRows` masks the attribute rows of secret variables, so every section that uses these rows hides them.
The condition heading shows `Condition (ABAC version (sensitive))`, the same text as in the 2.0 branch.

### Decisions that stay

- **Azure DevOps variables (issue 167, D2):** a mark on the whole `variable` set is ignored, and variables that are no
  secret stay visible.
- **Entries of plain lists (feature 148):** each entry is masked on the side that marks it. This is the same rule as
  everywhere now.

### Behaviour to know

- A value that did not change and only got or lost its mark is not a change. It has no row without
  `--show-unchanged-values`. This was already so for single attributes. It now also applies to an entry of a plain list
  that gets a mark; such an entry was shown as removed and added, with the value in plain text.
- Network security groups used to show rules as removed and added when they only moved; these rows were wrong and are gone.
- An old value is compared only at the same attribute. A secret that was public under another attribute name before is
  not recognised, because equal texts in different attributes are often a coincidence.
- A variable that becomes secret together with a new value shows its old value, which was public. The same applies to an
  API Management named value.

## Checked and found clean

- Replacement reasons and "Other plan inputs" show only paths, never values.
- Debug output of the secrets plans, in all render targets.
- Azure DevOps variables matched by name in the variable tables.
- The import ID is shown even when the `id` attribute is sensitive. It comes from the configuration and is an existing
  exception.
- An API Management named value with `secret = false` shows its value although it is marked. This is an existing decision.

## Not covered

- A change of only `secret_value` in a build definition had no row at all, although variable groups show it. The
  Maintainer asked to fix this here too; the row shows a hidden value.
- Of the five plans that the fourth review reported ([issue 724](https://github.com/oocx/tfplan2md/issues/724)), one is
  fixed: the drift of a parent with a child whose name a planned create marks. In the other four, Terraform does not mark
  the new value, so it is visible on purpose.
- Equal values in **different** resources are not linked, for example a secret of one resource that another resource
  carries without a mark. The only exception is a child that is also written in its parent, such as a route or a group member.
- The **names of map keys** below a map that is sensitive as a whole are shown in the attribute column and under "Other
  plan inputs". Only the values are hidden. This is an old behaviour that concerns names, not values, and hiding the
  names changes the rows. It is proposed as a follow-up.
- The condition section says `unchanged` when only the condition version changes, also without sensitive values. The
  heading shows the change of the version. This is a separate, older defect and is proposed as a follow-up.
- Status and diagnostic texts of action invocations, and texts of code analysis findings, are shown as the tools wrote
  them. A secret in such a text is a different kind of problem.

## Tests

In `src/tests/Oocx.TfPlan2Md.TUnit/MarkdownGeneration/Sensitivity/`:

- `SecretsPlanSensitivityTests`: three secrets plans in all render targets and modes, with and without a mapping file,
  show no marker; `--show-sensitive` shows the values.
- `MovedValueInvariantTests`: for every string attribute of every resource type in `TestData`, a value marked in one
  state only is not shown when all lists change their order, and a public value in the other state stays visible.
- `MovedValueSensitivityTests`, `PlanWideSensitivityTests`: one test per leak, which also checks that the change stays
  visible.
- `ReviewCaseSensitivityTests`: the cases from the code review.
- `SensitiveSameValueTests`: the rule for old values.

## Open Questions

None. The rule above also answers the question about entries of plain lists.
