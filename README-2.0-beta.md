# tfplan2md 2.0 Beta (`2.0.0-beta.2`)

`2.0.0-beta.2` is the second pre-release of tfplan2md 2.0. It builds on the self-contained, interactive HTML report with ten analysis views, adds names for networks and IP addresses in both HTML and Markdown, supports Terraform 1.16 and 1.17, and reworks the HTML navigator.

1.x stays the stable release. Markdown remains the default format.

You can also view the [2.0 beta page and live example reports on the website](https://oocx.github.io/tfplan2md/2-0.html).

## New since 2.0.0-beta.1

### Ten new views (HTML only)

All ten views are enabled by default during the beta. Pass `--no-html-<name>` to turn a view off, or `--html-<name>` to pin it on (defaults can change before the 2.0 release). Warnings from the network map, traffic matrix, access tree, Conditional Access flow, and lifecycle timeline also appear as review notes in the verdict at the top.

| View | What a reviewer gets | Switch off |
|------|----------------------|------------|
| **Change map** | Summarizes plans with 50 or more resources as one square per resource, grouped by module and sorted by risk, with marks for findings. | `--no-html-change-map` |
| **Same change, many resources** | Shows a change shared by five or more resources of one type once, lists the resources that also change something else, and adds a filter to hide equal cards. | `--no-html-same-changes` |
| **Replacement causes** | Draws which edit starts downstream replacements and changes across modules, and states when the plan does not prove a cause. | `--no-html-replacement-causes` |
| **Resource previews** | Opens a card from a resource name or ID in the plan with its change, findings, role assignments, and group members. | `--no-html-resource-previews` |
| **Network map** | Draws virtual network address spaces and subnets to scale before and after, and warns about overlapping subnets, out-of-range subnets, or overlapping peered networks. | `--no-html-network-map` |
| **Traffic matrix** | Shows which sources reach which ports in a network security group before and after, names the deciding rule, and warns about management ports that open to the Internet or rules that never take effect. | `--no-html-traffic-matrix` |
| **Access tree** | Shows who gets access to what through Azure role assignments, including eligible roles and inherited access, and warns about wider scopes or roles that can grant access. | `--no-html-access-tree` |
| **Conditional Access flow** | Shows an `azuread` or `msgraph` policy as Who, To what, When, and Then, and warns about new exclusions, removed grant controls, or off and report-only states. | `--no-html-conditional-access-flow` |
| **Lifecycle timeline** | Shows how long storage management policy rules keep data in each tier before deletion, and warns about earlier deletion, wider deletion scope, or early tier-exit fees. | `--no-html-lifecycle-timeline` |
| **Value explanations** | Explains IPv4 ranges, durations, Container Apps job schedules, storage replication types, and App Service plan sizes, comparing both sides when values change. | `--no-html-value-explanations` |

See [Switching views on and off](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/docs/features.md#switching-views-on-and-off) for details and scope notes.

### Names for networks and IP addresses (both formats)

Readable names stand next to networks and IP addresses, for example `10.20.4.0/24 (snet-app)` or `10.10.5.31 (in snet-build)`, so unnamed addresses stand out. Resources in the plan supply names without any setup, and `--network-mapping <file>` adds external networks and descriptions. See [Names for networks and IP addresses](#names-for-networks-and-ip-addresses) below.

### Terraform 1.16 and 1.17 (both formats)

- **Replace, keep old:** Replacements with `destroy = false` appear as their own action ("Replace, keep old") so reviewers see that the old object stays in place without Terraform.
- **Failed checks:** A section after the summary lists failed `check` blocks, preconditions, postconditions, and variable or output conditions with their messages.
- **Replacement and destroy reasons:** Replaced and destroyed resources state why (for example, which attribute forces replacement or that the resource was removed from configuration).
- **Actions:** Actions show what happens on failure and which resource triggered an invoked action.

### Reworked navigator (HTML only)

Resource names lead each entry. Each module shows its change counts alongside a bar of the mix of actions, and resources with static analysis findings carry a mark with the count and highest severity. Selecting an entry jumps to and opens its card.

### Bug fixes since 2.0.0-beta.1

- **Secrets in JSON text (both formats):** When an attribute with `jsonencode` text becomes sensitive, unchanged secrets in the old text stay hidden while the rest of the old text stays visible.
- **Parent-child matching (both formats):** Subnets, routes, network security rules, and DNS records match the right parent across resource groups instead of grouping under the first matching name.
- **Finding icons (HTML only):** Resources with several findings show the icon of the highest severity.

## Example reports

These reports were generated by tfplan2md `2.0.0-beta.2` and are hosted on the project website (best viewed in Chrome or Edge in a window at least 1052 pixels wide):

- [Network Names and Security Review](https://oocx.github.io/tfplan2md/assets/reports/network-names.html): 7 changes (plus 2 unchanged subnets) with address names from the plan and a mapping file, a network map, an NSG traffic matrix, and a warning for an SSH rule opened to an unnamed public IP address.
- [Replacement Causes and Bulk Changes](https://oocx.github.io/tfplan2md/assets/reports/replacement-causes.html): 64 changes across 7 modules with the change map, replacement cause chains across modules, two same-change groups (41 storage accounts with 4 exceptions, and 6 queues), and value explanations.
- [Policies and Peered Networks](https://oocx.github.io/tfplan2md/assets/reports/policies-and-networks.html): 16 changes across `azurerm`, `azuread`, and `msgraph` (14 review notes) showing network maps with overlapping subnets and a peered network clash, Conditional Access flows, and storage lifecycle timelines.
- [Access Tree and Traffic Matrix](https://oocx.github.io/tfplan2md/assets/reports/access-tree.html): 17 changes (10 Azure role assignments, 4 network security groups, 5 review notes) showing the access tree with inherited access and wider-scope warnings, plus NSG traffic matrices flagging Internet-exposed SSH/RDP and a rule that never takes effect.
- [Comprehensive Demo](https://oocx.github.io/tfplan2md/assets/reports/comprehensive-demo.html): 40 changes across 4 modules and 5 providers with static analysis findings, a failed check block, a replace-keep-old storage account, access tree, network maps, traffic matrix, firewall rules, and sensitive value handling.
- [Azure NSG Rules](https://oocx.github.io/tfplan2md/assets/reports/azurerm-nsg-rules.html): 3 Network Security Groups with inbound and outbound traffic matrices, Azure default rules, semantic rule diffs, and port popovers.
- [Azure Firewall Policy](https://oocx.github.io/tfplan2md/assets/reports/azurerm-firewall-policy.html): 3 rule collection groups (network, application, and NAT rules) with IP group ID popovers, known-after-apply references, and port and IPv4 range popovers.
- [AzAPI Large Values](https://oocx.github.io/tfplan2md/assets/reports/azapi-large-values.html): 1 updated AzAPI resource with a large-value diff, word-level highlighting, inline or side-by-side view, full-view dialog, and a Microsoft Learn API reference link.

## What 2.0 adds compared with 1.x

- **Self-contained HTML report:** `--format html` writes one HTML file, and `--html-output <file>` writes HTML alongside Markdown in the same run. The file has no external references and makes no network requests.
- **Full content plus analysis views:** Summary, module grouping, attribute diffs, large values, outputs, drift, static analysis findings, resolved names, provider views (Azure Firewall, NSG rules, role assignments, AzAPI, Azure AD, Microsoft Graph, Azure DevOps), and the ten HTML views.
- **Built for large plans:** A verdict at the top (destroyed and replaced resources, objects kept without Terraform, failed checks, critical and high findings, review notes, plan errors), a module and resource navigator, and live-count filters by action, module, provider, type, findings, and equal changes.
- **Details on demand:** Popovers for full resource IDs, attribute findings, large-value previews, well-known ports, network details, and resource previews. Inline or side-by-side layout for large-value diffs with changed words highlighted, plus Expand all / Collapse all and "Changed attributes only" (with `--show-unchanged-values`).
- **Works without JavaScript:** Layout, navigator, filters, expand/collapse, diff layout, popovers, views, and light and dark theme work when scripts are blocked. JavaScript adds search, copy buttons, and keyboard navigation (`/`, `j`, `k`, `e`).
- **Sensitive values stay out:** Sensitive values never appear anywhere in the HTML file, including hidden parts. Each side of a change is hidden only when Terraform marks that side. `--show-sensitive` is rejected when combined with HTML output.

See the [2.0 HTML report documentation](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/docs/features.md#html-report-20-pre-release) for all options and details.

## Names for networks and IP addresses

Virtual networks, subnets, network interfaces, private endpoints, public IP addresses and prefixes, load balancers, firewalls, and local network gateways of `azurerm` (plus virtual networks and subnets of `azapi`) supply names automatically from the plan, including data sources and unchanged resources.

To add names and descriptions for networks outside the plan, pass `--network-mapping <file>`. Pass `--no-network-names` to show addresses without names and skip reading the mapping file.

### Mapping file example

```json
{
  "networks": [
    {
      "range": "10.20.1.0/24",
      "name": "snet-web",
      "description": "Web servers behind the application gateway",
      "resourceId": "/subscriptions/.../virtualNetworks/vnet-shop-prod/subnets/snet-web"
    },
    {
      "range": "203.0.113.7",
      "name": "office-berlin",
      "description": "VPN exit of the Berlin office"
    }
  ]
}
```

### Creating the mapping file from Azure

[`scripts/create-network-mapping.cs`](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/scripts/create-network-mapping.cs) queries Azure Resource Graph to generate or update `networks.json`. It needs the .NET 11 SDK and a signed-in Azure CLI (`az login`). It is not part of the Docker image, and `tfplan2md` itself never uses the network.

```bash
dotnet run scripts/create-network-mapping.cs -- networks.json \
  --subscription "Shared Services" \
  --subscription "Shop Production"
```

Re-running the script adds new entries without overwriting your edited `name` or `description` values. It also supports `--management-group <ID>`, `--networks-only`, and `--prune`.

**Beta note:** `scripts/create-network-mapping.cs` has only been tested with recorded responses, not yet against a real Azure subscription. It only reads from Azure. Please report anything that does not work.

### Public pull requests

Names, descriptions, and resource IDs become part of the report (for addresses shown in the plan, enclosing networks, and named networks inside wide ranges). Consider what becomes visible before publishing reports of a private network in a public pull request. Pass `--no-network-names` to omit all of them. Sensitive addresses are hidden and never named.

See [Names for Networks and IP Addresses](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/docs/features.md#names-for-networks-and-ip-addresses) for full documentation.

## Install and quick start

This is a pre-release. It is not tagged `latest` on Docker Hub and is not published to Homebrew. Install it by naming the version.

### Docker

```bash
docker pull oocx/tfplan2md:2.0.0-beta.2
```

On Linux, pass `--user "$(id -u):$(id -g)"` when writing files into a mounted directory:

```bash
docker run --rm --user "$(id -u):$(id -g)" -v "$(pwd):/data" \
  oocx/tfplan2md:2.0.0-beta.2 \
  /data/plan.json --output /data/plan.md --html-output /data/plan.html
```

### Pre-built binaries

Download a binary for Linux, Windows, or macOS from the [v2.0.0-beta.2 GitHub release](https://github.com/oocx/tfplan2md/releases/tag/v2.0.0-beta.2).

Use `--format html` to write only an HTML report, or `--html-output` to write both Markdown and HTML from one run. The file extension never selects the format: `--output plan.html` alone writes Markdown.

```bash
# HTML report only
tfplan2md plan.json --format html --output plan.html

# Both Markdown and HTML from one run, with network names
tfplan2md plan.json --network-mapping networks.json \
  --output plan.md --html-output plan.html
```

## Recommended pull request setup

Post a short Markdown summary as the pull request comment and link to the full HTML report. One run creates both files, because `--template` and `--render-target` apply only to Markdown:

```bash
tfplan2md plan.json --render-target github --template summary \
  --output summary.md --html-output plan.html
```

On GitHub, attach `plan.html` with [PR Artifacts](https://github.com/github/gh-pr-artifact), a GitHub public preview that each account enables for itself. GitHub displays the file in the *Artifacts* tab of the pull request:

```bash
gh extension install github/gh-pr-artifact
gh pr-artifact publish 123 plan.html
```

For complete GitHub Actions workflows (one plan, and several Terraform roots with one or multiple comments), see [Attaching it to a GitHub pull request](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/docs/features.md#attaching-it-to-a-github-pull-request).

For Azure DevOps, publish `plan.html` as a pipeline artifact. See [Attaching it to an Azure DevOps pipeline run](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/docs/features.md#attaching-it-to-an-azure-devops-pipeline-run) for a pipeline example.

## Breaking changes

Compared with 1.x:

- `--large-value-format` is no longer supported. 1.x versions already stop with an error when it is used. Use `--render-target` (`github`, `azuredevops`, or `bitbucket`) instead.
- Networks and IP addresses in the Markdown report show a name behind them when the plan or mapping file has one. Tools parsing addresses from Markdown see different text; pass `--no-network-names` for the old output.
- The Markdown report shows the Terraform 1.16 and 1.17 additions (replace-keep-old, failed checks, replacement/destroy reasons, action details) when the plan contains them.

## Known limits

- **Browsers and window size:** The HTML report targets current Chromium-based browsers (Chrome, Edge, and the preview of GitHub PR Artifacts) and windows at least 1052 pixels wide. Other browsers display the content, though some interactive parts may not work.
- **Without JavaScript:** Search, copy buttons, and keyboard navigation require JavaScript. All other parts of the report work without it.
- **Network mapping script:** `scripts/create-network-mapping.cs` has only been tested with recorded responses, not yet against a real Azure subscription. It only reads from Azure.
- **Network names scope:** IPv6 ranges such as `fd00:20::/48` get no name in ordinary attribute tables (single IPv6 addresses and IPv6 ranges in the traffic matrix do). Names do not appear in large values, scripts, JSON code, or free text.
- **Sensitive values:** `--show-sensitive` is rejected when combined with `--format html` or `--html-output`; run a separate Markdown conversion when needed. A secret inside YAML text or a connection string can still show in the old value if only the new state marks it as sensitive.
- **GitHub PR Artifacts:** PR Artifacts is a public preview enabled per account. It displays reports of 5 MB; a plan with 1,000 changed resources stays below that, though a plan with many very large values can exceed it. For pull requests from forks, `GITHUB_TOKEN` is read-only by default.
- **Beta defaults and distribution:** `2.0.0-beta.2` is not tagged `latest` on Docker Hub and is not on Homebrew. All ten HTML views are enabled during the beta, and defaults can change before the 2.0 release.

## Feedback

Please report bugs, rendering issues, or feedback on `scripts/create-network-mapping.cs` in [GitHub issues](https://github.com/oocx/tfplan2md/issues).
