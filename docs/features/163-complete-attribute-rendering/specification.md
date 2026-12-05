# Feature: Complete Attribute Rendering

## Overview

`tfplan2md` processes Terraform attribute values through three largely independent stages: sorting values into small vs. large (`newline` or > 100 characters), running semantic value formatters (such as `--principal-mapping` and resource ID/icon formatting), and invoking provider-specific or parent-child renderers. Because these stages do not compose uniformly, attribute values can disappear silently or render poorly in real-world plans.

This feature bundles four GitHub issues into one coherent completeness and accuracy improvement:

- **[#695](https://github.com/oocx/tfplan2md/issues/695) (must-have, highest priority):** Custom resource-specific renderers and parent-child row renderers can silently drop attributes they were given—especially large values (multi-line or > 100 characters) and attributes outside fixed table columns. A confirmed case was multi-line `azurerm_role_assignment.condition`. While Feature 159 (`159-abac-condition-display`) now displays recognized role-assignment conditions in a dedicated section, the underlying class of bug—custom renderers silently dropping unconsumed attributes—remains across renderers and lacks any structural safeguard or test invariant.
- **[#667](https://github.com/oocx/tfplan2md/issues/667):** Values exceeding 100 characters can bypass value formatters and go straight to raw large-value rendering, preventing long Azure DevOps descriptors (`vssgp.*`, `aad.*`, `svc.*`) in `azuredevops_group_membership` (`group`, `members`) and related attributes from resolving via `--principal-mapping`.
- **[#666](https://github.com/oocx/tfplan2md/issues/666):** `azurerm_network_security_group` security rule tables show an opaque count such as `"7 items"` for `source_address_prefixes` and `destination_address_prefixes` instead of the actual addresses.
- **[#679](https://github.com/oocx/tfplan2md/issues/679) (smaller extra fix):** Inline parent-child tables (such as `azurerm_route_table` routes, NSG rules, and other parent-child tables) should follow `--show-unchanged-values` consistently, hiding unchanged rows by default and displaying a one-line note instead of the table when every child is unchanged. (Feature 158 added initial hiding behavior with empty-table omission; this item aligns all parent-child tables and updates the all-unchanged presentation.)

Expected outcome: **Every attribute value in a Terraform plan is either rendered (inline in a table/dedicated section or in a large-value block) or suppressed by an explicit, documented rule. Nothing disappears silently.**

## User Goals

- Trust that reviewing a `tfplan2md` report never misses security-critical or configuration attributes (such as multi-line conditions, long descriptions, or extra resource properties) that `terraform show` would display.
- Have long single-line identifiers (over 100 characters), such as Azure DevOps group and member descriptors, resolve cleanly through `--principal-mapping` and value formatters instead of rendering as raw opaque strings.
- See the actual source and destination address lists in `azurerm_network_security_group` rule tables instead of `"N items"`, so network access changes can be verified directly in PR reviews.
- Review inline parent-child tables (such as `azurerm_route_table` routes) without noise from unchanged rows when `--show-unchanged-values` is off, while seeing a clear one-line note when every child is unchanged instead of wondering whether children exist.
- Rely on automated safeguards so future custom renderers cannot reintroduce silent attribute drops.

## Scope

### Priority and Deferral Policy

- **Must-have core (#695):** Renderer and parent-child attribute audit, structural anti-drop safeguard, automated completeness invariant test, and multi-line / > 100-char regression snapshots.
- **Included enhancements (#667, #666):** Value formatting for > 100-character values and rendering actual NSG address lists.
- **Deferrable extra (#679):** Inline child-table `--show-unchanged-values` consistency and all-unchanged one-line note. If implementation scope becomes tight, the Architect may propose deferring `#679`, provided that deferral is stated and justified explicitly in `design.md`.

### In Scope

#### 1. Complete Attribute Accounting and Silent-Drop Prevention (#695)

- **A1. Universal completeness rule.** Every known, non-null attribute value (and every unknown/computed or sensitive attribute) in a resource's `before`/`after` plan state must appear in the rendered output (in a resource-specific section/table, the standard attribute table, or a `Large values` collapsible block) unless suppressed by an explicit, documented rule:
  - unchanged attributes (or unchanged items) when `--show-unchanged-values` is off;
  - attributes that are `null` or absent on both sides and not computed;
  - case-only Azure resource ID differences suppressed when `--ignore-azure-id-case-changes` is active;
  - sensitive values masked as `(sensitive)` / `(sensitive / hidden)` when `--show-sensitive` is off;
  - attributes already rendered by a dedicated resource section so they are not duplicated (such as `tags` badges, inline parent-child rows, or `azurerm_role_assignment.condition` and `condition_version` when rendered by Feature 159's Condition section).
- **A2. Mandatory audit of custom renderers and parent-child extractors.** Audit every resource-specific renderer and every parent-child child-row extractor for silently dropped attributes (both top-level attributes outside fixed custom tables, nested rule/item properties without a dedicated column, and large attributes > 100 chars or multi-line):
  - `azurerm_role_assignment` (including non-condition small and large attributes alongside Feature 159's ABAC Condition section);
  - `azurerm_network_security_group` and `azurerm_network_security_rule` (resource-level attributes and rule attributes outside table columns);
  - `azurerm_firewall_network_rule_collection` and `azurerm_firewall_application_rule_collection`;
  - `azurerm_firewall_policy_rule_collection_group` (covered by the shared guarantee and invariant);
  - `azuredevops_variable_group` and `azuredevops_build_definition`;
  - `azapi_resource` and `azapi_update_resource` (including top-level attributes, body properties, and output properties);
  - Parent-child inline/merged child rows for NSG rules (`azurerm_network_security_group`), route table routes (`azurerm_route_table`), virtual network subnets (`azurerm_virtual_network`), DNS and private DNS records (`azurerm_dns_zone`, `azurerm_private_dns_zone`), and Azure AD / Azure DevOps group and team memberships (`azuread_group`, `azuredevops_group`, `azuredevops_team`);
  - Any additional resource-specific renderers identified during the audit.
- **A3. Structural fallback guarantee.** Resource-specific rendering must account for all attributes handed to it: any attribute not intentionally rendered or suppressed by that custom layout must automatically render through the standard small/large attribute path rather than disappearing silently.
- **A4. Automated test-level completeness invariant.** An automated test across test fixtures verifies that every known, non-null, non-sensitive leaf value in `before`/`after` appears in the rendered markdown (or is accounted for on an explicit, documented suppression allowlist), failing the build if any existing or future renderer silently drops a value.
- **A5. Regression snapshot coverage.** Each custom renderer has test coverage containing both a multi-line value and a single-line value exceeding 100 characters, including a snapshot fixture with a real-world multi-line heredoc `azurerm_role_assignment.condition` (alongside verification that non-condition large attributes on role assignments also render).

#### 2. Value Formatting Across the Large-Value Threshold (#667)

- **F1. Formatters apply regardless of value length.** Semantic value formatters (including `--principal-mapping` resolution for Azure AD and Azure DevOps users, groups, service principals, projects, repositories, subscriptions, management groups, tenants, and role definitions, as well as IP/port/Azure resource ID formatting) must run on attribute values even when the raw value exceeds 100 characters. Long values must never skip formatting solely because of length.
- **F2. Resolved Azure DevOps descriptors.** In `azuredevops_group_membership` (`group`, `members`) and related Azure DevOps group/team attributes (`azuredevops_group.members`, `azuredevops_team.members`, `azuredevops_team.administrators`), long descriptors (> 100 characters, such as `vssgp.*`, `aad.*`, and explicitly mapped `svc.*` entries in `azdoGroups`/`azdoUsers`) must resolve via `--principal-mapping` and display their mapped display name and identifier.
- **F2a. Short display values for long identifiers (UAT rework, Maintainer decision).** When an attribute value would move to `Large values` only because of a long single-line identifier (> 100 characters), and that identifier resolves to a display value of at most 100 characters, the attribute table shows just the display value (for example `👥 Platform Readers`), and the `Large values` section shows the display value together with the identifier (`👥 Platform Readers (vssgp.…)`). The rule applies to single values and to lists:
  - **Single value** (`azuredevops_group_membership.group`, `azuredevops_group.descriptor`): the table row shows the display value; `Large values` shows the display value and the descriptor.
  - **List** (`azuredevops_group_membership.members`): the table cell lists each entry's display value; a long entry without a mapping (or whose display value exceeds 100 characters) shows `(see Large values)`; short entries render as usual. `Large values` lists every entry as before (display value and descriptor for mapped entries, the full raw descriptor for unmapped entries).
  - The rule applies only when at least one long value has a short display value, and never to multi-line values (those stay in `Large values` only). Long values that format without a separate display value (for example readable resource IDs) keep their current placement.
  - Dedicated member/administrator tables of `azuredevops_group` and `azuredevops_team` are not attribute tables, have no `Large values` counterpart, and keep `DisplayName (descriptor)`.
- **F3. Large-value block formatting.** When an attribute legitimately renders in a `Large values` block (for example, unmapped > 100-char values or multi-line values), applicable formatting/resolution still applies rather than leaving resolvable leaves unformatted (aligning with Feature 147's rule that large-value presentation must not bypass resolution).
- **F4. Snapshot fixture.** Add a snapshot fixture covering `azuredevops_group_membership` with long (> 100-char) Azure DevOps descriptor(s) and a matching `--principal-mapping` file.

#### 3. Actual Address Lists in NSG Security Rule Tables (#666)

- **N1. Render actual addresses.** In `azurerm_network_security_group` security rule tables (for both inline `security_rule` blocks and separate/merged `azurerm_network_security_rule` resources), `source_address_prefixes` and `destination_address_prefixes` must display the actual list of IP addresses / CIDR blocks instead of a summary count such as `"7 items"`.
- **N2. Consistent formatting and diffs.** Each address in the list uses existing network formatting (`🌐 <address>`) and preserves before/after `-`/`+` diff markers when a rule is modified. All addresses in the list remain visible without silent omission.
- **N3. Snapshot fixture.** Add a snapshot fixture covering an NSG rule with multi-entry source and destination address lists.

#### 4. Unchanged Rows and One-Line Note in Inline Child Tables (#679)

- **C1. Consistent `--show-unchanged-values` filtering.** Across all inline parent-child child tables (`azurerm_route_table` routes, `azurerm_network_security_group` security rules, `azurerm_virtual_network` subnets, DNS/private DNS records, and Azure AD/Azure DevOps group and team members), unchanged (`⏺️`) child rows are hidden by default on update and replace, and shown only when `--show-unchanged-values` is passed. Create and delete operations continue to display all children without a `Change` column.
- **C2. All-unchanged one-line note.** When a parent resource on update or replace has child rows and **every** child is unchanged (with `--show-unchanged-values` off), keep the child section heading and render a concise one-line note instead of the table (e.g., `_14 routes unchanged._`), rather than omitting the section silently (updating Feature 158 U2 for inline parent-child tables). When `--show-unchanged-values` is enabled, render the full child table with `⏺️` rows.
- **C3. Partially filtered child tables.** When some child rows changed and unchanged rows are hidden, display the changed rows cleanly (with an optional or consistent hidden-count note if desired; see [Open Questions and Assumptions](#open-questions-and-assumptions)).
- **C4. Snapshot fixture.** Add a snapshot fixture covering an `azurerm_route_table` update with mostly unchanged routes (and verify the all-unchanged one-line note behavior).

#### 5. Compatibility, Documentation, and UAT

- **U1. Render targets and linting.** Output across `azuredevops`, `github`, and `bitbucket` render targets remains valid Markdown under the repository's `markdownlint` configuration.
- **U2. Documentation updates.** Update `docs/features.md` (and `README.md` / `docs/report-style-guide.md` where user-visible output changes, such as NSG address lists or the all-unchanged child-table note) in the same change.
- **U3. Dual-platform UAT.** Because output changes are user-visible, UAT must be executed and approved on both GitHub and Azure DevOps.

### Out of Scope

- **Secondary issue of #667 (`svc.*` identity discovery and Graph API lookup):** While static `svc.*` descriptor keys explicitly provided in `azdoUsers` are already documented in `docs/features.md` and `README.md` and will resolve cleanly via the > 100-char formatter fix (F1–F2), the remaining parts of #667's secondary issue **do not belong in this feature and are explicitly excluded**:
  - Automatic or runtime lookup of `svc.*` descriptors against Azure DevOps REST/Graph APIs (`_apis/graph/subjects`), because `tfplan2md` is strictly offline during report generation.
  - Synthesizing/decoding display names from `svc.<base64(orgId:Build:projectId)>` without a mapping entry.
  - Adding new mapping file sections, changing `azdoUsers` schema conventions, or adding Azure DevOps identity-enumeration CLI tooling/guides for unentitled service identities.
- **#674 (Generic / `msgraph` resource readability improvements):** Remaining items from `#674` (beyond Feature 146, Feature 147, and Feature 148) are out of scope.
  - *Note for future `#674` work:* Applying value formatters regardless of the 100-character threshold (#667) removes a dependency explicitly noted by `#674`, and `#695`'s structural completeness guarantee and invariant test provide a regression net for future `#674` enhancements such as collapsing unchanged `msgraph` provider settings (which will simply need to register any intentional suppression rule cleanly).
- **#441 (Refactoring firewall rule collections onto the generic parent/child framework):** Migrating `azurerm_firewall_network_rule_collection` and `azurerm_firewall_application_rule_collection` onto the parent-child framework is out of scope.
  - *Note for future `#441` work:* Auditing both the standalone firewall renderers and parent-child child-row extractors together under `#695` establishes one shared attribute-accounting contract, and `#679` aligns `--show-unchanged-values` / all-unchanged behavior across parent-child tables so a future firewall migration inherits both safeguards automatically.
- **#696 (Human-readable ABAC condition display):** Already implemented by Feature 159 (`159-abac-condition-display`). This feature preserves Feature 159's behavior and complements it with the general renderer audit and completeness safeguards.
- **Configurable large-value threshold:** Changing the 100-character (or AzAPI's documented 200-character) threshold into a CLI flag remains out of scope.

## User Experience

### 1. Custom Renderers Never Drop Unhandled or Large Attributes (#695)

For an `azurerm_role_assignment` with a multi-line heredoc `condition` and a long (> 100-char) `description`:

```markdown
| Attribute | Value |
| ----------- | ------- |
| scope | Storage Account `🆔 stexample` in resource group `📁 rg-example` of subscription `🔑 00000000-0000-0000-0000-000000000000` |
| principal_id | `💻 11111111-1111-1111-1111-111111111111 (Service Principal)` [`11111111-1111-1111-1111-111111111111`] |
| principal_type | `💻 ServicePrincipal` |
| skip_service_principal_aad_check | `✅ true` |
| role_definition_name | `🛡️ Role Based Access Control Administrator` |

**Condition (ABAC v2.0):** role assignment delegation
...

<details>
<summary>Large values: description (1 line)</summary>

##### **description:**

`RBAC admin constrained to storage blob data roles for service principals across all production environments in West Europe`

</details>
```

More generally, whenever any resource-specific renderer receives an attribute it does not render in its custom layout (and does not suppress via a documented rule), that attribute automatically appears in the resource's standard attribute table or `Large values` block.

### 2. Long Azure DevOps Descriptors Resolve via `--principal-mapping` (#667)

Given a `--principal-mapping` file mapping a > 100-char `vssgp.*` group descriptor in `azdoGroups` and a > 100-char `aad.*` (or `svc.*`) member descriptor in `azdoUsers`:

**Before (formatter bypassed due to > 100 chars):**

```markdown
<details>
<summary>Large values: group (1 line), members (1 line)</summary>

##### **group:**

`vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTQwMDAwMDAwMDAtMC0wLTA`

##### **members:**

`aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTY2NjY2NjY2NjY2Ng`

</details>
```

**After (formatters applied regardless of raw length; short display values in the table, display value and descriptor in `Large values`, per F2a):**

````markdown
| Attribute | Value |
| ----------- | ------- |
| group | `👥 Platform Team` |
| members | `👤 Alice Johnson`<br>`(see Large values)` |

<details>
<summary>Large values: group (1 line, 1 change), members (2 lines, 2 changes)</summary>

##### **group:**

```
👥 Platform Team (vssgp.Uy0xLTktMTU1MTM3NDI0NS0xMjA0NDAwOTY5LTI0MDI5ODY0MTMtMjE3OTQwODYxNi0zLTQwMDAwMDAwMDAtMC0wLTA)
```

##### **members:**

```text
👤 Alice Johnson (aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTY2NjY2NjY2NjY2Ng)
aad.YzFhOTlhZTctY2E1NC00YjQ5LTgyYzktNzE4N2ViODQ1ZTRiLTIyMjIyMjIyLTMzMzMtNDQ0NC01NTU1LTk5OTk5OTk5OTk5OQ
```

</details>
````

### 3. NSG Security Rules Show Actual Address Lists (#666)

**Before:**

```markdown
| Change | Name | Priority | Direction | Access | Protocol | Source Addresses | Source Ports | Destination Addresses | Destination Ports | Description |
| -------- | ------ | ---------- | ----------- | -------- | ---------- | ------------------ | -------------- | ----------------------- | ------------------- | ------------- |
| ➕ | `🆔 allow-spoke-traffic` | `100` | `⬇️ Inbound` | `✅ Allow` | `🔗 TCP` | `7 items` | `✳️` | `2 items` | `🔌 443` | `Allow spoke subnets` |
```

**After:**

```markdown
| Change | Name | Priority | Direction | Access | Protocol | Source Addresses | Source Ports | Destination Addresses | Destination Ports | Description |
| -------- | ------ | ---------- | ----------- | -------- | ---------- | ------------------ | -------------- | ----------------------- | ------------------- | ------------- |
| ➕ | `🆔 allow-spoke-traffic` | `100` | `⬇️ Inbound` | `✅ Allow` | `🔗 TCP` | `🌐 10.1.0.0/24`, `🌐 10.2.0.0/24`, `🌐 10.3.0.0/24`, `🌐 10.4.0.0/24`, `🌐 10.5.0.0/24`, `🌐 10.6.0.0/24`, `🌐 10.7.0.0/24` | `✳️` | `🌐 10.10.0.0/24`, `🌐 10.11.0.0/24` | `🔌 443` | `Allow spoke subnets` |
```

### 4. Inline Child Tables Hide Unchanged Rows and Show One-Line Note When All Are Unchanged (#679)

When an `azurerm_route_table` update adds/removes routes while leaving 8 existing routes unchanged (default, without `--show-unchanged-values`):

```markdown
#### Routes

| Change | Name | Address Prefix | Next Hop Type | Next Hop Address |
| -------- | ------ | ---------------- | --------------- | ------------------ |
| ➕ | `🆔 spoke-a-new` | `🌐 10.1.0.0/24` | `VirtualAppliance` | `🌐 10.0.0.4` |
| ❌ | `🆔 spoke-a-old` | `🌐 10.1.0.0/24` | `VirtualAppliance` | `🌐 10.0.0.4` |
```

When an `azurerm_route_table` update changes a top-level attribute (such as tags) while all 14 routes are unchanged (default, without `--show-unchanged-values`):

```markdown
#### Routes

_14 routes unchanged._
```

When `--show-unchanged-values` is passed, all 14 routes appear in the table marked with `⏺️`.

### Error Behavior

- No new CLI errors or exit-code failures are introduced.
- Unmapped Azure DevOps descriptors or unresolved values remain visible as raw values without failing the report.
- Missing or empty lists render cleanly using the existing `-` / `[]` conventions.

## Open Questions and Assumptions

The following ambiguities and intersections with existing documented features were recorded in `state.json` for confirmation at specification review:

1. **Feature 158 U2 vs. `#679` (all-unchanged inline child tables and hidden-count footer):** Feature 158 (`U2`) currently specifies omitting both the heading and table when `--show-unchanged-values` hides every row, whereas `#679` asks for a one-line note instead of the table when all children are unchanged (and optionally mentions a hidden-count footer under partially filtered tables). *Assumed:* For inline parent-child tables, keep the child section heading and show a one-line note (`_N <items> unchanged._`) when every child is unchanged on update/replace (unless `--show-unchanged-values` is set), and omit an optional hidden-count footer under partially filtered tables unless aligned across all child tables. Non-parent-child tables (`azurerm_firewall_*`, `azuredevops_*`) keep Feature 158's empty-table omission unless unified consistently.
2. **`#667` placement of formatted > 100-char single-line identifiers:** When a > 100-character descriptor resolves via `--principal-mapping` to `DisplayName (descriptor)` (still > 100 chars), should it stay inline in the attribute table (like long Azure Resource IDs) or move to `Large values` with the display name shown inside the block? *Assumed:* Keep resolved single-line descriptors/identifiers inline in the attribute table (consistent with universal Azure Resource ID formatting), while unmapped > 100-character strings and multi-line values stay in `Large values` (still formatted where applicable). *Superseded at UAT (Maintainer decision):* a long descriptor that resolves to a short display value shows just the display value in the attribute table and the display value with the descriptor in `Large values` (see F2a).
3. **`#667` secondary issue (`azdoUsers` and `svc.*`):** `docs/features.md` already documents `svc.*` descriptor keys in `azdoUsers`, while `#667`'s secondary issue asks for Graph API resolution / service-identity enumeration. *Assumed:* Static `svc.*` keys in `azdoUsers` work via the > 100-char formatter fix; runtime Graph API lookups, synthetic decoding, and mapping-schema/enumeration additions are out of scope.
4. **`#666` NSG address list cell layout:** How multi-entry `source_address_prefixes` and `destination_address_prefixes` should separate items in table cells (comma vs. `<br>`) and whether long lists stay inline. *Assumed:* Render every address inline in the table cell using semantic `🌐` formatting separated consistently per `docs/report-style-guide.md`, never replaced by `"N items"` or truncated.
5. **`#695` completeness allowlist vs. documented rules:** How Feature 159's dedicated Condition section (`condition`, `condition_version`) and classic `azurerm_firewall_application_rule_collection` FQDN truncation (`> 5 items`) interact with the completeness invariant test. *Assumed:* Attributes rendered in a documented dedicated section (`condition`/`condition_version` via Feature 159, `tags`, inline parent-child tables) count as accounted for; non-condition large attributes on `azurerm_role_assignment` render via the standard `Large values` path; and documented intentional omissions/truncations (if retained) are explicitly allowlisted in the invariant check.

## Success Criteria

- [ ] Every resource-specific renderer and every parent-child child-row extractor listed in A2 (plus any others in the codebase) has been audited, and every attribute not explicitly consumed or suppressed by a documented rule renders via the standard attribute table or `Large values` block.
- [ ] On `azurerm_role_assignment`, a multi-line heredoc `condition` renders in full (via Feature 159's Condition section without duplication), and any other large attribute (such as a multi-line or > 100-character `description`) renders in `Large values` rather than being dropped.
- [ ] An automated completeness invariant test runs over the test suite's plan fixtures and fails if any known, non-null, non-sensitive leaf attribute value in `before`/`after` is absent from the rendered report without matching an explicit, documented suppression rule.
- [ ] Every custom renderer has regression test coverage containing at least one multi-line attribute value and one single-line attribute value exceeding 100 characters.
- [ ] Single-line values over 100 characters (and leaf values in large displays) pass through semantic value formatters; in `azuredevops_group_membership`, > 100-char `group` (`vssgp.*`) and `members` (`aad.*`, `svc.*`) descriptors resolve via `--principal-mapping` (`azdoGroups`, `azdoUsers`) when a mapping entry exists. Per F2a, the attribute table shows just the short display value and `Large values` shows the display value with the descriptor; unmapped long list entries show `(see Large values)` in the table cell.
- [ ] The `svc.*` runtime lookup / Graph API / schema-redesign secondary issue from `#667`, along with `#674` and `#441`, remains excluded and documented under Out of Scope with follow-up notes.
- [ ] In `azurerm_network_security_group` security rule tables (inline and parent-child merged), `source_address_prefixes` and `destination_address_prefixes` render all actual addresses with `🌐` formatting and `-`/`+` update diffs instead of `"N items"`.
- [ ] Unless `#679` is explicitly deferred in `design.md`, inline parent-child tables (`azurerm_route_table` routes, NSG rules, VNet subnets, DNS/private DNS records, group/team members) hide `⏺️` unchanged rows by default on update/replace, reveal them with `--show-unchanged-values`, and show a one-line note under the child heading when every child is unchanged.
- [ ] Snapshot fixtures and matching snapshots cover all four real-world shapes: multi-line heredoc `azurerm_role_assignment.condition` (plus large non-condition attribute coverage), `azuredevops_group_membership` with long descriptors + `--principal-mapping`, NSG rule with address lists, and (unless `#679` is deferred) `azurerm_route_table` with mostly unchanged routes.
- [ ] Reports for all new and updated scenarios pass `markdownlint` across `azuredevops`, `github`, and `bitbucket` render targets.
- [ ] `docs/features.md` (and `README.md` / `docs/report-style-guide.md` where affected) is updated to match the implemented behavior.
- [ ] UAT passes on both GitHub and Azure DevOps pull requests.
