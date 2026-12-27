# Feature: Ten New Views for the HTML Report

**Status:** approved by the Maintainer on 2026-12-26, together with the HTML preview. Part of work item 171, for the 2.0
betas. The general rules in [specification.md](specification.md) apply, above all R4 (one file), R5 (complete without
scripts), R6 (no network), R7 (sensitive values), R8 (report size), R10 (binary size) and R11 (accessibility).

**Design:** [preview-html-insights.html](preview-html-insights.html) has a working example of each view, with invented
data. Open it in a browser. Where the preview and this text differ, this text is right.

## Overview

The HTML report shows every fact of a plan, but mostly as text and tables. Reviewers still have to combine facts
themselves: which edit caused five replacements, whether two address ranges overlap, or what a list of firewall rules
allows in the end. Ten new views do that work.

Each view has its own feature flag. During the beta all ten are on, so that every reviewer sees them. Before the first
release candidate the Maintainer decides for each view whether it stays on, becomes opt-in, or is removed.

| # | View | Option | Question it answers |
|---|---|---|---|
| 1 | Change map | `--html-change-map` | Where are the risky changes in a large plan? |
| 2 | Same change, many resources | `--html-same-changes` | Which of these 41 similar changes is different? |
| 3 | Replacement causes | `--html-replacement-causes` | Which edit causes all these replacements? |
| 4 | Resource previews | `--html-resource-previews` | What is the resource behind this name? |
| 5 | Network map | `--html-network-map` | Do the address ranges fit, and what is free? |
| 6 | Traffic matrix | `--html-traffic-matrix` | What can reach what after this change? |
| 7 | Access tree | `--html-access-tree` | Who gets access to what, including inherited access? |
| 8 | Conditional Access flow | `--html-conditional-access-flow` | Whom does this policy affect, and what does it demand? |
| 9 | Lifecycle timeline | `--html-lifecycle-timeline` | When is data moved or deleted? |
| 10 | Value explanations | `--html-value-explanations` | What does this range, schedule, duration or size mean? |

## User Goals

- **Find the risky part first**, even in a plan with hundreds of resources.
- **Understand the effect of a change**, not only which attribute changed.
- **Look things up in place**, without leaving the report or the current card.
- **Trust the report.** A view that cannot be sure says so, and never suggests that something is safe.
- **Switch off** a view that does not help, or that is wrong for a plan, without losing the others.

## Scope

### Feature flags

- Every option in the table has an opposite form with `no-`, for example `--no-html-change-map`. If both are given, the
  last one wins, as for `--ignore-azure-id-case-changes`.
- **Default during the beta: on.** Both forms work from the start, so a pipeline that names its choice keeps working
  when a default changes later.
- The options work with `--format html` and with `--html-output`. In a run without HTML output they are rejected with a
  clear message, like markdown-only options are today with `--format html` (Q2).
- Each view works without the others. If one is off, the rest of the report stays the same.
- With all ten off, the report has the same content as before this feature.
- `--help` lists the ten options in a group of their own. The release notes of each beta name the new views and how to
  switch them off.

### Rules for all views

1. **Nothing is lost.** A view adds to the existing tables and never replaces one. Everything that a reviewer can read,
   search, filter or link to today stays.
2. **No false safety.** If a value is sensitive, known only after apply, or not understood, the view says which part it
   leaves out. It never writes "no overlap", "no access" or "blocked" when it could not check.
3. **Only this plan.** The views use the resources in the plan file, including unchanged ones. Each view whose answer
   can depend on resources outside the plan says so in one line.
4. **Sensitive values stay hidden, also indirectly (R7).** They are not drawn, compared, grouped or used in a
   calculation, because the result could reveal them.
5. **Works for everyone.** Every view works without scripts, with a keyboard, and in light and dark mode. The narrowest
   window is GitHub's default view of a PR Artifact, 1052 pixels wide. Colour is never the only sign. Each drawing has a
   table with the same data.
6. **Shown only when useful.** Each view has a condition below. A plan that does not meet it shows nothing, not an empty
   section.
7. **Markdown does not change.**

