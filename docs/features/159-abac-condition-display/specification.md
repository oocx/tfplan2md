# Feature: Readable Azure ABAC Role Assignment Conditions

## Overview

Azure role assignments can carry an attribute-based access control (ABAC) condition.
For a role that can itself assign roles, such as *Role Based Access Control
Administrator*, the condition is the only thing that separates a tightly constrained
delegation from an unrestricted one. Role assignments with conditions are among the
most security-relevant changes in an Azure plan.

Today these conditions are very hard to review, even when the report shows them in full:

- **They are full of GUIDs.** Allowed roles appear only as role definition GUIDs, and
  allowed principals as object IDs. A reviewer has to look up every ID by hand, although
  tfplan2md already resolves role names and principals everywhere else in the report.
- **Nested boolean logic hides the effect.** The common delegation pattern
  `(!(ActionMatches{write}) OR (<roles> AND <principal types>)) AND (!(ActionMatches{delete}) OR (…))`
  means "may assign and remove only these roles, only for these principal types". A
  reviewer gets there only after mentally evaluating negations, `OR`, `AND` and
  `@Request` against `@Resource`.
- **Mistakes are easy to miss.** A write clause without a delete clause, different role
  lists for write and delete, a privileged role in the allowed list, or one role added
  to a list of six all look like any other line of the expression.

