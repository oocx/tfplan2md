# Feature: Drift Noise Reduction

## Overview

The `🌀 Drift Detected` section exists to show reviewers changes made outside Terraform. Two
kinds of harmless drift still bury those changes:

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

The plan JSON already holds everything needed to tell these cases apart: the drift
entries and the refreshed `prior_state`, which includes the child resources.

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

- **See real out-of-band changes first.** An element of a parent collection that no
  Terraform resource in this state manages, such as a manually added NSG rule, stands out
  at the top of the drift section. It is not buried among harmless entries.
- **Skip harmless drift with confidence.** When a parent collection only trails its managed
  child resources, the reviewer sees one short entry that says so and names the matching
  child resources. They do not have to unpack the `.tfplan` file, compare states or search
  the activity log.
- **Scale with provider upgrades.** Many resources whose attribute went from no value to a
  value after a refresh produce one entry per resource type and attribute, not one per
  resource. That entry is labelled as likely provider read-back.
- **Lose nothing.** Every drifted resource address, every affected element and every after
  value stays available behind a collapsed `<details>` list.

## Scope

### In Scope

#### 1. Classifying parent-collection drift against managed child resources (#683)

Classification applies to these three relationships, which tfplan2md's parent-child
grouping already knows:

| Parent type | Inline collection | Child resource type |
|---|---|---|
| `azurerm_network_security_group` | `security_rule` | `azurerm_network_security_rule` |
| `azurerm_route_table` | `route` | `azurerm_route` |
| `azurerm_virtual_network` | `subnet` | `azurerm_subnet` |