**Review notes.** Views 5 to 9 can add a warning to a card, such as "This plan opens SSH to the Internet". Only the notes
listed below exist. They state a fact that follows from the plan, not advice. "Review before applying" counts them and
links to the resources (Q3).

**Order in the report.** The change map ends the summary. After the checks come three new sections: replacement causes,
same changes, and access. Views 5, 6, 8 and 9 are inside the card of their resource, above its tables. Views 4 and 10 are
popovers.

### 1. Change map

- One square per resource, grouped by module and sorted by risk: destroyed, replaced, changed, added, others. A mark
  shows findings.
- Pointing at or focusing a square shows the action, the address and the number of findings. Selecting it opens the
  resource's card.
- The reader can highlight replaced or destroyed resources, or resources with findings. Resources hidden by the
  toolbar's filters are dimmed.
- **Shown** from 50 resources in the report.

### 2. Same change, many resources

- Resources form a group if they have the same type, are changed in place, and have the same changed attributes with the
  same old and new values. A group has at least 5 resources.
- A resource that has all changes of a group **and more** is listed as different, with its extra changes. This list
  comes before the names of the equal resources.
- Sensitive values and values known only after apply never count as equal. An extra change with such a value is listed
  with its placeholder.
- Every resource keeps its own card in its module, so links, search and filters still work (Q4). The card says "same
  change as 37 others" or "differs from its group", with a link to the group.
- A new filter hides the cards of equal resources.
- **Shown** when at least one group exists.

### 3. Replacement causes

- A drawing connects the resource whose own edit starts a replacement with the resources that are replaced or changed as
  a result. The start shows the attribute with its old and new value.
- Resource B is a result of resource A if the plan names an attribute of B as the reason for its replacement, the new
  value is known only after apply, and the configuration of that attribute refers to A, which is replaced or created.
  A resource that is only changed belongs to the chain if one of its changed attributes meets the same conditions.
- References through module inputs and module outputs are followed.
- **The plan does not contain everything.** Where the chain cannot be followed, it ends with a text that says why:

| Case | Text |
|---|---|
| The attribute refers to a local value | "Through `local.subnet_id`. The plan does not say what it refers to." |
| `replace_triggered_by` | "Because of `replace_triggered_by`. The plan does not name the resource." |
| The reference is in a `dynamic` block | "The plan does not name the cause." |
| Several instances of A, and the plan does not say which one | The resource name without an index, with the number of replaced instances |

- A resource with several causes appears once, with a link from the other causes.
- Each card in a chain links to the drawing. The existing text "Replacement forced by …" stays.
- **Shown** when at least one replacement or change is the result of another replacement.

### 4. Resource previews

- A name or ID that belongs to another resource of the plan opens a small card on hover, focus or tap. It shows the
  action, type and name, up to five changed attributes, the number of findings, and a link to the full card.
- For an added resource, the summary line replaces the changed attributes. An unchanged resource says "not changed by
  this plan" and has no link, because it has no card.
- For an identity or group, the preview also lists its role assignments and members in this plan, at most five of each.
- What such a popover contains today, for example the full ID, stays.
- One preview per resource is written into the report and shared by all its links.
- **Shown** wherever such a link exists.

### 5. Network map

- For `azurerm_virtual_network` with its `azurerm_subnet` and `azurerm_virtual_network_peering` resources, and for
  inline subnets. The card shows the address space and the subnets to scale, before and after the change. A new or
  destroyed network has one row.
- Each address range of the network has its own drawing. IPv6 ranges are listed, not drawn.
- The table lists each subnet with its range, its usable addresses and its change. Azure reserves five addresses in each
  subnet.
- **Review notes:** two subnets overlap; a subnet is outside the address space; the address space overlaps that of a
  peered network in this plan. Azure does not allow a peering between overlapping networks.
- If the peered network is not in the plan, the card names it and says that its range could not be compared.
- **Shown** when the plan changes the address space or a subnet, and the network has at least one readable range.

### 6. Traffic matrix

- For `azurerm_network_security_group`, with inline rules and `azurerm_network_security_rule` resources, one matrix per
  direction. Rows are the other side of the traffic, columns are protocol and port. Rules for different targets get a
  matrix each.
