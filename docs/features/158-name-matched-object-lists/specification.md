# Feature: Name-Matched Object Lists and Firewall Policy Rule Collection Groups

## Overview

Generic attribute tables compare lists of nested objects by index. When an element is
inserted or removed, every element after it shifts position. The report then pairs
unrelated elements and shows a cascade of changes that did not happen. Elements are
identified only by numbers such as `http_listener[4]` or `network_rule_collection[6].rule[10]`,
so a reviewer cannot tell which listener or rule changed without opening the source.
A changed element's attributes are scattered across rows that sort as text.

This affects every resource with lists of named nested blocks: application gateways
(listeners, rules, probes, pools), Front Door, load balancers, WAF policies and others.
The worst case is `azurerm_firewall_policy_rule_collection_group`, which holds most
firewall rules in current Azure hub-and-spoke setups. It nests rules two levels deep,
and reviewers need to check every affected rule's sources, destinations and ports.

This feature implements GitHub issues #677 and #676:

- **#677:** the generic attribute table matches list elements by their `name` instead
  of by index, and shows each matched element as a named group.
- **#676:** a resource-specific template for `azurerm_firewall_policy_rule_collection_group`,
  in the style of the existing classic firewall rule collection templates (features 002
  and 040).

It also makes the existing resource-specific item tables hide unchanged items by default,
so all name-matched tables follow `--show-unchanged-values` in the same way.

The layouts were chosen by the Maintainer from the mock-ups in
[layout-options.html](layout-options.html): generic option B (element group rows) and
template T1 (one section per rule collection).

## User Goals

- See which named element of a nested list was added, removed or changed, identified
  by its name rather than its position.
- Never see two unrelated elements paired because an element was inserted or removed
  before them.
- See all changes to one element together.
- Review firewall policy rules the way the firewall is organised: by rule collection,
  with each rule's protocols, sources, destinations and ports visible together. This is
  needed to confirm, for example, that a refactoring of IP groups keeps every rule
  pointing at the same address space.
- Get the same "changed items only, unless asked" behaviour from every table that lists
  matched items.

## Scope

### In Scope

#### Name matching in generic attribute tables (#677)

- **G1.** **Qualifying lists.** A list in a generic attribute table is matched by name when every
  element on both sides is an object, and every element has a `name` attribute that is:
  - known, not null, and not an empty string;
  - not sensitive (masked) on either side;
  - unique within its side of the list.

  Any other list keeps today's index-based rows. Examples are duplicate names, an unknown
  name, a missing name, a sensitive name or mixed element kinds. Each list is evaluated
  on its own.
- **G2.** **Matching.** Elements with the same name before and after form a pair. A name present
  only after is an added element. A name present only before is a removed element.
  A renamed element is therefore one removal and one addition.
- **G3.** **Recursion.** Lists nested inside an element (for example `network_rule_collection[].rule[]`)
  follow the same rules, at any depth. A nested list that does not qualify keeps its
  indexed rows, which are shown inside its parent element's group.
- **G4.** **Element groups.** Each shown element is a group within the existing
  `Attribute | Before | After` table (layout option B):
  - A group header row names the list attribute and the element's name, with its change
    marker: ➕ added, 🔄 changed, ❌ removed, ⏺️ unchanged.
  - The element's attribute rows follow the header. They are visibly indented under it
    and use attribute names relative to the element (`protocol`, not
    `http_listener["x"].protocol`).
  - A nested element's group header sits inside its parent's group, indented one level
    further.
  - The `name` attribute is not repeated as a row, because the header shows it.
- **G5.** **What each element shows:**
  - **Added element:** every attribute that a new resource would show today, with `-` as
    the before value.
  - **Removed element:** every attribute that a deleted resource would show today, with
    `-` as the after value.
  - **Changed element:** only its changed attributes. With `--show-unchanged-values`, all
    its attributes are shown.
  - **Unchanged element:** hidden. With `--show-unchanged-values`, it is shown with ⏺️ and
    all its attributes.
  - **Parent with only nested changes:** the parent element shows 🔄 and contains only its
    nested changes.
- **G6.** **Create and delete actions.** The resource's two-column `Attribute | Value` table groups
  elements by name in the same way. The header rows carry no change marker, because the
  resource action already implies one.
- **G7.** **Order-only changes.** Sometimes a qualifying list holds the same elements with
  identical content in a different order. The list then shows that its order changed,
  and no element is marked as changed. If any element was also added, removed or changed,
  order is not reported. Plan JSON cannot tell lists from sets, and a set may re-sort when
  an element's content changes, so reporting order there would be misleading.
- **G8.** **Existing value rules apply unchanged inside elements:**
  - value formatting, icons and Azure resource ID formatting;
  - compact primitive collections (feature 148);
  - masking of sensitive values;
  - known-after-apply placeholders and references (feature 127);
  - the case-only Azure resource ID filter;
  - moving large values to the large-value section;
  - natural index sorting for lists that keep indices.
