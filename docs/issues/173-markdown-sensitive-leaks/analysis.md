# Issue: markdown reports show values that are sensitive on only one side of a change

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
| 9 | Outputs | The old and new value when the plan removes the mark | 1.45.0 |
| 10 | Drift section | A value that only the planned change marks, or that only the drift marks | with the drift section |
| 11 | Drift section, name of the resource | A name that the change or the drift marks, taken from the unmarked prior state | 1.54.0 |

The code review found more cases of the same kind, which are fixed as well:

- an unnamed block that moves and changes at the same time;
- a marked flag (true or false) in a renamed block;
- a secret pipeline variable that is renamed and is no secret under its new name, but keeps its value;
- a text that moves to another attribute of the same block, such as from `source_address_prefix` to
  `source_address_prefixes`;
- a condition version whose mark is on the side without a version;
- the drift of a deleted resource that the plan creates again;
- the value of a managed child resource in the drift section, read from the unmarked prior state;
- a marked flag in a block that is renamed and changed at the same time;
- a marked entry of a list that mixes single values and blocks;
- the `secret_value` of a variable that becomes the plain value of another variable;
- the drift of an optional block that was removed and that the plan restores;
- a value that only the prior state marks;
- a secret variable that is removed while another existing variable takes over its value;
- a block that is renamed together with its secret attribute;
- a secret that stays in its block while the same attribute of another block gets a copy;
- a name or member id that only the child resource marks, in the table of its parent;
- a name, member id or value that only the managed child resource marks, in the drift section of its parent;
- a value of a child, such as a route, that moves between a block in its parent and a resource of its own.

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
- **Outputs (9):** the mark of the after side replaced the mark of the before side.
- **Prior state (11):** `prior_state` can lack the marks that the change has, and the report read names and values from
  it.

## Fix

**One shared rule instead of a patch per view.** `SensitivePlanMarks.Share` runs once at the start of
`ReportModelBuilder.Build` and shares the marks between the states of a resource: before and after the change, and the
drift of the same resource. `SensitiveMarkSharing` decides what belongs together:

- object properties by name, also when one side is empty;
- list elements by `name`, then by equal content, then by content without the name, then by position;
- a value that left one element and turned up at the same attribute of another one;
- a text that left one attribute of an object and turned up at another one.

When nothing says which elements belong together, a mark on an attribute counts for all of these elements.
`SensitivePriorState` adds the marks of changed and drifted resources to the prior state, from which the report reads
resource names and managed child resources. `SensitivePriorMarks` does the opposite and brings marks that only the prior
state has to the changes. `SensitiveChildMarks` shares the marks between the two forms of a child: a block or member in its
parent, and a resource of its own. The drift section groups the elements of a parent with their managed children; there
the classifiers read the marks of the child, so the groups stay as they are.

Marks are only ever added, so the rule can only hide more. With `--show-sensitive` it does not run. A plan without
marks is passed through unchanged. All views keep their own code and read complete marks.

`AzureDevOpsSecretRows` masks the attribute rows of secret variables, so every section that uses these rows hides them.
The condition heading shows `Condition (ABAC version (sensitive))`, the same text as in the 2.0 branch.

### Decisions that stay

- **Azure DevOps variables (issue 167, D2):** a mark on the whole `variable` set is ignored, and variables that are no
  secret stay visible.
- **Entries of plain lists (feature 148, decision of the Maintainer on 2026-10-16):** a text or number in a plain list,
  such as `["a", "b"]`, is masked **per side**. If Terraform marks it on one side only, the other side shows it. This is
  the opposite of the rule used here for all other values. The decision is recorded in
  `docs/features/148-compact-collection-diffs/specification.md` with its own acceptance criteria, so this fix does not
  change it. See Open Questions.

### Behaviour to know

- A value that did not change and only got or lost its mark is not a change. It has no row without
  `--show-unchanged-values`. This was already so for single attributes. Network security groups used to show such rules
  as removed and added when they moved; these rows were wrong and are gone.
- When a block moves, provider tables such as the one for security rules can also hide the public value of the block
  that is now at the old position. They apply the marks of both sides to both sides by position. This was already so on
  `main` when Terraform marks both sides. It is safe, but hides more than needed; see Not covered.
- A public value is not hidden because a secret elsewhere in the resource happens to have the same text.

## Checked and found clean

- Replacement reasons and "Other plan inputs" show only paths, never values.
- Debug output of the secrets plans, in all render targets.
- Azure DevOps variables matched by name in the variable tables.
- The import ID is shown even when the `id` attribute is sensitive. It comes from the configuration and is an existing
  exception.
- An API Management named value with `secret = false` shows its value although it is marked. This is an existing decision.

## Not covered

- Provider tables that hide the public neighbour of a moved secret (see above). Reading only the marks of the own side
  there needs a separate change, because per-side entries of plain lists would then be shown that are hidden today.
- A change of only `secret_value` in a build definition had no row at all, although variable groups show it. The
  Maintainer asked to fix this here too; the row shows a hidden value.
- Five unusual plans from the fourth review still show a value; the Maintainer accepted them as follow-ups in
  [issue 724](https://github.com/oocx/tfplan2md/issues/724).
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
  state only is not shown when all lists change their order.
- `MovedValueSensitivityTests`, `PlanWideSensitivityTests`: one test per leak, which also checks that the change stays
  visible.
- `ReviewCaseSensitivityTests`: the cases from the code review.
- `SensitiveMarkSharingTests`: the shared rule itself.

## Open Questions

- Should entries of plain lists be hidden on both sides as well, when Terraform marks them on one side only? That would
  reverse the decision for feature 148.