- **Rows and columns never overlap.** If a rule names `203.0.113.0/24` and another names `Internet`, the rows are
  "203.0.113.0/24" and "Internet, all other addresses". Port ranges are split in the same way.
- Each cell shows "Allowed" or "Blocked" and the number of the deciding rule: the first match in the order of priority,
  with Azure's default rules at the end. A popover shows the rule, before and after. Changed cells show both results.
- **"Not certain" is a third result.** A cell has it if a rule could match only a part of the traffic, for example with
  an unknown service tag, an application security group, a value known only after apply, or a private range that may or
  may not belong to `VirtualNetwork`. The popover names that rule.
- **Review notes:** the plan opens port 22, 3389, 5985 or 5986 to the Internet; an added or changed rule never takes
  effect, because an earlier rule covers all its traffic.
  - TCP and UDP are checked separately. A port that opens for TCP always gets the note, also if UDP was open before. A
    port that opens only for UDP gets it unless TCP can use the port or could before: SSH and WinRM use only TCP, and RDP
    begins with TCP.
  - Like the matrix, the notes are about IPv4 unless a rule names an IPv6 address. If a rule certainly has no effect only
    for IPv4, the note says so.
- One line below the matrix says that routes, other security groups and rules outside this plan can change the result.
- A group that needs more than 12 rows, 12 columns or 6 matrices per direction shows only its rule table and says so.
- **Shown** when the plan changes at least one rule.

### 7. Access tree

- For `azurerm_role_assignment` and `azurerm_pim_eligible_role_assignment`. A tree of management groups, subscriptions,
  resource groups and resources shows each assignment at its scope, with its change. Eligible assignments and those with
  a condition are marked.
- Selecting an identity marks every scope it reaches, and shows which access is inherited and from where. The list has
  the identities with changes first and at most 12 entries. The table below the tree has all.
- The plan does not say which management group a subscription belongs to. Unless an ID shows it, both stand side by side.
- **Review notes:** an identity gets a role at a wider scope than the one it loses it at; an identity gets Owner, User
  Access Administrator or Role Based Access Control Administrator.
- One line says that access granted outside this plan is not shown, and that group members are not listed one by one.
- **Shown** when the plan changes at least one role assignment and contains at least two.

### 8. Conditional Access flow

- For `azuread_conditional_access_policy`, and for `msgraph_resource` with the same policy type. The card shows four
  steps: who, to what, when, then. Each step lists what is included and excluded, and marks changes.
- The last step names the grant controls with "all of" or "one of", the session controls, and the state. A policy in
  report-only mode says that it does not block anything.
- Settings that the flow does not know stay visible in the attribute table, and the flow says that there are more.
- **Review notes:** a user, group or role is newly excluded; a policy that was on is switched off or to report-only; a
  grant control is removed.
- The text always says "under this policy", because other policies can apply too.
- **Shown** for every added, changed or destroyed policy.

### 9. Lifecycle timeline

- For `azurerm_storage_management_policy`. Each rule shows, before and after, how many days data stays in each tier and
  when it is deleted. Tiers are cool, cold and archive; before the first move, the bar says "Start", because the plan
  may not contain the first tier.
- Current data, snapshots and earlier versions have separate rows. So do limits that count from creation, last change or
  last access, because these days cannot be compared.
- **Review notes:** data is deleted earlier than before, or for the first time, with the range of days that is affected;
  data leaves a tier before its minimum time, which costs a fee (cool 30 days, cold 90, archive 180).
- **Review note for another start date:** data was already deleted, and a new limit counts from another event. The note names both
  limits and no range of days. There is no note if the old limit was always reached first: a limit from the last change
  comes first only with fewer days than one from creation, and one from the last access only with fewer than both.
- **Review note for more data:** a rule that deletes data applies to data that it did not apply to before, because a filter was
  removed, changed or extended. There is no note for a narrower filter, or if a filter cannot be read.
- **Shown** when the plan adds, changes or destroys a rule.

### 10. Value explanations

A value in an attribute table opens a short explanation on hover, focus or tap. If the value changes, the explanation
compares both sides.

