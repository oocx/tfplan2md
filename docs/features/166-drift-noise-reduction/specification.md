# Feature: Drift Noise Reduction

## Overview

The `🌀 Drift Detected` section exists to show reviewers changes made outside Terraform.
Three kinds of harmless drift still bury those changes:

1. **Provider read-back noise (#669).** After a provider upgrade, many resources report an
   attribute that was empty in state and now has a value, such as `url` on
   `azurerm_storage_container` or `user_assigned_identity_id` on
   `azurerm_federated_identity_credential`. Feature 145 already shipped the first two
   proposals of #669: grouping of identical drift and the `--drift <all|relevant|none>`
   option. Its grouping key includes the after value, though, and these values differ per
   resource (each container has its own URL). So 35 containers still produce 35 separate
   entries. Feature 145 left #669's third proposal, flagging likely provider read-back,
   explicitly out of scope. This feature delivers it.

2. **Parent collections that trail their child resources (#683).** An NSG's
   `security_rule`, a route table's `route` and a virtual network's `subnet` are copies of
   rules, routes and subnets that Terraform often manages as separate resources
   (`azurerm_network_security_rule`, `azurerm_route`, `azurerm_subnet`). When a saved plan
   is applied, the parent's copy in state can lag behind the children. Every later plan then
   reports the difference as drift on the parent, and keeps doing so until the next apply. A
   reviewer cannot tell this harmless case apart from the one drift exists to catch: a rule
   or route that someone added outside Terraform. Today one added route produces one drift
   entry per route attribute, and nothing says that a managed `azurerm_route` already
   accounts for it.

   The same pattern hits Azure AD and Azure DevOps group membership. `azuread_group.members`
   and the `members` and `administrators` lists of `azuredevops_group` and `azuredevops_team`
   trail their `azuread_group_member`, `azuredevops_group_membership`,
   `azuredevops_team_members` and `azuredevops_team_administrators` resources in the same way.

3. **Churn the user already knows about (#669).** Some attributes change on every refresh
   without anyone touching the resource, such as `size` on `azuredevops_git_repository`
   (about 25 entries in #669's example), or after a known provider change, such as
   `repository[0].branch_name` on `azuredevops_build_definition`. Only the user knows which
   of these are harmless in their estate. Today they can only drop all drift
   (`--drift none`) or keep all of it.

The plan JSON already holds everything needed to tell the first two cases apart: the
drift entries and the refreshed `prior_state`, which includes the child resources. The
third case needs the user to say which drift is accepted.

Current output for one added route that a managed `azurerm_route` accounts for, and two
storage containers that gained a `url` (tfplan2md 1.52.0):

```markdown
## 🌀 Drift Detected

<details><summary>🌀 1 azurerm_route_table resources — <code>route["route-b"].address_prefix</code>:  → <code>10.250.0.0/24</code></summary>

- <code>azurerm_route_table.hub</code>

</details>
<details><summary>🌀 1 azurerm_route_table resources — <code>route["route-b"].name</code>:  → <code>route-b</code></summary>

- <code>azurerm_route_table.hub</code>

</details>
<details><summary>🌀 1 azurerm_route_table resources — <code>route["route-b"].next_hop_in_ip_address</code>:  → <code>10.0.0.4</code></summary>

- <code>azurerm_route_table.hub</code>

</details>
<details><summary>🌀 1 azurerm_route_table resources — <code>route["route-b"].next_hop_type</code>:  → <code>VirtualAppliance</code></summary>

- <code>azurerm_route_table.hub</code>

</details>
<details><summary>🌀 1 azurerm_storage_container resources — <code>url</code>:  → <code>https://st.blob.core.windows.net/data</code></summary>

- <code>azurerm_storage_container.data</code>

</details>
<details><summary>🌀 1 azurerm_storage_container resources — <code>url</code>:  → <code>https://st.blob.core.windows.net/logs</code></summary>

- <code>azurerm_storage_container.logs</code>

</details>
```

## User Goals

- **See real out-of-band changes first.** A rule, route, subnet or member that no
  Terraform resource in this state manages separately stands out at the top of the drift
  section, whether the parent's other elements are managed inline or as child resources.
  It is not buried among harmless entries.
- **Skip harmless drift with confidence.** When a parent collection only trails its managed
  child resources, the reviewer sees one short entry that says so and names the matching
  child resources. They do not have to unpack the `.tfplan` file, compare states or search
  the activity log.
- **Scale with provider upgrades.** Many resources whose attribute went from no value to a
  value after a refresh produce one entry per resource type and attribute, not one per
  resource. That entry is labelled as likely provider read-back.
- **Silence known churn on purpose.** A pipeline owner can name the resource types and
  attributes whose drift their team has accepted. That drift leaves the report, and a
  short note keeps it visible that something was silenced.
- **Lose nothing silently.** Every drifted resource address, every affected element and
  every after value stays available behind a collapsed `<details>` list. Drift hidden by an
  ignore rule is counted and listed by address.

## Scope

### In Scope

#### 1. Classifying parent-collection drift against managed child resources (#683)

Classification applies to these relationships, which tfplan2md's parent-child grouping
already knows:

| Parent type | Collection | Child resource type | Elements identified by |
|---|---|---|---|
| `azurerm_network_security_group` | `security_rule` | `azurerm_network_security_rule` | `name` |
| `azurerm_route_table` | `route` | `azurerm_route` | `name` |
| `azurerm_virtual_network` | `subnet` | `azurerm_subnet` | `name` |
| `azuread_group` | `members` | `azuread_group_member` | member object ID |
| `azuredevops_group` | `members` | `azuredevops_group_membership` | member descriptor |
| `azuredevops_team` | `members` | `azuredevops_team_members` | member descriptor |
| `azuredevops_team` | `administrators` | `azuredevops_team_administrators` | administrator descriptor |

The first three are *object collections*: each element is a named object with its own
attributes. The last four are *member collections*: each element is a single ID or
descriptor.

- **Which parents are classified.** Every drifted parent of a listed type whose drift
  changes one of the listed collections. This holds whether or not `prior_state` contains
  any child resource for it (Maintainer decision Q6). An object collection is classified
  only when it is matched by element name (Feature 158's rules). Otherwise it renders as
  today.
- **Which children belong to a parent.** A child belongs to a parent when it refers to the
  parent the way the existing parent-child grouping recognises. For the azurerm network
  types, this is the parent's name in the same resource group. For the member types, it is
  the group or team reference that the grouping uses. Children in any module of the same
  state count.
- **When a child manages an element.** For object collections, a child manages the element
  with the same `name`. For member collections, a child manages every member it lists. One
  `azuredevops_group_membership`, `azuredevops_team_members` or
  `azuredevops_team_administrators` resource can list several members.
- **How each changed element is classified.** Only elements that the drift added, removed
  or changed are classified. A member is only ever added or removed.

  | Class | Element change | Condition |
  |---|---|---|
  | **Matches managed child** | added | A child of this parent manages the element. For object collections, every attribute that both the element and the child have also holds the same value on both. Attributes that only the element has are ignored. |
  | **Matches managed child** | changed (objects only) | A child with the same name belongs to this parent. For every attribute the drift changed on the element, the child has an attribute of the same name with the same value as the element's after value. |
  | **Matches managed child** | removed | The parent has at least one child of this relationship in `prior_state`, and none of them manages the element. |
  | **Not managed in this state** | added or changed | No child of this parent manages the element. This includes parents that have no child of this relationship at all. |
  | **Not managed in this state** | removed | The parent has no child of this relationship in `prior_state`. |
  | **Differs from managed child** | added (objects only) | A child with the same name belongs to this parent, but an attribute that both have holds a different value. |
  | **Differs from managed child** | changed (objects only) | A child with the same name belongs to this parent, but at least one changed attribute is missing on the child or has a different value there. |
  | **Differs from managed child** | removed | A child of this parent still manages the element. |

  Why added and changed elements differ: some inline attributes exist only on the
  parent's copy, such as a subnet's `security_group`, which a separate association
  resource manages. An added subnet always carries that attribute, and its existence is
  fully accounted for by its `azurerm_subnet`. A *change* to such an attribute on an
  existing element is something the child cannot account for, so it needs review.

  Why removals depend on the parent having children: a removed element counts as matching
  only because a Terraform-destroyed child explains it (Maintainer decision Q3). A parent
  that has no child resources at all manages its elements inline or not at all, so nothing
  can explain the removal, and it needs review.

- **Rendering.**
  - **Elements that need attention** are elements that are *not managed in this state* or
    *differ from their managed child*. Each parent and collection with such elements gets
    one entry. The entry names the parent type, address and collection, and how many
    elements need attention and their names or values. It lists each such element with
    its change marker (➕, 🔄, ❌). For object elements, it also lists the changed
    attributes, Before → After. These entries come before every other drift entry.
  - **Member values** are displayed the way today's collection drift displays the same
    attribute.
  - **Wording.** An element that is not managed is described as *not managed by any
    `<child type>` in this state*. Words that assert intent or a cause, such as "manual",
    "ClickOps" or "out-of-band", are not used: the child may legitimately live in another
    root module. An element that differs names the child resource's address. Where a
    changed attribute differs, the line shows the managed resource's value. Where the child
    lacks the attribute, it says so.
  - **Elements that match managed children** are grouped across parents by parent type and
    collection, in one collapsed entry per group (Maintainer decision Q4). The summary
    names the parent type, the number of parents, the collection and the child resource
    type. The expanded list has one line per parent address with its matched elements:
    change marker, element name or member value, and the address of the managing child
    resource. For a removed element, the line says that no child manages it any more. These
    groups come after all other drift entries and are ordered by parent type, then
    collection.
  - **Replaced entries.** A classified parent's drift entries for a classified collection,
    both scalar groups and Feature 148 collection entries, are replaced by the
    classified output. Drift on the parent's other attributes, such as `tags` or
    `display_name`, renders as today.
- **Child drift is untouched.** A child resource's own drift entries and planned changes
  render exactly as today. The classification hides nothing that a child's own drift
  would show.

#### 2. Grouping likely provider read-back drift (#669, proposal 3)

- **Which drift is read-back.** A scalar drift entry is likely provider read-back when the
  attribute exists in the before value with `null`, and the after value is a known,
  non-null string, number or boolean.
- **What never counts as read-back:**
  - an attribute of a collection element that the drift added (the element was absent,
    not `null`);
  - a newly added map key;
  - a whole collection or map that goes from `null` to a value;
  - any other transition.

  These keep today's rendering, so out-of-band additions are never labelled read-back.
- **Grouping.** Read-back entries are grouped by resource type and attribute path,
  whatever their after values (Maintainer decision Q1). Each group is one collapsed
  entry. The summary names the resource type, the number of resources, the attribute path,
  and that the value went from none to set as likely provider read-back. The expanded list
  shows each resource address with its after value. Sensitive values stay masked.
- **Entries not affected.** Drift entries that are not read-back keep Feature 145's
  grouping. This includes other attributes of the same resource.

#### 3. User-defined drift ignore rules (#669, Maintainer decision Q5)

- **Options.** Rules come from two sources (Maintainer decision Q9):
  - `--drift-ignore <rule>` can be given any number of times. Each occurrence adds one
    rule.
  - `--drift-ignore-file <file>` reads rules from a JSON file. It can be given any number
    of times, so a pipeline can combine a shared file with a repository-specific one.
- **Rule form.** `<resource type>.<attribute path>`:
  - The resource type is an exact Terraform resource type, such as
    `azuredevops_git_repository`, or `*` for every type.
  - The attribute path is written the way drift entries display it, for example `size`,
    `repository[0].branch_name`, `route["route-b"].address_prefix` or `tags.owner`.
  - `[*]` matches any index or element key at that position, for example
    `repository[*].branch_name`.
  - A rule matches its path and everything below it. `azurerm_storage_account.tags`
    ignores drift on every tag key.
  - Matching is case-sensitive. Rules select by resource type, never by resource address.
- **Examples.**

  ```text
  tfplan2md --drift-ignore azuredevops_git_repository.size plan.json
  tfplan2md --drift-ignore 'azuredevops_build_definition.repository[*].branch_name' \
            --drift-ignore azuredevops_git_repository.size plan.json
  tfplan2md --drift-ignore '*.etag' plan.json
  tfplan2md --drift-ignore-file drift-ignore.json plan.json
  tfplan2md --drift-ignore-file drift-ignore.json --drift-ignore '*.etag' plan.json
  ```

- **Rules file.** A JSON object with one property, `rules`: an array of objects. Each
  object has a required `rule`, a string in the rule form above, and an optional `reason`,
  a free-text string. JSON has no comments, so `reason` records why the team accepted the
  drift. The reason is not rendered in the report.

  ```json
  {
    "rules": [
      {
        "rule": "azuredevops_git_repository.size",
        "reason": "Repository size changes on every refresh."
      },
      {
        "rule": "azuredevops_build_definition.repository[*].branch_name",
        "reason": "azuredevops provider 1.16 trims the refs/heads/ prefix."
      },
      { "rule": "*.etag" }
    ]
  }
  ```

  An empty `rules` array is valid and adds no rules. The file is read as UTF-8, with or
  without a byte-order mark.
- **Combining sources.** The rules in effect are the union of every `--drift-ignore`
  rule and every rule from every `--drift-ignore-file`. A rule that appears more than once,
  with identical text, counts once. A drift change is ignored when any rule matches it.
  The order for the transparency note is: command-line rules in the order given, then
  each file's rules in file order, with the files in the order given. A repeated rule keeps
  its first position.

- **Effect.**
  - Ignored attribute changes are removed from drift before classification, read-back
    detection and grouping.
  - A resource whose drifted attributes are all ignored produces no drift entry.
  - A classified element whose changed attributes are all ignored is neither classified
    nor shown. A rule that names a whole classified collection, such as
    `azurerm_network_security_group.security_rule` or `azuread_group.members`, removes
    that collection's classification for every parent of the type.
  - In a Feature 148 collection entry, an ignored collection path is dropped from the
    entry. An entry with no paths left is not shown.
  - Rules apply only to drift. Planned resource changes are never filtered.
  - Rules apply to the drift that `--drift all` or `--drift relevant` selects.
    `--drift none` omits the section as today.
- **Transparency note.** When at least one rule matched, the drift section ends with one
  collapsed note (Maintainer decision Q8). Its summary gives the number of resources with
  ignored drift. The expanded list has one line per matching rule, in the order defined
  under *Combining sources*. The note does not show which source a rule came from. Each
  line gives the number of
  resources it matched and their addresses. When every drift entry is ignored, the section
  keeps its heading and shows only this note. Rules that match nothing produce no output
  and no warning.
- **Errors.** Every error below makes tfplan2md exit with a non-zero code, write the
  message to stderr and write no report. Each message names the problem, and for the
  file, the file path and the first invalid entry.
  - **Invalid rule**, from either source: a rule without a `.` separator, with an empty
    resource type or attribute path, or with unbalanced brackets or quotes. The message
    names the rule and shows the expected form.
  - **File not found or unreadable**, for example
    `Drift ignore file 'drift-ignore.json' was not found.`
  - **Invalid JSON**, with the parser's line and position, for example
    `Drift ignore file 'drift-ignore.json' is not valid JSON: line 4, position 7: ...`
  - **Wrong shape:** the top level is not an object; `rules` is missing or not an array;
    an entry is not an object; `rule` is missing, empty or not a string; `reason` is not a
    string; or an unknown property appears, at the top level or in an entry. Unknown
    properties are rejected so that a typo such as `"rul"` cannot silently ignore nothing.
    For example
    `Drift ignore file 'drift-ignore.json': rules[2] is missing the required property "rule".`
  - **Invalid rule in the file**, for example
    `Drift ignore file 'drift-ignore.json': rules[1]: invalid rule 'azuredevops_git_repository': expected <resource type>.<attribute path>, for example azuredevops_git_repository.size`

#### 4. Order of the drift section

Within `## 🌀 Drift Detected`, from top to bottom:

1. Parent entries with elements that need attention (⚠️).
2. All other drift entries, as rendered today (🌀 scalar groups, collection entries).
3. Groups of parent-collection elements that match managed children (🔁).
4. Likely provider read-back groups (📖).
5. The ignore-rule note (🔕).

No new headings are added inside the section. The style guide reserves H3 for module
grouping, so the summary-line icon tells the classes apart. The icons above are
illustrative. The Architect may pick others, provided they are distinct from the existing
action, drift and import icons and are recorded in `docs/report-style-guide.md`.

#### 5. Options, compatibility and documentation

- `--drift all`, `--drift relevant` and `--drift none` select drift exactly as today.
  Classification, read-back grouping and ignore rules apply only to the drift that the mode
  selects.
- `--drift-ignore` and `--drift-ignore-file` are the only new command-line options. Both
  appear in `--help`, the CLI table in `docs/features.md` and `README.md`. The rules file
  format is documented in `docs/features.md` with an example.
- Without `--drift-ignore` or `--drift-ignore-file`, plans without `resource_drift`, and plans without any drift on
  a listed parent collection or any read-back entry render as before.
- `docs/features.md` (Drift Detected section and CLI table), `docs/report-style-guide.md`
  (icons and drift order) and `README.md` (option list, and drift output if it describes
  it) describe the new behaviour.
- The output passes markdownlint and renders correctly in GitHub and Azure DevOps pull
  requests.

### Out of Scope

- **Parts of #669 already shipped in Feature 145.** Grouping identical drift and the
  `--drift` option are not changed. Their behaviour for entries that are not classified,
  read-back or ignored here stays as it is.
- **Ignore rules beyond the specified form:** rules by resource address, regular
  expressions, wildcards other than `*` for the type and `[*]` in the path, a JSON
  schema file for the rules file, and showing a rule's `reason` in the report.
- **Built-in ignore rules.** tfplan2md ships no default rules. Ordinary computed churn,
  such as `azuredevops_git_repository.size`, renders as today unless the user ignores it.
- **A flag that hides classified drift** (Maintainer decision Q2).
- **Other parent-child relationships**, such as DNS zones, which have no inline collection.
- **Children in another Terraform state.** They cannot be seen in the plan. Their elements
  are reported as not managed in this state, which is accurate.
- **Provider schemas.** tfplan2md does not learn which attributes are computed. The
  read-back rule is based only on the `null` → value shape.
- **Object collections that do not qualify for name matching** (for example duplicate or
  unknown names). Their drift renders as today.
- **Existing rendering details**, such as the empty cell for a missing before value in
  current drift entries, or the wording `1 … resources`. New entries use correct singular
  and plural.
- Planned resource changes, parent-child tables in Resource Changes, refactoring
  operations, relevant-attribute annotations and plan-status banners.

## User Experience

The example below shows the drift section for one plan, run as
`tfplan2md --drift-ignore azuredevops_git_repository.size plan.json`. In this plan:

- `azurerm_network_security_group.hub` gained rule `allow-any-inbound`, which has no
  `azurerm_network_security_rule` in this state, and a changed `deny-all`, which matches its
  managed rule;
- `azurerm_network_security_group.legacy` defines its rules inline, has no
  `azurerm_network_security_rule` at all, and gained `allow-rdp`;
- `azurerm_route_table.shared` reports `route-c` with a next hop its managed
  `azurerm_route.route_c` does not have;
- `azurerm_route_table.hub` gained `route-b`, which matches `azurerm_route.route_b`;
- `azurerm_route_table.spoke` lost `route-old`, and no `azurerm_route` of that name is left;
- `azuread_group.admins` gained a member that `azuread_group_member.bob` manages;
- two storage containers gained a `url`;
- three Git repositories changed `size`, and the rule ignores them.

Icons and exact wording are illustrative (see In Scope §4).

```markdown
## 🌀 Drift Detected

<details><summary>⚠️ azurerm_network_security_group <code>azurerm_network_security_group.hub</code> — 1 <code>security_rule</code> not managed by any <code>azurerm_network_security_rule</code> in this state: <code>allow-any-inbound</code></summary>

- ➕ <code>security_rule["allow-any-inbound"]</code>
  - <code>access</code>: <code>Allow</code>
  - <code>destination_port_range</code>: <code>*</code>
  - <code>direction</code>: <code>Inbound</code>
  - <code>priority</code>: <code>100</code>
  - <code>protocol</code>: <code>*</code>
  - <code>source_address_prefix</code>: <code>*</code>

</details>
<details><summary>⚠️ azurerm_network_security_group <code>azurerm_network_security_group.legacy</code> — 1 <code>security_rule</code> not managed by any <code>azurerm_network_security_rule</code> in this state: <code>allow-rdp</code></summary>

- ➕ <code>security_rule["allow-rdp"]</code>
  - <code>access</code>: <code>Allow</code>
  - <code>destination_port_range</code>: <code>3389</code>
  - …

</details>
<details><summary>⚠️ azurerm_route_table <code>azurerm_route_table.shared</code> — 1 <code>route</code> differs from its managed <code>azurerm_route</code>: <code>route-c</code></summary>

- 🔄 <code>route["route-c"]</code> — differs from managed <code>azurerm_route.route_c</code>
  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code> → <code>10.0.0.5</code> (managed resource has <code>10.0.0.4</code>)

</details>
<details><summary>🔁 1 azuread_group resource — <code>members</code> drift matches managed <code>azuread_group_member</code> resources</summary>

- <code>azuread_group.admins</code>: ➕ <code>00000002-aaaa-4bbb-8ccc-000000000002</code> (<code>azuread_group_member.bob</code>)

</details>
<details><summary>🔁 1 azurerm_network_security_group resource — <code>security_rule</code> drift matches managed <code>azurerm_network_security_rule</code> resources</summary>

- <code>azurerm_network_security_group.hub</code>: 🔄 <code>deny-all</code> (<code>azurerm_network_security_rule.deny_all</code>)

</details>
<details><summary>🔁 2 azurerm_route_table resources — <code>route</code> drift matches managed <code>azurerm_route</code> resources</summary>

- <code>azurerm_route_table.hub</code>: ➕ <code>route-b</code> (<code>azurerm_route.route_b</code>)
- <code>azurerm_route_table.spoke</code>: ❌ <code>route-old</code> (no <code>azurerm_route</code> manages it any more)

</details>
<details><summary>📖 2 azurerm_storage_container resources — <code>url</code>: no value → set, likely provider read-back</summary>

- <code>azurerm_storage_container.data</code>: <code>https://st.blob.core.windows.net/data</code>
- <code>azurerm_storage_container.logs</code>: <code>https://st.blob.core.windows.net/logs</code>

</details>
<details><summary>🔕 3 resources with drift ignored by <code>--drift-ignore</code></summary>

- <code>azuredevops_git_repository.size</code> — 3 resources: <code>azuredevops_git_repository.api</code>, <code>azuredevops_git_repository.infra</code>, <code>azuredevops_git_repository.web</code>

</details>
```

When a ⚠️ entry has both kinds of element, its summary counts them together, for example
`— 2 <code>route</code> elements need review: <code>route-c</code>, <code>route-x</code>`.

A member that is not managed, on a group without any membership resource:

```markdown
<details><summary>⚠️ azuredevops_group <code>azuredevops_group.release_managers</code> — 1 <code>members</code> entry not managed by any <code>azuredevops_group_membership</code> in this state: <code>aad.MDAwMDAwMDItYWFhYS00YmJi</code></summary>

- ➕ <code>aad.MDAwMDAwMDItYWFhYS00YmJi</code>

</details>
```

### Error behaviour

- An invalid `--drift-ignore` rule fails the run with a message such as
  `Invalid --drift-ignore rule 'azuredevops_git_repository': expected <resource type>.<attribute path>, for example azuredevops_git_repository.size`.
- A missing, unreadable, malformed or wrongly shaped `--drift-ignore-file` fails the run
  with a message that names the file and the first problem (see In Scope §3, *Errors*).
- Plan JSON with missing, partial or unexpected `prior_state` content is never an error.
  Parents are then classified as having no child resources.

## Success Criteria

Classification (#683):

- [ ] For each of the three object relationships, an added element that a managed child in
      `prior_state` accounts for (same name, same parent, equal values on every attribute
      both have) produces no per-attribute drift entries. Instead the element appears in a
      🔁 group with the child's address.
- [ ] An added `subnet` element whose `security_group` attribute has no counterpart on its
      managed `azurerm_subnet`, but whose shared attributes match, is grouped as matching.
      A changed `security_group` on an existing subnet element is listed in the ⚠️ entry as
      differing.
- [ ] A changed object element whose changed values match its managed child is grouped as
      matching.
- [ ] On a parent with at least one child of the relationship in state, a removed element
      that no child manages is grouped as matching, marked ❌, and says that no child
      manages it any more.
- [ ] On a parent with no child of the relationship in state, an added, changed or removed
      element appears in a ⚠️ entry as *not managed by any `<child type>` in this state*.
- [ ] An added or changed element that no child of a parent with children manages appears in
      a ⚠️ entry. The summary names the parent type, address, collection and element, and
      says *not managed by any `<child type>` in this state*.
- [ ] An object element whose managed child has a different value or lacks a changed
      attribute, and a removed element that a child still manages, appear in the parent's
      ⚠️ entry with the child's address. They are not grouped as matching.
- [ ] For each of the four member relationships, an added member that a child of the parent
      lists is grouped as matching with that child's address. A member that no child lists
      appears in a ⚠️ entry. This holds when one membership resource lists several members.
- [ ] Every ⚠️ entry comes before all other drift entries. Every 🔁 group comes after all
      unclassified drift entries, ordered by parent type, then collection.
- [ ] No drift output contains the words "manual", "ClickOps" or "out-of-band"
      (case-insensitive).
- [ ] A parent that has elements in both a ⚠️ entry and a 🔁 group shows each element
      exactly once.
- [ ] A 🔁 group's expanded list contains every parent address in the group, and every
      matched element of each one.
- [ ] Drift on a classified parent's other attributes (for example `tags`) renders exactly
      as today.
- [ ] An object collection that does not qualify for name matching renders exactly as
      today.
- [ ] A child resource's own drift entries and planned changes are unchanged.
- [ ] Children in a child module of the same state count as managed children.

Read-back grouping (#669):

- [ ] Two or more drift entries of the same resource type and attribute path whose before
      value is `null` and after value is a known non-null scalar render as one 📖 group,
      even when their after values differ. The expanded list shows every address with its
      after value.
- [ ] A 📖 group's summary names the resource type, resource count (with correct singular or
      plural), attribute path, and the label *likely provider read-back*.
- [ ] An attribute of a collection element added by the drift, a newly added map key, a
      whole collection or map going from `null` to a value, and a value → different-value
      transition are never rendered as read-back.
- [ ] A sensitive after value inside a 📖 group stays masked.
- [ ] 📖 groups come after every ⚠️, 🌀 and 🔁 entry.
- [ ] Drift entries that are not read-back keep Feature 145's grouping and summary format.

Ignore rules (#669):

- [ ] `--drift-ignore azuredevops_git_repository.size` removes every `size` drift entry of
      that type and leaves drift on other attributes and types unchanged.
- [ ] `--drift-ignore` can be repeated. Every given rule applies.
- [ ] `*` as the resource type matches every type. `[*]` matches any index or element key.
      A rule matches its path and every path below it, so `azurerm_storage_account.tags`
      matches `tags.owner`.
- [ ] A resource whose drifted attributes are all ignored produces no drift entry other
      than its line in the 🔕 note.
- [ ] A rule naming a classified collection removes that collection's ⚠️ and 🔁 output for
      the matched type. A rule naming a path inside a Feature 148 collection entry removes
      only that path.
- [ ] Ignored drift never becomes a read-back group, a ⚠️ entry or a 🔁 group.
- [ ] Planned resource changes are identical with and without `--drift-ignore`.
- [ ] When any rule matched, the section ends with one 🔕 note that lists each matching rule
      with its resource count and addresses. With no matches, there is no note.
- [ ] When every drift entry is ignored, the section shows its heading and only the 🔕
      note. `--drift none` still omits the section entirely.
- [ ] An invalid rule (no `.`, empty type or path, unbalanced brackets or quotes) exits
      non-zero with a message that names the rule and the expected form, and no report is
      written.
- [ ] `--drift-ignore-file` with the example file from In Scope §3 ignores the same drift
      as the same three rules given with `--drift-ignore`.
- [ ] Rules from `--drift-ignore` and from one or more `--drift-ignore-file` options
      combine as a union. A rule present in several sources appears once in the 🔕 note.
      The note lists command-line rules first, then file rules in file order.
- [ ] A file with `"rules": []` is accepted and ignores nothing.
- [ ] A missing file, invalid JSON, each wrong-shape case listed in In Scope §3 (including
      an unknown property), and an invalid rule inside the file each exit non-zero
      without writing a report. The message names the file path and, where it applies,
      the JSON line and position or the index of the offending entry.
- [ ] A rule's `reason` never appears in the report.
- [ ] `--help` lists `--drift-ignore` and `--drift-ignore-file`, with the rule form and an
      example. `docs/features.md` documents the file format.

Options, compatibility and documentation:

- [ ] `--drift relevant` classifies, groups and ignores only drift on resources with a
      displayable planned change.
- [ ] Existing drift snapshot tests (`drift-single-entry`, `drift-multiple-entries`,
      `name-matched-lists`, `relevant-attrs-drift-with-relevant-attrs`) are unchanged.
      None of their fixtures contain a listed parent collection or a read-back entry, and
      none use `--drift-ignore`.
- [ ] A new snapshot fixture covers an NSG, a route table and a virtual network with child
      resources in `prior_state`, an inline-only NSG, an `azuread_group` and an
      `azuredevops_group` or `azuredevops_team` with membership resources, at least one
      element of each class and change marker, and read-back drift on at least two
      resources of one type with differing after values.
- [ ] A snapshot covers ignore rules from both `--drift-ignore` and `--drift-ignore-file`,
      with at least one rule using `[*]`, and shows the 🔕 note.
- [ ] The generated report passes markdownlint and renders correctly in GitHub and Azure
      DevOps pull requests (UAT).
- [ ] `docs/features.md`, `docs/report-style-guide.md` and `README.md` describe the
      classification, the read-back grouping, the ignore rules, the drift section order
      and the icons used.

## Maintainer Decisions

Answered at the specification gate.

- **Q1, read-back grouping:** one 📖 entry per resource type and attribute path, even when
  after values differ. This overrides Feature 145's rule that different value transitions
  are not grouped, for the read-back class only.
- **Q2, matched drift:** it stays visible as collapsed 🔁 groups at the end of the drift
  section. No new flag hides it.
- **Q3, removed element with no child left:** it counts as matching and is shown in the 🔁
  group. On parents that never had children, Q10 applies.
- **Q4, grouping across parents:** one 🔁 entry per parent type and collection, with a line
  per parent. This is an accepted exception to Feature 148's rule that collection drift is
  never combined across resources.
- **Q5, ignore rules:** "Include the ignore rules in this feature." User-defined drift
  ignore rules are in scope, and #669 closes with this item. Computed churn such as
  `azuredevops_git_repository.size` stays in the report unless the user ignores it. This
  revises Feature 145's out-of-scope line "Adding configuration beyond the `--drift`
  command-line option".
- **Q6, parents without child resources:** "Classify anyway." Drifted elements of a parent
  that has no child resources in state are flagged ⚠️ *not managed*.
- **Q7, member relationships:** "Include members too." The `azuread_group` members and the
  `azuredevops_group` and `azuredevops_team` members and administrators relationships are
  classified as well.
- **Q8, ignored drift:** one collapsed 🔕 note at the end of the drift section lists each
  matching rule with its resource count and addresses. When every entry is ignored, the
  section keeps its heading and shows only the note.
- **Q9, rule sources:** both a repeatable `--drift-ignore` option and a JSON rules file
  (`--drift-ignore-file`), combined as a union. The Maintainer chose this over the assumed
  option-only form.
- **Q10, removals on parents without children:** on a parent with no child of the
  relationship in `prior_state`, a removed element is flagged ⚠️ as
  *removed; not managed by any `<child type>` in this state*. Q3's grouping applies only
  when the parent has at least one such child.
- **Added-element rule:** an added object element matches when the attributes it shares
  with its child are equal, and attributes only the element has are ignored. The
  Maintainer did not object to this rule, which came up while the preview was being built.

## Open Questions and Assumptions

None open. Q1–Q10 are recorded in `state.json` → `open_questions` and answered in
Maintainer Decisions above.

## Preview

[drift-preview.html](drift-preview.html) shows before and after drift sections for
simulated plans, made at the Maintainer's request. *Before* is the actual tfplan2md 1.52.0
output, and *after* is hand-written from this spec.
