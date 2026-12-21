# Issue: Azure AD summary lines show empty, unknown or miscounted values

Four bugs in the markdown summary lines of `azuread` resources. They were found while building the HTML views of
feature 171 (`docs/features/171-html-output/decisions.md` on `feature/171-html-output`, "Known gaps"). This fix is
based on `main` and does not depend on that branch.

## Problem Description

| # | Resource | Observed | Expected |
| --- | --- | --- | --- |
| 1 | `azuread_directory_role_assignment` | `👤 Alice →` (nothing after the arrow) | `👤 Alice → 🛡️ Global Administrator` |
| 2 | `azuread_service_principal_delegated_permission_grant` | `💻 Deploy App → 📋 User.Read → 🎯 (unknown)` | `💻 Deploy App → 📋 User.Read → 🎯 Microsoft Graph` |
| 3 | `azuread_app_role_assignment`, principal known only after apply | `👤 (unknown) → …` | `👤 (known after apply: azuread_service_principal.app) → …` |
| 4 | `azuread_group`, members named by the mapping | `0 👤 0 👥 0 💻 4 ❓` | `1 👤 1 👥 1 💻 1 ❓` |

All four are reproduced on `2787fe09` (v1.54.2) with the real CLI. Bugs 1 to 3 do not depend on the options. Bug 4 needs
a principal mapping, GUID member IDs and identity resolution, which is on by default. With `--no-resolve-guids` the
counts are correct.

## Steps to Reproduce

Save as `plan.json`:

```json
{
  "format_version": "1.2",
  "terraform_version": "1.14.0",
  "resource_changes": [
    {
      "address": "azuread_directory_role_assignment.b1", "mode": "managed", "type": "azuread_directory_role_assignment", "name": "b1",
      "provider_name": "registry.terraform.io/hashicorp/azuread",
      "change": { "actions": ["create"], "before": null, "after_unknown": { "id": true },
        "after": { "role_id": "62e90394-69f5-4237-9190-012177145e10", "principal_object_id": "11111111-1111-4111-8111-111111111111" } }
    },
    {
      "address": "azuread_service_principal_delegated_permission_grant.b2", "mode": "managed", "type": "azuread_service_principal_delegated_permission_grant", "name": "b2",
      "provider_name": "registry.terraform.io/hashicorp/azuread",
      "change": { "actions": ["create"], "before": null, "after_unknown": { "id": true },
        "after": { "service_principal_object_id": "33333333-3333-4333-8333-333333333333", "resource_service_principal_object_id": "44444444-4444-4444-8444-444444444444", "claim_values": ["User.Read"] } }
    },
    {
      "address": "azuread_app_role_assignment.b3", "mode": "managed", "type": "azuread_app_role_assignment", "name": "b3",
      "provider_name": "registry.terraform.io/hashicorp/azuread",
      "change": { "actions": ["create"], "before": null, "after_unknown": { "id": true, "principal_object_id": true },
        "after": { "app_role_id": "df021288-bdef-4463-88db-98f22de89214", "resource_object_id": "44444444-4444-4444-8444-444444444444" } }
    },
    {
      "address": "azuread_group.b4", "mode": "managed", "type": "azuread_group", "name": "b4",
      "provider_name": "registry.terraform.io/hashicorp/azuread",
      "change": { "actions": ["create"], "before": null, "after_unknown": { "id": true },
        "after": { "display_name": "Inline", "members": ["11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222", "33333333-3333-4333-8333-333333333333", "55555555-5555-4555-8555-555555555555"] } }
    }
  ],
  "configuration": { "root_module": { "resources": [
    { "address": "azuread_app_role_assignment.b3", "mode": "managed", "type": "azuread_app_role_assignment", "name": "b3",
      "expressions": { "principal_object_id": { "references": ["azuread_service_principal.app.object_id", "azuread_service_principal.app"] } } }
  ] } }
}
```

Save as `map.json`:

```json
{
  "users": { "11111111-1111-4111-8111-111111111111": "Alice" },
  "groups": { "22222222-2222-4222-8222-222222222222": "Team A" },
  "servicePrincipals": {
    "33333333-3333-4333-8333-333333333333": "Deploy App",
    "44444444-4444-4444-8444-444444444444": "Microsoft Graph"
  }
}
```

Run `tfplan2md plan.json --principal-mapping map.json` and read the `<summary>` lines. They show the "Observed" column.
Add `--no-resolve-guids` to see the counts of bug 4 become correct.

## Root Cause

Paths are relative to `src/Oocx.TfPlan2Md/`.

### 1. Directory role assignment reads an attribute that does not exist

`Providers/AzureAD/Models/AzureAdSummaryBuilder.AppRoleAssignments.cs:95` and `:101` use `role_definition_id`. The
provider schema (`hashicorp/terraform-provider-azuread`, `directory_role_assignment_resource.go`, commit `b88c9606`) has
`role_id`, and no `role_definition_id`. The read returns an empty string, and `FormatSummaryValue`
(`AzureAdSummaryBuilder.cs:165`) turns that into an empty string.

