# Feature: Names for Networks and IP Addresses

**Status:** approved by the Maintainer on 2026-12-27, with one change: the script is a C# file instead of Python. Implemented and approved on the same day. Part of work item 171, for the 2.0 betas. The general rules in
[specification.md](specification.md) apply, above all R4 (one file), R6 (no network), R7 (sensitive values), R8 (report
size) and R10 (binary size).

**Example:** [HTML report](preview-network-names/report.html) (download it and open it in a browser),
[markdown report](preview-network-names/report.md) and the [mapping file](preview-network-names/networks.json) for both.
The reports come from tfplan2md
(`plan.json` with `principals.json` for the names of the subscriptions). All data is invented.

## Overview

Reports are full of addresses: security rules, firewall rules, routes, DNS records. A reviewer who reads
`203.0.113.7` or `10.10.5.20` has to look up elsewhere what it is, or approves without knowing. tfplan2md already shows
names for principals, subscriptions and other IDs. This feature does the same for networks and IP addresses.

```text
Today:  🌐 10.20.4.0/24                 🌐 10.10.5.31                   🌐 198.51.100.24
New:    🌐 10.20.4.0/24 (snet-app)      🌐 10.10.5.31 (in snet-build)   🌐 198.51.100.24
```

An address without a name now stands out, too: in the example, the only source of an SSH rule that nobody knows is the
one that opens the port to the internet.

Names come from two sources:

1. **The plan.** It contains virtual networks, subnets and other resources with their addresses. This needs no setup.
2. **A mapping file** with `--network-mapping <file>`, for everything outside the plan. A script creates it from Azure,
   and people can add names and descriptions.

## User Goals

- **Recognise an address** in a rule, a route or a DNS record without leaving the report.
- **Notice an address that nobody knows.**
- **See what is behind it:** the description, the network around it and the Azure resource it belongs to.
- **Maintain names with little work:** a script reads what Azure knows, and own descriptions stay when it runs again.

## Scope

### 1. Mapping file

`--network-mapping <file>` reads a JSON file of its own, separate from the principal mapping. The option works with
markdown and HTML.

```json
{
  "networks": [
    {
      "range": "10.20.1.0/24",
      "name": "snet-web",
      "description": "Web servers behind the application gateway",
      "resourceId": "/subscriptions/…/virtualNetworks/vnet-shop-prod/subnets/snet-web"
    },
    { "range": "203.0.113.7", "name": "office-berlin", "description": "VPN exit of the Berlin office" }
  ]
}
```

| Field | Required | Meaning |
|---|---|---|
| `range` | yes | A network (`10.20.1.0/24`) or one address (`203.0.113.7`, the same as `203.0.113.7/32`). IPv4 or IPv6. |
| `name` | yes, unless `resourceId` is there | Short name. Without it, tfplan2md takes the name of the resource from `resourceId`. |
| `description` | no | Free text, written by people. The script never writes it. |
| `resourceId` | no | Azure ID of the resource that the address belongs to, or of the network itself. |

- The same `range` may occur more than once. Separate networks often use the same addresses.
- Unknown fields are ignored, so that a file can hold more than tfplan2md reads.

### 2. Descriptions

The reader sees the first of these that exists:

1. `description` from the file.
2. A text that tfplan2md makes from `resourceId`: the type, the name and the subscription, for example "Virtual Machine
   vm-build-01 in subscription Shared Services" or "API Management foo in subscription bar". The name of the subscription
   comes from the principal mapping. Without it, the text ends after the name of the resource.
3. For a name from the plan: the type and name of the resource, for example "Subnet vnet-shop-prod/snet-app".

tfplan2md makes the text when it writes the report, not the script. So the file stays small, the text is always right for
the current ID, and a description in the file is always one that a person wrote.

### 3. Names from the plan