- **G9.** **Name-keyed paths.** Wherever a single attribute path is shown outside the table, an
  element of a qualifying list is identified by name in Terraform's key form, for
  example `http_listener["app-private-http"].host_name`. This covers the large-value
  section, the resource summary and the drift section. A name is escaped so that it
  cannot break the path or the Markdown.
- **G10.** **Resource summary.** The changed-attribute count and list name elements instead of
  indexed paths, for example `➕ http_listener app-private-http`:
  - an added, removed or changed element counts as one change;
  - an element whose only changes are in nested named elements does not count itself;
    its nested elements count;
  - the nested elements of an added or removed element are not counted separately;
  - attributes outside qualifying lists count as they do today.
- **G11.** **Drift.** Drift in a qualifying list is detected by matching elements by name, and
  entries use name-keyed paths. Adding or removing an element produces no drift entries
  for other elements. Feature 145's grouping of scalar drift and the `--drift` options
  work as before, applied to the name-keyed paths.
- **G12.** **Scope of the change.** The generic table, summary, large-value section and drift
  section change for every resource without a resource-specific rendering of that list.
  Resource-specific tables and inline parent-child child tables keep their own layouts.

#### Template for `azurerm_firewall_policy_rule_collection_group` (#676)

- **F1.** **Automatic selection.** The template applies automatically to this resource type,
  like the other resource-specific templates. There is no new CLI option.
- **F2.** **Group attributes.** Group-level attributes (`name`, `priority`, `firewall_policy_id`)
  use the normal attribute table. A group priority change is visible.
- **F3.** **Collection sections (layout T1).** Each shown rule collection has a heading that
  states:
  - its change marker;
  - its type (NAT, network or application);
  - its name, priority and action.

  A changed priority or action shows both the before and the after value in the
  heading. The heading is followed by a table of that collection's shown rules.
- **F4.** **Collection matching.** Collections are matched by name within their type. Rules are
  matched by name within their collection. An added or removed collection lists all its
  rules as added or removed.
- **F5.** **Collection with no rule changes.** If a collection changed only at collection level,
  the section shows its heading and states that no rules changed.
- **F6.** **Rule table columns:**

  | Rule type | Columns |
  |---|---|
  | Network | Change, Rule, Protocols, Source, Destination, Ports, Description |
  | Application | Change, Rule, Protocols (`type:port`), Source, Destination, TLS inspection (`terminate_tls`), Description |
  | NAT | Change, Rule, Protocols, Source, Destination (address and ports), Translated (address or FQDN, and port), Description |

- **F7.** **Merged columns.** Source shows `source_addresses` and `source_ip_groups` together.
  Destination shows every destination attribute of the rule type together:
  - addresses, IP groups and FQDNs for network rules;
  - addresses, FQDNs, URLs, FQDN tags and web categories for application rules.

  A reader can tell the kinds of value apart: an IP group, an address or range, an FQDN,
  a URL, an FQDN tag and a web category.
- **F8.** **IP groups by name.** IP group IDs are shown by their name, with the same
  Azure-resource-ID formatting the report uses elsewhere.
- **F9.** **Changed rule rows.** A changed rule shows every column:
  - a changed cell shows the before value prefixed with `-` and the after value
    prefixed with `+`, as in the existing rule templates;
  - an unchanged cell shows its single value.

  A change to a rule attribute that has no column of its own, such as application rule
  `http_headers`, is still visible in the rule's row.
- **F10.** **Unknown values.** A rule value that is known only after apply shows the reference
  that produces it where the plan's configuration allows it, for example
  `(known after apply: azurerm_ip_group.new_a)`. Otherwise it shows the plain
  `(known after apply)` placeholder.
- **F11.** **Order.** Collections are ordered by type in the order Azure Firewall evaluates them
  (NAT, then network, then application), then by ascending priority. Rule order within
  a collection is deterministic.
- **F12.** **Unchanged rules and collections.** They are hidden by default. With
  `--show-unchanged-values`, unchanged rules are shown with ⏺️, and unchanged collections
  are shown with their rules.
- **F13.** **Create and delete.** All collections and rules are shown, and rule tables have no
  Change column, as in the existing rule templates.
- **F14.** **Summary.** The resource summary names changed rules and collections, using the
  element counting rules of the generic summary (G10).
- **F15.** **Render targets.** Azure DevOps, GitHub and Bitbucket show the same information.
  Colour highlighting only appears where the target supports it.

#### Unchanged items in existing resource-specific tables