The wrong name comes from the feature 124 specification. It is also in:

- `MarkdownGeneration/Summaries/ResourceSummaryMappings.cs:84`
- `Providers/AzureAD/Icons/azuread-icons.json`, the 🛡️ rule for `role_definition_id`

The table cell is already right (`| role_id | 🛡️ Global Administrator |`), so identity resolution knows `role_id`.

The same line also ends in `→` when `role_id` is known only after apply, as in
`role_id = azuread_directory_role.x.template_id`. Correcting the name alone leaves that symptom.

### 2. Delegated permission grant reads an attribute that does not exist

`AzureAdSummaryBuilder.AppRoleAssignments.cs:123` and `:136` use the constant `ResourceObjectIdAttribute`
(`resource_object_id`). The schema has `resource_service_principal_object_id`. `resource_object_id` is correct only for
`azuread_app_role_assignment`. `ResourceSummaryMappings.cs:85` has the same mistake, and `azuread-icons.json` has no 🎯
rule for the real name.

The constant also decides that the target keeps its 🎯 icon instead of the icon of its kind
(`AzureAdSummaryBuilder.cs:201` and `:238`). Both checks must know the second name, or the line shows 💻.

### 3. "Not known yet" is not told apart from "missing"

`BuildResolvedPrincipalSummary` (`AzureAdSummaryBuilder.AppRoleAssignments.cs:162`) prints `(unknown)` for every blank ID
and never looks at `after_unknown`. All callers are affected: principal and resource of an app role assignment, principal
of a directory role assignment, and both service principals of a permission grant. An unknown `app_role_id` goes through
`FormatSummaryId` (`:189`) and leaves an empty segment (`→  →`).

**Do not reuse `HasComputedAttribute`** (`AzureAdSummaryBuilder.Groups.cs:380`). It looks for an attribute row, and there
is a row only when `after` holds an explicit `null`. Terraform leaves unknown attributes out of `after` (`omitUnknowns` in
`internal/command/jsonplan/plan.go`), so real plans have no row. Reproduced with both shapes: `azuread_group_member`
shows `👥 Team A → azuread_user.new` for `null`, and only `👥 Team A` when the attribute is absent. The fix has to read
`ResourceChangeModel.AfterUnknown`.

### 4. Member IDs are read back from formatted text

`BuildGroupSummaryHtml` (`AzureAdSummaryBuilder.Groups.cs:49`) first counts the raw `members` correctly. After the parent-child merge,
`AzureAdGroupSummaryRebuilder.cs:58` counts again, from the formatted `member` cell.
`ExtractMemberIdFromFormattedValue` (`:102`) understands `Name [id]`, `` `id` `` and `<code>id</code>`. Since feature 147
(v1.54.0) the cell of a resolved member is `` `👤 Alice` `` without an ID. The parser returns `👤 Alice`, the mapping has
no such ID, and the member is counted as ❓.

An unmapped member stays a raw ID in the cell and is ❓ correctly. A cell that holds a before/after diff or extra
attributes cannot be parsed either.

## Suggested Fix Approach

1. **`role_id`:** replace `role_definition_id` in the builder, in `ResourceSummaryMappings` and in the icon rule. Remove
   the old name, because this type does not have it. Scope the icon rule with
   `resourceTypePattern`.
2. **`resource_service_principal_object_id`:** use it in the grant builder and in `ResourceSummaryMappings`. Add a 🎯
   icon rule scoped to the grant type. Replace the two string comparisons with one helper that knows both target
   attributes.
3. **Known after apply:** when the ID is blank, ask `AfterUnknownHelper.IsAttributeUnknownAfterApply(model.AfterUnknown,
   attributeName)` and show the label that the table cell uses: `(known after apply: <reference>)`, or
   `(known after apply)` without a reference. Keep the attribute's icon.
   - Apply it in `BuildResolvedPrincipalSummary` and for the role IDs, so every segment of the three lines is covered.
   - Keep `(unknown)` for an ID that is blank and not marked unknown.
   - The label logic already exists twice (`Stages/ResourceChangeStage.Helpers.cs:29` and
     `MsGraphResourceViewModelFactory.cs:212`). Move it to one shared helper instead of adding a third copy.
4. **Counts from raw IDs:** let each `ChildResourceRow` carry the masked child state it was built from, as a separate
   internal property. Set it where the rows are built (`ReportModelBuilder.ParentChildMerging.cs:675`, `:741`, `:857`,
   `:872`; the after state for an update). Let the rebuilder read the ID with
   `AzureAdGroupMemberRowExtractor.ResolveMemberId`, and delete the text parser.
   - **Do not put the raw ID into `row.Values`.** `UnresolvedGuidCollector.cs:74` visits every value, so unmapped
     members would get an extra diagnostic entry. The formatted cell has backticks and is not recognised as a GUID.
   - Use the masked state, so a sensitive member stays ❓ and its kind is not revealed.