- tfplan2md takes the name and the range from resources and data sources in the plan that **own** an address: virtual
  networks, subnets (also inside a virtual network), network interfaces, private endpoints, public IP addresses and
  prefixes, load balancers, firewalls and local network gateways of `azurerm`, and virtual networks and subnets of `azapi`.
- Resources without changes count too. Ranges that are known only after apply cannot be used.
- An address gets the same text everywhere, on both sides of a change. If the plan replaces the network of a range by another, the
  text names both: `10.20.1.0/24 (snet-new, before: snet-old)`. If a network stays but gives up a range, the text is `(snet-app, before)`.
- **A network that the plan removes keeps its name, with a remark:** `10.20.9.0/24 (snet-batch, removed)`. The reviewer
  sees that a rule still names a network that will be gone.
- `--no-network-names` switches all names off, for markdown and HTML. The mapping file is then not read.

### 4. Which name an address gets

| Case | Shown |
|---|---|
| The file or the plan has exactly this range | `10.20.1.0/24 (snet-web)` |
| The address or range is inside a named network | `10.10.5.31 (in snet-build)`. The smallest network counts. |
| Several entries fit equally well | All names, joined by "or", from the third on "and 2 others". tfplan2md does not guess. |
| The range is wider than named networks | No name in the text. The popover lists the networks inside, at most 8 and the number of the others. |
| No entry fits | The address, as today |

- **The address is always visible.** A name is only added, never put in its place, because a file can be out of date.
- If the file and the plan name the same range, the name and description of the file count if both mean the same resource,
  or if the entry has no `resourceId`. If the entry has the ID of a different resource, both names are shown. The virtual machine of a
  network interface and the resource behind a private endpoint count as the same resource, because the script names the address after
  them. So does every owner of a single **public** address, because only one resource can have it.
- If several networks or subnets have the same name (for example `default`), the name of the virtual network is put before
  it: `vnet-hub/default`.
- A card does not repeat its own name: `address_prefixes` of the subnet `snet-app` has no "(snet-app)" next to it.
- `0.0.0.0/0`, `::/0`, `*` and service tags never get a name.

### 5. Where names appear

Wherever tfplan2md recognises an address and marks it with 🌐 today: attribute tables, rule and route tables, lists,
summary lines and drift, for every provider. Names do not appear in large values, scripts, JSON code or free text.

**Markdown** shows only the name. Descriptions and the resource would make the tables too wide.

**HTML** shows the name in a quieter colour next to the address, or below it in narrow columns. In addition:

- The popover of an address, which explains ranges today, also shows the description, whether this plan adds, changes or
  removes the network, the resource ID to copy, the named networks around it, and the source of the name ("networks.json"
  or "this plan"). Single addresses get a popover if they have a name.
- If several entries fit, the popover lists each with its description, and says that the plan does not show which one is meant.
- The rows and headings of the traffic matrix, and the review notes about security rules, show the names. The results of the
  matrix and the notes themselves do not change.
- Search also finds the resources that show a name: `office-berlin` finds every rule table with that address.
- `--no-html-value-explanations` removes the popovers, but not the names.

### 6. Sensitive values

- A sensitive address is hidden and is not looked up. Nothing shows that a name exists for it.
- A sensitive address or name of a resource is not used as a source either. Otherwise the name in one place would reveal the
  value of another.
- From the mapping file, the report contains only entries for addresses that it shows, the networks around them, and the
  networks listed for a wide range. The rest of the file never gets into the report.

### 7. Script

`scripts/create-network-mapping.cs <networks.json> [options]` creates or updates the file. It is a C# file that .NET 11 runs without a
project: `dotnet run scripts/create-network-mapping.cs -- <networks.json>`, or directly on Linux and macOS. It needs the .NET 11 SDK and
the signed-in Azure CLI, and no NuGet packages. Only the script uses the network, never tfplan2md.