- **U1.** **Affected tables.** These tables currently always list unchanged items with ⏺️. On
  update and replace, they hide unchanged items by default and show them with ⏺️ only
  with `--show-unchanged-values`:
  - `azurerm_firewall_network_rule_collection` rules;
  - `azurerm_firewall_application_rule_collection` rules;
  - `azurerm_network_security_group` security rules;
  - `azuredevops_variable_group` variables;
  - `azuredevops_build_definition` variables;
  - inline children in parent-child child tables (feature 068).
- **U2.** **Empty tables.** A table left with no rows after hiding is omitted, together with
  its heading.

### Out of Scope

- Matching keys other than `name`, such as `key`, `id` or `display_name`, and per-resource
  key configuration.
- Detecting renames. A renamed element is a removal and an addition.
- The `Change | Element | Details` layout proposed in #677, and the other layouts in
  [layout-options.html](layout-options.html) that were not chosen.
- Arrays inside azapi `body` JSON and other provider-specific renderers. They keep their
  own array handling.
- Changing the layouts, columns or comparison rules of existing resource-specific tables,
  apart from hiding unchanged items. For example, the classic application rule template's
  truncation of long FQDN lists is unchanged.
- Resource-specific templates for other resources with named nested blocks, such as
  `azurerm_application_gateway`. They get the generic name matching only.
- Changing how primitive collections are compared (feature 148) or how scalar drift is
  grouped (feature 145).
- Terraform plan generation, and inferring provider schema information that is not in
  the plan JSON.

## User Experience

The rendered examples are in [layout-options.html](layout-options.html): option B for
generic tables and T1 for the template. The examples below show the Markdown structure.

### Generic table

An application gateway update that adds a listener and attaches a WAF policy to another
listener:

```markdown
<summary>🔄 azurerm_application_gateway <b><code>main</code></b> — … | 2 🔧 ➕ http_listener <code>app-private-http</code>, 🔄 http_listener <code>app-argocd-http</code></summary>

| Attribute | Before | After |
| --- | --- | --- |
| 🔄 **http_listener** `app-argocd-http` |  |  |
| &emsp;&emsp;firewall_policy_id | - | WAF policy `🆔 wafpol-argocd` in … |
| ➕ **http_listener** `app-private-http` |  |  |
| &emsp;&emsp;frontend_ip_configuration_name | - | `private_frontend` |
| &emsp;&emsp;frontend_port_name | - | `http` |
| &emsp;&emsp;host_name | - | `argocd.internal.example.com` |
| &emsp;&emsp;protocol | - | `Http` |
```

The six unchanged listeners are not shown. In nested lists, a rule's group header is
indented inside its collection's group:

```markdown
| 🔄 **network_rule_collection** `C-to-D` |  |  |
| &emsp;&emsp;➕ **rule** `app-to-dns` |  |  |
| &emsp;&emsp;&emsp;&emsp;protocols | - | `📨 UDP` |
```

The exact indentation, emphasis and escaping are design decisions. The required outcome is
the group structure described in G4–G5.

### Firewall policy rule collection group

```markdown
#### 🔄 Network rule collection `C-to-D` — priority `160`, `✅ Allow`

| Change | Rule | Protocols | Source | Destination | Ports | Description |
| --- | --- | --- | --- | --- | --- | --- |
| ➕ | `🆔 app-to-dns` | `📨 UDP` | `🆔 ipg-app` | `🌐 10.0.0.4` | `🔌 53` | - |
| 🔄 | `🆔 app-to-sql` | `🔗 TCP` | `🆔 ipg-app` | - `🆔 ipg-old-a`<br>- `🆔 ipg-old-b`<br>+ `(known after apply: azurerm_ip_group.new_a)`<br>+ `(known after apply: azurerm_ip_group.new_b)` | `🔌 1433` | - |

#### 🔄 Network rule collection `E-to-F` — priority `170` → `175`, `✅ Allow`

No rule changes.
```

### Errors

The feature introduces no new error conditions. Input that does not qualify for name
matching renders as it does today.

## Success Criteria

### Generic name matching

- [ ] Inserting an element into the middle of a qualifying list shows exactly one ➕ group
  for it. Elements after it are not shown as changed.
- [ ] Removing an element from the middle of a qualifying list shows exactly one ❌ group
  for it. Elements after it are not shown as changed.
- [ ] A changed element shows one 🔄 group header with its name, followed only by its
  changed attributes, using attribute names relative to the element.
- [ ] An added element shows every attribute that a newly created resource would show,
  with `-` before. A removed element shows every attribute that a deleted resource would
  show, with `-` after.
- [ ] Unchanged elements are hidden by default. With `--show-unchanged-values` they are
  shown with ⏺️ and all attributes, and changed elements also show their unchanged
  attributes.
- [ ] A list nested in a named element is matched by name at any depth. Its group headers
  are nested and indented inside the parent's group.