| Kind | Where | Explanation |
|---|---|---|
| IPv4 range | Address attributes | First and last address, number of addresses. For a subnet also the usable ones |
| Duration, such as `P14D` | Values that are a complete ISO 8601 duration | "14 days", and the difference |
| Schedule | `cron_expression` of `azurerm_container_app_job` | "02:00 UTC, Monday to Friday" and a drawing of the week |
| Storage replication | `account_replication_type` of storage accounts | Where copies are kept, and which failure they survive |
| App Service plan size | `sku_name` of `azurerm_service_plan` | CPU cores and memory |

- Schedules of other resources are added only after their format and time zone are checked in the vendor's
  documentation, because these differ between services.
- Replication types and sizes come from small tables in the binary. Each table names its source and the date of the
  check. An unknown value gets no explanation.
- A value has only one popover. If it also has another one, such as a port or a full ID, both are shown together.

### Out of Scope

- Changes to the markdown report.
- One option that switches all ten views at once.
- The same views for AWS, Google Cloud or AzAPI resources.
- **Network map:** networks outside the plan, and names for ranges from a mapping file.
- **Traffic matrix:** Azure Firewall, routes, and a combination of several security groups. A firewall also has
  application and translation rules, so it needs its own investigation.
- **Access tree:** Entra directory roles, and who is a member of a group outside this plan.
- **Permissions of a role** in a popover, and syntax highlighting of large values. Both stay on the list in
  [specification.md](specification.md) §2.6.
- Costs and prices.
- Phones and printing on paper, as for the whole report: [specification.md](specification.md) §2.8.

## User Experience

```bash
# All ten views (default during the beta)
tfplan2md plan.json --format html -o review.html

# Without two of them
tfplan2md plan.json --format html -o review.html --no-html-change-map --no-html-traffic-matrix

# Markdown comment plus HTML report without the access tree
tfplan2md plan.json -o comment.md --html-output review.html --no-html-access-tree
```

"Review before applying" gets one line for all review notes, for example "🔎 3 review notes", with a link to each
resource.

### Error behaviour

| Case | Result |
|---|---|
| `--html-change-map` in a run that writes only markdown | Exit code and message as for other rejected options: "--html-change-map needs HTML output. Add --format html or --html-output." |
| Misspelled option | Rejected like every unknown option |
| Data for a view is missing or has an unexpected form | The view leaves that part out and says so, or is not shown. The report is still written. |

## Size

The Maintainer raised both limits on 2026-12-26, after step 1. Each delivery step still measures them with all views on.

| Limit | Allowed | Last measured | Left |
|---|---|---|---|
| Report with 1,000 resources (R8) | 5,000,000 bytes | 4,763,184 bytes (step 4, with 400 links between resources). Plans made to find the end: 4,999,794 bytes for 100 networks, 200 Conditional Access policies and 200 storage policies; **5,240,649 bytes for 300 changed security groups and 300 role assignments** | about 236,000 bytes; the last plan is over the limit, which is accepted |
| Native ARM64 image (R10) | 2,350,000 bytes | 2,324,796 bytes (after step 4) | about 25,200 bytes |

The limit for the report applies to the test plan of R8 with 1,000 resources. The Maintainer accepted on 2026-12-27 that a
plan with very many changed security groups (more than about 280) makes a larger report. That report is still complete, and
no view is left out. `--no-html-traffic-matrix` makes it smaller.

If a step would exceed a limit, work stops there and the Maintainer decides. The report must never drop a view silently
to save space. The change map and the resource previews add the most to the report, because they grow with the number of
resources.

## Delivery

One pre-release step each, with an HTML preview for the Maintainer's approval before the next step starts.

| Step | Views | Reason |
|---|---|---|
| 1 | Flags, 1 Change map, 4 Previews, 10 Explanations | Small, and they show early how much report size is left |
| 2 | 2 Same change, 3 Replacement causes, review notes | Useful for every provider |
| 3 | 5 Network map, 8 Conditional Access, 9 Lifecycle | Three independent resource views |
| 4 | 7 Access tree, 6 Traffic matrix | A wrong answer does most harm here, so they get the most tests |

## Success Criteria

### Options