| Option | Effect |
|---|---|
| *(none)* | Reads the active subscription |
| `--subscription <name or ID>` | Reads this subscription. Can be repeated, for example for the hub and one environment. |
| `--management-group <ID>` | Reads all subscriptions below it |
| `--networks-only` | Only virtual networks and subnets, no single addresses |
| `--prune` | Removes entries that Azure no longer has |

It reads with Azure Resource Graph:

| Azure resource | `range` | `name` and `resourceId` |
|---|---|---|
| Virtual network, subnet | All address ranges | The network or subnet |
| Network interface | Private addresses | The virtual machine; the resource behind a private endpoint (for example the SQL server); else the interface |
| Public IP address | The address | The resource that uses it, else the public IP address |
| Public IP prefix | The range | The prefix |
| Load balancer, application gateway, Azure Firewall | Private front-end addresses | The resource |
| API Management | Public and private addresses of all regions | The service |

**Own names and descriptions stay.** The script identifies an entry by `range` and `resourceId`:

- It adds entries that are missing. It never changes `name` or `description` of an existing entry.
- It never touches an entry without `resourceId`; those belong to people.
- It lists entries that Azure no longer returns, but leaves them in the file. `--prune` removes them, except those with a
  description, which are always only listed. The reason for this caution: Resource Graph leaves out resources that the
  account may not read, **without saying so** (see "Facts about Azure"). A missing resource can also mean a missing permission.
  For the same reason, it only judges entries that this run asked for (not single addresses with `--networks-only`, not other
  subscriptions), and `--prune` removes nothing of a subscription for which Azure returned nothing at all.
- At the end it prints how many entries it added and kept per subscription, and which ones it did not find.

**To describe a network,** a person adds `description` to the entry that the script made, or writes an own entry with
`range` and `name`.

### 8. Errors and diagnostics

| Case | Result |
|---|---|
| File missing, unreadable or not valid JSON | Warning on stderr and a report without names from the file, as with the principal mapping |
| Entry with an invalid range, with length 0 (`0.0.0.0/0`), or without a name and `resourceId` | Warning with the position of the entry. All other entries count. |
| `resourceId` is not an Azure ID | Shown as text. No description is made from it. |
| `--debug` | Number of entries read, names used from the file and from the plan, and the addresses without a name |

## Effects on existing users

**Markdown changes without a new option,** because names from the plan are on by default. Every plan with a subnet and a
rule that uses its range gets a different text. tfplan2md 2.0 allows this if it is listed in §2.7 of the
[specification](specification.md). The entry follows with the approval; `--no-network-names` gives the old text.

Names, descriptions and resource IDs become part of the report. Whoever publishes reports of a private network in a public
pull request shows more than before. The documentation says so next to the option.

## Changes during the implementation

- **2026-12-27, one text for both sides.** The approved text used the names before the change for old values and the names after it for new
  values. The markdown tables do not mark reliably which side a text belongs to, so an address has one text that holds for both.
  In a row that a change removes, a removed network therefore also says "removed", unlike in the example.
- **2026-12-27, special characters in markdown.** A name with characters that markdown would interpret shows a similar character or a
  character reference. The HTML report shows the name as it is.

- **2026-12-27, before and after in one popover.** If both sides of a change have the same network, the popover shows it once.
- **2026-12-27, known limit.** tfplan2md has never marked IPv6 ranges (`fd00:20::/48`) in ordinary attributes as networks, so they get no name
  there. Single IPv6 addresses do, and so do IPv6 ranges in the traffic matrix. A change would alter the markdown beyond the names.

## Not included

- Recognising from the context which of two networks with equal ranges is meant. One file per environment solves most cases:
  the script reads exactly the given subscriptions.
- Subnets from the file in the network map. This would show whether a new subnet overlaps with one outside the plan. It would
  be useful, but a file that is out of date would give wrong warnings. It is a candidate for later.
- Scripts for AWS and Google Cloud. The file itself works with every provider, because it only contains ranges.
- Names for host names, ports or service tags.
- DNS records and IP groups as sources of names: they point to addresses that belong to something else.
- Names in the `--unresolved-guids` file.