**Side effect to expect:** the new icon rules also apply to table cells. An unresolved `role_id` or
`resource_service_principal_object_id` cell gains 🛡️ or 🎯 in front of the raw ID, as `app_role_id` and
`resource_object_id` have today.

**Documentation:** `docs/features.md` ("Azure AD App Role Assignment Enhancement") should name the correct attributes and
the known-after-apply text.

**Merging with 171:** that branch moves `ChildResourceRow` out of `MarkdownGeneration/Models` and touches the `using`
lines of the same files. Expect small conflicts there. Its known gaps 1 to 4 for Azure AD can then be closed.

## Related Tests

### Why the existing tests passed

- **1 and 2:** the tests use the same invented attribute names as the code: `AzureAdAppRoleAssignmentTests` (TC-18 to
  TC-22), `SummaryLineCellAgreementTests` (`DirectoryRole`, `PermissionGrant` and the `Render_SensitiveId…` argument),
  `SummaryLineLegendTests`, and `GenericIdentityResolverTests.cs:191`. No fixture has a plan with either type.
- **3:** no test has an app role assignment with an unknown principal.
- **4:** the fixtures and the demo use IDs such as `user-100`. Identity resolution handles only GUIDs, so those cells
  keep the raw ID and parsing works.

### Test plan

Write these first and see them fail. Render through the CLI composition where possible (`RenderWithCliDefaults`, as in
`SummaryLineCellAgreementTests`). Unknown attributes must be **absent** from `after`.

| ID | Test | Expected |
| --- | --- | --- |
| T1 | Directory role, built-in `role_id`, mapped principal | `👤 Alice → 🛡️ Global Administrator`; both in the legend |
| T2 | Directory role, unmapped custom `role_id`; also with `--no-resolve-guids` | `→ 🛡️ <raw ID>` |
| T3 | Directory role, delete | role read from `before` |
| T4 | Directory role, `role_id` unknown, with a reference | `→ 🛡️ (known after apply: …)` |
| T5 | Directory role, `role_id` sensitive | neither ID nor role name on the line or in the legend |
| T6 | Grant, mapped target | `→ 🎯 Microsoft Graph` with 🎯, not 💻; target in the legend |
| T7 | Grant, unmapped target; also with `--no-resolve-guids` | `→ 🎯 <raw ID>` |
| T8 | Grant, both service principals unknown | 💻 and 🎯 with the known-after-apply label |
| T9 | App role, principal unknown, with a reference | `👤 (known after apply: azuread_service_principal.app)` |
| T10 | App role, principal unknown, no reference | `👤 (known after apply)` |
| T11 | App role, principal explicitly `null` in `after` and unknown | same text as T9, and equal to the table cell |
| T12 | App role, `app_role_id` and `resource_object_id` unknown | labels, no empty segment |
| T13 | App role, principal blank and not marked unknown | still `(unknown)` |
| T14 | Group, GUID members: user, group, service principal, unmapped | `1 👤 1 👥 1 💻 1 ❓` |
| T15 | T14 with `--no-resolve-guids` | the same counts |
| T16 | Group, members from `azuread_group_member`, and mixed with inline ones | counted by kind |
| T17 | Group update with unchanged members that are hidden | hidden members still counted by kind |
| T18 | Group, sensitive members | ❓, kind not revealed |
| T19 | Group with mapped and unmapped GUID members | unresolved-GUID diagnostics are the same as before the fix |

Change the existing tests above to the real attribute names. The three
`AzureAdGroupSummaryRebuilderTests` that feed formatted text (`…WithFormattedMemberValues…`, `…WithBacktickWrappedIds…`,
`…WithHtmlCodeTags…`) test the parser that goes away. Replace them with T14 to T16.

### Snapshots

- **Existing snapshots should not change.** None contains a directory role assignment, a permission grant, `(unknown)` or
  an empty segment, and their group members have non-GUID IDs that are counted correctly today. This is a prediction from
  reading the snapshots; no fix was run. Treat any change to an existing one as a regression until it is explained.
- **Add one snapshot** with a new fixture, for example `azuread-summary-lines-plan.json`, that covers the four resources
  with GUID IDs and the CLI composition. Commit it with `SNAPSHOT_UPDATE_OK` and the reason: it pins the corrected lines.

### Done when

T1 to T19 pass, snapshot changes are justified as above, and the full suite passes
(`scripts/test-with-timeout.sh -- dotnet test --solution src/tfplan2md.slnx`). The change alters rendered output, so UAT
applies. The Developer supplies `uat-plan.json` and `uat-plan.md` with the plan from "Steps to Reproduce".

## Found nearby, not part of this fix

1. A group member that only the plan names, without a mapping entry, is `👤 Plan User` in the table but ❓ in the count.
2. The counts include removed members. In `azuread-group-members.md`, `user-004` is removed and still counted.
3. A member known only after apply has an empty table cell and is missing from the counts, but is in `➕ n members`.
4. `azuread_group_member` drops an unknown member from its line when the attribute is absent from `after` (see cause 3).
5. An unknown attribute that is absent from `after` has no table row on create, for any provider.