- [ ] A parent element whose only changes are in nested elements shows 🔄 and contains
  only those nested changes.
- [ ] Each of these keeps today's index-based rows for that list: a duplicate name, an
  unknown name, a null or empty name, a missing name, a sensitive name, or a non-object
  element.
- [ ] A nested list that does not qualify keeps indexed rows with natural index order,
  shown inside its parent element's group.
- [ ] A renamed element is shown as one ❌ group and one ➕ group.
- [ ] On create and delete, elements are grouped by name without change markers.
- [ ] A qualifying list whose elements are unchanged in content but reordered shows that
  its order changed and marks no element as changed. Order is not reported when any
  element was added, removed or changed.
- [ ] Inside an element, values follow the existing rules: formatting, compact primitive
  collections, sensitive masking, known-after-apply references, the case-only Azure ID
  filter, and the large-value section.
- [ ] No sensitive value, and no sensitive name, appears without `--show-sensitive`.
- [ ] Large values from named elements appear in the large-value section under
  name-keyed paths such as `http_listener["app-private-http"].host_name`.
- [ ] The resource summary counts each added, removed or changed element once and names it.
  A parent element with only nested changes and the nested elements of an added or
  removed element are not counted separately. Other attributes count as today.
- [ ] Drift in a qualifying list is reported per name with name-keyed paths. Adding or
  removing an element by drift produces no entries for other elements.
- [ ] `--drift all`, `--drift relevant` and `--drift none` still select drift entries as
  before, and scalar drift still groups across resources.
- [ ] A name containing characters that are special in Markdown or in the key form
  renders without breaking the table, the path or the summary.
- [ ] Resource-specific tables and inline parent-child child tables keep their layouts.

### Firewall policy rule collection group template

- [ ] `azurerm_firewall_policy_rule_collection_group` uses the template automatically for
  create, update, replace and delete.
- [ ] Each shown collection has a heading with its change marker, type, name, priority
  and action. A changed priority or action shows before and after in the heading.
- [ ] A collection with only collection-level changes shows its heading and states that
  no rules changed.
- [ ] Rules are matched by name within their collection, and collections are matched by
  name within their type. Inserting a rule or a collection marks no other rule or
  collection as changed.
- [ ] Network, application and NAT rule tables have the columns listed in F6.
- [ ] Source and Destination merge the attributes listed in F7, and each kind of
  value can be told apart.
- [ ] IP group IDs are shown by their name.
- [ ] A changed rule shows every column, with `-`/`+` before and after values in the
  changed cells and single values in the unchanged cells.
- [ ] A change to a rule attribute without its own column is visible in that rule's row.
- [ ] A rule value that is known only after apply shows the replacing resource's
  reference when the plan's configuration contains one. Otherwise it shows
  `(known after apply)`.
- [ ] Unchanged rules and collections are hidden by default, and shown with ⏺️ under
  `--show-unchanged-values`.
- [ ] Collections are ordered NAT, network, application, then by ascending priority.
- [ ] On create and delete, all collections and rules are shown without a Change column.
- [ ] The resource summary names changed rules and collections.
- [ ] The report shows the same information for `azuredevops`, `github` and `bitbucket`
  render targets.

### Existing resource-specific tables

- [ ] On update and replace, each table listed in U1 hides unchanged items by default
  and shows them with ⏺️ under `--show-unchanged-values`.
- [ ] A table with no rows left after hiding is omitted together with its heading.
- [ ] Create and delete output of these tables is unchanged.

## Open Questions and Assumptions

Decisions by the Maintainer (2026-12-02):

- Work item 158 covers both #677 and #676.
- The drift section is in scope and uses name-keyed paths.
- Generic layout: option B (element group rows). Template layout: T1 (one section per
  collection). See [layout-options.html](layout-options.html).
- Unchanged rules are shown only with `--show-unchanged-values`. The same behaviour
  applies to the existing resource-specific templates.

Assumptions, recorded in `state.json`:

- **Known after apply** values in rule cells show the replacing resource's reference,
  best effort (F10).
- **Which existing tables hide unchanged items.** The Maintainer named "classic firewall
  rule collections, NSG, etc." This specification reads "etc." as every existing table
  that lists name-matched items with ⏺️ (U1).
- **Order changes** are reported only when the elements' content is identical and only
  their order differs (G7). Without this, sets that re-sort after a content change
  would show false order changes.
- **Summary counting** counts changed elements, not their leaf attributes (G10). This
  matches feature 148, which counts one logical attribute per collection.
- **Create and delete** actions use name groups without change markers (G6),
  consistent with parent-child child tables.
- **Description column.** The template includes one, as the classic rule templates do.
  Changes to attributes without a column stay visible in the row (F9).
- **Collection order** follows Azure Firewall's processing order, then priority (F11).