## Facts about Azure

Read on Microsoft Learn on 2026-12-27:

- Two virtual networks may have the same address range as long as they are not peered or connected by VPN
  ([FAQ](https://learn.microsoft.com/en-us/azure/virtual-network/virtual-networks-faq)). So the same address can mean two things.
- Resource Graph needs read permission and returns only what the account may read, "without any indication that the result might
  be partial". Its data can be slightly behind
  ([overview](https://learn.microsoft.com/en-us/azure/governance/resource-graph/overview)).
- It returns at most 1,000 rows per request; more need a sorted query and a skip token
  ([paging](https://learn.microsoft.com/en-us/azure/governance/resource-graph/concepts/paging-results)). `mv-expand` stops at 128 rows by
  default and at 2,000 at most, so the script asks for 2,000.
- A network interface names its virtual machine or private endpoint
  ([reference](https://learn.microsoft.com/en-us/rest/api/virtualnetwork/network-interfaces/list-all)), a private endpoint names the
  connected resource ([reference](https://learn.microsoft.com/en-us/rest/api/virtualnetwork/private-endpoints/get)).
- API Management has `publicIPAddresses` and `privateIPAddresses`, but not in every tier: the reference names Basic, Standard,
  Premium and Isolated ([reference](https://learn.microsoft.com/en-us/rest/api/apimanagement/api-management-service/get)).

Not checked yet: whether Resource Graph returns each of these properties in the same form as the reference. The implementation
tests every query against recorded answers. A run against a real subscription needs the Maintainer.

## Size

| | Target |
|---|---|
| Native ARM64 image | At most 80,000 bytes more (limit 3,525,000; now 2,325,128) |
| Report | About 100 bytes for each address with a name; each popover text once per card and address at most |
| Time | A file with 10,000 entries makes a run at most half a second slower |

## Success Criteria

- [x] Without a mapping file, a rule that uses the range of a subnet of the plan shows the name of the subnet, in markdown and HTML.
- [x] Each case in "Which name an address gets" has a test, for IPv4 and IPv6, with and without `/32`.
- [x] The name search is compared with an independent calculation on random networks and addresses, and gives the same results.
- [x] With `--no-network-names`, markdown and HTML are byte-identical to today's output for all example plans.
- [x] For all example plans, removing the added names from the markdown gives today's text. No address is lost or changed.
- [x] A report never contains a name for a hidden address, and a hidden address never becomes a name. Tested with random plans.
- [x] An entry of the file whose range does not occur in the report does not get into the report.
- [x] Names with `|`, `<`, backticks, quotes and line breaks break neither a markdown table nor the HTML.
- [x] Every case in "Errors and diagnostics" has a test. A damaged entry never stops the report.
- [x] The script has tests with recorded answers: creating, updating, keeping own names and descriptions, equal ranges in two
      networks, more than 1,000 rows, a missing permission and `--prune`.
- [x] A second run of the script without changes in Azure leaves the file byte-identical.
- [x] No table is wider with names than without them at 1052 and 1280 pixels, and no popover leaves the window.
- [x] The documentation explains the file, the script, both options and the effect on public pull requests.

## Points that Claude added

These were not part of the Maintainer's request. They are listed so that approval covers them knowingly:

1. "(…, removed)" for a network that the plan removes.
2. `vnet-hub/default` if names are not unique.
3. A wide range such as `10.0.0.0/8` lists its named networks only in the popover. The first idea was "contains 3 named
   networks" in the text, which would add little to many cells.
4. `--no-network-names` as an off switch.
5. For a private endpoint, the script writes the resource behind it (the SQL server), not the endpoint.
6. By default the script reads only the active subscription, so that equal ranges of other environments do not get into the file.
7. `--networks-only` and `--prune`.

## Delivery

One step: mapping file, names from the plan, markdown, HTML, script and documentation, followed by a preview for approval.
