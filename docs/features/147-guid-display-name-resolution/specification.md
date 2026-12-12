# Feature: Identity Resolution for Generic Resources

## Overview

Plans that manage Microsoft Entra objects through generic resources
(`msgraph_resource`, `msgraph_update_resource`, `azapi_resource`) hide every identity
behind a GUID. A Conditional Access policy for administrators lists 15 or more role
template IDs, users, groups, an authentication strength and named locations, and today
none of them resolve, even when the mapping file passed with `--principal-mapping`
already names them. Principal mapping only applies to attributes whose meaning
tfplan2md recognises, such as `principal_id` or `members`.

This feature adds one identity resolver that every displayed value passes through:
attribute table cells, collection elements, `Large values` blocks, drift entries,
resource summary lines and known-after-apply hints. It asks three sources in order,
the user's mapping file, the plan's own resources and built-in offline catalogs, and it
is on by default for exact matches. Resolved values read like the Entra admin center,
while a collapsed per-resource legend keeps every full ID verifiable. Identities that
tfplan2md already resolves today, such as `tenant_id`, `principal_id`, subscriptions and
role definitions, adopt the same presentation, so every resolved identity in an
attribute table looks alike: icon and name in the cell, full ID in the legend. For
`msgraph_resource` and `msgraph_update_resource`, summary lines also say what kind of
object a resource is and, for Conditional Access policies, whether the policy is on.
A new `--unresolved-guids <file>` option and a lookup script help users fill the gaps
in their mapping file, while tfplan2md itself stays offline.