- [x] Each of the ten views can be switched on and off on its own, with both forms of its option, for `--format html` and
      for `--html-output`. The last form given wins.
- [x] Without options, all ten are on.
- [x] A run without HTML output rejects each of the options with the message above, before it reads the plan.
- [x] With all ten off, the content of the report is the same as before this feature for all test and example plans.
- [x] Each view is also tested as the only one that is on.
- [x] Markdown output is byte-identical for all test and example plans.

### All views

- [x] The sentinel tests for sensitive values pass with all views on. They include plans in which only a comparison or a
      calculation could reveal a value.
- [x] Each view has tests for values known only after apply, missing data and unexpected data.
- [x] Each view works with scripts off, with the keyboard and at a width of 1052 pixels, and has readable contrast in light
      and dark mode. Each drawing has its table.
- [x] Each review note has a test in which it appears and one in which it must not.
- [x] Both size limits are met with all views on. This is true for the test plan of R8. A plan with more than about 280 changed
      security groups is larger, see "Size".

### Single views

- [x] **Change map:** absent at 49 resources, present at 50. The squares per action match the summary.
- [x] **Same change:** 38 equal resources and 3 different ones give one group with 3 listed differences. Every resource is
      still found by link, search and filter.
- [x] **Replacement causes:** a plan created with Terraform covers a direct reference, a module input, a module output, a
      local value and `replace_triggered_by`. No connection appears that the plan does not prove.
- [x] **Previews:** a resource with several links has one preview. What the popovers contain today is still there.
- [x] **Network map:** the three review notes, a network with two address ranges, and a peered network outside the plan.
- [x] **Traffic matrix:** the results equal those of a simple, separate check of single packets for at least 1,000 random
      rule sets. "Allowed" and "Blocked" are never wrong; "Not certain" is allowed only for the listed reasons.
- [x] **Access tree:** a role that moves from a resource group to its subscription is marked, and all scopes below the
      subscription are shown as reached.
- [x] **Conditional Access:** the same policy as `azuread` and as `msgraph` resource gives the same flow.
- [x] **Lifecycle:** all three kinds of start date, all tiers, snapshots and versions.
- [x] **Explanations:** every kind in the table, before and after, and values that only look similar.

### Documentation

- [x] `docs/features.md`, `--help`, the 2.0 release notes and the example report describe the views and their options.

## Maintainer Decisions

Answered on 2026-12-26.

| # | Question | Decision |
|---|---|---|
| Q1 | Are option names like `--html-change-map` and `--no-html-change-map` right? | **Yes.** The common prefix shows that they affect only HTML and keeps them together in `--help`. |
| Q2 | Reject these options when a run writes no HTML? | **Yes.** An option without effect hides a mistake in a pipeline. Markdown-only options already behave this way. |
| Q3 | Count the review notes in "Review before applying"? | **Yes.** Cards can be collapsed, and "SSH is open to the Internet" must not be hidden in one. |
| Q4 | Keep the cards of equal resources in their modules? | **Yes.** Links, search and filters keep working. A filter can hide the equal ones. |

## Sources

Checked on 2026-12-26:

- [Network security groups](https://learn.microsoft.com/en-us/azure/virtual-network/network-security-groups-overview) and
  [service tags](https://learn.microsoft.com/en-us/azure/virtual-network/service-tags-overview): default rules, first
  match by priority, meaning of `Internet` and `VirtualNetwork`
- [Virtual network FAQ](https://learn.microsoft.com/en-us/azure/virtual-network/virtual-networks-faq): five reserved
  addresses, no peering between overlapping networks
- [Access tiers](https://learn.microsoft.com/en-us/azure/storage/blobs/access-tiers-overview): minimum days per tier
- [Storage redundancy](https://learn.microsoft.com/en-us/azure/storage/common/storage-redundancy)
- [Container Apps jobs](https://learn.microsoft.com/en-us/azure/container-apps/jobs): five fields, UTC
- [Terraform JSON format](https://developer.hashicorp.com/terraform/internals/json-format): no references from `dynamic`
  blocks. A plan created for this specification shows that the content of local values and the targets of
  `replace_triggered_by` are missing too, while module inputs and outputs are present.