This feature implements GitHub issue
[#696](https://github.com/oocx/tfplan2md/issues/696), ideas 1, 2, 3, 4 and 6. Idea 5, a
generic readable tree for conditions that match no known pattern, is out of scope (see
[Out of Scope](#out-of-scope)).

It depends on bug [#695](https://github.com/oocx/tfplan2md/issues/695): today a
multi-line `azurerm_role_assignment.condition` is dropped from the report. This feature
shows the condition in its own section (P1), so it makes the `azurerm_role_assignment`
case of #695 visible. The renderer audit and the safeguards that #695 proposes remain
with that bug fix.

Microsoft documents the delegation condition format, its four portal templates and its
examples in
[Delegate Azure role assignment management using conditions — examples](https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples)
and the general grammar in
[Azure role assignment condition format and syntax](https://learn.microsoft.com/azure/role-based-access-control/conditions-format).

## User Goals

- Review which roles a delegate may assign and remove, to which principal types and to
  which principals, without decoding boolean logic or looking up GUIDs.
- Notice immediately when a condition leaves an action unrestricted, constrains write
  and delete differently, or lets the delegate hand out a privileged role and so
  escalate privileges.
- See what an update actually changes in a condition — "added role X", "removed
  principal type Y" — rather than a text diff of a long expression.
- Notice when an update removes a condition, so the assignment becomes unconstrained.
- Still be able to check the exact expression, and each resolved name against its GUID,
  when the readable view is not enough.
- Never be shown a summary that misrepresents what Azure will enforce.

## Scope

### In Scope

#### Where conditions are recognised (idea 6)

- **S1.** The `condition` attribute of `azurerm_role_assignment`. Its version is read
  from `condition_version`.
- **S2.** `properties.condition` in the `body` of an `azapi_resource` whose type is one of
  the following (any API version). Its version is read from `properties.conditionVersion`.
  - `Microsoft.Authorization/roleAssignments`
  - `Microsoft.Authorization/roleEligibilityScheduleRequests` (PIM eligible assignment)
  - `Microsoft.Authorization/roleAssignmentScheduleRequests` (PIM active assignment)
- **S3.** Resource types are matched by name only. The condition is treated in the same
  way for all of them; the rest of each resource's report is unchanged.

#### Placement and raw text (P)

- **P1.** A recognised condition attribute (S1, S2) is shown in a dedicated **condition
  section** inside the resource's details, after the resource's attribute and body
  tables. It is not shown anywhere else in that resource: not as an attribute table row,
  not in the large-attributes section, not in the body table. Every resource that has a
  condition on either side of the change gets the section, whatever the condition's size,
  subject to P6 and P8.
- **P2.** The section starts with a heading line that names the condition and its version
  when one is known, for example `**Condition (ABAC v2.0)**`, followed by a short
  verdict: `role assignment delegation` (D1 recognised), `not summarised` (not
  recognised), or the change verdict for updates (C1).
- **P3.** The raw condition text is always available, collapsed, at the end of the
  section and unchanged character for character (apart from the escaping needed for
  valid markdown). For create and delete it shows the single value; for update and
  replace it shows the change in the same diff format that large values use today for
  the selected `--render-target`.
- **P4.** The collapsed raw view also contains a **Referenced IDs** table that lists every
  GUID in the condition (on both sides for an update) with what it resolved to, or
  `not resolved`. This keeps every name shown in the section verifiable against its GUID.
- **P5.** The condition version (`condition_version` for azurerm,
  `properties.conditionVersion` for azapi) is shown only in the section heading and is
  not repeated as a table row. A version change appears in the heading, for example
  `ABAC v1.0 → v2.0`. A version without a condition on either side stays in its table as
  today.
- **P6.** A condition that is null, absent or empty on both sides produces no section.
- **P7.** A sensitive condition is masked as today and produces no summary, no warnings
  and no referenced IDs unless `--show-sensitive` is set. A condition that is known
  after apply is shown as `(known after apply)` and produces no summary and no warnings.
- **P8.** On an update whose condition text is identical before and after, the section
  follows `--show-unchanged-values` as unchanged attributes do today: hidden by default,
  shown with the verdict `unchanged` when the option is set.

#### ID resolution (idea 1)

- **R1.** A GUID compared against the role definition ID attribute
  (`…roleAssignments:RoleDefinitionId`) is resolved as a role, using the existing role
  resolution: the built-in role catalog and the custom roles of the `--principal-mapping`
  file. It is shown with the existing role icon, for example `🛡️ Storage Blob Data Reader`.
- **R2.** A GUID compared against the principal ID attribute
  (`…roleAssignments:PrincipalId`) is resolved as a principal from the users, groups and
  service principals of the mapping file, shown with the existing principal icons.
- **R3.** R1 and R2 apply by default. They do not require `--resolve-all-guids`, because
  the meaning of these GUIDs is known from the attribute they are compared with (the
  same rule feature 147 uses for attributes with a known meaning).
- **R4.** Any other GUID in a condition is resolved only when `--resolve-all-guids` is set,
  under feature 147's rules (all mapping sections; left unresolved when ambiguous).
- **R5.** A GUID that cannot be resolved is shown unchanged. Resolution never fails a run
  and never hides a GUID.
- **R6.** GUIDs are matched case-insensitively.
- **R7.** Unresolved role and principal GUIDs in conditions appear in the existing
  `--debug` list of failed resolutions, with the referencing resource address.

#### Delegation summary (idea 2)

- **D1.** **Recognised pattern.** A condition is recognised as a role assignment
  delegation condition when it consists only of one or two clauses joined by `AND`, where:
  - each clause has the form "action is not *A*, or *constraints* hold", for *A* either
    `Microsoft.Authorization/roleAssignments/write` or
    `Microsoft.Authorization/roleAssignments/delete`;
  - no action appears in more than one clause;
  - *constraints* is one comparison, or several comparisons joined by `AND`, each
    comparing one of the attributes `RoleDefinitionId`, `PrincipalId` or `PrincipalType`
    with a list of values, with each attribute at most once per clause;
  - the write clause uses only `@Request` attributes and the delete clause only
    `@Resource` attributes;
  - each comparison is either an inclusion ("is one of": `GuidEquals`,
    `ForAnyOfAnyValues:GuidEquals`, `StringEqualsIgnoreCase`,
    `ForAnyOfAnyValues:StringEqualsIgnoreCase`) or an exclusion ("is none of":
    `GuidNotEquals`, `ForAnyOfAllValues:GuidNotEquals`, `StringNotEqualsIgnoreCase`,
    `ForAnyOfAllValues:StringNotEqualsIgnoreCase`).

  This covers all four Azure portal templates ("Constrain roles", "Constrain roles and
  principal types", "Constrain roles and principals", "Allow all except specific roles")
  and every example on Microsoft's examples page, including the write-only example.
- **D2.** **Tolerated variations.** Recognition does not depend on whitespace, line
  breaks, redundant parentheses, clause order, comparison order within a clause, the
  case of operator and attribute keywords, or the symbolic forms `&&`, `||` and `!` in
  place of `AND`, `OR` and `NOT`.
- **D3.** **Never guess.** Any condition that does not fully meet D1 is *not recognised*.
  It gets no delegation summary and no delegation warnings — only its heading
  (`not summarised`), any applicable W5 warning and the collapsed raw view (P3, P4). A
  partially understood condition is never summarised.
- **D4.** **Summary table.** A recognised condition is shown as a table with one row per
  action:

  | Column | Content |
  | ------ | ------- |
  | Action | `Assign roles` (`roleAssignments/write`), `Remove roles` (`roleAssignments/delete`), `Any other action` |
  | Allowed roles | the resolved roles; `all except` followed by the roles for an exclusion; `any` when the clause does not constrain roles |
  | Allowed principal types | the types with the existing principal type icons (`👤 User`, `👥 Group`, `💻 ServicePrincipal`); `all except …` or `any` as for roles |
  | Allowed principals | the resolved principals; `all except …` or `any` as for roles |

  An action without a clause shows `not restricted by this condition` across its row.
  The `Any other action` row always shows `not restricted by this condition`.
- **D5.** Values within a cell keep the order in which they appear in the condition.

#### Warnings (idea 3)

- **W1.** Warnings appear in the condition section, below the heading and above the
  summary table, in the visual style of the existing code-analysis findings (severity
  icon and label, followed by the finding text). Each warning names the action and the
  roles, principal types or principals it is about.
- **W2.** The following warnings are raised for create, and for update and replace when
  the condition text changed. An unchanged condition and a delete raise none.

  | Id | Applies to | Raised when | Severity |
  | -- | ---------- | ----------- | -------- |
  | W2a | recognised (D1) | `Assign roles` has no clause, while `Remove roles` has one: any role may be assigned to anyone | High |
  | W2b | recognised (D1) | `Remove roles` has no clause, while `Assign roles` has one: any role assignment at the scope may be removed | Medium |
  | W2c | recognised (D1) | both actions are constrained, but their allowed roles, principal types or principals differ | Low |
  | W2d | recognised (D1) | the roles allowed for `Assign roles` include a privileged role (W3): the delegate can grant that role and so escalate privileges | High |
  | W5 | any condition | an update or replace removes the condition or leaves it empty or whitespace-only: the assignment becomes unconstrained | High |

- **W3.** A **privileged role** is Owner, User Access Administrator, Role Based Access
  Control Administrator, or any other built-in role whose permissions allow
  `Microsoft.Authorization/roleAssignments/write` (directly or through a wildcard, and
  not removed by its `NotActions`). For an inclusion, W2d fires for each privileged role
  in the list. For an exclusion ("all except"), it fires for each privileged role that
  the list does *not* exclude. Custom roles are never treated as privileged, because
  tfplan2md does not know their permissions.
- **W4.** Warnings are a tfplan2md check of the plan, not SARIF findings. They are not
  counted in the Code Analysis Summary, are not filtered by
  `--code-analysis-minimum-level`, and do not affect the exit code of
  `--fail-on-static-code-analysis-errors`.
- **W6.** With `--details auto` (the default), a resource whose condition section shows at
  least one warning is expanded, as a resource with code-analysis findings is today.

#### Changes to conditions (idea 4)

- **C1.** For update and replace, the heading verdict describes the change: `added`
  (no condition before), `removed` (no condition after, W5), `changed`, or `unchanged`.
- **C2.** When both sides are recognised (D1) and differ, the section lists the changes per
  action above the summary table, for example:
  - `Assign roles: added 🛡️ Storage Queue Data Reader; removed 🛡️ Storage Blob Data Contributor`
  - `Remove roles: allowed principal types changed from 💻 ServicePrincipal to 👥 Group, 💻 ServicePrincipal`
  - `Remove roles: now restricted` / `no longer restricted`
  - a change between inclusion and exclusion, shown as the old and the new list

  The summary table then shows the state after the change.
- **C3.** When only one side is recognised, the summary table shows that side, labelled
  `before` or `after`. When neither side is recognised, there is no summary table. In
  both cases the change itself is visible in the raw diff (P3), and no per-action change
  list is shown.
- **C4.** When only the order of values or the formatting (D2) differs between two
  recognised sides, the verdict is `unchanged (reformatted)` and no change list is shown.
- **C5.** For a delete, the section shows the condition that is being removed together
  with the assignment (summary table if recognised), without a change list and without
  warnings.

### Out of Scope

- **Idea 5, the generic readable fallback**: an indented tree or bullet list of the
  expression with readable operators and friendly attribute labels, for conditions that
  do not match D1, including storage data-plane conditions on containers, blob paths or
  tags. Such conditions get the heading, W5, the raw text and the referenced IDs only.
  Candidate follow-up feature.
- Conditions on other resource types or attributes, including `azapi_update_resource`,
  other azurerm resources, `msgraph_*` resources and the condition of PIM role management
  policies.
- Treating custom roles as privileged, including custom roles defined by
  `azurerm_role_definition` in the same plan.
- Validating conditions against Azure (for example syntax errors, unknown attributes, a
  write clause using `@Resource`). Such a condition is simply not recognised.
- Warnings about role assignments that have *no* condition, for example a new
  unconstrained Role Based Access Control Administrator assignment.
- Changes to the resource summary line (`<summary>`), the report summary table or the
  Code Analysis Summary.
- Changes to condition rendering in the drift section.
- The renderer audit and attribute-loss safeguards of bug #695.

## User Experience

There is no new command-line option. The feature is always on.

### Example: create, recognised condition

Input: the `plan.json` from bug #695, which assigns *Role Based Access Control
Administrator* constrained to *Storage Blob Data Reader* and *Storage Blob Data
Contributor* for service principals, for both write and delete. Illustrative output
(exact markup is the Architect's decision):

```markdown
**Condition (ABAC v2.0): role assignment delegation**

| Action | Allowed roles | Allowed principal types | Allowed principals |
| ------ | ------------- | ----------------------- | ------------------ |
| Assign roles (`roleAssignments/write`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Remove roles (`roleAssignments/delete`) | 🛡️ Storage Blob Data Reader, 🛡️ Storage Blob Data Contributor | 💻 ServicePrincipal | any |
| Any other action | not restricted by this condition | | |

<details><summary>Raw condition</summary>

(the condition text, unchanged)

| Referenced ID | Resolved as |
| ------------- | ----------- |
| `2a2b9908-6ea1-4ae2-8e65-a410df84e7d1` | 🛡️ Storage Blob Data Reader |
| `ba92f5b4-2d11-453d-a403-e96b0029c9fe` | 🛡️ Storage Blob Data Contributor |

</details>
```

### Example: write-only clause with a privileged role

A condition with only a write clause that allows Owner produces, above the table:

```markdown
⚠️ **High:** `Assign roles` allows the privileged role 🛡️ Owner. The delegate can grant this role and escalate privileges.
⚠️ **Medium:** `Remove roles` is not restricted by this condition. Any role assignment at this scope may be removed.
```

### Example: update

An update that adds one role to the write and delete lists shows `**Condition (ABAC v2.0):
changed**`, a change list per action, the summary table after the change, and the raw
diff collapsed.

### Error behaviour

- A condition that cannot be recognised is never an error; it is shown as described in D3.
- Malformed condition text (for example unbalanced parentheses) is shown raw and not
  summarised. The run does not fail.
- All output is valid markdown under the repository's markdownlint rules for every render
  target. Characters in the condition that are special in markdown or HTML (`|`, `*`,
  `<`, `{`, `}` and others) are escaped. With `--render-target bitbucket`, the collapsed
  raw view degrades as other `<details>` blocks do today.

## Success Criteria

- [ ] The #695 example plan shows a condition section for
  `azurerm_role_assignment.constrained_rbac_admin` with the summary table of the first
  example above, and the condition appears nowhere else in that resource.
- [ ] Each of the eight condition expressions on Microsoft's delegation examples page is
  recognised (D1) and summarised with the correct roles, principal types and principals
  per action.
- [ ] A recognised condition still produces the same summary after changing whitespace,
  line breaks, redundant parentheses, clause order, comparison order, keyword case, and
  `AND`/`OR`/`NOT` to `&&`/`||`/`!` (D2).
- [ ] Conditions that break any D1 rule — an `OR` between constraints, an unknown
  attribute or operator, a third clause, two clauses for the same action, `@Resource` in
  the write clause, a storage data-plane condition, the snapshot's
  `request.clientip != '10.0.0.0/24'`, unbalanced parentheses — are shown as
  `not summarised` with the raw text and no delegation warnings.
- [ ] Built-in role GUIDs in conditions resolve to role names without a mapping file;
  custom role and principal GUIDs resolve with a mapping file; unresolved GUIDs stay
  unchanged and are listed in `--debug` output.
- [ ] Other GUIDs in a condition are resolved only with `--resolve-all-guids` (R4).
- [ ] The collapsed raw view contains the exact condition text and a Referenced IDs table
  listing every GUID in it.
- [ ] Each of W2a, W2b, W2c, W2d (inclusion and exclusion forms) and W5 is raised in its
  case with the stated severity, and none is raised for a delete or for a correct
  "Constrain roles and principal types" condition on both actions.
- [ ] Removing or emptying a condition on update raises W5, also for a condition that is
  not recognised.
- [ ] Warnings do not change the Code Analysis Summary, the `--code-analysis-minimum-level`
  filter or the `--fail-on-static-code-analysis-errors` exit code.
- [ ] With `--details auto`, a resource with a condition warning is expanded; without one,
  it follows the existing rule.
- [ ] An update that adds a role on both sides lists `added` for that role per action;
  removed roles, changed principal types, a newly restricted or unrestricted action, and
  an inclusion/exclusion switch are each reported (C2).
- [ ] A reformatting-only or reordering-only update is reported as `unchanged
  (reformatted)` with no change list (C4).
- [ ] The same condition in `azapi_resource` bodies of `Microsoft.Authorization/roleAssignments`,
  `roleEligibilityScheduleRequests` and `roleAssignmentScheduleRequests` produces the same
  section as in `azurerm_role_assignment`, and `properties.condition` is not repeated in
  the body table.
- [ ] Sensitive conditions stay masked without `--show-sensitive`; known-after-apply
  conditions are shown as such; neither produces a summary or warnings.
- [ ] Reports with condition sections pass markdownlint for the `azuredevops`, `github`
  and `bitbucket` render targets.
- [ ] Role assignments without a condition render exactly as before.
- [ ] `docs/features.md` describes the condition section, the recognised pattern, the
  warnings and their severities.