Source: [GitHub issue #674](https://github.com/oocx/tfplan2md/issues/674), ideas 3 and 4,
plus the identity gaps left by ideas 1, 7 and 8. Features 146
(`generic-resource-review-clarity`) and 148 (`compact-collection-diffs`) shipped the
other ideas.

The options were chosen by the Maintainer on 2026-12-11 from the mocked report
renderings in [design-options.html](design-options.html) (mock-up trigger: the
Maintainer asked for it). The Maintainer accepted every recommended option (A3, R3, S3,
L0, U3) and the related improvements listed on that page. The sample plan and mapping
used for the mock-ups are [design-sample-plan.json](design-sample-plan.json) and
[design-sample-principals.json](design-sample-principals.json).

This specification replaces the earlier draft of feature 147 (commit `5d964a83`), which
specified an opt-in `--resolve-all-guids` option and never passed the specification
gate. At the specification gate on 2026-12-11 the Maintainer answered open questions 1
to 8; answer 1 reversed the assumption that existing formats stay unchanged (see
[Existing resolutions](#existing-resolutions-aligned-to-r3)).

## User Goals

- Review Conditional Access policies, named locations, cross-tenant partners and other
  generic Entra resources without looking up GUIDs by hand.
- Benefit from the mapping file already passed to tfplan2md, without discovering an
  extra option first.
- Recognise built-in Entra roles, authentication strengths, first-party applications
  and Conditional Access keywords without a mapping file or network access.
- Recognise objects created or managed in the same plan without a mapping file.
- Still verify the exact ID behind every name, and see where each name came from, so an
  authoritative built-in name can be told apart from a user-supplied one.
- See every resolved identity in an attribute table in the same form, whether
  tfplan2md resolved it before this feature or not.
- Tell collapsed msgraph resources apart by kind, name and, for Conditional Access
  policies, enforcement state, and notice when a policy starts being enforced.
- Find out which GUIDs could not be named and add them to the mapping file with little
  effort.
- Never have a masked value revealed or inferred through its name.

## Scope

### In Scope

#### Activation (decision A3)

- Resolution is on by default. `--no-resolve-guids` switches off everything this
  feature resolves (see [Turning resolution off](#turning-resolution-off)).
- A value is eligible only when it is a **standalone GUID**: the whole value is a GUID in
  the hyphenated 8-4-4-4-12 form. GUIDs inside larger strings, such as Azure resource
  IDs, URLs or free text, are not resolved by this feature. GUID matching is
  case-insensitive.
- A **randomly generated GUID** that exactly matches an entry in any source resolves
  wherever it appears, in any attribute of any resource and provider.
- A **non-random, well-known ID**, such as `00000000-0000-0000-0000-000000000004` or
  `00000003-0000-0000-c000-000000000000`, resolves only where the attribute path names
  its category (a *path hint*). Such IDs also appear as placeholders, so an unrelated
  attribute holding one stays raw.
- Path hints, matched case-insensitively against the last named segment of the
  attribute path (list indices ignored):

  | Path | Category |
  | ------ | ---------- |
  | ends with `Users` (for example `includeUsers`, `excludeUsers`) | users |
  | ends with `Groups` | groups |
  | ends with `Roles` | directory roles |
  | ends with `Applications` | applications |
  | ends with `Locations` | named locations |
  | `tenantId` | tenants |
  | ends with `authenticationStrength.id` | authentication strengths |

  Path hints match the camelCase names of Microsoft Graph bodies and, with underscores
  ignored, the snake_case names of `azuread_conditional_access_policy` and similar
  resources: `included_users`, `excluded_groups`, `included_roles`,
  `included_applications`, `excluded_locations`, `tenant_id` and
  `authentication_strength_policy_id` hint like their Graph counterparts (Maintainer
  answer to question 5).

- A path hint also narrows a random GUID to the hinted category when that GUID appears
  in more than one mapping section (for example a tenant ID that is also listed as the
  root management group).
- Conditional Access keywords (non-GUID values) resolve only under a path hint of their
  category (see [Built-in catalogs](#built-in-catalogs)).

#### Sources and precedence

Three sources are asked in this order; the first source with an unambiguous match wins:

1. **The user's mapping file** (`--principal-mapping`): every GUID-keyed section,
   existing (`users`, `groups`, `servicePrincipals`, `subscriptions`, `tenants`,
   `roles`, and the Azure DevOps sections) and new (`directoryRoles`, `applications`,
   `namedLocations`).
2. **The plan itself**: every resource in `prior_state` and `planned_values` that has
   an `id`, `object_id` or `client_id` attribute holding a GUID is indexed under that
   GUID with its display identity, the same identity its resource summary line shows.
   A resource without a display identity is named by its address (for example
   `random_uuid.role_id`). A resource's own `id`, `object_id` and `client_id`
   attributes are not resolved against itself and stay raw (Maintainer answer to
   question 7).
3. **Built-in offline catalogs** shipped with tfplan2md.

- A user mapping entry always wins over a plan resource and a built-in name for the same
  GUID.
- **Ambiguity:** when a GUID appears in more than one user mapping section and no path
  hint selects one, the value stays raw in the cell, and the identifier legend lists
  every candidate with its section.

#### New mapping sections

- `directoryRoles`: custom Microsoft Entra directory roles, keyed by role definition
  ID. Kept separate from `roles`, which continues to mean Azure RBAC role definitions.
- `applications`: applications keyed by **application (client) ID**. Conditional
  Access lists client IDs, not the service principal object IDs that
  `servicePrincipals` holds.
- `namedLocations`: Conditional Access named locations, keyed by ID.
- All three are optional and accept the same entry shapes the mapping file accepts
  today. Existing mapping files remain valid unchanged.
- A user entry in `directoryRoles` or `applications` overrides a built-in catalog name
  for the same ID.
- `--debug` mapping diagnostics report the number of entries loaded for each new section,
  like the existing sections.

#### Built-in catalogs

- All Microsoft Entra built-in role templates published in Microsoft's
  [built-in roles reference](https://learn.microsoft.com/en-us/entra/identity/role-based-access-control/permissions-reference)
  (about 130), for example Global Administrator
  (`62e90394-69f5-4237-9190-012177145e10`), Security Administrator
  (`194ae4cb-b126-40b2-bd5b-6091b380977d`) and Directory Synchronization Accounts
  (`d29b2b05-8046-44ba-8758-1e26182fcf32`).
- The three built-in authentication strengths: Multifactor authentication
  (`00000000-0000-0000-0000-000000000002`), Passwordless MFA
  (`00000000-0000-0000-0000-000000000003`) and Phishing-resistant MFA
  (`00000000-0000-0000-0000-000000000004`).
- Around 25 well-known Microsoft first-party application IDs, including Microsoft Graph
  (`00000003-0000-0000-c000-000000000000`), Windows Azure Service Management API
  (`797f4846-ba00-4fd7-ba43-dac1f8f63013`), Office 365 Exchange Online
  (`00000002-0000-0ff1-ce00-000000000000`) and Azure Portal
  (`c44b4083-3bb0-49c1-b47d-974e53cbdf3c`).
- Conditional Access keywords, shown as the Entra admin center labels them, by
  category: users (`All` → All users, `None` → None, `GuestsOrExternalUsers` → All guest
  and external users), applications (`All` → All cloud apps, `None` → None,
  `Office365` → Office 365, `MicrosoftAdminPortals` → Microsoft Admin Portals) and
  locations (`All` → Any location, `AllTrusted` → All trusted locations). The raw
  keyword stays visible in the legend. Values such as `clientAppTypes = all` are not
  keywords of a hinted category and stay unchanged.
- The catalogs tfplan2md already ships, the 473 Azure RBAC built-in role definitions and
  the Microsoft Graph application permissions, are built-in sources too.
- Every built-in entry whose ID is a randomly generated GUID (Entra role templates,
  first-party applications with random IDs, Azure RBAC built-in roles, Graph
  application permissions) resolves in any attribute, like a mapping entry; only
  non-random IDs need a path hint (Maintainer answer to question 6).

#### Where resolution applies

- Attribute table cells, before and after values, for create, update, replace, delete
  and import, in the generic attribute table, the `azapi_resource` body tables, and the
  fallback attribute table of every resource-specific template (ADR-013).
- The value cells of resource-specific tables that show identities: the
  `azurerm_role_assignment` table, parent-child member and administrator tables
  (`azuread_group` members, `azuredevops_group`, `azuredevops_team`) and the
  `azuredevops_build_definition` repository table (see
  [Existing resolutions](#existing-resolutions-aligned-to-r3)).
- Other GUIDs in ABAC role assignment conditions (feature 159, R4), the ones not
  compared with a role or principal attribute, resolve by default under this feature's
  sources and rules, in the condition section's existing presentation: names in the
  summary table, name and GUID in the condition's `Referenced IDs` table. They stay
  unresolved with `--no-resolve-guids` (Maintainer answer to question 4).
- Each element of a compact primitive collection (feature 148) and each indexed row.
  Equality is still decided by the raw value: names never make two different GUIDs
  equal or merge two members.
- Lines in `Large values` blocks. Large-value presentation never bypasses resolution.
- Drift entries, scalar and collection. Today drift `members` GUIDs stay raw even when
  mapped (see [design-sample-plan.json](design-sample-plan.json)).
- Resource summary lines (the cross-tenant partner identity, see
  [Summary lines](#summary-lines-for-msgraph-resources-decision-s3)).
- Known-after-apply hints (see [Known-after-apply values](#known-after-apply-values)).

#### Rendering (decision R3)

- In the tables listed above, a resolved value shows its icon and name only, for
  example `` `👤 Break Glass Account` ``. This applies equally to values that this
  feature resolves and to values that tfplan2md resolves today. Icons follow the object
  kind: 👤 user, 👥 group, 💻 application or service principal, 🛡️ role, 🔑
  authentication strength, 📍 named location, 🏢 tenant, 🔑 subscription, 🗂️ management
  group, and the existing icons of the Azure DevOps sections. Conditional Access
  keywords have no icon.
- **Same name, different IDs** (Maintainer answer to question 2): when two or more
  different IDs shown in one resource resolve to the same name, each of those values
  shows its icon, name and full ID inline, for example
  `` `👤 John Smith (aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa)` ``, so distinct members never
  look identical. This is the only case in which a resolved value shows its ID in the
  cell; the values are still listed in the legend.
- An unresolved GUID stays inline in full, unchanged from today.
- Each resource with at least one resolved value gets a collapsed legend,
  `🆔 Identifiers (N)`, after its attribute table and `Large values` and before
  `Provider settings`. It lists every value resolved anywhere in that resource (summary
  line, tables, `Large values`) with three columns: **Name**, **ID** and **Source**.
  N is the number of rows.
- ID is the full GUID or keyword as written in the plan. For an existing resolution,
  it is the identifier today's format shows beside the name: the role definition GUID
  (not the whole role definition resource ID), the subscription ID of a scope, the
  Azure DevOps descriptor or GUID.
- Source names where the name came from: `mapping: <section>` (`mapping: principals`
  for the legacy flat principal format), `plan: <resource address>`, `built-in`,
  `built-in (path hint)` for a non-random ID resolved through a path hint, or
  `built-in keyword`. Ambiguous candidates are listed with
  `mapping: <section> (ambiguous)`.
- Each identifier appears once per legend, in order of first appearance in the
  resource's output.
- The legend stays collapsed regardless of `--details`, like `Provider settings`, and
  degrades for `--render-target bitbucket` the same way other collapsed sections do.
- No legend is rendered for a resource with nothing resolved.

#### Existing resolutions (aligned to R3)

The Maintainer decided at the specification gate (answer to question 1) that values
tfplan2md already resolves today adopt R3: icon and name only in the table cell, full ID
in the resource's `🆔 Identifiers (N)` legend. The `name (GUID)`, `name (Type)`
[`GUID`] and `name` (`GUID`) formats disappear from attribute tables and
resource-specific tables.

- The existing attribute-specific resolvers keep deciding *which* name a recognised
  attribute gets: the same mapping sections, built-in roles, principal types,
  management group and root management group rules, and Azure DevOps mappings as
  today. Only the presentation changes.
- Changes per attribute, in every table where the attribute is shown (generic attribute
  table, `azapi_resource` body table, fallback tables, resource-specific tables, compact
  collections, `Large values` and drift):

  | Attribute (examples) | Today | With this feature |
  | ---------------------- | ------- | ------------------- |
  | `principal_id`, `user_principal_id`, `object_id` (azurerm); `principal_object_id`, `resource_object_id` (azuread) | `` `👤 Jane Doe (00000000-…)` `` | `` `👤 Jane Doe` `` |
  | `principal_id` in the `azurerm_role_assignment` table | `` `👤 Jane Doe (User)` [`00000000-…`] `` | `` `👤 Jane Doe` `` |
  | `role_definition_id`, `role_definition_resource_id` | `` `🛡️ Owner (8e3af657-…)` `` | `` `🛡️ Owner` `` |
  | `role_definition_id` in the `azurerm_role_assignment` table | `` `🛡️ Reader` (`acdd72a7-…`) `` | `` `🛡️ Reader` `` |
  | `app_role_id` (azuread) | `` `🛡️ User.Read.All (df021288-…)` `` | `` `🛡️ User.Read.All` `` |
  | `tenant_id` | `` `🏢 Contoso Corp (12345678-…)` `` | `` `🏢 Contoso Corp` `` |
  | `subscription_id` | `` `Production (d1828a48-…)` `` | `` `🔑 Production` `` |
  | subscription in a readable scope (`scope`, `key_vault_id` and other Azure resource IDs) | `` … of subscription `🔑 Production (d1828a48-…)` `` | `` … of subscription `🔑 Production` `` (open question 13) |
  | `management_group_id` | `` `🗂️ Production Workloads` `` | unchanged, plus a legend row |
  | tenant root management group in a scope | `` `🗂️ Tenant Contoso Corp (12345678-…) root` `` | `` `🗂️ Tenant Contoso Corp root` `` (UAT decision, 2026-12-12) |
  | Azure DevOps users, groups, projects and repositories (`members`, `administrators`, `group`, `descriptor`, `project_id`, `repo_id` and similar, member and administrator tables, build definition repository table) | `` `👥 Platform Team (vssgp.…)` ``, `` `🗃️ Infrastructure-Platform (a1b2c3d4-…)` `` | `` `👥 Platform Team` ``, `` `🗃️ Infrastructure-Platform` `` (open question 14) |

- In the `azurerm_role_assignment` table the type label `(User)` goes away with the GUID;
  the `principal_type` row continues to show the type.
- A resource whose only resolved values come from existing resolutions gets a legend
  too, for example every `azurerm_role_assignment` with a resolved role or principal.
- A value that an existing resolver cannot name keeps today's format.
- Same-name values follow the same rule as new resolutions (Maintainer answer to
  question 2): they show name and full ID inline.
- **Summary lines** of existing resource types follow the same rule (Maintainer decision
  at UAT, question 15); see
  [Summary lines of existing resource types](#summary-lines-of-existing-resource-types).
- **Unchanged:** the ABAC condition
  section keeps its own presentation, with names in its summary table and IDs in its
  `Referenced IDs` table, and its values are not repeated in the legend. The `--debug`
  failed-resolution list is unchanged.

#### Summary lines of existing resource types

Decided by the Maintainer at UAT on 2026-12-12; it supersedes the first answer to
question 15.

- A summary line shows a resolved name without its ID. The ID is in the resource's legend,
  also when no table shows the value. This applies to `azuread_group_member`,
  `azuread_app_role_assignment`, `azuread_directory_role_assignment`,
  `azuread_service_principal_delegated_permission_grant`, `azurerm_role_assignment`,
  `azurerm_role_management_policy` and `azurerm_pim_eligible_role_assignment`, including
  subscriptions, management groups and tenant root groups in their scopes.
- A summary line names an ID exactly when the attribute's table cell names it, with the same
  name (second UAT decision, 2026-12-12). Both use the same resolution: path hints,
  precedence, ambiguity, sensitivity and self-exclusion. This adds names for IDs that were
  raw on the line: `role_definition_id` of `azuread_directory_role_assignment`, principals,
  groups, members and app roles known only from the plan, `application_id` of
  `azuread_service_principal`, `principal_id` of `azurerm_pim_eligible_role_assignment`,
  and, in the standard summary line of every other type, `subscription_id` and a
  `--summary-name-attributes` value that is an ID.
- An ambiguous ID stays raw on the line, as in its cell, and the legend lists the candidates.
- A principal shows the icon of its resolved kind (👤 user, 👥 group, 💻 service
  principal), like its table cell. When the kind is unknown, the line keeps the icon it has
  on `main`. `resource_object_id` keeps 🎯, which marks the target of the assignment or
  grant, not a kind.
- The line still shows an ID when:
  - its table cell shows the raw ID, because no source names it or it is ambiguous
  - two different IDs in the resource share a name; the summary line takes part in that rule
  - the name comes from the resource's own attributes, such as `principal_display_name` or
    `resource_display_name`, because no legend row lists the ID
  - it is one of the resource's own attributes: `azurerm_subscription` with its
    subscription ID, the user principal name and mail of `azuread_user`, the details of
    `azuread_group`, and the `application_id` of `azuread_service_principal` when its name
    is the display name that the line already shows
- With `--no-resolve-guids`, summary lines are the same as on `main`, including icons.

#### Summary lines for msgraph resources (decision S3)

For `msgraph_resource` and `msgraph_update_resource`, the summary line shows, after the
resource address:

- The **object kind**, derived from the provider `url` (case-insensitive; a trailing
  object ID segment is ignored):

  | `url` | Kind |
  | ------- | ------ |
  | `identity/conditionalAccess/policies` | 🔐 CA policy |
  | `identity/conditionalAccess/namedLocations` | 📍 Named location |
  | `policies/crossTenantAccessPolicy/partners` | 🤝 Cross-tenant partner |
  | `groups` | 👥 Group |
  | `applications` | 💻 Application |
  | `servicePrincipals` | 💻 Service principal |
  | `roleManagement/directory/roleAssignments` | 🛡️ Directory role assignment |

  Any other `url` shows no kind.
- The **display name**, as provided by the prerequisite fix (see
  [Dependencies](#dependencies-and-conflicts)).
- For a cross-tenant partner, which has no display name, the **resolved `tenantId`**
  serves as its identity (`🏢 Fabrikam Ltd`). An unresolved tenant ID is shown in full.
- For a Conditional Access policy, the **state**: `enabled` → 🟢 On,
  `enabledForReportingButNotEnforced` → 🧪 Report-only, `disabled` → ⚪ Off. On an
  update that changes the state, the transition is shown (`🧪 Report-only → 🟢 On`). A
  delete shows the prior state. An unknown or masked state is omitted; any other value
  is shown as written.
- The import marker and the changed-attribute list keep their current position and
  format.

#### Known-after-apply values

- When a value is known only after apply and tfplan2md already identifies a static
  reference to a resource in the plan (the hint `(known after apply: <address>)` shown
  today), and that resource has a display identity, the cell shows the resource's icon
  and name followed by the reference, naming the referenced attribute when the
  reference names one: `` `📍 Corporate egress` (known after apply: id of
  `msgraph_resource.named_location[0]`) ``.
- When no such reference is known, or the resource has no display identity, the hint is
  unchanged.
- Known-after-apply values have no ID yet, so they add no legend row.
- Naming follows direct resource references only. A value driven by `each.value`,
  `each.key`, `count.index` or a `local.*` expression stays `(known after apply)`, because
  the plan does not carry the expressions of locals (Maintainer answer to question 8).

#### Drift

- Drift values resolve under the same rules as planned values, in the drift summary
  line and in the entry body.
- A per-resource drift entry (collection drift and the classified entries of feature
  166) shows the resource's display identity after its address, as the summary line of a
  planned change does.
- The drift line and body show icon and name only. Each drift entry with at least one
  resolved value ends with its own collapsed `🆔 Identifiers (N)` legend inside the
  expanded entry, with the same columns and rules as a resource legend (Maintainer
  answer to question 3).

#### Unresolved GUIDs (decision U3)

- `--unresolved-guids <file>` writes, as JSON, every standalone GUID that resolution
  considered but could not name, with the resource address and attribute path of each
  occurrence. The report itself is unchanged by this option.
- A documented script reads that file, resolves the IDs through Microsoft Graph
  `directoryObjects/getByIds` (in batches of up to 1,000) using the user's signed-in
  Azure CLI session, and merges the results into the mapping file, so the next pipeline
  run resolves them. tfplan2md itself never calls a network service.

#### Turning resolution off

- `--no-resolve-guids` turns off every name this feature adds: resolution from all three
  sources in tables, collections, `Large values`, drift, summary lines, known-after-apply
  hints and the other GUIDs of ABAC conditions, and with it the identifier legends.
  Values render as they do without this feature.
- Resolution that exists today in recognised attributes (for example `principal_id`,
  `tenant_id`, `subscription_id`, `role_definition_id`, `app_role_id`, Azure DevOps
  entities, role and principal GUIDs of ABAC conditions) keeps working with
  `--no-resolve-guids`, in today's formats with the ID inline (`name (GUID)`,
  `name (Type)` [`GUID`] and so on), because without a legend name-only cells would hide
  the ID (open question 16).
- The summary line's kind, display name and state are not affected by
  `--no-resolve-guids`.

#### Sensitivity

- A masked value is never resolved, never listed in a legend and never written to the
  `--unresolved-guids` file.
- A plan resource whose display identity is masked contributes no name.
- With `--show-sensitive`, revealed values follow the same rules as any other visible
  value.
- Names from the mapping file and from the plan are untrusted text and are escaped like
  any other value, so they cannot break a table, a summary line or the HTML structure.

#### Documentation

- README and `docs/features.md`: the new options, the new mapping sections with export
  commands, the resolution rules, the legend, the summary line additions and the lookup
  script.
- Every description and example of an existing resolution format in README and
  `docs/features.md` is updated to the R3 presentation: Universal Azure Resource ID
  Detection, Subscription, Tenant and Role Definition Display Names, the Visual Icons
  table, Enhanced Azure Role Assignment Display (example table and the
  `Display Name (Type) [guid]` sentence), Azure DevOps descriptor and repository
  display, and `app_role_id` resolution. Summary-line examples show names without IDs
  (question 15).
- The interactive examples on the website (`website/src/examples`) show the old
  formats; updating them belongs to the Web Designer and follows this feature.
- Statements written against the earlier draft are updated: `docs/features.md` refers
  to the planned `--resolve-all-guids` option (ABAC conditions) and to names shown "as
  annotations beside raw values" (compact collections).

### Out of Scope

- A dedicated Conditional Access layout. The Include/Exclude matrix (option L1 in
  [design-options.html](design-options.html)) is a possible later feature; option L2
  (plain-language sentence) is rejected.
- Report-title double escaping, the `(fatal: )` version string, the trailing dot in
  `Other plan inputs`, and the missing `displayName` in msgraph summary lines. These go
  to a separate bug-fix work item.
- Any network lookup during report generation.
- A report footnote listing unresolved GUIDs (option U2).
- Changing *which* name an existing attribute-specific resolver picks. Existing
  resolutions change presentation only.
- Changing the ABAC condition section's presentation (feature 159).
- Updating the website's interactive examples (Web Designer, after this feature).
- Resolving GUIDs inside larger strings, URLs, attribute names or map keys, and fuzzy or
  partial matching.
- Resolving identities from object ID segments in the msgraph `url`.
- Outputs (the Outputs table) and the `Other plan inputs` section.
- Following `each.value`, `each.key`, `count.index` or `local.*` references back to the
  resource they come from.
- New summary formats for resource-specific templates, such as the
  `azuread_group_member` summary.
- Summary kinds for `url` values other than the seven listed.
- Repurposing or renaming the existing `roles` section.

## User Experience

### Command line

```text
tfplan2md --principal-mapping principals.json plan.json
tfplan2md --principal-mapping principals.json --no-resolve-guids plan.json
tfplan2md --principal-mapping principals.json --unresolved-guids unresolved.json plan.json
```

| Option | Description |
| -------- | ------------- |
| `--no-resolve-guids` | Turn off identity resolution for generic attributes, drift, summary identities and known-after-apply hints; existing attribute-specific resolutions show their IDs inline as before |
| `--unresolved-guids <file>` | Write the GUIDs that could not be named, with their locations, as JSON |

A missing or unreadable mapping file keeps today's error behaviour. A
`--unresolved-guids` path that cannot be written is an error with a non-zero exit code,
like an unwritable `--output` path.

### Mapping file

```json
{
  "users": [ { "id": "11111111-1111-4111-8111-111111111111", "displayName": "Break Glass Account" } ],
  "directoryRoles": [ { "id": "aaaaaaaa-0000-4000-8000-00000000c0de", "displayName": "Tier-0 Helpdesk (custom)" } ],
  "applications": [ { "id": "5b1e8f1c-4f3e-4a52-9c1d-2f0c8a6b7e10", "displayName": "HR Portal" } ],
  "namedLocations": [ { "id": "6c9d2b0a-7e1f-4c33-8a5e-0b4d3c2a1f90", "displayName": "Corporate egress" } ]
}
```

### A Conditional Access policy

Today (current `main`, sample plan and mapping, mapping extended with the
`directoryRoles` entry above):

```markdown
<summary>➕ msgraph_resource <b><code>conditional_access_policies["require_phish_resistant_admins"]</code></b></summary>

| Attribute | Value |
| ----------- | ------- |
| body.conditions.applications.includeApplications | `All` |
| body.conditions.clientAppTypes | `all` |
| body.conditions.users.excludeGroups | `22222222-2222-4222-8222-222222222222` |
| body.conditions.users.excludeUsers | `11111111-1111-4111-8111-111111111111` |
| body.conditions.users.includeRoles | `62e90394-69f5-4237-9190-012177145e10`<br>`194ae4cb-b126-40b2-bd5b-6091b380977d`<br>…<br>`aaaaaaaa-0000-4000-8000-00000000c0de` |
| body.displayName | `Require phishing-resistant MFA for admins` |
| body.grantControls.authenticationStrength.id | `00000000-0000-0000-0000-000000000004` |
| body.state | `enabled` |
```

With this feature:

```markdown
<summary>➕ msgraph_resource <b><code>conditional_access_policies["require_phish_resistant_admins"]</code></b> — <code>🔐 CA policy</code> <code>Require phishing-resistant MFA for admins</code> <code>🟢 On</code></summary>

| Attribute | Value |
| ----------- | ------- |
| body.conditions.applications.includeApplications | `All cloud apps` |
| body.conditions.clientAppTypes | `all` |
| body.conditions.users.excludeGroups | `👥 CA Exclusion - Emergency` |
| body.conditions.users.excludeUsers | `👤 Break Glass Account` |
| body.conditions.users.includeRoles | `🛡️ Global Administrator`<br>`🛡️ Security Administrator`<br>…<br>`🛡️ Tier-0 Helpdesk (custom)` |
| body.displayName | `Require phishing-resistant MFA for admins` |
| body.grantControls.authenticationStrength.id | `🔑 Phishing-resistant MFA` |
| body.state | `enabled` |

<details><summary>🆔 Identifiers (19)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| All cloud apps | `All` | built-in keyword |
| CA Exclusion - Emergency | `22222222-2222-4222-8222-222222222222` | mapping: groups |
| Break Glass Account | `11111111-1111-4111-8111-111111111111` | mapping: users |
| Global Administrator | `62e90394-69f5-4237-9190-012177145e10` | built-in |
| … | … | … |
| Tier-0 Helpdesk (custom) | `aaaaaaaa-0000-4000-8000-00000000c0de` | mapping: directoryRoles |
| Phishing-resistant MFA | `00000000-0000-0000-0000-000000000004` | built-in (path hint) |

</details>

<details><summary>Provider settings</summary>
…
</details>
```

An update keeps the feature 148 collection diff, with names:

```markdown
| body.conditions.users.excludeGroups | `👥 CA Exclusion - Emergency` | `👥 CA Exclusion - Emergency`<br>➕ `👥 CA Exclusion - Service Accounts` |
```

First-party applications and keywords:

```markdown
| body.conditions.applications.includeApplications | `💻 Microsoft Graph`<br>`💻 Windows Azure Service Management API`<br>`💻 Office 365 Exchange Online`<br>`💻 Azure Portal` |
| body.conditions.applications.excludeApplications | `Microsoft Admin Portals` |
```

An ambiguous GUID stays raw; the legend shows the candidates:

```markdown
| body.conditions.users.excludeUsers | `44444444-4444-4444-8444-444444444444` |

| Name | ID | Source |
| ------ | ---- | -------- |
| Jane Doe | `44444444-4444-4444-8444-444444444444` | mapping: users (ambiguous) |
| Jane Doe Automation | `44444444-4444-4444-8444-444444444444` | mapping: servicePrincipals (ambiguous) |
```

Two different IDs that resolve to the same name show the ID inline (Maintainer answer
to question 2):

```markdown
| body.conditions.users.excludeUsers | ➖ `👤 John Smith (aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa)`<br>➕ `👤 John Smith (bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb)` |
```

### Existing resolutions

An `azurerm_role_assignment` today (from `artifacts/comprehensive-demo.md`):

```markdown
<summary>➕ azurerm_role_assignment <b><code>rg_reader</code></b> — <code>👤 Jane Doe</code> → <code>🛡️ Reader</code> on <code>📁 rg-tfplan2md-demo</code></summary>

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-tfplan2md-demo` in subscription `🔑 Production (12345678-1234-1234-1234-123456789012)` |
| role_definition_id | `🛡️ Reader` (`acdd72a7-3385-48ef-bd42-f606fba81ae7`) |
| principal_id | `👤 Jane Doe (User)` [`00000000-0000-0000-0000-000000000001`] |
| principal_type | `👤 User` |
| role_definition_name | `🛡️ Reader` |
```

With this feature (this summary line shows no ID today, so it looks the same):

```markdown
<summary>➕ azurerm_role_assignment <b><code>rg_reader</code></b> — <code>👤 Jane Doe</code> → <code>🛡️ Reader</code> on <code>📁 rg-tfplan2md-demo</code></summary>

| Attribute | Value |
| ----------- | ------- |
| scope | `📁 rg-tfplan2md-demo` in subscription `🔑 Production` |
| role_definition_id | `🛡️ Reader` |
| principal_id | `👤 Jane Doe` |
| principal_type | `👤 User` |
| role_definition_name | `🛡️ Reader` |

<details><summary>🆔 Identifiers (3)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Jane Doe | `00000000-0000-0000-0000-000000000001` | mapping: users |
| Reader | `acdd72a7-3385-48ef-bd42-f606fba81ae7` | built-in |
| Production | `12345678-1234-1234-1234-123456789012` | mapping: subscriptions |

</details>
```

Generic attributes resolved today:

```markdown
Today:              | tenant_id | `🏢 Contoso Corp (12345678-1234-1234-1234-123456789012)` |
                    | subscription_id | `Production (d1828a48-fced-4ea2-b2ec-4b9623f327fd)` |
                    | role_definition_id | `🛡️ Owner (8e3af657-a8ff-443c-a75c-2fe8c4bcb635)` |
                    | app_role_id | `🛡️ User.Read.All (df021288-bdef-4463-88db-98f22de89214)` |
With this feature:  | tenant_id | `🏢 Contoso Corp` |
                    | subscription_id | `🔑 Production` |
                    | role_definition_id | `🛡️ Owner` |
                    | app_role_id | `🛡️ User.Read.All` |
                    plus one legend row each
With --no-resolve-guids: today's formats, no legend
```

### Summary lines

Today all five sample resources look alike once collapsed. With this feature (inner
`<code>`/`<b>` markup abbreviated):

```text
➕ msgraph_resource conditional_access_policies["require_phish_resistant_admins"] — 🔐 CA policy  Require phishing-resistant MFA for admins  🟢 On
🔄 msgraph_resource conditional_access_policies["block_legacy_auth"] — 🔐 CA policy  Block legacy authentication  🟢 On | 1 🔧 body.conditions.users.excludeGroups
🔄 msgraph_resource conditional_access_policies["require_mfa_guests"] — 🔐 CA policy  Require MFA for guests  🧪 Report-only → 🟢 On | 1 🔧 body.state
➕ msgraph_resource named_location[0] — 📍 Named location  Corporate egress
🔄 msgraph_update_resource cross_tenant_partner["fabrikam"] — 🤝 Cross-tenant partner  🏢 Fabrikam Ltd | 2 🔧 body.b2bCollaborationInbound.usersAndGroups.targets[0].target, …
```

Kind, name and state are each a separate code span, as in
[design-options.html](design-options.html), decision 3, option S3.

Existing resource types, with the IDs in the legend:

```text
Today:              ➕ azuread_app_role_assignment graph_user_read — 👤 Deployment Pipeline (66666666-6666-4666-8666-666666666666) → 🛡️ User.Read.All → 🎯 Microsoft Graph (77777777-7777-4777-8777-777777777777)
With this feature:  ➕ azuread_app_role_assignment graph_user_read — 💻 Deployment Pipeline → 🛡️ User.Read.All → 🎯 Microsoft Graph
With --no-resolve-guids: today's line
```

### Known-after-apply

When the configuration sets `excludeLocations` directly from
`msgraph_resource.named_location[0].id` (today:
`(known after apply: msgraph_resource.named_location[0])`):

```markdown
| body.conditions.locations.excludeLocations | `📍 Corporate egress` (known after apply: id of `msgraph_resource.named_location[0]`) |
```

### Drift

Today:

```markdown
<details><summary>🚩 azuread_group <code>azuread_group.ca_exclusion</code> — 1 <code>members</code> entry not managed by any <code>azuread_group_member</code> in this state: <code>40404040-4040-4040-8040-404040404040</code></summary>

- ➕ <code>40404040-4040-4040-8040-404040404040</code>

</details>
```

With this feature:

```markdown
<details><summary>🚩 azuread_group <code>azuread_group.ca_exclusion</code> — <code>👥 CA Exclusion - Emergency</code> — 1 <code>members</code> entry not managed by any <code>azuread_group_member</code> in this state: <code>👤 Sam Patel</code></summary>

- ➕ <code>👤 Sam Patel</code>

<details><summary>🆔 Identifiers (1)</summary>

| Name | ID | Source |
| ------ | ---- | -------- |
| Sam Patel | `40404040-4040-4040-8040-404040404040` | mapping: users |

</details>

</details>
```

### Unresolved GUIDs file

```json
{
  "unresolved": [
    {
      "id": "aaaaaaaa-0000-4000-8000-00000000c0de",
      "paths": [
        "module.ca.msgraph_resource.conditional_access_policies[\"require_phish_resistant_admins\"]: body.conditions.users.includeRoles"
      ]
    }
  ]
}
```

- Entries are sorted by ID (lower case); each ID appears once; paths are sorted and
  unique. A collection element reports the collection path, as the compact row shows it.
- The file is written even when nothing is unresolved (`{ "unresolved": [] }`).

```text
tfplan2md plan.json --principal-mapping principals.json --unresolved-guids unresolved.json
<lookup script> unresolved.json principals.json
```

The script requires a signed-in Azure CLI session with permission to read directory
objects. It adds users, groups and service principals to their sections, never
overwrites existing entries, creates the mapping file if it does not exist, and reports
IDs it could not find.

## Dependencies and Conflicts

- **Prerequisite fix.** msgraph summary lines do not show `displayName` today, although
  feature 146 promised it: their explicit summary mapping skips the generic identity
  lookup. A separate bug-fix work item fixes this, together with the other leftover
  defects from issue #674 idea 9, and ships first. This feature builds the kind, the
  cross-tenant identity and the state on top of that fix and must not start
  implementation before it is merged.
- **Feature 148** (`docs/features.md`, Compact Collection Diffs) states that feature 147
  shows names "as annotations beside raw values". With decision R3, the cell shows the
  name and the legend holds the GUID. Equality by raw value, as feature 148 requires, is
  unchanged.
- **Feature 159** (ABAC conditions) specifies that other GUIDs in a condition resolve
  only with `--resolve-all-guids`. That option no longer exists; by the Maintainer's
  answer to question 4 they resolve by default and stay unresolved with
  `--no-resolve-guids`. The `docs/features.md` paragraph "ID resolution" is updated.
- **Feature 163** (F3) requires that large-value presentation never bypasses
  resolution; this feature keeps that rule. **Feature 163 (F2)** shows a long Azure
  DevOps descriptor's display value in the table and display value plus descriptor in
  `Large values`; with the alignment the descriptor moves to the legend instead (open
  question 14).
- **Existing attribute-specific resolution changes presentation** (Maintainer answer to
  question 1). This supersedes the table formats specified by:
  - feature 005 and the Enhanced Azure Role Assignment Display section
    (`name (Type)` [`GUID`], role `name` (`GUID`)),
  - features 042 and 043 and the Azure Resource Display Enhancements section
    (subscription, tenant and role definition `DisplayName (ID)`, the Visual Icons
    table, subscriptions in readable scopes),
  - features 086 and 098 and the Azure DevOps sections (`DisplayName (descriptor)` in
    member and administrator tables, `🗃️ DisplayName [GUID]` repositories),
  - feature 124 (`app_role_id` shown with its GUID).
  Which names these attributes get and their icons in table cells do not change; their
  summary lines follow
  [Summary lines of existing resource types](#summary-lines-of-existing-resource-types).
  The `docs/features.md` sections and README paragraphs that describe these formats are
  updated (see [Documentation](#documentation)).
- **Snapshot, test and demo impact.** The alignment changes output for plans that
  contain no generic resources at all. On `main`, the old formats appear in 10 snapshot
  files under `src/tests/Oocx.TfPlan2Md.TUnit/TestData/Snapshots`, in unit tests of the
  role assignment, principal, entity and Azure DevOps formatters, in 17 generated files
  under `artifacts/` (among them `comprehensive-demo.md`, `role.md`,
  `azure-display-enhancements-demo.md`, `azuredevops-feature-096.md`,
  `tenant-mapping-uat.md` and the six `uat-details-*.md` files) and in
  `examples/comprehensive-demo/report.md` and `report-with-sensitive.md`. All are
  regenerated; UAT covers existing resolutions (a role assignment, `tenant_id`, a scope
  with a mapped subscription, an Azure DevOps member table) as well as generic
  resources.
- **Website.** `website/src/examples` (examples 5, 6 and 9) show the old formats. They
  belong to the Web Designer and are updated after this feature ships.
- The earlier draft's `release-notes.md` placeholder in this folder belongs to the
  Release Manager and is left unchanged.

## Success Criteria

Activation and sources:

- [ ] Without `--no-resolve-guids`, a randomly generated standalone GUID that exactly
  matches a user mapping entry resolves in an arbitrary attribute path of any resource
  type, including `msgraph_resource`, `msgraph_update_resource` and `azapi_resource`
  bodies.
- [ ] Every GUID-keyed mapping section, existing and new, can be the source of a
  resolution.
- [ ] A GUID that is the `id`, `object_id` or `client_id` of a resource in `prior_state`
  or `planned_values` resolves to that resource's display identity without a mapping
  file.
- [ ] A user mapping entry wins over a plan resource and over a built-in name for the
  same GUID.
- [ ] `00000000-0000-0000-0000-000000000004` resolves to Phishing-resistant MFA under
  `body.grantControls.authenticationStrength.id` and stays raw in an attribute without
  a matching path hint.
- [ ] `00000003-0000-0000-c000-000000000000` resolves to Microsoft Graph under an
  `includeApplications` path and stays raw elsewhere.
- [ ] The three built-in authentication strengths, the Entra built-in role templates
  from Microsoft's reference (including Global Administrator, Security Administrator
  and Directory Synchronization Accounts) and the four first-party applications named
  in this specification resolve offline.
- [ ] The Conditional Access keywords listed in this specification resolve to their
  labels under their category's path hint, and `clientAppTypes = all` stays unchanged.
- [ ] `directoryRoles`, `applications` (keyed by client ID) and `namedLocations` resolve,
  and a user entry overrides a built-in name for the same ID.
- [ ] The `roles` section continues to resolve Azure RBAC roles and is not read as
  directory roles.
- [ ] A GUID found in two user mapping sections without a selecting path hint stays raw,
  and the legend lists both candidates with `(ambiguous)`. Under a path hint, the hinted
  section is used.
- [ ] Mapping files without the new sections load and behave exactly as before.
- [ ] GUID matching is case-insensitive; the legend shows the ID as written in the plan.
- [ ] Non-GUID strings, partial GUIDs, Azure resource IDs and GUIDs inside larger text
  are unchanged.
- [ ] `--debug` reports the number of loaded entries per new section.
- [ ] Path hints and keywords match snake_case paths: `included_users = All` in an
  `azuread_conditional_access_policy` shows `All users`, and
  `authentication_strength_policy_id = 00000000-0000-0000-0000-000000000004` shows
  `🔑 Phishing-resistant MFA`.
- [ ] Built-in entries with random GUIDs resolve without a path hint: Global
  Administrator under `body.roleDefinitionId`, an Azure RBAC built-in role and a Graph
  application permission in an arbitrary attribute.
- [ ] A GUID that is the `id` of a plan resource without a display identity shows that
  resource's address; a resource's own `id`, `object_id` and `client_id` stay raw.

Rendering:

- [ ] A resolved value in an attribute table, a compact collection element, an indexed
  row and a `Large values` block shows icon and name only; an unresolved GUID stays in
  full.
- [ ] Every resource with at least one resolved value has one collapsed
  `🆔 Identifiers (N)` legend after its tables and `Large values` and before `Provider
  settings`, with Name, ID and Source per identifier, each identifier once, in order of
  first appearance, N equal to the number of rows.
- [ ] Source shows `mapping: <section>`, `plan: <address>`, `built-in`, `built-in (path
  hint)` or `built-in keyword` as applicable.
- [ ] A resource with nothing resolved has no legend.
- [ ] Two different IDs in one resource that resolve to the same name each show icon,
  name and full ID inline, and both are listed in the legend.
- [ ] A compact collection that removes one GUID and adds another still shows one ➖
  and one ➕ occurrence, whatever their names.
- [ ] The legend stays collapsed with `--details open` and renders acceptably with
  `--render-target bitbucket`.
- [ ] Reports with legends pass the repository's markdown lint and render correctly in
  GitHub and Azure DevOps pull request comments (UAT).

Existing resolutions:

- [ ] In every table where they appear, resolved values of `principal_id`,
  `user_principal_id`, `object_id` (azurerm), `principal_object_id`,
  `resource_object_id`, `role_definition_id`, `role_definition_resource_id`,
  `app_role_id`, `tenant_id`, `subscription_id`, management groups, subscriptions in
  readable scopes and Azure DevOps users, groups, projects and repositories show icon
  and name only, and each has a row in the resource's legend with the identifier today's
  format shows and the source.
- [ ] The `azurerm_role_assignment` table shows `` `👤 Jane Doe` `` and `` `🛡️ Reader` ``
  for the comprehensive demo's `rg_reader`, with no type label and no GUID in the cell,
  and a legend with three rows (principal, role, subscription: the summary line comes
  first).
- [ ] For the same plan and mapping, the name shown for each existing resolution is the
  name part of `main`'s output (no resolver picks a different name).
- [ ] Values that existing resolvers cannot name render as on `main`.
- [ ] Summary lines of existing resource types show resolved names without their IDs, and
  each of those IDs has a legend row. IDs without a name, IDs of same-name objects, IDs
  whose name comes from the resource's own attributes, and a resource's own IDs stay on
  the line. With `--no-resolve-guids` the lines are unchanged from `main`.
- [ ] A summary line and its table cell never disagree: an ID that the cell names is named on
  the line, for example `🛡️ Global Administrator` on an
  `azuread_directory_role_assignment`, and an ID that is raw or ambiguous in the cell is raw
  on the line.
- [ ] A tenant root management group shows `🗂️ Tenant Fabrikam Ltd root`, without the tenant
  ID, in table cells and on summary lines, and the legend lists the ID.
- [ ] A principal on a summary line has the icon of its resolved kind: a service principal
  shows 💻, as its table cell does.
- [ ] Other GUIDs in an ABAC condition resolve by default under this feature's sources
  and appear in the condition's `Referenced IDs` table; with `--no-resolve-guids` they
  stay `not resolved`.

Summary lines:

- [ ] `msgraph_resource` and `msgraph_update_resource` summary lines show the kind for
  each of the seven listed `url` values, with or without a trailing object ID segment,
  and no kind for other `url` values.
- [ ] Conditional Access policy summary lines show 🟢 On, 🧪 Report-only or ⚪ Off, and
  `before → after` when an update changes the state.
- [ ] A cross-tenant partner's summary line shows its resolved tenant name, or the full
  tenant ID when unresolved.

Known-after-apply and drift:

- [ ] A known-after-apply value whose static reference points to a plan resource with a
  display identity shows that resource's icon, name and reference; other
  known-after-apply values render as today.
- [ ] Drift values resolve, including collection drift `members` (the sample's
  `40404040-4040-4040-8040-404040404040` shows `👤 Sam Patel`), and a per-resource drift
  entry shows the resource's display identity.
- [ ] A drift entry with a resolved value contains one collapsed `🆔 Identifiers (N)`
  legend inside the expanded entry; a drift entry with nothing resolved has none.
- [ ] A known-after-apply value driven by `each.value` or a local stays
  `(known after apply)`.

Unresolved GUIDs and script:

- [ ] `--unresolved-guids` writes the documented JSON with every considered but
  unresolved GUID, its addresses and paths, sorted and de-duplicated; an empty result
  writes an empty list; the report is byte-identical with and without the option.
- [ ] An unwritable `--unresolved-guids` path fails with a non-zero exit code and a
  clear message.
- [ ] The lookup script, run against a mapping file and an unresolved file, adds found
  users, groups and service principals to the right sections without overwriting
  existing entries, and is documented with its prerequisites.
- [ ] Report generation performs no network access with any combination of options.

Opt-out and safety:

- [ ] With `--no-resolve-guids`, attribute tables, collections, `Large values`, drift,
  ABAC conditions and known-after-apply hints render exactly as before this feature,
  including today's inline formats of existing resolutions, and no legend is rendered:
  every snapshot that exists on `main` before this feature passes unchanged when
  rendered with `--no-resolve-guids`, except msgraph summary lines, which still show
  kind, display name and state.
- [ ] A masked value whose underlying value is a mapped GUID shows only the existing
  sensitive placeholder, adds no legend row and is not written to the unresolved file;
  with `--show-sensitive` it resolves like any visible value.
- [ ] A mapping or plan name containing `|`, backticks, `<`, `>` or `&` renders safely in
  table cells, legends, summary lines and drift.

Documentation:

- [ ] README and `docs/features.md` describe both options, the three new mapping
  sections with export commands, the sources and precedence, path hints, the legend, the
  summary additions and the lookup script.
- [ ] No mention of the abandoned opt-in option remains outside work-item history:
  `git grep -niE "resolve[-_ ]?all[-_ ]?guids" -- . ':!docs/features' ':!docs/issues' ':!docs/workflow'`
  returns nothing. On `main` it returns two hits: `docs/features.md` (ABAC ID
  resolution paragraph) and
  `src/Oocx.TfPlan2Md/Platforms/Azure/RoleAssignmentConditions/ConditionReferences.cs`
  (XML comment).
- [ ] The compact-collection statement in `docs/features.md` about names "as annotations
  beside raw values" is updated to the R3 rendering.
- [ ] No description or example of an old inline format remains for a table cell in
  README or `docs/features.md`:
  ``git grep -niE '\(`?([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[a-z]+-guid|abc-123[^)]*|descriptor|vssgp\.[^)]*)`?\)?|\[`?([0-9a-f]{8}-[0-9a-f]{4}-|guid\])' -- README.md docs/features.md``
  returns only the same-name exception, the description of
  `--no-resolve-guids` and README's description of the `azdoGroups` mapping keys. On
  `main` it returns 16 hits: README.md lines 424 (`azdoGroups` keys, stays) and 428
  (descriptor and `🗃️ DisplayName [GUID]` formats); `docs/features.md` lines 1097
  (`key_vault_id` scope), 1115 (`subscription_id`), 1143 (`tenant_id`), 1159
  (`role_definition_id`), 1260 (`azurerm_role_management_policy` summary line, updated to the name),
  1269 and 1271 (Visual Icons table), 1426 and 1427 (role assignment example table), 1531
  (`Display Name (Type) [guid]`), 1696 and 1697 (Azure DevOps descriptors), 1801 and
  1840 (Azure DevOps repositories).

## Open Questions

Decisions A3, R3, S3, L0 and U3 and the related improvements were made by the
Maintainer on 2026-12-11 before this specification was written.

### Resolved at the specification gate (2026-12-11)

The Maintainer answered questions 1 to 8. The specification above is written against
these answers; `state.json` records each decision.

| # | Question | Decision |
| --- | ---------- | ---------- |
| 1 | Do attributes resolved today keep their `name (GUID)` formats? | **Reversed:** no. They align to R3: icon and name only in the table cell, full ID in the legend (see [Existing resolutions](#existing-resolutions-aligned-to-r3)). |
| 2 | Two different GUIDs in one resource with the same name? | Confirmed: name and full GUID inline, the only exception to name-only cells. |
| 3 | Where does a drift entry show the full IDs? | Confirmed: a collapsed `🆔 Identifiers (N)` legend inside the drift entry. |
| 4 | Do other ABAC condition GUIDs (feature 159, R4) resolve by default? | Confirmed: yes, in the condition section's existing presentation; off with `--no-resolve-guids`. |
| 5 | Do path hints and keywords cover `azuread_conditional_access_policy` snake_case paths? | Confirmed: yes. |
| 6 | Do built-in catalogs with random GUIDs resolve in any attribute? | Confirmed: yes; only non-random IDs need a path hint. |
| 7 | How is a plan resource without a display identity named; does a resource's own ID resolve to itself? | Confirmed: by its address; a resource's own `id`, `object_id` and `client_id` stay raw. |
| 8 | Does known-after-apply naming follow `each.value` through locals? | Confirmed: no; direct resource references only. |

### Open

Each question is recorded in `state.json` with the assumption this specification is
written against. Questions 13 to 16 change visible output; they follow from the answer
to question 1, which does not settle them.

- **Q9 — What counts as a randomly generated GUID?** Assumed: an RFC 4122 version 4 GUID
  (version digit `4`, variant digit `8`, `9`, `a` or `b`); every other GUID is treated
  as a well-known ID that needs a path hint.
- **Q10 — Which GUIDs go into the `--unresolved-guids` file?** Assumed: random GUIDs anywhere
  and non-random GUIDs under a path hint that found no name; ambiguous GUIDs are left
  out because they are in the legend; the file is computed the same way whether or not
  `--no-resolve-guids` is set.
- **Q11 — What does the lookup script cover, and where does it ship?** Assumed: users, groups
  and service principals through `getByIds`; remaining IDs are also tried as
  application client IDs and added to `applications`. Custom directory roles and named
  locations are not directory objects and use the documented export commands. The
  script ships in the repository, location chosen by the Architect, and is not
  required inside the Docker image.
- **Q12 — What if several plan resources share an indexed ID** (for example an application
  and its service principal share a client ID)? Assumed: the value resolves when they
  agree on the name, and stays raw like an ambiguous mapping when they do not.
- **Q13 — Does the alignment cover subscriptions inside readable scopes?** The scope
  formatter turns Azure resource IDs in `scope`, `key_vault_id` and similar attributes
  into readable text that names the subscription with its ID. Assumed: yes, the cell
  names the subscription only and the legend holds its ID; an unresolved subscription
  stays as today. Scopes in summary lines follow the same rule (question 15).

  ```markdown
  Assumed:      | key_vault_id | Key Vault `🆔 kv-tfplan2md` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 Production` |   plus a legend row
  Alternative:  | key_vault_id | Key Vault `🆔 kv-tfplan2md` in resource group `📁 rg-tfplan2md-demo` of subscription `🔑 Production (12345678-1234-1234-1234-123456789012)` |
  ```

- **Q14 — Does the alignment cover Azure DevOps entities?** Assumed: yes. Users, groups,
  projects and repositories in attribute tables, member and administrator tables and
  the build definition repository table show icon and name; the descriptor or GUID
  moves to the legend. A long descriptor that resolves to a short name no longer gets a
  `Large values` entry (feature 163, F2), because its identifier is in the legend.

  ```markdown
  Assumed:      | ➕ | `👥 Platform Readers` |        | `TfsGit` | `🗃️ Infrastructure-Platform` | …
  Alternative:  | ➕ | `👥 Platform Readers (vssgp.Uy0xLTktMTU1MTM…)` |   | `TfsGit` | `🗃️ Infrastructure-Platform (a1b2c3d4-e5f6-7a8b-9c0d-1e2f3a4b5c6d)` | …
  ```

- **Q15 — Do summary lines of existing resource types drop their IDs too?** Some summary
  lines show IDs today. **Decided at UAT (2026-12-12): yes**, names only, with the IDs in
  the legend. This supersedes the answer given at the specification gate (keep the IDs).
  See [Summary lines of existing resource types](#summary-lines-of-existing-resource-types).

  ```markdown
  Decided:     ➕ azuread_group_member devops_jane — `👥 DevOps Team` → `👤 Jane Doe`   IDs only in the legend
  Superseded:  ➕ azuread_group_member devops_jane — `👥 DevOps Team` (`5f1e…-full-guid`) → `👤 Jane Doe` (`0000…-full-guid`)
  ```

- **Q16 — How does `--no-resolve-guids` render existing resolutions?** Assumed: in today's
  inline formats without legends, so the output with `--no-resolve-guids` equals the
  output before this feature and no ID is hidden. Alternatives: keep R3 and the legend
  for existing resolutions only, or switch existing resolution off as well (a feature
  loss).

  ```markdown
  Assumed:      | tenant_id | `🏢 Contoso Corp (12345678-1234-1234-1234-123456789012)` |   no legend
  Alternative:  | tenant_id | `🏢 Contoso Corp` |   legend with the existing resolutions only
  Alternative:  | tenant_id | `12345678-1234-1234-1234-123456789012` |
  ```