- **Which parents are classified.** A drifted parent of one of these types is classified
  when the drift changes its inline collection, the collection is matched by element name
  (Feature 158's rules), and the plan's `prior_state` contains at least one child resource
  of that relationship that belongs to this parent. A parent with no such child in
  `prior_state` keeps today's output unchanged.
- **Which children belong to a parent.** A child belongs to a parent when it refers to
  that parent the way the existing parent-child grouping recognises: the parent's name in
  the same resource group. Children in any module of the same state count. Children are
  matched to collection elements by `name`.
- **How each changed element is classified.** Only elements that the drift added,
  removed or changed are classified. Each gets one of three classes:

  | Class | Element change | Condition |
  |---|---|---|
  | **Matches managed child** | added | A child with the same name belongs to this parent, and every attribute that both the element and the child have holds the same value on both. Attributes that only the element has are ignored. |
  | **Matches managed child** | changed | A child with the same name belongs to this parent, and for every attribute the drift changed on the element, the child has an attribute of the same name with the same value as the element's after value. |
  | **Matches managed child** | removed | No child with that name belongs to this parent. |
  | **Not managed in this state** | added or changed | No child with that name belongs to this parent. |
  | **Differs from managed child** | added | A child with the same name belongs to this parent, but an attribute that both have holds a different value. |
  | **Differs from managed child** | changed | A child with the same name belongs to this parent, but at least one changed attribute is missing on the child or has a different value there. |
  | **Differs from managed child** | removed | A child with that name still belongs to this parent. |

  Why added and changed elements differ: some inline attributes exist only on the
  parent's copy, such as a subnet's `security_group`, which a separate association
  resource manages. An added subnet always carries that attribute, and its existence is
  fully accounted for by its `azurerm_subnet`. A *change* to such an attribute on an
  existing element is something the child cannot account for, so it needs review.

- **Rendering.**
  - **Elements that need attention** are elements that are *not managed in this state* or
    *differ from their managed child*. Each parent that has such elements gets one entry.
    The entry names the parent type, address and collection, and how many elements need
    attention and their names. It lists each such element with its change marker (➕, 🔄,
    ❌) and its changed attributes, Before → After. These entries come before every other
    drift entry.
  - **Wording.** An element that is not managed is described as *not managed by any
    `<child type>` in this state*. Words that assert intent or a cause, such as "manual",
    "ClickOps" or "out-of-band", are not used: the child may legitimately live in another
    root module. An element that differs names the child resource's address.
  - **Elements that match managed children** are grouped across parents by parent type and
    collection, in one collapsed entry per group. The summary names the parent type, the
    number of parents, the collection and the child resource type. The expanded list shows
    each parent address with its matched elements: change marker, element name, and the
    address of the matching child resource (or, for a removed element, that no child of that
    name is left in this state). These entries come after all other drift entries.
  - **Replaced entries.** A classified parent's drift entries for its inline collection,
    both scalar groups and Feature 148 collection entries, are replaced by the
    classified output. Drift on the parent's other attributes, such as `tags`, renders as
    today.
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
  whatever their after values. Each group is one collapsed entry. The summary names the
  resource type, the number of resources, the attribute path, and that the value went from
  none to set as likely provider read-back. The expanded list shows each resource address
  with its after value. Sensitive values stay masked.
- **Placement.** Read-back groups come after all other drift entries, including the groups
  of parent elements that match managed children.
- **Entries not affected.** Drift entries that are not read-back keep Feature 145's
  grouping. This includes other attributes of the same resource.

#### 3. Order of the drift section

Within `## 🌀 Drift Detected`, from top to bottom:

1. Parent entries with elements that need attention (⚠️).
2. All other drift entries, as rendered today (🌀 scalar groups, collection entries).
3. Groups of parent-collection elements that match managed children (🔁).
4. Likely provider read-back groups (📖).

No new headings are added inside the section. The style guide reserves H3 for module
grouping, so the summary-line icon tells the classes apart. The icons above are
illustrative. The Architect may pick others, provided they are distinct from the existing
action, drift and import icons and are recorded in `docs/report-style-guide.md`.

#### 4. Options, compatibility and documentation

- `--drift all`, `--drift relevant` and `--drift none` select drift exactly as today.
  Classification and read-back grouping apply only to the drift that the mode selects.
  `--drift none` still omits the section entirely.
- No new command-line options.
- Plans without `resource_drift`, without `prior_state`, or without any qualifying parent
  or read-back entry render as before.
- `docs/features.md` (Drift Detected section), `docs/report-style-guide.md` (icons and drift
  order) and `README.md` (if it describes drift output) describe the new behaviour.
- The output passes markdownlint and renders correctly in GitHub and Azure DevOps pull
  requests.

### Out of Scope

- **Parts of #669 already shipped in Feature 145.** Grouping identical drift and the
  `--drift` option are not changed. Their behaviour for entries that are not classified
  here stays as it is.
- **User-defined drift rules**, such as a configuration file or option that ignores
  specific resource types or attribute paths.
- **Ordinary computed churn** that is not `null` → value, such as `size` on
  `azuredevops_git_repository` in #669's example. It keeps Feature 145's grouping.
- **New command-line options**, including one that hides classified drift (Maintainer decision Q2).
- **Other parent-child relationships**: Azure AD group members, Azure DevOps group and team
  members or administrators, and DNS zones. DNS zones have no inline collection. The member
  relationships are lists of IDs, not named objects.
- **Children in another Terraform state.** They cannot be seen in the plan. Their elements
  are reported as not managed in this state, which is accurate.
- **Provider schemas.** tfplan2md does not learn which attributes are computed. The
  read-back rule is based only on the `null` → value shape.
- **Inline collections that do not qualify for name matching** (for example duplicate or
  unknown names). Their drift renders as today.
- **Existing rendering details**, such as the empty cell for a missing before value in
  current drift entries, or the wording `1 … resources`. New entries use correct singular
  and plural.
- Planned resource changes, parent-child tables in Resource Changes, refactoring
  operations, relevant-attribute annotations and plan-status banners.

## User Experience

No new command or option. The examples below show the drift section for one plan with
default options. In this plan:

- `azurerm_network_security_group.hub` gained rule `allow-any-inbound`, which has no
  `azurerm_network_security_rule` in this state, and a changed `deny-all`, which matches its
  managed rule;
- `azurerm_route_table.hub` gained `route-b`, which matches `azurerm_route.route_b`;
- `azurerm_route_table.spoke` lost `route-old`, and no `azurerm_route` of that name is left;
- two storage containers gained a `url`.

Icons and exact wording are illustrative (see In Scope §3).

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
<details><summary>🔁 2 azurerm_route_table resources — <code>route</code> drift matches managed <code>azurerm_route</code> resources</summary>

- <code>azurerm_route_table.hub</code>: ➕ <code>route-b</code> (<code>azurerm_route.route_b</code>)
- <code>azurerm_route_table.spoke</code>: ❌ <code>route-old</code> (no <code>azurerm_route</code> left in this state)

</details>
<details><summary>🔁 1 azurerm_network_security_group resource — <code>security_rule</code> drift matches managed <code>azurerm_network_security_rule</code> resources</summary>

- <code>azurerm_network_security_group.hub</code>: 🔄 <code>deny-all</code> (<code>azurerm_network_security_rule.deny_all</code>)

</details>
<details><summary>📖 2 azurerm_storage_container resources — <code>url</code>: no value → set, likely provider read-back</summary>

- <code>azurerm_storage_container.data</code>: <code>https://st.blob.core.windows.net/data</code>
- <code>azurerm_storage_container.logs</code>: <code>https://st.blob.core.windows.net/logs</code>

</details>
```

An element that differs from its managed child appears in the parent's ⚠️ entry with the
child's address, for example:

```markdown
- 🔄 <code>route["route-c"]</code> — differs from managed <code>azurerm_route.route_c</code>
  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code> → <code>10.0.0.5</code> (managed resource has <code>10.0.0.4</code>)
```

Where a changed attribute differs, the line shows the managed resource's value. Where the
child lacks the attribute, it says so.

The ⚠️ summary then counts both kinds, for example
`— 2 <code>route</code> elements need review: <code>route-c</code>, <code>route-x</code>`.

### Error behaviour

There are no new error cases. Plan JSON with missing, partial or unexpected `prior_state`
content is never an error. Affected parents fall back to today's drift output.

## Success Criteria

Classification (#683):

- [ ] For each of the three relationships in In Scope §1, a drifted parent whose added
      element matches a managed child in `prior_state` (same name, same parent, equal
      values on every attribute both have) produces no per-attribute drift entries for that
      element. Instead the element appears in a 🔁 group with the child's address.
- [ ] An added `subnet` element whose `security_group` attribute has no counterpart on its
      managed `azurerm_subnet`, but whose shared attributes match, is grouped as matching.
      A changed `security_group` on an existing subnet element is listed in the ⚠️ entry as
      differing.
- [ ] A changed element whose changed values match its managed child is grouped the same
      way.
- [ ] A removed element with no child of that name left for the parent is grouped the same
      way, marked as removed, and states that no child is left in this state.
- [ ] An added or changed element with no child of that name for the parent appears in a ⚠️
      entry for the parent. The summary names the parent type, address, collection and
      element name, and says *not managed by any `<child type>` in this state*.
- [ ] An element whose managed child has a different value or lacks a changed attribute,
      or a removed element whose child is still in state, appears in the parent's ⚠️ entry
      with the child's address. It is not grouped as matching.
- [ ] Every ⚠️ entry comes before all other drift entries. Every 🔁 group comes after all
      unclassified drift entries.
- [ ] No drift output contains the words "manual", "ClickOps" or "out-of-band"
      (case-insensitive).
- [ ] A parent that has elements in both a ⚠️ entry and a 🔁 group shows each element
      exactly once.
- [ ] A 🔁 group's expanded list contains every parent address in the group, and every
      matched element of each one.
- [ ] Drift on a classified parent's other attributes (for example `tags`) renders exactly
      as today.
- [ ] A parent of a listed type with no child of that relationship in `prior_state` renders
      exactly as today (byte-identical drift section).
- [ ] A plan without `prior_state` renders exactly as today.
- [ ] An inline collection that does not qualify for name matching renders exactly as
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
- [ ] 📖 groups come after every other drift entry.
- [ ] Drift entries that are not read-back keep Feature 145's grouping and summary format.

Options, compatibility and documentation:

- [ ] `--drift relevant` classifies and groups only drift on resources with a displayable
      planned change. `--drift none` still omits the whole section.
- [ ] Existing drift snapshot tests (`drift-single-entry`, `drift-multiple-entries`,
      `name-matched-lists`, `relevant-attrs-drift-with-relevant-attrs`) are unchanged.
      None of their fixtures qualify for classification or read-back.
- [ ] A new snapshot fixture covers an NSG, a route table and a virtual network with child
      resources in `prior_state`, including at least one element of each class and each
      change marker, plus read-back drift on at least two resources of one type with
      differing after values.
- [ ] The generated report passes markdownlint and renders correctly in GitHub and Azure
      DevOps pull requests (UAT).
- [ ] `docs/features.md` and `docs/report-style-guide.md` describe the classification,
      the read-back grouping, the drift section order and the icons used.

## Maintainer Decisions

Answered at the specification gate. Each answer confirms the assumption the spec was
written against.

- **Q1, read-back grouping:** one 📖 entry per resource type and attribute path, even when
  after values differ. This overrides Feature 145's rule that different value transitions
  are not grouped, for the read-back class only.
- **Q2, matched drift:** it stays visible as collapsed 🔁 groups at the end of the drift
  section. No new flag hides it.
- **Q3, removed element with no child left:** it counts as matching and is shown in the 🔁
  group as `❌ route-old (no azurerm_route left in this state)`.
- **Q4, grouping across parents:** one 🔁 entry per parent type and collection, with a line
  per parent. This is an accepted exception to Feature 148's rule that collection drift is
  never combined across resources.

## Open Questions and Assumptions

These are recorded in `state.json` → `open_questions`, and the spec is written against the
stated assumptions. The Maintainer asked to see their implications rendered. See
[drift-preview.html](drift-preview.html), sections 3a–3c. Each one shows the current
output, the output under this spec, and what the other answer would change.

5. **Scope reconciliation for #669 (preview 3c).** *Assumed:* proposals 1 and 2 are done
   (Feature 145). This item delivers proposal 3 and closes #669. User-defined ignore rules
   and ordinary computed churn, such as `azuredevops_git_repository.size`, are out of
   scope and render as today.
6. **When classification applies (preview 3a).** *Assumed:* only when the parent has at
   least one child of the relationship in `prior_state`. A parent configured only with
   inline blocks keeps today's 🌀 output. An added rule stays visible, but it is neither
   flagged nor moved to the top. Classifying it would flag every drifted inline element as
   *not managed by any `<child type>`*. That is useful for an added rule, but misleading
   for a rule the parent's own inline block manages.
7. **Relationships covered (preview 3b).** *Assumed:* only the three azurerm network
   relationships. Azure AD and Azure DevOps member drift keeps today's Feature 148
   collection entry, even when a managed membership resource accounts for it.

## Preview

[drift-preview.html](drift-preview.html) shows before and after drift sections for
simulated plans, made at the Maintainer's request. *Before* is the actual tfplan2md 1.52.0
output, and *after* is hand-written from this spec.
